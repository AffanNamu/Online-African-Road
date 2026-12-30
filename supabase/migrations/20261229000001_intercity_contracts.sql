-- Contracts between cities for the long trucks (docs/CONTRACTS.md; owner's directive of 2026-12-27, part E: "intercity cargo contracts ... deadlines ... cargo damage ... better-paying contracts").
-- PREPARED, NOT APPLIED: the live database changes only with the owner's yes.
--   * contract_depots, contract_links   where the depots of the maps stand and which roads join two maps: the game's own data (Routes/start_places.json, WorldMap/road_network.json), written here by a test (ContractTests) that fails when they part.
--   * contracts        the offers. Made by the server on demand (contract_board), with the numbers of NetCore/Contracts.cs, never by a client.
--   * contract_runs    one player's drive with one contract. The rules of a job hold: only the server's clock counts, a position is accepted only when the truck could have got there, the distance is the server's own sum.
--     New here: the truck goes from map to map. contract_enter_map accepts a new map only when a road joins it to the last one and the truck stood at the end of that road; the way is the player's choice.
--   * fuel is taken from the vehicle with every accepted position and every road between two maps, so that a pump on the way fills what is really missing (buy_fuel needs no word about contracts).
--   * the pay is the contract's; it falls when an urgent load comes late and when the truck took damage on the way (more for fragile loads), and is never less than a quarter.
-- One thing at a time, as always: a contract, a job of the board or a bus run.
create temp table _fn_before as select oid from pg_proc where pronamespace = 'public'::regnamespace;

create table contract_depots (route text primary key check (route ~ '^[a-z0-9-]{3,40}$'), name text not null, world_x double precision not null, world_z double precision not null);
create table contract_links (id text primary key, km numeric not null check (km >= 0), a_route text not null references contract_depots(route), a_x double precision not null, a_z double precision not null, b_route text not null references contract_depots(route), b_x double precision not null, b_z double precision not null, check (a_route <> b_route));
create table contract_cargo (name text primary key references cargo_types(name), min_kg integer not null check (min_kg > 0), max_kg integer not null check (max_kg >= min_kg), fragile boolean not null, special boolean not null);
create table contracts (
  id uuid primary key default gen_random_uuid(), from_route text not null references contract_depots(route), to_route text not null references contract_depots(route), cargo text not null references contract_cargo(name), kg integer not null check (kg > 0),
  maps integer not null check (maps between 2 and 20), drive_km numeric not null check (drive_km > 0), road_km numeric not null check (road_km >= 0), difficulty smallint not null check (difficulty between 1 and 5), min_level integer not null check (min_level >= 1), pay bigint not null check (pay > 0), xp integer not null check (xp >= 0),
  fragile boolean not null, special boolean not null, urgent boolean not null, minutes numeric not null check (minutes >= 0), status text not null default 'open' check (status in ('open', 'taken', 'expired')), created_at timestamptz not null default now(), expires_at timestamptz not null default now() + interval '6 hours', check (from_route <> to_route), check (urgent = (minutes > 0)));
create index contracts_open on contracts(from_route, expires_at) where status = 'open';
create table contract_runs (
  id uuid primary key default gen_random_uuid(), contract_id uuid not null unique references contracts(id), player_id uuid not null references profiles(id) on delete cascade, vehicle_id uuid not null references vehicle_ownership(id),
  status text not null default 'accepted' check (status in ('accepted', 'in_progress', 'completed', 'abandoned')), accepted_at timestamptz not null default now(), started_at timestamptz, completed_at timestamptz,
  route text not null, last_x double precision, last_z double precision, last_at timestamptz, driven_km numeric not null default 0, road_km numeric not null default 0, maps integer not null default 1, rejected integer not null default 0, flagged boolean not null default false, damage_start numeric not null default 0, paid bigint);
create unique index contract_runs_one on contract_runs(player_id) where status in ('accepted', 'in_progress');
create index contract_runs_player on contract_runs(player_id, accepted_at desc);
do $$ declare t text; begin foreach t in array array['contract_depots','contract_links','contract_cargo','contracts','contract_runs'] loop execute format('alter table %I enable row level security', t); execute format('revoke all on %I from anon, authenticated', t); end loop; end $$;

insert into contract_cargo(name, min_kg, max_kg, fragile, special) values
  ('Containers', 14000, 24000, false, false), ('Electronics', 9000, 16000, true, false), ('Furniture', 8000, 14000, true, false), ('Textiles', 9000, 18000, false, false), ('Fuel (Diesel)', 24000, 33000, false, true),
  ('Cement Bags', 22000, 27000, false, false), ('Steel Pipes', 14000, 18000, false, false), ('Agricultural Goods', 16000, 24000, false, false), ('Food & Produce', 12000, 20000, true, false);

-- BEGIN MAP DATA (written by ContractTests, ARO_WRITE_CONTRACTS=1)
insert into contract_depots(route, name, world_x, world_z) values
  ('ng-lagos-island', 'Lagos Island', 1080, 124),
  ('ng-lagos-victoria', 'Victoria Island', 8043, -1503),
  ('ng-lagos-apapa', 'Apapa port', -431, -2137),
  ('ng-lagos-ibadan', 'the Ibadan road', 1521, -454),
  ('ng-lokoja-city', 'Lokoja', 1915, 6147),
  ('ng-abuja-central', 'Abuja', -5346, -2428),
  ('ng-kaduna-city', 'Kaduna', 2057, 3913),
  ('ng-kano-city', 'Kano', -3519, -3845),
  ('ng-jos-city', 'Jos', -1191, -8337),
  ('ng-yola-city', 'Yola', 3324, 7155),
  ('ng-jalingo-city', 'Jalingo', -5246, -2234),
  ('ng-mubi-city', 'Mubi', -1397, -4836),
  ('ng-portharcourt-city', 'Port Harcourt', 5248, 6796);
insert into contract_links(id, km, a_route, a_x, a_z, b_route, b_x, b_z) values
  ('lagos-island-victoria', 1, 'ng-lagos-island', 2640, 120, 'ng-lagos-victoria', 1190, -300),
  ('lagos-island-apapa', 1, 'ng-lagos-island', -1255, 1687, 'ng-lagos-apapa', -1049, -368),
  ('lagos-ibadan-road', 12, 'ng-lagos-island', 1120, 4970, 'ng-lagos-ibadan', 0, 0),
  ('ibadan-lokoja', 390, 'ng-lagos-ibadan', 39500, 22800, 'ng-lokoja-city', -4100, 50),
  ('lokoja-abuja', 195, 'ng-lokoja-city', 1985, 6700, 'ng-abuja-central', -5650, -2548),
  ('abuja-kaduna', 185, 'ng-abuja-central', -2560, 3500, 'ng-kaduna-city', -1920, -6100),
  ('kaduna-kano', 230, 'ng-kaduna-city', 1031, 5500, 'ng-kano-city', -4900, -4700),
  ('kaduna-jos', 220, 'ng-kaduna-city', 2950, 1560, 'ng-jos-city', -4400, 8000),
  ('abuja-jos', 270, 'ng-abuja-central', 1079, -3368, 'ng-jos-city', -2150, -8700),
  ('jos-yola', 520, 'ng-jos-city', 3800, 9800, 'ng-yola-city', -7000, 3250),
  ('abuja-jalingo', 560, 'ng-abuja-central', 3575, 2500, 'ng-jalingo-city', -7200, -2520),
  ('jalingo-yola', 165, 'ng-jalingo-city', 6900, 9260, 'ng-yola-city', -4700, -2500),
  ('yola-mubi', 190, 'ng-yola-city', 3480, 8300, 'ng-mubi-city', -3220, -5350),
  ('lokoja-portharcourt', 470, 'ng-lokoja-city', 470, -7350, 'ng-portharcourt-city', 6900, 7390),
  ('lagos-portharcourt', 610, 'ng-lagos-victoria', 8700, -1262, 'ng-portharcourt-city', -4200, 8570);
-- END MAP DATA

-- ---------------------------------------------------------------- the numbers of NetCore/Contracts.cs (ContractTests compares the two)
insert into game_config(key, value, note) values
  ('contract_winding', 1.3, 'streets are longer than the straight line between two places by this much'), ('contract_road_share', 1.0 / 12.0, 'the share of the road between two cities that counts, for the pay and for the fuel'),
  ('contract_coins_per_km', 60, 'coins for a kilometre'), ('contract_minutes_per_km', 2.2, 'minutes an urgent contract has for every kilometre driven in the maps'), ('contract_minutes_start', 8, 'and once'), ('contract_late_per_minute', 0.02, 'share of the pay lost for every minute late'),
  ('contract_late_least', 0.60, 'and what is left at least'), ('contract_cargo_least', 0.40, 'what is left for spoiled cargo at least'), ('contract_fuel_kept_l', 15, 'litres the road between two cities never takes')
on conflict (key) do nothing;

create function _contract_pay(p_drive_km numeric, p_road_km numeric, p_kg integer, p_fragile boolean, p_special boolean, p_urgent boolean) returns bigint language sql stable set search_path = public as $$
  select (round((p_drive_km + p_road_km * cfg('contract_road_share')) * cfg('contract_coins_per_km')
    * (1 + case when p_fragile then 0.25 else 0 end + case when p_special then 0.35 else 0 end + case when p_urgent then 0.20 else 0 end + greatest(0, p_kg - 20000) / 1000.0 * 0.012) / 10) * 10)::bigint $$;
create function _contract_cargo_pct(p_damage numeric, p_fragile boolean) returns numeric language sql immutable as $$ select greatest(0, 100 - greatest(0, p_damage) * case when p_fragile then 2.5 else 1 end) $$;
create function _contract_share(p_late_min numeric, p_cargo_pct numeric) returns numeric language sql stable set search_path = public as $$
  select case when p_late_min <= 0 then 1 else greatest(cfg('contract_late_least'), 1 - cfg('contract_late_per_minute') * ceil(p_late_min)) end * case when p_cargo_pct >= 95 then 1 else greatest(cfg('contract_cargo_least'), p_cargo_pct / 95) end $$;

/* The shortest way by road between the depots of two maps (RoadNetwork.Way): how many maps it goes through, how far the roads between them are, and how much is driven inside them (ContractBoard.DriveKm). Null when no road leads there. */
create function _contract_way(p_from text, p_to text, out o_maps integer, out o_km numeric, out o_drive numeric) language plpgsql stable set search_path = public as $$
begin
  with recursive l as (select id, km, a_route as h, a_x as hx, a_z as hz, b_route as t, b_x as tx, b_z as tz from contract_links union all select id, km, b_route, b_x, b_z, a_route, a_x, a_z from contract_links),
  w(route, maps, km, x, z, m, seen) as (
    select route, 1, 0::numeric, world_x, world_z, 0::double precision, array[route] from contract_depots where route = p_from
    union all
    select l.t, w.maps + 1, w.km + l.km, l.tx, l.tz, w.m + sqrt(power(l.hx - w.x, 2) + power(l.hz - w.z, 2)), w.seen || l.t from w join l on l.h = w.route where w.maps < 12 and l.t <> all(w.seen))
  select w.maps, w.km, round(((w.m + sqrt(power(d.world_x - w.x, 2) + power(d.world_z - w.z, 2))) / 1000.0 * cfg('contract_winding'))::numeric, 1) into o_maps, o_km, o_drive from w join contract_depots d on d.route = p_to where w.route = p_to order by w.km + 15 * w.maps, w.maps limit 1;
end $$;

create function _make_contracts(p_route text, p_count integer) returns integer language plpgsql security definer set search_path = public as $$
declare r record; c contract_cargo; v_kg integer; v_urgent boolean; v_class integer; v_diff integer; v_n integer := 0;
begin
  for r in select q.route, w.o_maps as maps, w.o_km as km, w.o_drive as drive, ntile(3) over (order by w.o_km) as part from contract_depots q cross join lateral _contract_way(p_route, q.route) w where q.route <> p_route and w.o_maps is not null order by random() loop
    exit when v_n >= p_count;
    continue when (select count(*) from contracts k where k.from_route = p_route and k.status = 'open' and k.expires_at > now() and k.to_route = r.route) > 0;
    select * into c from contract_cargo order by random() limit 1; v_kg := round((c.min_kg + random() * (c.max_kg - c.min_kg)) / 500) * 500; v_urgent := random() < 0.34;
    v_class := case when r.maps <= 1 or r.km < 20 then 0 when r.km < 600 then 1 else 2 end; v_diff := least(5, 1 + v_class + c.fragile::int + c.special::int);
    insert into contracts(from_route, to_route, cargo, kg, maps, drive_km, road_km, difficulty, min_level, pay, xp, fragile, special, urgent, minutes)
    values (p_route, r.route, c.name, v_kg, r.maps, r.drive, r.km, v_diff, case v_class when 0 then 1 when 1 then 2 else 4 end, _contract_pay(r.drive, r.km, v_kg, c.fragile, c.special, v_urgent),
      ceil((r.drive + r.km * cfg('contract_road_share')) * (5 + v_diff * 2)), c.fragile, c.special, v_urgent, case when v_urgent then ceil(cfg('contract_minutes_start') + r.drive * cfg('contract_minutes_per_km')) else 0 end);
    v_n := v_n + 1;
  end loop; return v_n;
end $$;

-- ---------------------------------------------------------------- what the player sees and does
/* Three offers of one depot: one near, one middle, one far as long as there are such. Names are those of contract_depots; field names are those of NetCore/Contracts.cs. */
create function contract_board(p_route text) returns jsonb language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v_open integer;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if; perform _rate_limit('contracts_read', 60, 60);
  if not exists (select 1 from contract_depots where route = p_route) then raise exception 'depot_not_found'; end if;
  perform pg_advisory_xact_lock(hashtext('contracts:' || p_route)); update contracts set status = 'expired' where from_route = p_route and status = 'open' and expires_at <= now();
  select count(*) into v_open from contracts where from_route = p_route and status = 'open'; if v_open < 6 then perform _make_contracts(p_route, 6 - v_open); end if;
  return jsonb_build_object('server_time', now(), 'items', coalesce((select jsonb_agg(jsonb_build_object('id', q.id, 'fromRoute', q.from_route, 'toRoute', q.to_route, 'fromName', f.name, 'toName', t.name, 'cargo', q.cargo, 'kg', q.kg, 'maps', q.maps, 'minLevel', q.min_level, 'xp', q.xp, 'difficulty', q.difficulty,
      'roadKm', q.road_km, 'driveKm', q.drive_km, 'minutes', q.minutes, 'pay', q.pay, 'fragile', q.fragile, 'special', q.special, 'urgent', q.urgent) order by q.road_km)
    from (select distinct on (n) o.* from (select k.*, ntile(3) over (order by k.road_km, k.id) as n from contracts k where k.from_route = p_route and k.status = 'open') o order by n, o.created_at, o.id) q
    join contract_depots f on f.route = q.from_route join contract_depots t on t.route = q.to_route), '[]'::jsonb));
end $$;

create function accept_contract(p_contract uuid, p_vehicle uuid) returns uuid language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); c contracts; v vehicle_ownership; d vehicle_definitions; v_id uuid;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if; perform _rate_limit('contract_write', 30, 60); perform pg_advisory_xact_lock(hashtext('activity:' || v_uid));
  if exists (select 1 from bus_runs where player_id = v_uid and status = 'active') then raise exception 'bus_run_active'; end if;
  if exists (select 1 from job_assignments where player_id = v_uid and status in ('accepted', 'in_progress')) then raise exception 'job_active'; end if;
  if exists (select 1 from contract_runs where player_id = v_uid and status in ('accepted', 'in_progress')) then raise exception 'contract_active'; end if;
  select * into c from contracts where id = p_contract for update; if not found then raise exception 'contract_not_found'; end if;
  if c.status <> 'open' or c.expires_at <= now() then raise exception 'contract_unavailable'; end if;
  if (select level from profiles where id = v_uid) < c.min_level then raise exception 'level_too_low'; end if;
  select * into v from vehicle_ownership where id = p_vehicle and player_id = v_uid; if not found then raise exception 'vehicle_not_owned'; end if;
  select * into d from vehicle_definitions where id = v.definition_id; if d.category <> 'truck' or d.id not like 'aro\_titan\_%' then raise exception 'needs_long_truck'; end if;
  if d.cargo_capacity_kg < c.kg then raise exception 'truck_too_small'; end if; if v.damage_pct >= 100 then raise exception 'vehicle_destroyed'; end if;
  update contracts set status = 'taken' where id = c.id; insert into contract_runs(contract_id, player_id, vehicle_id, route) values (c.id, v_uid, v.id, c.from_route) returning id into v_id; return v_id;
end $$;

create function start_contract(p_run uuid, p_x double precision, p_z double precision) returns void language plpgsql security definer set search_path = public as $$
declare r contract_runs; q contract_depots; v vehicle_ownership;
begin
  perform _rate_limit('contract_write', 30, 60);
  select * into r from contract_runs where id = p_run and player_id = auth.uid() for update; if not found then raise exception 'contract_not_found'; end if; if r.status <> 'accepted' then raise exception 'invalid_state'; end if;
  select * into q from contract_depots where route = r.route; if sqrt(power(p_x - q.world_x, 2) + power(p_z - q.world_z, 2)) > 120 then raise exception 'not_at_pickup'; end if;
  select * into v from vehicle_ownership where id = r.vehicle_id; if v.fuel_l <= 0 then raise exception 'out_of_fuel'; end if;
  update contract_runs set status = 'in_progress', started_at = now(), last_x = p_x, last_z = p_z, last_at = now(), damage_start = v.damage_pct where id = r.id;
end $$;

/* One position in the map the server believes the truck is in. As submit_telemetry: never an error for a position that cannot be, it just does not count. */
create function contract_telemetry(p_run uuid, p_route text, p_x double precision, p_z double precision) returns jsonb language plpgsql security definer set search_path = public as $$
declare r contract_runs; v_max numeric; v_burn numeric; dt numeric; dist double precision;
begin
  select * into r from contract_runs where id = p_run and player_id = auth.uid() for update; if not found then raise exception 'contract_not_found'; end if; if r.status <> 'in_progress' then raise exception 'invalid_state'; end if;
  if r.flagged then return jsonb_build_object('accepted', false, 'reason', 'flagged', 'verified_km', r.driven_km); end if; if p_route is distinct from r.route then return jsonb_build_object('accepted', false, 'reason', 'other_map', 'verified_km', r.driven_km); end if;
  dt := extract(epoch from (now() - r.last_at)); if dt < 0.5 then return jsonb_build_object('accepted', false, 'reason', 'rate_limited', 'verified_km', r.driven_km); end if;
  select d.max_speed_kmh, coalesce((d.stats->>'fuelBurnLPerKm')::numeric, 0.35) into v_max, v_burn from vehicle_ownership o join vehicle_definitions d on d.id = o.definition_id where o.id = r.vehicle_id; dist := sqrt(power(p_x - r.last_x, 2) + power(p_z - r.last_z, 2));
  if dist is null or not (dist <= (v_max * 1.3 / 3.6) * dt + 15) then
    update contract_runs set rejected = rejected + 1, flagged = (rejected + 1 >= 10) where id = r.id; return jsonb_build_object('accepted', false, 'reason', 'too_fast', 'verified_km', r.driven_km);
  end if;
  update contract_runs set last_x = p_x, last_z = p_z, last_at = now(), driven_km = driven_km + dist / 1000.0 where id = r.id;
  update vehicle_ownership set fuel_l = greatest(0, fuel_l - dist / 1000.0 * v_burn) where id = r.vehicle_id; return jsonb_build_object('accepted', true, 'verified_km', r.driven_km + dist / 1000.0);
end $$;

/* By road into the next map: a road joins the two, the truck stood at its end here (the last accepted position), and stands at its end there. The place before the road is within reach of the game's own gate (38 m before the end, 110 m inside on the other side). */
create function contract_enter_map(p_run uuid, p_route text, p_x double precision, p_z double precision) returns jsonb language plpgsql security definer set search_path = public as $$
declare r contract_runs; k record; v_reach numeric; v_burn numeric;
begin
  perform _rate_limit('contract_write', 30, 60);
  select * into r from contract_runs where id = p_run and player_id = auth.uid() for update; if not found then raise exception 'contract_not_found'; end if; if r.status <> 'in_progress' then raise exception 'invalid_state'; end if;
  if p_route = r.route then return jsonb_build_object('route', r.route, 'maps', r.maps); end if;
  select d.max_speed_kmh * 1.3 / 3.6 * extract(epoch from (now() - r.last_at)) + 260, coalesce((d.stats->>'fuelBurnLPerKm')::numeric, 0.35) into v_reach, v_burn from vehicle_ownership o join vehicle_definitions d on d.id = o.definition_id where o.id = r.vehicle_id;
  select l.km, h.hx, h.hz, h.tx, h.tz into k from contract_links l cross join lateral (select l.a_x as hx, l.a_z as hz, l.b_x as tx, l.b_z as tz where l.a_route = r.route and l.b_route = p_route union all select l.b_x, l.b_z, l.a_x, l.a_z where l.b_route = r.route and l.a_route = p_route) h
   order by power(r.last_x - h.hx, 2) + power(r.last_z - h.hz, 2) limit 1;
  if not found then raise exception 'no_road'; end if;
  if sqrt(power(r.last_x - k.hx, 2) + power(r.last_z - k.hz, 2)) > least(v_reach, 1500) then raise exception 'not_at_gate'; end if;
  if sqrt(power(p_x - k.tx, 2) + power(p_z - k.tz, 2)) > 400 then raise exception 'not_at_gate'; end if;
  if r.maps >= 25 then raise exception 'too_many_maps'; end if;
  update contract_runs set route = p_route, last_x = p_x, last_z = p_z, last_at = now(), maps = maps + 1, road_km = road_km + k.km where id = r.id;
  update vehicle_ownership set fuel_l = greatest(least(fuel_l, cfg('contract_fuel_kept_l')), fuel_l - k.km * v_burn * cfg('contract_road_share')) where id = r.vehicle_id; return jsonb_build_object('route', p_route, 'maps', r.maps + 1);
end $$;

create function abandon_contract(p_run uuid) returns void language plpgsql security definer set search_path = public as $$
declare v_c uuid;
begin
  perform _rate_limit('contract_write', 30, 60);
  update contract_runs set status = 'abandoned' where id = p_run and player_id = auth.uid() and status in ('accepted', 'in_progress') returning contract_id into v_c; if v_c is null then raise exception 'contract_not_found'; end if;
end $$;

create function complete_contract(p_run uuid, p_damage_pct numeric) returns jsonb language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); r contract_runs; c contracts; q contract_depots; v vehicle_ownership; d vehicle_definitions; v_secs numeric; v_late numeric; v_share numeric; v_paid bigint; v_level integer; v_damage numeric;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if; perform _rate_limit('contract_write', 30, 60); select * into r from contract_runs where id = p_run and player_id = v_uid for update; if not found then raise exception 'contract_not_found'; end if;
  if r.status = 'completed' then raise exception 'already_completed'; end if; if r.status <> 'in_progress' then raise exception 'invalid_state'; end if; if r.flagged then raise exception 'telemetry_flagged'; end if;
  select * into c from contracts where id = r.contract_id; if r.route <> c.to_route then raise exception 'not_at_destination'; end if; select * into q from contract_depots where route = c.to_route;
  if extract(epoch from (now() - r.last_at)) > 60 then raise exception 'telemetry_stale'; end if; if sqrt(power(r.last_x - q.world_x, 2) + power(r.last_z - q.world_z, 2)) > 150 then raise exception 'not_at_destination'; end if;
  if r.maps < c.maps then raise exception 'distance_implausible'; end if;                       -- fewer maps than the shortest way has cannot be
  select * into v from vehicle_ownership where id = r.vehicle_id for update; select * into d from vehicle_definitions where id = v.definition_id;
  v_secs := extract(epoch from (now() - r.started_at)); if v_secs < r.driven_km / (d.max_speed_kmh * 1.25) * 3600 or v_secs < 20 * (c.maps - 1) then raise exception 'delivery_too_fast'; end if;
  if p_damage_pct is null or p_damage_pct = 'NaN' or p_damage_pct < v.damage_pct or p_damage_pct > 100 or p_damage_pct > v.damage_pct + 5 + r.driven_km * 10 then raise exception 'vehicle_state_invalid'; end if;
  v_damage := p_damage_pct - r.damage_start; v_late := case when c.minutes > 0 then v_secs / 60.0 - c.minutes else 0 end; v_share := _contract_share(v_late, _contract_cargo_pct(v_damage, c.fragile)); v_paid := greatest(1, round(c.pay * v_share))::bigint;
  update contract_runs set status = 'completed', completed_at = now(), paid = v_paid where id = r.id;
  if not _apply_transaction(v_uid, 'JOB_REWARD', v_paid, 'contract:' || r.id, 'contract_run', r.id) then raise exception 'already_completed'; end if;
  update profiles set experience = experience + c.xp, level = level_for_xp(experience + c.xp), distance_km = distance_km + r.driven_km, jobs_completed = jobs_completed + 1 where id = v_uid returning level into v_level;
  update vehicle_ownership set damage_pct = p_damage_pct, odometer_km = odometer_km + r.driven_km where id = v.id;
  return jsonb_build_object('reward', v_paid, 'bonus', 0, 'xp', c.xp, 'level', v_level, 'balance', (select balance from player_wallets where player_id = v_uid), 'cargo_pct', _contract_cargo_pct(v_damage, c.fragile), 'late_min', greatest(0, v_late));
end $$;

/* The other two activities refuse while a contract runs: a guard on their tables, so that no function of theirs has to be written again. */
create function _contract_excludes() returns trigger language plpgsql security definer set search_path = public as $$
begin
  if exists (select 1 from contract_runs where player_id = new.player_id and status in ('accepted', 'in_progress')) then raise exception 'contract_active'; end if; return new;
end $$;
create trigger job_assignments_contract before insert on job_assignments for each row execute function _contract_excludes();
create trigger bus_runs_contract before insert on bus_runs for each row execute function _contract_excludes();

/* The contract on its way, for a player who signs in again. */
create function my_contract() returns jsonb language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid();
begin
  if v_uid is null then raise exception 'not_authenticated'; end if; perform _rate_limit('contracts_read', 60, 60);
  return coalesce((select jsonb_build_object('run', r.id, 'status', r.status, 'route', r.route, 'vehicle_id', r.vehicle_id, 'damage_start', r.damage_start, 'seconds', case when r.started_at is null then 0 else extract(epoch from (now() - r.started_at)) end, 'contract', jsonb_build_object('id', c.id, 'fromRoute', c.from_route, 'toRoute', c.to_route, 'fromName', f.name, 'toName', t.name, 'cargo', c.cargo, 'kg', c.kg, 'maps', c.maps,
      'minLevel', c.min_level, 'xp', c.xp, 'difficulty', c.difficulty, 'roadKm', c.road_km, 'driveKm', c.drive_km, 'minutes', c.minutes, 'pay', c.pay, 'fragile', c.fragile, 'special', c.special, 'urgent', c.urgent))
    from contract_runs r join contracts c on c.id = r.contract_id join contract_depots f on f.route = c.from_route join contract_depots t on t.route = c.to_route where r.player_id = v_uid and r.status in ('accepted', 'in_progress')), jsonb_build_object('run', null));
end $$;

-- ---------------------------------------------------------------- lock-down (same convention as every migration)
do $$ declare r record;
begin
  for r in select p.oid::regprocedure as sig, p.proname from pg_proc p where p.pronamespace = 'public'::regnamespace and p.oid not in (select oid from _fn_before) loop
    execute format('revoke execute on function %s from public, anon, authenticated', r.sig);
    if r.proname in ('contract_board', 'accept_contract', 'start_contract', 'contract_telemetry', 'contract_enter_map', 'abandon_contract', 'complete_contract', 'my_contract') then execute format('grant execute on function %s to authenticated', r.sig); end if;
  end loop;
end $$;
drop table _fn_before;
