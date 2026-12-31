\set ON_ERROR_STOP on
-- Races, seasons and the race garage: engines, looks, selling, prizes once a day, times no engine can drive, rankings by class, season prizes.
create function pg_temp.j(p_uid uuid, p_sql text) returns jsonb language sql as $$ select testkit.as_user(p_uid, p_sql)::jsonb $$;
create temp table fx(k text primary key, v text);
insert into fx select k, testkit.make_user(n)::text from (values ('A','RcA'),('B','RcB'),('C','RcC'),('D','RcD')) t(k, n);
create function pg_temp.u(k text) returns uuid language sql as $$ select v::uuid from fx where fx.k = $1 $$;
create function pg_temp.g(k text) returns jsonb language sql as $$ select pg_temp.j(pg_temp.u($1), 'select get_race_garage()::text') $$;
create function pg_temp.veh(k text, d text) returns uuid language sql as $$ select id from vehicle_ownership where player_id = pg_temp.u($1) and definition_id = $2 $$;
create function pg_temp.one(k text, d text) returns jsonb language sql as $$ select e from jsonb_array_elements(pg_temp.g($1)->'vehicles') e where e->>'definition_id' = $2 $$;
create function pg_temp.fund(k text, amt bigint) returns void language sql as $$ select _apply_transaction(pg_temp.u($1), 'BONUS', $2, 'fund:' || gen_random_uuid()) $$;
create function pg_temp.bal(k text) returns bigint language sql as $$ select balance from player_wallets where player_id = pg_temp.u($1) $$;
create function pg_temp.start(k text, e text, d text) returns uuid language sql as $$ select (pg_temp.j(pg_temp.u($1), format('select start_race(%L, %L)::text', $2, pg_temp.veh($1, $3)))->>'run_id')::uuid $$;
-- a race that really took that long on the clock
create function pg_temp.drive(k text, e text, d text, s numeric, p int) returns jsonb language plpgsql as $$
declare r uuid := pg_temp.start($1, $2, $3);
begin update race_runs set started_at = started_at - make_interval(secs => $4::double precision + 5) where id = r; return pg_temp.j(pg_temp.u($1), format('select finish_race(%L, %s, %s)::text', r, $4, coalesce($5::text, 'null'))); end $$;
create function pg_temp.ledger(k text) returns bigint language sql as $$ select sum(amount)::bigint from transactions where player_id = pg_temp.u($1) $$;

-- ===== the garage and the first car
select testkit.assert_eq('the lorry and the first car', (select string_agg(e->>'definition_id', ',') from jsonb_array_elements(pg_temp.g('A')->'vehicles') e), 'truck_light_01,car_hatch_01');
select testkit.assert_eq('asking again gives no second one', jsonb_array_length(pg_temp.g('A')->'vehicles')::text, '2');
select testkit.assert_eq('a present is no purchase', (select count(*)::text from analytics_events where player_id = pg_temp.u('A') and name = 'vehicle_purchased'), '0');
select testkit.assert_eq('the lorry stays the chosen vehicle', _selected_vehicle(pg_temp.u('A'))::text, pg_temp.veh('A', 'truck_light_01')::text);
select testkit.assert_eq('starting coins', pg_temp.g('A')->>'coins', '5000');
select testkit.assert_eq('its horsepower', pg_temp.one('A', 'car_hatch_01')->>'hp', '110');
select testkit.expect_error('anon', null, 'select get_race_garage()', 'permission denied');
select testkit.expect_error('authenticated', pg_temp.u('A'), 'select * from race_runs', 'permission denied');
select testkit.expect_error('authenticated', pg_temp.u('A'), 'select * from race_records', 'permission denied');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select _give_first_car(%L)', pg_temp.u('A')), 'permission denied');
select testkit.expect_error('authenticated', pg_temp.u('A'), $$update vehicle_ownership set engine_stage = 3$$, 'permission denied');

-- ===== engines
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select buy_vehicle_engine(%L, 2)', pg_temp.veh('A', 'car_hatch_01')), 'engine_step_missing');
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select buy_vehicle_engine(%L, 1)', pg_temp.veh('A', 'car_hatch_01')), 'vehicle_not_owned');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select buy_vehicle_engine(%L, 4)', pg_temp.veh('A', 'car_hatch_01')), 'unknown_engine');
select testkit.assert_eq('the starting coins pay the first engine', pg_temp.j(pg_temp.u('A'), format('select buy_vehicle_engine(%L, 1)::text', pg_temp.veh('A', 'car_hatch_01')))->>'coins', '3500');
select testkit.assert_eq('130 hp now', pg_temp.one('A', 'car_hatch_01')->>'hp', '130');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select buy_vehicle_engine(%L, 1)', pg_temp.veh('A', 'car_hatch_01')), 'engine_fitted');
select testkit.assert_eq('second engine 3,000', pg_temp.j(pg_temp.u('A'), format('select buy_vehicle_engine(%L, 2)::text', pg_temp.veh('A', 'car_hatch_01')))->>'paid', '3000');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select buy_vehicle_engine(%L, 3)', pg_temp.veh('A', 'car_hatch_01')), 'insufficient_funds');
select testkit.assert_eq('a refused engine costs nothing', pg_temp.bal('A')::text, '500');
select testkit.assert_eq('the free lorry can be tuned too', pg_temp.j(pg_temp.u('B'), format('select buy_vehicle_engine(%L, 1)::text', (select pg_temp.veh('B', 'truck_light_01'))))->>'paid', '4000');
select testkit.assert_eq('220 hp', pg_temp.one('B', 'truck_light_01')->>'hp', '220');

-- ===== looks
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select buy_vehicle_style(%L, %L)', pg_temp.veh('A', 'car_hatch_01'), 'blue/dark/mesh/gold'), 'insufficient_funds');
select pg_temp.fund('A', 60000);
select testkit.assert_eq('blue, dark windows, mesh wheels in gold', pg_temp.j(pg_temp.u('A'), format('select buy_vehicle_style(%L, %L)::text', pg_temp.veh('A', 'car_hatch_01'), 'blue/dark/mesh/gold'))->>'paid', '1500');      -- 300 + 200 + 800 + 200
select testkit.assert_eq('it is kept', pg_temp.one('A', 'car_hatch_01')->>'style', 'blue/dark/mesh/gold');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select buy_vehicle_style(%L, %L)', pg_temp.veh('A', 'car_hatch_01'), 'blue/dark/mesh/gold'), 'style_fitted');
select testkit.assert_eq('only what changes is paid', pg_temp.j(pg_temp.u('A'), format('select buy_vehicle_style(%L, %L)::text', pg_temp.veh('A', 'car_hatch_01'), 'red/dark/mesh/gold'))->>'paid', '300');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select buy_vehicle_style(%L, %L)', pg_temp.veh('A', 'car_hatch_01'), 'pink/dark/mesh/gold'), 'unknown_style');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select buy_vehicle_style(%L, %L)', pg_temp.veh('A', 'car_hatch_01'), 'red/dark/mesh'), 'unknown_style');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select buy_vehicle_style(%L, %L)', pg_temp.veh('A', 'truck_light_01'), '//mesh/'), 'keeps_own_wheels');
select testkit.as_user(pg_temp.u('A'), format($$select set_vehicle_customization(%L, '{"plate":"KN 1"}')$$, pg_temp.veh('A', 'car_hatch_01')));
select testkit.assert_eq('a new plate keeps the look', pg_temp.one('A', 'car_hatch_01')->>'style', 'red/dark/mesh/gold');
select testkit.assert_eq('back to the factory look is free', pg_temp.j(pg_temp.u('A'), format('select buy_vehicle_style(%L, %L)::text', pg_temp.veh('A', 'car_hatch_01'), '///'))->>'paid', '0');

-- ===== buying and selling
select testkit.as_user(pg_temp.u('A'), $$select buy_vehicle('car_saloon_01')$$);
select testkit.assert_eq('a purchase counts as one', (select count(*)::text from analytics_events where player_id = pg_temp.u('A') and name = 'vehicle_purchased'), '1');
select testkit.as_user(pg_temp.u('A'), format('select buy_vehicle_engine(%L, 1)', pg_temp.veh('A', 'car_saloon_01')));
select testkit.assert_eq('60% of the car and half the engine', pg_temp.one('A', 'car_saloon_01')->>'sell_price', '15600');                 -- 14,400 + 1,200
select testkit.assert_eq('the first car stays', pg_temp.one('A', 'car_hatch_01')->>'sell_block', 'starter_vehicle');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select sell_vehicle(%L)', pg_temp.veh('A', 'car_hatch_01')), 'starter_vehicle');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select sell_vehicle(%L)', pg_temp.veh('A', 'truck_light_01')), 'starter_vehicle');
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select sell_vehicle(%L)', pg_temp.veh('A', 'car_saloon_01')), 'vehicle_not_owned');
update vehicle_ownership set damage_pct = 40 where id = pg_temp.veh('A', 'car_saloon_01');
select testkit.assert_eq('damage lowers it', pg_temp.one('A', 'car_saloon_01')->>'sell_price', '15200');
update vehicle_ownership set damage_pct = 0 where id = pg_temp.veh('A', 'car_saloon_01');
insert into fx select 'sold', pg_temp.veh('A', 'car_saloon_01')::text; insert into fx select 'before', pg_temp.bal('A')::text;
select testkit.as_user(pg_temp.u('A'), format('select set_active_vehicle(%L)', pg_temp.veh('A', 'car_saloon_01')));
select testkit.assert_eq('sold', pg_temp.j(pg_temp.u('A'), format('select sell_vehicle(%L)::text', pg_temp.u('sold')))->>'sold_for', '15600');
select testkit.assert_eq('the money is there', (pg_temp.bal('A') - (select v::bigint from fx where k = 'before'))::text, '15600');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select sell_vehicle(%L)', pg_temp.u('sold')), 'vehicle_not_owned');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select start_race(%L, %L)', 'street', pg_temp.u('sold')), 'vehicle_not_owned');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select repair_vehicle(%L)', pg_temp.u('sold')), 'vehicle_not_owned');
select testkit.assert_eq('it is gone from the garage', pg_temp.one('A', 'car_saloon_01')::text, null);
select testkit.assert_eq('the chosen vehicle is the lorry again', _selected_vehicle(pg_temp.u('A'))::text, pg_temp.veh('A', 'truck_light_01')::text);
select testkit.as_user(pg_temp.u('A'), $$select buy_vehicle('car_saloon_01')$$);
select testkit.assert_eq('the model can be bought again, with its first engine', pg_temp.one('A', 'car_saloon_01')->>'engine_stage', '0');
select testkit.assert_eq('no coins came from nowhere', pg_temp.ledger('A')::text, pg_temp.bal('A')::text);
-- not while it carries a contract between cities (only where that change is in too)
do $$ declare v_c uuid; v_r text;
begin
  if to_regclass('public.contract_runs') is null then return; end if;
  execute $q$insert into contracts(from_route, to_route, cargo, kg, maps, drive_km, road_km, difficulty, min_level, pay, xp, fragile, special, urgent, minutes, status)
             select a.route, b.route, 'Cement Bags', 25000, 2, 5, 100, 1, 1, 100, 1, false, false, false, 0, 'taken' from contract_depots a, contract_depots b where a.route < b.route order by 1, 2 limit 1 returning id$q$ into v_c;
  execute 'insert into contract_runs(contract_id, player_id, vehicle_id, route) select $1, $2, $3, from_route from contracts where id = $1' using v_c, pg_temp.u('A'), pg_temp.veh('A', 'car_saloon_01');
  v_r := pg_temp.one('A', 'car_saloon_01')->>'sell_block'; perform testkit.assert_eq('a vehicle on a contract', v_r, 'vehicle_on_job');
  execute 'delete from contract_runs where contract_id = $1' using v_c; execute 'delete from contracts where id = $1' using v_c;
end $$;
-- not while it works
select testkit.mk_job('RC-1'); select pg_temp.fund('B', 100000); select testkit.as_user(pg_temp.u('B'), $$select buy_vehicle('truck_medium_01')$$);
select testkit.as_user(pg_temp.u('B'), format('select accept_job((select id from jobs where code = %L), %L)', 'RC-1', pg_temp.veh('B', 'truck_medium_01')));
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select sell_vehicle(%L)', pg_temp.veh('B', 'truck_medium_01')), 'vehicle_on_job');
update job_assignments set status = 'abandoned' where player_id = pg_temp.u('B');
select testkit.assert_eq('a lorry with a past can be sold', (pg_temp.j(pg_temp.u('B'), format('select sell_vehicle(%L)::text', pg_temp.veh('B', 'truck_medium_01')))->>'sold_for'), '36000');
select testkit.assert_eq('its old job still knows it', (select count(*)::text from job_assignments a join vehicle_ownership v on v.id = a.vehicle_id where a.player_id = pg_temp.u('B') and v.sold_by = pg_temp.u('B')), '1');

-- ===== races
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select start_race(%L, %L)', 'nope', pg_temp.veh('A', 'car_hatch_01')), 'unknown_race');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select start_race(%L, %L)', 'danfo', pg_temp.veh('A', 'truck_light_01')), 'not_a_race_car');
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select start_race(%L, %L)', 'danfo', pg_temp.veh('A', 'car_hatch_01')), 'vehicle_not_owned');
-- 160 hp: best 45.47
select testkit.assert_eq('first place pays the prize and the part', (select concat_ws(' ', r->>'place', r->>'prize', r->>'taking_part') from pg_temp.drive('A', 'danfo', 'car_hatch_01', 45.8, 1) r), '1 300 150');
select testkit.assert_eq('the prize once a day', (select concat_ws(' ', r->>'place', r->>'prize', r->>'taking_part') from pg_temp.drive('A', 'danfo', 'car_hatch_01', 45.9, 1) r), '1 0 150');
select testkit.assert_eq('nobody wins by saying so', (select concat_ws(' ', r->>'place', r->>'prize') from pg_temp.drive('A', 'street', 'car_hatch_01', 45.8, 1) r), '2 250');         -- 230 hp was home long before
select testkit.assert_eq('a worse place is believed', (select concat_ws(' ', r->>'place', r->>'prize') from pg_temp.drive('B', 'danfo', 'car_hatch_01', 51.5, 4) r), '4 0');
select testkit.assert_eq('a better place later pays the difference', (select concat_ws(' ', r->>'place', r->>'prize') from pg_temp.drive('B', 'danfo', 'car_hatch_01', 51.2, 3) r), '3 75');
select testkit.assert_eq('the garage knows today''s prizes', pg_temp.g('A')->'prizes_today'->>'street', '250');
select testkit.assert_eq('and the paid races', pg_temp.g('A')->>'races_paid_today', '3');
-- times no engine can drive
insert into fx select 'run', pg_temp.start('A', 'danfo', 'car_hatch_01')::text;
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select finish_race(%L, 45.8, 1)', pg_temp.u('run')), 'time_not_possible');         -- it began just now
update race_runs set started_at = now() - interval '2 minutes' where id = pg_temp.u('run');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select finish_race(%L, 30, 1)', pg_temp.u('run')), 'time_not_possible');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select finish_race(%L, null, 1)', pg_temp.u('run')), 'time_not_possible');
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select finish_race(%L, 45.8, 1)', pg_temp.u('run')), 'unknown_run');
select testkit.as_user(pg_temp.u('A'), format('select finish_race(%L, 45.8, 1)', pg_temp.u('run')));
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select finish_race(%L, 45.8, 1)', pg_temp.u('run')), 'race_finished');
delete from fx where k = 'run'; insert into fx select 'run', pg_temp.start('A', 'danfo', 'car_hatch_01')::text; update race_runs set started_at = now() - interval '20 minutes' where id = pg_temp.u('run');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select finish_race(%L, 45.8, 1)', pg_temp.u('run')), 'race_over');
-- twenty paid races a day
update race_runs set finished_at = now() where false; insert into race_runs(player_id, event_id, definition_id, hp, class, finished_at, seconds, taking_part) select pg_temp.u('B'), 'danfo', 'car_hatch_01', 110, 'city', now(), 52, 150 from generate_series(1, 18);
select testkit.assert_eq('after twenty the coins for taking part stop', (select concat_ws(' ', r->>'taking_part', r->>'xp') from pg_temp.drive('B', 'danfo', 'car_hatch_01', 51.2, 3) r), '0 0');

-- ===== time trial, rankings, seasons
select testkit.assert_eq('a first time is a record', (select concat_ws(' ', r->>'record', r->>'rank', r->>'class', r->>'taking_part') from pg_temp.drive('A', 'trial', 'car_hatch_01', 46.2, null) r), 'true 1 road 150');       -- 160 hp is a road engine
select testkit.assert_eq('a slower one is not', (select concat_ws(' ', r->>'record', r->>'before', r->>'rank') from pg_temp.drive('A', 'trial', 'car_hatch_01', 46.9, null) r), 'false 46.20 1');
select pg_temp.fund('C', 30000), pg_temp.fund('D', 30000), pg_temp.g('C'), pg_temp.g('D');
select testkit.as_user(pg_temp.u('C'), $$select buy_vehicle('car_saloon_01')$$), testkit.as_user(pg_temp.u('D'), $$select buy_vehicle('car_saloon_01')$$);
select testkit.assert_eq('a stronger car goes past', (select concat_ws(' ', r->>'record', r->>'rank') from pg_temp.drive('C', 'trial', 'car_saloon_01', 42.9, null) r), 'true 1');
select testkit.assert_eq('the same time later is behind', (select r->>'rank' from pg_temp.drive('D', 'trial', 'car_saloon_01', 42.9, null) r), '2');
select testkit.assert_eq('the board', (select string_agg(concat_ws(' ', e->>'rank', e->>'display_name', e->>'seconds'), ', ') from jsonb_array_elements(pg_temp.j(pg_temp.u('A'), $$select get_race_board('road')::text$$)->'items') e), '1 RcC 42.90, 2 RcD 42.90, 3 RcA 46.20');
select testkit.assert_eq('my place', pg_temp.j(pg_temp.u('A'), $$select get_race_board('road', null, 1)::text$$)->'me'->>'rank', '3');
select testkit.assert_eq('another class is empty', pg_temp.j(pg_temp.u('A'), $$select get_race_board('super')::text$$)->>'total', '0');
select testkit.expect_error('authenticated', pg_temp.u('A'), $$select get_race_board('fast')$$, 'unknown_class');
select testkit.expect_error('authenticated', pg_temp.u('A'), $$select get_race_board('road', 'x')$$, 'unknown_season');
select testkit.expect_error('anon', null, $$select get_race_board('road')$$, 'permission denied');
select testkit.assert_eq('a running season pays nothing', pg_temp.j(pg_temp.u('C'), 'select claim_season_prizes()::text')->>'sum', '0');
update race_records set season = '2026-01';
select testkit.assert_eq('a finished one does', pg_temp.j(pg_temp.u('C'), 'select claim_season_prizes()::text')->>'sum', '10000');
select testkit.assert_eq('once', pg_temp.j(pg_temp.u('C'), 'select claim_season_prizes()::text')->>'sum', '0');
select testkit.assert_eq('second and third', concat_ws(' ', pg_temp.j(pg_temp.u('D'), 'select claim_season_prizes()::text')->>'sum', pg_temp.j(pg_temp.u('A'), 'select claim_season_prizes()::text')->>'sum'), '6000 3000');
insert into race_records(season, class, player_id, seconds, hp, definition_id) values ('2026-02', 'super', pg_temp.u('A'), 31, 730, 'car_sport_01');
select testkit.assert_eq('alone in a class wins nothing', pg_temp.j(pg_temp.u('A'), 'select claim_season_prizes()::text')->>'sum', '0');
select testkit.assert_eq('every coin has its line in the ledger', (select string_agg((pg_temp.ledger(k) = pg_temp.bal(k))::text, ',') from (values ('A'),('B'),('C'),('D')) t(k)), 'true,true,true,true');
\echo 'races and garage: ok'
