-- Rooms: what the players of a room (a convoy in the database) do together.
--   A room was "drive the Lagos to Ibadan road together". Now its leader also chooses WHAT they do and WHERE:
--     drive   free drive in one of the game's worlds
--     job     everybody takes the leader's job, each with their own truck and their own pay
--     race    a race on a race ground (the race itself runs on the players' devices: no coins are won or lost here)
-- Nothing that exists is removed or rewritten: four new columns with defaults, one new function, and four functions that keep their signature and their old behaviour for a room without a plan.
-- The server still decides: only the leader plans, only in the lobby; a changed plan clears everybody's ready flag; a job is checked for the leader when chosen and for EVERY member at the start.
create temp table _fn_before as select oid from pg_proc where pronamespace = 'public'::regnamespace;

alter table convoys
  add column activity  text not null default 'drive' check (activity in ('drive','job','race')),
  add column place     text check (place ~ '^[a-z0-9][a-z0-9-]{2,39}$'),       -- the game's world (a route file of the game); null = the world of route_code
  add column job_id    uuid references jobs(id) on delete set null,
  add column race_code text check (race_code ~ '^[a-z0-9][a-z0-9-]{1,39}$');
create index convoys_job_idx on convoys(job_id) where job_id is not null;

-- ---------------------------------------------------------------- what the room looks like to its members (the 20261011000002 version plus the plan)
create or replace function _convoy_json(p_viewer uuid, c convoys) returns jsonb
language plpgsql stable security definer set search_path = public as $$
declare v_members jsonb; v_count integer; v_job jsonb;
begin
  select coalesce(jsonb_agg((_person_json(p_viewer, m.player_id) - 'friend_status') || jsonb_build_object(
           'is_leader', m.player_id = c.leader_id, 'joined_at', m.joined_at, 'ready', m.ready or m.player_id = c.leader_id,
           'vehicle', _member_vehicle(m.player_id),
           'connected', exists (select 1 from game_sessions s where s.player_id = m.player_id and s.ended_at is null and s.last_seen_at > now() - make_interval(secs => cfg('presence_ttl_seconds')))) order by m.joined_at, m.player_id), '[]'::jsonb), count(*)
    into v_members, v_count from convoy_members m where m.convoy_id = c.id;
  if c.activity = 'job' and c.job_id is not null then
    select _job_json(j, p_viewer, (select level from profiles where id = p_viewer)) into v_job from jobs j where j.id = c.job_id;
  end if;
  return jsonb_build_object('id', c.id, 'name', c.name, 'leader_id', c.leader_id, 'is_leader', p_viewer = c.leader_id,
    'capacity', c.capacity, 'is_private', c.is_private, 'member_count', v_count,
    'status', case when c.disbanded_at is not null then 'disbanded' when c.phase = 'driving' then 'in_progress' when v_count >= c.capacity then 'full'
                   when c.session_code is not null then 'in_session' else 'open' end,
    'phase', c.phase, 'route', _route_json(c.route_code), 'tags', to_jsonb(c.tags), 'language', c.language, 'started_at', c.started_at,
    'driving_mode', c.driving_mode, 'min_level', c.min_level, 'has_password', c.password_hash is not null,
    'activity', c.activity, 'place', c.place, 'race', c.race_code, 'job', v_job,
    'invited', coalesce((select jsonb_agg(jsonb_build_object('player_id', i.invitee_id, 'display_name', p.display_name, 'level', p.level, 'created_at', i.created_at) order by i.created_at)
                           from convoy_invites i join profiles p on p.id = i.invitee_id where i.convoy_id = c.id and i.status = 'pending' and i.expires_at > now()), '[]'::jsonb),
    'all_ready', not exists (select 1 from convoy_members m where m.convoy_id = c.id and m.player_id <> c.leader_id and not m.ready),
    'session_active', c.session_code is not null, 'created_at', c.created_at, 'members', v_members);
end $$;

-- ---------------------------------------------------------------- the leader's plan
create function set_room_plan(p_activity text, p_place text default null, p_job uuid default null, p_race text default null) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); c convoys; j jobs; v_reason text; v_line text;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('convoy_write', 60, 60);
  c := _my_led_convoy();
  if c.phase <> 'lobby' then raise exception 'convoy_driving'; end if;
  if p_activity is null or p_activity not in ('drive','job','race') or p_place is null then raise exception 'invalid_plan'; end if;
  if (p_activity = 'race') <> (p_race is not null) or (p_activity <> 'job' and p_job is not null) then raise exception 'invalid_plan'; end if;
  if p_job is not null then
    select * into j from jobs where id = p_job;
    if not found then raise exception 'job_not_found'; end if;
    if j.status <> 'open' or j.expires_at <= now() then raise exception 'job_unavailable'; end if;
    v_reason := _job_block_reason(j, v_uid, (select level from profiles where id = v_uid));
    if v_reason is not null then raise exception '%', v_reason; end if;
  end if;
  if (c.activity, c.place, c.job_id, c.race_code) is distinct from (p_activity, p_place, p_job, p_race) then
    begin
      update convoys set activity = p_activity, place = p_place, job_id = p_job, race_code = p_race where id = c.id returning * into c;
    exception when check_violation then raise exception 'invalid_plan';
    end;
    update convoy_members set ready = false where convoy_id = c.id;               -- the ready check is about THIS plan
    v_line := case p_activity when 'drive' then 'Plan: drive together.' when 'race' then 'Plan: a race.'
                   else 'Plan: a job together' || case when p_job is null then '.' else ': ' || j.cargo_type || '.' end end;
    perform _convoy_sys(c.id, v_line);
  end if;
  return _convoy_json(v_uid, c);
end $$;

create or replace function set_my_ready(p_ready boolean) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); c convoys;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('convoy_ready', 30, 60);
  select cv.* into c from convoy_members m join convoys cv on cv.id = m.convoy_id where m.player_id = v_uid and cv.disbanded_at is null for update of cv;
  if not found then raise exception 'not_in_convoy'; end if;
  if c.phase <> 'lobby' then raise exception 'convoy_driving'; end if;
  if p_ready and c.route_code is null and c.place is null then raise exception 'route_required'; end if;
  if p_ready and c.activity = 'job' and c.job_id is null then raise exception 'job_required'; end if;
  update convoy_members set ready = coalesce(p_ready, false) where convoy_id = c.id and player_id = v_uid;
  return _convoy_json(v_uid, c);
end $$;

create or replace function start_convoy_drive() returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); c convoys; r world_routes; j jobs; m record; v_what text;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('convoy_write', 60, 60);
  c := _my_led_convoy();
  if c.phase <> 'lobby' then raise exception 'convoy_driving'; end if;
  if c.place is null then                                            -- a room without a plan: exactly as before
    if c.route_code is null then raise exception 'route_required'; end if;
    select * into r from world_routes where code = c.route_code;
    if r.status <> 'OPEN' then raise exception 'route_unavailable'; end if;
  elsif c.activity = 'job' then
    if c.job_id is null then raise exception 'job_required'; end if;
    select * into j from jobs where id = c.job_id;
    if j.status <> 'open' or j.expires_at <= now() then raise exception 'job_unavailable'; end if;
    if (select count(*) from job_assignments where job_id = j.id and status in ('accepted','in_progress','completed')) >= j.max_participants then raise exception 'job_full'; end if;
  end if;
  if exists (select 1 from convoy_members where convoy_id = c.id and player_id <> v_uid and not ready) then raise exception 'members_not_ready'; end if;
  -- everyone must actually be online: a member whose heartbeat has stopped could not join the live session, so the start would only strand them
  if exists (select 1 from convoy_members cm where cm.convoy_id = c.id and not exists (
               select 1 from game_sessions gs where gs.player_id = cm.player_id and gs.ended_at is null and gs.last_seen_at > now() - make_interval(secs => cfg('presence_ttl_seconds')))) then
    raise exception 'members_offline';
  end if;
  for m in select cm.player_id, p.level from convoy_members cm join profiles p on p.id = cm.player_id where cm.convoy_id = c.id loop
    if r.id is not null and m.level < r.unlock_level or j.id is not null and m.level < j.min_level then raise exception 'member_level_too_low'; end if;
    if j.id is not null then
      if exists (select 1 from job_assignments a where a.player_id = m.player_id and (a.status in ('accepted','in_progress') or a.job_id = j.id))
         or exists (select 1 from bus_runs b where b.player_id = m.player_id and b.status = 'active') then raise exception 'member_busy'; end if;
      if not exists (select 1 from vehicle_ownership v join vehicle_definitions d on d.id = v.definition_id
                      where v.player_id = m.player_id and d.category = j.required_category and v.damage_pct < 100) then raise exception 'member_no_vehicle'; end if;
    end if;
  end loop;
  update convoys set phase = 'driving', started_at = now() where id = c.id returning * into c;
  v_what := case when j.id is not null then j.cargo_type when c.activity = 'race' then 'a race' else coalesce(r.name, 'driving together') end;
  perform _convoy_sys(c.id, 'The convoy is on the road: ' || v_what || '.');
  for m in select player_id from convoy_members where convoy_id = c.id and player_id <> v_uid loop
    perform _notify(m.player_id, 'convoy_event', 'Convoy on the road', c.name || ' has started: ' || v_what || '.', jsonb_build_object('convoy_id', c.id));
  end loop;
  perform _track(v_uid, 'convoy_started', jsonb_build_object('convoy_id', c.id, 'players', (select count(*) from convoy_members where convoy_id = c.id)));
  return _convoy_json(v_uid, c);
end $$;

-- ---------------------------------------------------------------- the shared job
-- The 20261009000006 version with one difference: the places of a job are not counted for a player whose own room is on the road with exactly this job. Everybody still drives the whole way and
-- is paid by the same rules (telemetry, time, damage); the unique index still allows each player one assignment per job and one active job.
create or replace function accept_job(p_job uuid, p_vehicle uuid) returns uuid
language plpgsql security definer set search_path = public as $$
declare
  v_uid uuid := auth.uid(); v_job jobs; v_veh vehicle_ownership; v_cat text; v_id uuid;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  if exists (select 1 from bus_runs where player_id = v_uid and status = 'active') then raise exception 'bus_run_active'; end if;
  select * into v_job from jobs where id = p_job for update;
  if not found then raise exception 'job_not_found'; end if;
  if v_job.status <> 'open' or v_job.expires_at <= now() then raise exception 'job_unavailable'; end if;
  select * into v_veh from vehicle_ownership where id = p_vehicle and player_id = v_uid;
  if not found then raise exception 'vehicle_not_owned'; end if;
  select category into v_cat from vehicle_definitions where id = v_veh.definition_id;
  if v_cat <> v_job.required_category then raise exception 'wrong_vehicle_category'; end if;
  if v_veh.damage_pct >= 100 then raise exception 'vehicle_destroyed'; end if;
  if (select count(*) from job_assignments where job_id = p_job
        and status in ('accepted','in_progress','completed')) >= v_job.max_participants
     and not exists (select 1 from convoy_members m join convoys c on c.id = m.convoy_id
                      where m.player_id = v_uid and c.disbanded_at is null and c.phase = 'driving' and c.activity = 'job' and c.job_id = p_job) then
    raise exception 'job_full';
  end if;
  insert into job_assignments(job_id, player_id, vehicle_id) values (p_job, v_uid, p_vehicle)
    returning id into v_id;
  return v_id;
exception when unique_violation then raise exception 'already_assigned';
end $$;

-- ---------------------------------------------------------------- the list of open convoys says what each one does (the 20261011000002 version plus the plan)
create or replace function list_open_convoys(p_limit integer default 20, p_offset integer default 0, p_search text default null, p_tag text default null)
returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v_q text; v_total integer; v_items jsonb; v_off integer; v_lim integer; v_level integer;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('convoy_read', 120, 60);
  select level into v_level from profiles where id = v_uid;
  if p_tag is not null and p_tag not in ('jobs','freight','chill_drive','realistic_driving','training','help_support','friendly','long_haul','events') then raise exception 'invalid_tag'; end if;
  v_q := nullif(trim(coalesce(p_search, '')), '');
  if v_q is not null then
    if char_length(v_q) > 40 then raise exception 'invalid_search'; end if;
    v_q := '%' || replace(replace(replace(lower(v_q), '\', '\\'), '%', '\%'), '_', '\_') || '%';
  end if;
  v_off := greatest(coalesce(p_offset, 0), 0); v_lim := least(greatest(coalesce(p_limit, 20), 1), 50);
  with f as (
    select c.id, row_number() over (order by (c.phase = 'lobby') desc, c.created_at desc, c.id) as seq
      from convoys c join profiles l on l.id = c.leader_id left join world_routes r on r.code = c.route_code
     where c.disbanded_at is null and not c.is_private
       and (p_tag is null or p_tag = any (c.tags))
       and (v_q is null or lower(c.name) like v_q or lower(l.display_name) like v_q or lower(coalesce(r.name, '')) like v_q))
  select (select count(*)::int from f),
         coalesce((select jsonb_agg(jsonb_build_object('id', c.id, 'name', c.name, 'leader', l.display_name, 'capacity', c.capacity,
                     'member_count', (select count(*) from convoy_members where convoy_id = c.id), 'phase', c.phase,
                     'activity', c.activity, 'place', c.place, 'race', c.race_code, 'cargo', case when c.activity = 'job' then (select j.cargo_type from jobs j where j.id = c.job_id) end,
                     'session_active', c.session_code is not null, 'created_at', c.created_at, 'route', _route_json(c.route_code),
                     'tags', to_jsonb(c.tags), 'language', c.language, 'driving_mode', c.driving_mode, 'min_level', c.min_level, 'has_password', c.password_hash is not null,
                     'joinable', (select count(*) from convoy_members where convoy_id = c.id) < c.capacity and v_level >= c.min_level) order by f.seq)
                     from f join convoys c on c.id = f.id join profiles l on l.id = c.leader_id where f.seq > v_off and f.seq <= v_off + v_lim), '[]'::jsonb)
    into v_total, v_items;
  return jsonb_build_object('total', v_total, 'items', v_items, 'server_time', now());
end $$;

-- ---------------------------------------------------------------- lock-down (same convention as every migration)
do $$ declare r record;
begin
  for r in select p.oid::regprocedure as sig, p.proname from pg_proc p
            where p.pronamespace = 'public'::regnamespace and p.oid not in (select oid from _fn_before) loop
    execute format('revoke execute on function %s from public, anon, authenticated', r.sig);
    if r.proname = 'set_room_plan' then execute format('grant execute on function %s to authenticated', r.sig); end if;
  end loop;
end $$;
