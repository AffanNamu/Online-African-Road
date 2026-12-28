\set ON_ERROR_STOP on
-- What a room does together (migration 20261224000001_room_plan.sql): plan, ready check, start, the shared job and its pay; a room without a plan behaves as before (41 and 42 run unchanged).
create function pg_temp.j(p_uid uuid, p_sql text) returns jsonb language sql as $$ select testkit.as_user(p_uid, p_sql)::jsonb $$;
create temp table fx(k text primary key, v text);
insert into fx select k, testkit.make_user(n)::text from (values ('L','RpL'),('M','RpM'),('S','RpS')) t(k, n);
create function pg_temp.u(k text) returns uuid language sql as $$ select v::uuid from fx where fx.k = $1 $$;
create function pg_temp.cv(p_uid uuid) returns jsonb language sql as $$ select testkit.as_user(p_uid, 'select get_my_convoy()::text')::jsonb->'convoy' $$;
create function pg_temp.refused(k text, p_sql text, p_msg text) returns void language sql as $$ select testkit.expect_error('authenticated', pg_temp.u(k), p_sql, p_msg) $$;
update convoys set disbanded_at = now() where disbanded_at is null; delete from convoy_members;
select testkit.as_user(pg_temp.u(k), $$select start_session('webgl')::text$$) from fx;
select testkit.mk_job('RP-1', 1, 700); select testkit.mk_job('RP-2', 1, 700); select testkit.mk_job('RP-OLD', 1, 700, 'truck', 3.0, true);
create function pg_temp.job(p text) returns uuid language sql as $$ select id from jobs where code = p $$;
create function pg_temp.truck(k text) returns uuid language sql as $$ select v.id from vehicle_ownership v join vehicle_definitions d on d.id = v.definition_id where v.player_id = pg_temp.u($1) and d.category = 'truck' limit 1 $$;
insert into fx select 'cv', testkit.as_user(pg_temp.u('L'), $$select create_convoy_lobby('Room One')$$);
select testkit.as_user(pg_temp.u('M'), format('select join_convoy(%L)', (select v from fx where k = 'cv')));

-- ===== a room starts without a plan
select testkit.assert_eq('no plan: free drive', pg_temp.cv(pg_temp.u('M'))->>'activity', 'drive');
select testkit.assert_eq('no plan: no place', (pg_temp.cv(pg_temp.u('M'))->'place')::text, 'null');
select pg_temp.refused('M', 'select set_my_ready(true)', 'route_required');

-- ===== who may plan, and what
select pg_temp.refused('M', $$select set_room_plan('drive', 'ng-kano-city')$$, 'not_leader');
select pg_temp.refused('S', $$select set_room_plan('drive', 'ng-kano-city')$$, 'not_leader');
select testkit.expect_error('anon', null, $$select set_room_plan('drive', 'ng-kano-city')$$, 'permission denied');
select testkit.expect_error('authenticated', null, $$select set_room_plan('drive', 'ng-kano-city')$$, 'not_authenticated');
select pg_temp.refused('L', $$select set_room_plan('fight', 'ng-kano-city')$$, 'invalid_plan');
select pg_temp.refused('L', $$select set_room_plan(null, 'ng-kano-city')$$, 'invalid_plan');
select pg_temp.refused('L', $$select set_room_plan('drive', null)$$, 'invalid_plan');
select pg_temp.refused('L', $$select set_room_plan('drive', '<b>Kano</b>')$$, 'invalid_plan');
select pg_temp.refused('L', $$select set_room_plan('race', 'ng-kano-raceway')$$, 'invalid_plan');
select pg_temp.refused('L', $$select set_room_plan('drive', 'ng-kano-city', null, 'street')$$, 'invalid_plan');
select pg_temp.refused('L', format($$select set_room_plan('drive', 'ng-kano-city', %L)$$, pg_temp.job('RP-1')), 'invalid_plan');
select pg_temp.refused('L', format($$select set_room_plan('job', 'ng-lagos-ibadan', %L)$$, gen_random_uuid()), 'job_not_found');
select pg_temp.refused('L', format($$select set_room_plan('job', 'ng-lagos-ibadan', %L)$$, pg_temp.job('RP-OLD')), 'job_unavailable');
select pg_temp.refused('M', $$update convoys set activity = 'race'$$, 'permission denied');
select testkit.assert_eq('refused plans change nothing', pg_temp.cv(pg_temp.u('L'))->>'activity', 'drive');

-- ===== driving together in any world, with no server route
select testkit.assert_eq('drive in Kano', pg_temp.j(pg_temp.u('L'), $$select set_room_plan('drive', 'ng-kano-city')::text$$)->>'place', 'ng-kano-city');
select pg_temp.j(pg_temp.u('M'), 'select set_my_ready(true)::text');
select testkit.assert_eq('the same plan again keeps the ready flags', pg_temp.j(pg_temp.u('L'), $$select set_room_plan('drive', 'ng-kano-city')::text$$)->>'all_ready', 'true');
select testkit.assert_eq('starts without a route', pg_temp.j(pg_temp.u('L'), 'select start_convoy_drive()::text')->>'phase', 'driving');
select pg_temp.refused('L', $$select set_room_plan('race', 'ng-kano-raceway', null, 'street')$$, 'convoy_driving');
select pg_temp.j(pg_temp.u('L'), 'select end_convoy_drive()::text');

-- ===== a race
select pg_temp.j(pg_temp.u('M'), 'select set_my_ready(true)::text');
select testkit.assert_eq('race plan', pg_temp.j(pg_temp.u('L'), $$select set_room_plan('race', 'ng-kano-raceway', null, 'street')::text$$)->>'race', 'street');
select testkit.assert_eq('a new plan clears the ready flags', pg_temp.cv(pg_temp.u('L'))->>'all_ready', 'false');
select testkit.assert_eq('members see the plan', pg_temp.cv(pg_temp.u('M'))->>'activity', 'race');
select pg_temp.refused('L', 'select start_convoy_drive()', 'members_not_ready');
select pg_temp.j(pg_temp.u('M'), 'select set_my_ready(true)::text');
select testkit.assert_eq('a race starts', pg_temp.j(pg_temp.u('L'), 'select start_convoy_drive()::text')->>'phase', 'driving');
select pg_temp.j(pg_temp.u('L'), 'select end_convoy_drive()::text');

-- ===== a job together
select pg_temp.j(pg_temp.u('L'), $$select set_room_plan('job', 'ng-lagos-ibadan')::text$$);
select pg_temp.refused('M', 'select set_my_ready(true)', 'job_required');
select pg_temp.refused('L', 'select start_convoy_drive()', 'job_required');
select testkit.as_user(pg_temp.u('S'), format('select accept_job(%L, %L)', pg_temp.job('RP-2'), pg_temp.truck('S')));
select pg_temp.refused('L', format($$select set_room_plan('job', 'ng-lagos-ibadan', %L)$$, pg_temp.job('RP-2')), 'job_full');
delete from job_assignments where player_id = pg_temp.u('S');
select testkit.assert_eq('the job is shown to members', pg_temp.j(pg_temp.u('L'), format($$select set_room_plan('job', 'ng-lagos-ibadan', %L)::text$$, pg_temp.job('RP-1')))->'job'->>'code', 'RP-1');
select testkit.assert_eq('...with its reward', pg_temp.cv(pg_temp.u('M'))->'job'->>'reward', '700');
select pg_temp.j(pg_temp.u('M'), 'select set_my_ready(true)::text');
-- before the start the place of the job is an ordinary one: the first who takes it has it, a member too
insert into fx select 'early', testkit.as_user(pg_temp.u('S'), format('select accept_job(%L, %L)', pg_temp.job('RP-1'), pg_temp.truck('S')));
select pg_temp.refused('M', format('select accept_job(%L, %L)', pg_temp.job('RP-1'), pg_temp.truck('M')), 'job_full');
delete from job_assignments where player_id = pg_temp.u('S');
update vehicle_ownership set damage_pct = 100 where player_id = pg_temp.u('M');
select pg_temp.refused('L', 'select start_convoy_drive()', 'member_no_vehicle');
update vehicle_ownership set damage_pct = 0 where player_id = pg_temp.u('M');
update jobs set min_level = 2 where code = 'RP-1'; update profiles set level = 2 where id = pg_temp.u('L');
select pg_temp.refused('L', 'select start_convoy_drive()', 'member_level_too_low');
update jobs set min_level = 1 where code = 'RP-1';
insert into fx select 'other', testkit.as_user(pg_temp.u('M'), format('select accept_job(%L, %L)', pg_temp.job('RP-2'), pg_temp.truck('M')));
select pg_temp.refused('L', 'select start_convoy_drive()', 'member_busy');
select testkit.as_user(pg_temp.u('M'), format('select abandon_job(%L)::text', (select v from fx where k = 'other')));
insert into fx select 'stranger', testkit.as_user(pg_temp.u('S'), format('select accept_job(%L, %L)', pg_temp.job('RP-1'), pg_temp.truck('S')));
select pg_temp.refused('L', 'select start_convoy_drive()', 'job_full');
select testkit.as_user(pg_temp.u('S'), format('select abandon_job(%L)::text', (select v from fx where k = 'stranger')));
update jobs set expires_at = now() - interval '1 minute' where code = 'RP-1';
select pg_temp.refused('L', 'select start_convoy_drive()', 'job_unavailable');
update jobs set expires_at = now() + interval '1 day' where code = 'RP-1';
select testkit.assert_eq('the job starts', pg_temp.j(pg_temp.u('L'), 'select start_convoy_drive()::text')->>'phase', 'driving');
-- everybody of the room takes the one job, nobody else can
insert into fx select 'aL', testkit.as_user(pg_temp.u('L'), format('select accept_job(%L, %L)', pg_temp.job('RP-1'), pg_temp.truck('L')));
select pg_temp.refused('S', format('select accept_job(%L, %L)', pg_temp.job('RP-1'), (select v.id from vehicle_ownership v join vehicle_definitions d on d.id = v.definition_id where v.player_id = pg_temp.u('S') and d.category = 'truck' limit 1)), 'job_full');
insert into fx select 'aM', testkit.as_user(pg_temp.u('M'), format('select accept_job(%L, %L)', pg_temp.job('RP-1'), pg_temp.truck('M')));
select pg_temp.refused('M', format('select accept_job(%L, %L)', pg_temp.job('RP-1'), pg_temp.truck('M')), 'already_assigned');
select testkit.assert_eq('two drivers, one job', (select count(*)::text from job_assignments where job_id = pg_temp.job('RP-1') and status = 'accepted'), '2');
-- the exception is for this room's own job only
select testkit.as_user(pg_temp.u('S'), format('select accept_job(%L, %L)', pg_temp.job('RP-2'), pg_temp.truck('S')));
select testkit.as_user(pg_temp.u('M'), format('select abandon_job(%L)::text', (select v from fx where k = 'aM')));
select pg_temp.refused('M', format('select accept_job(%L, %L)', pg_temp.job('RP-2'), pg_temp.truck('M')), 'job_full');
delete from job_assignments where player_id = pg_temp.u('M'); insert into fx select 'aM2', testkit.as_user(pg_temp.u('M'), format('select accept_job(%L, %L)', pg_temp.job('RP-1'), pg_temp.truck('M')));
-- each drives it and each is paid once, by the ordinary rules
create function pg_temp.deliver(k text, a text) returns text language plpgsql as $$
declare v_a uuid := (select v::uuid from fx where fx.k = a);
begin
  perform testkit.as_user(pg_temp.u($1), format('select start_job(%L, 0, 0)::text', v_a)); perform testkit.drive(pg_temp.u($1), v_a, 0, 0, 2600, -900);
  return testkit.as_user(pg_temp.u($1), format('select complete_job(%L, 0)::text', v_a));
end $$;
create temp table money as select id, (select balance from player_wallets w where w.player_id = p.id) as b from profiles p where id in (pg_temp.u('L'), pg_temp.u('M'));
select pg_temp.deliver('L', 'aL'); select pg_temp.deliver('M', 'aM2');
select testkit.assert_eq('both delivered', (select count(*)::text from job_assignments where job_id = pg_temp.job('RP-1') and status = 'completed'), '2');
select testkit.assert_eq('both were paid', (select count(*)::text from money m join player_wallets w on w.player_id = m.id where w.balance > m.b), '2');
select pg_temp.refused('M', format('select complete_job(%L, 0)', (select v from fx where k = 'aM2')), '');
-- a stranger reads in the list what the convoy does, but not more than that
select testkit.assert_eq('the list says what a convoy does', (select concat_ws('|', x->>'activity', x->>'place', x->>'race', x->>'cargo') from jsonb_array_elements(pg_temp.j(pg_temp.u('S'), 'select list_open_convoys()::text')->'items') x where x->>'id' = pg_temp.cv(pg_temp.u('L'))->>'id'),
  (select concat_ws('|', 'job', c.place, j.cargo_type) from convoys c join jobs j on j.id = c.job_id where c.leader_id = pg_temp.u('L') and c.disbanded_at is null));
-- the leader goes back to the lobby; the finished job cannot be started again
select pg_temp.j(pg_temp.u('L'), 'select end_convoy_drive()::text'); select pg_temp.j(pg_temp.u('M'), 'select set_my_ready(true)::text');
select pg_temp.refused('L', 'select start_convoy_drive()', 'job_full');
-- a deleted job does not break the room
delete from job_assignments where job_id = pg_temp.job('RP-1'); delete from jobs where code = 'RP-1';
select testkit.assert_eq('the job is gone, the room stays', (pg_temp.cv(pg_temp.u('L'))->'job')::text, 'null');
select pg_temp.refused('L', 'select start_convoy_drive()', 'job_required');
\echo 'room plan: ok'
