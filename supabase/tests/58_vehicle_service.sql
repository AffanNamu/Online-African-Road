\set ON_ERROR_STOP on
-- Vehicle service (migration 20261231000001_vehicle_service.sql): wear comes only from the server's own odometer, a service costs what the quote said, sets only the parts that were paid for,
-- and nobody can service another player's vehicle or pay with coins they do not have.
create temp table fx(k text primary key, v text);
insert into fx select k, testkit.make_user(n)::text from (values ('A','ServiceA'),('B','ServiceB')) t(k, n);
create function pg_temp.u(k text) returns uuid language sql as $$ select v::uuid from fx where fx.k = $1 $$;
create function pg_temp.veh(k text) returns uuid language sql as $$ select id from vehicle_ownership where player_id = pg_temp.u($1) and definition_id = 'truck_light_01' $$;
create function pg_temp.bal(k text) returns bigint language sql as $$ select balance from player_wallets where player_id = pg_temp.u($1) $$;
create function pg_temp.q(k text) returns jsonb language sql as $$ select testkit.as_user(pg_temp.u($1), format('select get_vehicle_service_quote(%L)::text', pg_temp.veh($1)))::jsonb $$;
create function pg_temp.serve(k text, part text) returns jsonb language sql as $$ select testkit.as_user(pg_temp.u($1), format('select service_vehicle(%L, %L)::text', pg_temp.veh($1), $2))::jsonb $$;
update player_wallets set balance = 5000 where player_id in (pg_temp.u('A'), pg_temp.u('B'));

select testkit.assert_eq('a new vehicle has new parts', (pg_temp.q('A')->>'oil_wear_pct')::numeric + (pg_temp.q('A')->>'brakes_wear_pct')::numeric + (pg_temp.q('A')->>'tyres_wear_pct')::numeric || '', '0.0');
select testkit.assert_eq('and needs no service', pg_temp.q('A')->>'service_needed', 'false');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select service_vehicle(%L)', pg_temp.veh('A')), 'nothing_to_service');

-- 200 km later: oil 80 %, brakes 50 %, tyres 33.3 %
update vehicle_ownership set odometer_km = 200 where id = pg_temp.veh('A');
select testkit.assert_eq('oil after 200 km', pg_temp.q('A')->>'oil_wear_pct', '80.0');
select testkit.assert_eq('brakes after 200 km', pg_temp.q('A')->>'brakes_wear_pct', '50.0');
select testkit.assert_eq('tyres after 200 km', pg_temp.q('A')->>'tyres_wear_pct', '33.3');
select testkit.assert_eq('the garage list says the same', testkit.as_user(pg_temp.u('A'), 'select list_my_vehicles()->''items''->0->>''oil_wear_pct'''), '80.0');
select testkit.assert_eq('the price of oil: 120 x (1 + 4200 / 5000)', pg_temp.q('A')->>'oil_cost', '221');
select testkit.assert_eq('the full service is the sum of its parts', pg_temp.q('A')->>'service_cost',
  ((pg_temp.q('A')->>'oil_cost')::int + (pg_temp.q('A')->>'brakes_cost')::int + (pg_temp.q('A')->>'tyres_cost')::int)::text);
do $$ declare b0 bigint := pg_temp.bal('A'); r jsonb; begin
  r := pg_temp.serve('A', 'oil');
  perform testkit.assert_eq('one part: charged what the quote said', r->>'cost', '221');
  perform testkit.assert_eq('the coins are gone', pg_temp.bal('A')::text, (b0 - 221)::text);
  perform testkit.assert_eq('the answer gives the balance', r->>'balance', (b0 - 221)::text);
  perform testkit.assert_eq('new oil', r->>'oil_wear_pct', '0.0');
  perform testkit.assert_eq('the brakes are as they were', r->>'brakes_wear_pct', '50.0');
  perform testkit.assert_eq('one ledger row', (select count(*)::text from transactions where player_id = pg_temp.u('A') and kind = 'REPAIR' and amount = -221), '1');
end $$;
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select service_vehicle(%L, ''oil'')', pg_temp.veh('A')), 'nothing_to_service');
select testkit.assert_eq('the rest at once: only the worn parts', pg_temp.serve('A', 'all')->>'cost', '957');
select testkit.assert_eq('all new', pg_temp.q('A')->>'service_needed', 'false');
update vehicle_ownership set odometer_km = 100000 where id = pg_temp.veh('A');
select testkit.assert_eq('never more than worn out', pg_temp.q('A')->>'tyres_wear_pct', '100.0');

-- refusals
update vehicle_ownership set odometer_km = 300 where id = pg_temp.veh('B');
select testkit.expect_error('authenticated', pg_temp.u('A'), format('select service_vehicle(%L)', pg_temp.veh('B')), 'vehicle_not_owned');
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select service_vehicle(%L, ''engine'')', pg_temp.veh('B')), 'invalid_part');
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select service_vehicle(%L, null)', pg_temp.veh('B')), 'invalid_part');
update player_wallets set balance = 100 where player_id = pg_temp.u('B');
select testkit.assert_eq('not enough coins: the quote says so', pg_temp.q('B')->>'can_service', 'false');
select testkit.expect_error('authenticated', pg_temp.u('B'), format('select service_vehicle(%L)', pg_temp.veh('B')), 'insufficient_funds');
select testkit.assert_eq('nothing was charged', pg_temp.bal('B')::text, '100');
select testkit.assert_eq('and nothing was changed', (select oil_at_km::text from vehicle_ownership where id = pg_temp.veh('B')), '0');
\echo 58_vehicle_service passed
