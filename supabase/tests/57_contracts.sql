\set ON_ERROR_STOP on
-- Contracts between cities (migration 20261229000001_intercity_contracts.sql): offers are the server's, a drive goes from map to map only by the roads that join them, the pay falls with lateness and spoiled cargo, one activity at a time, nothing is paid twice.
create temp table fx(k text primary key, v text);
insert into fx select k, testkit.make_user(n)::text from (values ('A','ContractA'),('B','ContractB')) t(k, n);
create function pg_temp.u(k text) returns uuid language sql as $$ select v::uuid from fx where fx.k = $1 $$;
create function pg_temp.keep(k text, v text) returns void language sql as $$ insert into fx values ($1, $2) on conflict (k) do update set v = excluded.v $$;
create function pg_temp.bal(k text) returns bigint language sql as $$ select balance from player_wallets where player_id = pg_temp.u($1) $$;
-- a long truck for both (the shop sells them once the races' migration is there; here the row is made by hand)
insert into vehicle_definitions(id, category, name, price, cargo_capacity_kg, passenger_capacity, fuel_capacity_l, max_speed_kmh, stats) values ('aro_titan_test', 'truck', 'Test head', 1, 30000, 0, 600, 100, '{"fuelBurnLPerKm":0.4}') on conflict (id) do nothing;
insert into vehicle_ownership(player_id, definition_id, fuel_l) select pg_temp.u(k), 'aro_titan_test', 300 from (values ('A'), ('B')) t(k);
create function pg_temp.veh(k text) returns uuid language sql as $$ select id from vehicle_ownership where player_id = pg_temp.u($1) and definition_id = 'aro_titan_test' $$;
create function pg_temp.light(k text) returns uuid language sql as $$ select id from vehicle_ownership where player_id = pg_temp.u($1) and definition_id = 'truck_light_01' $$;
create function pg_temp.fuel(k text) returns numeric language sql as $$ select fuel_l from vehicle_ownership where id = pg_temp.veh($1) $$;
create function pg_temp.age(r uuid, s numeric) returns void language sql as $$ update contract_runs set last_at = last_at - make_interval(secs => $2), started_at = started_at - make_interval(secs => $2) where id = $1 $$;
create function pg_temp.say(k text, r uuid, route text, x numeric, z numeric) returns jsonb language sql as $$ select testkit.as_user(pg_temp.u($1), format('select contract_telemetry(%L, %L, %s, %s)::text', $2, $3, $4, $5))::jsonb $$;
create function pg_temp.enter(k text, r uuid, route text, x numeric, z numeric) returns jsonb language sql as $$ select testkit.as_user(pg_temp.u($1), format('select contract_enter_map(%L, %L, %s, %s)::text', $2, $3, $4, $5))::jsonb $$;

-- ===== the way by road is the one the game finds
select testkit.assert_eq('Kano to Lagos Island', (select o_maps || '|' || o_km || '|' || o_drive from _contract_way('ng-kano-city', 'ng-lagos-island')), '6|1012|103.4');
select testkit.assert_eq('Kano to Yola', (select o_maps || '|' || o_km || '|' || o_drive from _contract_way('ng-kano-city', 'ng-yola-city')), '4|970|33.5');
select testkit.assert_eq('the pay of the game: Kano to Yola, 20 t in a container', _contract_pay(33.1, 970, 20000, false, false, false)::text, '6840');
select testkit.assert_eq('late: nothing lost in time', _contract_share(-4, 100)::text, '1');
select testkit.assert_eq('five minutes late: ten in a hundred', round(_contract_share(4.2, 100), 4)::text, '0.9000');
select testkit.assert_eq('never less than sixty for time', round(_contract_share(900, 100), 4)::text, '0.6000');
select testkit.assert_eq('fragile cargo suffers more', _contract_cargo_pct(10, true)::text || '|' || _contract_cargo_pct(10, false)::text, '75.0|90');

-- ===== the board
select testkit.expect_error('anon', null, $$select contract_board('ng-kano-city')$$, 'permission denied');
select testkit.expect_error('authenticated', pg_temp.u('A'), $$select contract_board('nowhere-city')$$, 'depot_not_found');
select testkit.expect_error('authenticated', pg_temp.u('A'), $$select * from contracts$$, 'permission denied');
select testkit.expect_error('authenticated', pg_temp.u('A'), $$insert into contract_runs(contract_id, player_id, vehicle_id, route) values (gen_random_uuid(), gen_random_uuid(), gen_random_uuid(), 'x')$$, 'permission denied');
select testkit.expect_error('authenticated', pg_temp.u('A'), $$select _make_contracts('ng-kano-city', 5)$$, 'permission denied');
do $$ declare b jsonb; i jsonb; begin
  b := testkit.as_user(pg_temp.u('A'), $q$select contract_board('ng-kano-city')::text$q$)::jsonb;
  perform testkit.assert_eq('three offers', jsonb_array_length(b->'items')::text, '3');
  for i in select * from jsonb_array_elements(b->'items') loop
    perform testkit.assert_eq('from here', i->>'fromRoute', 'ng-kano-city'); if (i->>'pay')::int < 100 or (i->>'kg')::int < 8000 or (i->>'toRoute') = 'ng-kano-city' then raise exception 'ASSERT a poor offer: %', i; end if;
  end loop;
  perform testkit.assert_eq('the same board a minute later', (testkit.as_user(pg_temp.u('B'), $q$select contract_board('ng-kano-city')::text$q$)::jsonb->'items')::text, (b->'items')::text);
  perform testkit.assert_eq('six wait behind it', (select count(*)::text from contracts where from_route = 'ng-kano-city' and status = 'open'), '6');
end $$;

-- ===== taking one: a fragile, urgent load from Abuja to Kano (three maps: Abuja, Kaduna, Kano)
with c as (insert into contracts(from_route, to_route, cargo, kg, maps, drive_km, road_km, difficulty, min_level, pay, xp, fragile, special, urgent, minutes) select 'ng-abuja-central', 'ng-kano-city', 'Electronics', 12000, o_maps, o_drive, o_km, 3, 1, 1000, 200, true, false, true, 40 from _contract_way('ng-abuja-central', 'ng-kano-city') returning id) select pg_temp.keep('C1', id::text) from c;
with c as (insert into contracts(from_route, to_route, cargo, kg, maps, drive_km, road_km, difficulty, min_level, pay, xp, fragile, special, urgent, minutes) values ('ng-abuja-central', 'ng-kaduna-city', 'Fuel (Diesel)', 33000, 2, 10, 185, 2, 1, 900, 100, false, true, false, 0) returning id) select pg_temp.keep('HEAVY', id::text) from c;
with c as (insert into contracts(from_route, to_route, cargo, kg, maps, drive_km, road_km, difficulty, min_level, pay, xp, fragile, special, urgent, minutes) values ('ng-abuja-central', 'ng-kaduna-city', 'Containers', 15000, 2, 10, 185, 2, 9, 900, 100, false, false, false, 0) returning id) select pg_temp.keep('HIGH', id::text) from c;
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select accept_contract(%L, %L)', pg_temp.u('C1'), pg_temp.light('A')), 'needs_long_truck');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select accept_contract(%L, %L)', pg_temp.u('C1'), pg_temp.veh('B')), 'vehicle_not_owned');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select accept_contract(%L, %L)', pg_temp.u('HEAVY'), pg_temp.veh('A')), 'truck_too_small');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select accept_contract(%L, %L)', pg_temp.u('HIGH'), pg_temp.veh('A')), 'level_too_low');
select pg_temp.keep('R1', testkit.as_user(pg_temp.u('A'), format('select accept_contract(%L, %L)', pg_temp.u('C1'), pg_temp.veh('A'))));
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select accept_contract(%L, %L)', pg_temp.u('C1'), pg_temp.veh('B')), 'contract_unavailable');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select accept_contract(%L, %L)', pg_temp.u('HEAVY'), pg_temp.veh('A')), 'contract_active');
select testkit.mk_job('CONTRACT-J1');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select accept_job(%L, %L)', (select id from jobs where code = 'CONTRACT-J1'), pg_temp.light('A')), 'contract_active');
select testkit.assert_eq('the player finds it again', testkit.as_user(pg_temp.u('A'), 'select my_contract()->>''run'''), pg_temp.u('R1')::text);
select testkit.assert_eq('another one has none', testkit.as_user(pg_temp.u('B'), 'select my_contract()::text'), '{"run": null}');

-- ===== loading and driving
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select start_contract(%L, 0, 0)', pg_temp.u('R1')), 'not_at_pickup');
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select start_contract(%L, -5346, -2428)', pg_temp.u('R1')), 'contract_not_found');
select testkit.as_user(pg_temp.u('A'), format('select start_contract(%L, -5340, -2420)::text', pg_temp.u('R1')));
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select contract_enter_map(%L, ''ng-kano-city'', -4900, -4700)', pg_temp.u('R1')), 'no_road');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select contract_enter_map(%L, ''ng-kaduna-city'', -1920, -6100)', pg_temp.u('R1')), 'not_at_gate');
do $$ declare r uuid := pg_temp.u('R1'); f0 numeric := pg_temp.fuel('A'); j jsonb; begin
  j := pg_temp.say('A', r, 'ng-abuja-central', -5300, -2400); perform testkit.assert_eq('too soon does not count', j->>'reason', 'rate_limited');
  perform pg_temp.age(r, 60); j := pg_temp.say('A', r, 'ng-abuja-central', 9000, 9000); perform testkit.assert_eq('a jump does not count', j->>'reason', 'too_fast'); j := pg_temp.say('A', r, 'ng-kaduna-city', -5300, -2400); perform testkit.assert_eq('nor a place in another map', j->>'reason', 'other_map');
  perform pg_temp.age(r, 400); j := pg_temp.say('A', r, 'ng-abuja-central', -2590, 3470); perform testkit.assert_eq('the way to the gate counts', j->>'accepted', 'true');
  perform testkit.assert_eq('and takes its fuel', round(f0 - pg_temp.fuel('A'), 1)::text, round((j->>'verified_km')::numeric * 0.4, 1)::text);
end $$;
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select contract_enter_map(%L, ''ng-kaduna-city'', 2000, 3900)', pg_temp.u('R1')), 'not_at_gate');
do $$ declare r uuid := pg_temp.u('R1'); f0 numeric := pg_temp.fuel('A'); j jsonb; begin
  j := pg_temp.enter('A', r, 'ng-kaduna-city', -1880, -5990); perform testkit.assert_eq('the road is open', j->>'maps', '2'); perform testkit.assert_eq('it takes a twelfth of its fuel', round(f0 - pg_temp.fuel('A'), 2)::text, round(185 * 0.4 / 12, 2)::text);
  perform testkit.assert_eq('entering twice changes nothing', pg_temp.enter('A', r, 'ng-kaduna-city', -1880, -5990)->>'maps', '2');
  perform testkit.expect_error('authenticated', pg_temp.u('A'), format('select complete_contract(%L, 0)', r), 'not_at_destination');
  perform pg_temp.age(r, 900); j := pg_temp.say('A', r, 'ng-kaduna-city', 1020, 5470); perform testkit.assert_eq('through Kaduna', j->>'accepted', 'true'); j := pg_temp.enter('A', r, 'ng-kano-city', -4860, -4600);
  perform pg_temp.age(r, 200); j := pg_temp.say('A', r, 'ng-kano-city', -3560, -3900); perform testkit.assert_eq('to the depot in Kano', j->>'accepted', 'true');
end $$;

-- ===== handing over: 26 minutes gone of 40, ten percent more damage on a fragile load: 75 of 95 of the pay
do $$ declare r uuid := pg_temp.u('R1'); b0 bigint := pg_temp.bal('A'); j jsonb; n integer; begin
  perform testkit.expect_error('authenticated', pg_temp.u('B'), format('select complete_contract(%L, 0)', r), 'contract_not_found'); perform testkit.expect_error('authenticated', pg_temp.u('A'), format('select complete_contract(%L, ''NaN'')', r), 'vehicle_state_invalid'); perform testkit.expect_error('authenticated', pg_temp.u('A'), format('select complete_contract(%L, null)', r), 'vehicle_state_invalid');
  select jobs_completed into n from profiles where id = pg_temp.u('A'); j := testkit.as_user(pg_temp.u('A'), format('select complete_contract(%L, 10)::text', r))::jsonb;
  perform testkit.assert_eq('paid for the cargo as it is', j->>'reward', '789'); perform testkit.assert_eq('in the wallet', pg_temp.bal('A')::text, (b0 + 789)::text); perform testkit.assert_eq('one ledger row', (select count(*)::text from transactions where idempotency_key = 'contract:' || r), '1');
  perform testkit.assert_eq('counts as a job', (select jobs_completed::text from profiles where id = pg_temp.u('A')), (n + 1)::text); perform testkit.assert_eq('the damage stays', (select damage_pct::text from vehicle_ownership where id = pg_temp.veh('A')), '10');
  perform testkit.expect_error('authenticated', pg_temp.u('A'), format('select complete_contract(%L, 10)', r), 'already_completed'); perform testkit.expect_error('authenticated', pg_temp.u('A'), format('select abandon_contract(%L)', r), 'contract_not_found');
end $$;

-- ===== late, at once, given up, flagged
create function pg_temp.short(k text, minutes numeric) returns uuid language plpgsql as $$ declare c uuid; r uuid; begin      -- Kaduna to Kano, loaded and standing at the depot in Kano after `minutes`
  insert into contracts(from_route, to_route, cargo, kg, maps, drive_km, road_km, difficulty, min_level, pay, xp, fragile, special, urgent, minutes) values ('ng-kaduna-city', 'ng-kano-city', 'Containers', 15000, 2, 6, 230, 2, 1, 1000, 100, false, false, true, 30) returning id into c;
  r := testkit.as_user(pg_temp.u(k), format('select accept_contract(%L, %L)', c, pg_temp.veh(k)))::uuid; perform testkit.as_user(pg_temp.u(k), format('select start_contract(%L, 1085, 3266)::text', r)); perform pg_temp.age(r, minutes * 30); perform pg_temp.say(k, r, 'ng-kaduna-city', 1030, 5480); perform pg_temp.enter(k, r, 'ng-kano-city', -4850, -4620); perform pg_temp.age(r, minutes * 30); perform pg_temp.say(k, r, 'ng-kano-city', -3519, -3845); return r; end $$;
select testkit.assert_eq('ten minutes late: a fifth less', testkit.as_user(pg_temp.u('B'), format('select complete_contract(%L, 0)->>''reward''', pg_temp.short('B', 39.5))), '800');
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select complete_contract(%L, 90)', pg_temp.short('B', 10)), 'vehicle_state_invalid');
select testkit.as_user(pg_temp.u('B'), format('select abandon_contract(%L)::text', (select id from contract_runs where player_id = pg_temp.u('B') and status = 'in_progress')));
select testkit.assert_eq('free again', testkit.as_user(pg_temp.u('B'), format('select (accept_contract(%L, %L) is not null)::text', (select id from contracts where from_route = 'ng-kano-city' and status = 'open' and min_level = 1 and kg <= 30000 union all select pg_temp.u('HIGH') limit 1), pg_temp.veh('B'))), 'true') where exists (select 1 from contracts where from_route = 'ng-kano-city' and status = 'open' and min_level = 1 and kg <= 30000);
do $$ declare r uuid; j jsonb; begin
  update contract_runs set status = 'abandoned' where player_id = pg_temp.u('B') and status = 'accepted'; r := pg_temp.short('B', 10); perform pg_temp.age(r, 5);
  for i in 1..10 loop j := pg_temp.say('B', r, 'ng-kano-city', 90000, 90000); end loop; perform testkit.assert_eq('ten jumps and nobody is believed', pg_temp.say('B', r, 'ng-kano-city', -3519, -3845)->>'reason', 'flagged'); perform testkit.expect_error('authenticated', pg_temp.u('B'), format('select complete_contract(%L, 0)', r), 'telemetry_flagged');
end $$;
\echo contracts: ok
