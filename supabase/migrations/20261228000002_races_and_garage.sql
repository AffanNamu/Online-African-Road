-- Races, seasons and the race garage on the server (docs/RACES.md; owner's directive of 2026-12-27, sections B and C).
-- What a player buys, sells, wins and drives as a record is kept with their account and follows them to every device.
--   * vehicles     the cars of the game and the long ARO Titans join vehicle_definitions; buying one is buy_vehicle, as for every vehicle before
--   * engines      vehicle_ownership.engine_stage 0..3, one step at a time (buy_vehicle_engine)
--   * looks        customization.style "paint/windows/wheels/wheel paint" (buy_vehicle_style); the paint skins of the Garage page stay as they are
--   * selling      sell_vehicle pays part of the price back. The row stays for the history of the jobs done with it, without an owner, so the player can buy the model again
--   * races        start_race / finish_race: the server takes the engine from the garage, refuses a time no such engine can drive, and pays each prize once a day
--   * time trial   the best time of a player in each engine class and each season (a calendar month): get_race_board ranks them, claim_season_prizes pays when a season is over
-- Nothing here is taken from the client except the time and the place, and both are checked. No entry fee, no stake, nothing paid out as money.
create temp table _fn_before as select oid from pg_proc where pronamespace = 'public'::regnamespace;

-- ---------------------------------------------------------------- figures of the game (written by RaceServerTests from VehicleCatalog, RacePrices, VehicleStyles, RaceEvents and RaceSim; that test fails when they differ)
create table race_events (
  id         text primary key check (id ~ '^[a-z0-9_]{2,24}$'),
  name       text not null check (char_length(name) between 2 and 40),
  kind       text not null check (kind in ('race','trial')),
  prize      bigint not null default 0 check (prize >= 0),
  rivals_hp  integer[] not null default '{}',
  sort_order integer not null default 100
);
create table race_times (hp integer primary key check (hp > 0), best_s numeric not null check (best_s > 0));     -- the least time an engine needs for the course, without any reaction time
create table style_parts (
  kind  text not null check (kind in ('paint','windows','wheels','wheel_paint')),
  id    text not null check (id ~ '^[a-z0-9]{2,16}$'),
  share numeric not null check (share > 0),                    -- of the vehicle's worth
  least bigint not null check (least > 0),
  primary key (kind, id)
);
--@@FIGURES@@
insert into vehicle_definitions(id, category, name, price, cargo_capacity_kg, passenger_capacity, fuel_capacity_l, max_speed_kmh, stats, unlock_level, description, vehicle_class, drive, engine, engine_hp, torque_nm, fuel_type, weight_kg, weight_basis, features, availability, picture_key, sort_order) values
 ('van_danfo_01', 'van', 'Lagos Danfo', 14000, 0, 14, 60, 125, '{"powerHp":101.971,"massKg":2100,"torqueNm":175,"fuelBurnLPerKm":0.11}', 1, 'The yellow minibus of every Lagos street. Small engine, big heart.', 'City Minibus', null, 'Petrol', 100, 175, 'Petrol', 2100, 'kerb', array['City class'], 'available', 'van_danfo_01', 400),
 ('car_hatch_01', 'car', 'Tarmac Hatch', 15000, 0, 5, 45, 180, '{"powerHp":111.489,"massKg":1120,"torqueNm":150,"fuelBurnLPerKm":0.06}', 1, 'The first car of every driver: light, cheap to run and easy to tune.', 'Compact Car', null, 'Petrol', 110, 150, 'Petrol', 1120, 'kerb', array['City class'], 'available', 'car_hatch_01', 410),
 ('pickup_01', 'car', 'Sahel Hauler', 20000, 0, 5, 80, 175, '{"powerHp":169.952,"massKg":2050,"torqueNm":400,"fuelBurnLPerKm":0.1}', 1, 'A pickup for work and rough roads.', 'Pickup', '4x4', 'Turbo Diesel', 170, 400, 'Diesel', 2050, 'kerb', array['Road class'], 'available', 'pickup_01', 420),
 ('car_saloon_01', 'car', 'Zuma Saloon', 24000, 0, 5, 60, 210, '{"powerHp":203.943,"massKg":1520,"torqueNm":245,"fuelBurnLPerKm":0.08}', 1, 'A clean saloon for the city and the highway.', 'Saloon', null, 'Petrol', 200, 245, 'Petrol', 1520, 'kerb', array['Road class'], 'available', 'car_saloon_01', 430),
 ('van_family_01', 'car', 'Zuma Family', 28000, 0, 7, 76, 185, '{"powerHp":217.539,"massKg":1950,"torqueNm":300,"fuelBurnLPerKm":0.11}', 1, 'Room for the whole family, and more power than it looks.', 'Family Van', null, 'Petrol', 220, 300, 'Petrol', 1950, 'kerb', array['Road class'], 'available', 'van_family_01', 440),
 ('suv_sahel_01', 'car', 'Sahel 4x4', 36000, 0, 5, 110, 180, '{"powerHp":231.135,"massKg":2300,"torqueNm":500,"fuelBurnLPerKm":0.13}', 1, 'A square 4x4 for sand, rain and broken roads.', 'Off-road SUV', '4x4', 'Turbo Diesel', 230, 500, 'Diesel', 2300, 'kerb', array['Road class'], 'available', 'suv_sahel_01', 450),
 ('suv_family_01', 'car', 'Obudu Highland', 48000, 0, 7, 72, 200, '{"powerHp":278.722,"massKg":1980,"torqueNm":350,"fuelBurnLPerKm":0.11}', 1, 'A large, quiet SUV with real power.', 'SUV', '4x4', 'Turbo Petrol', 280, 350, 'Petrol', 1980, 'kerb', array['Power class'], 'available', 'suv_family_01', 460),
 ('car_coupe_01', 'car', 'Zuma RS', 85000, 0, 4, 64, 280, '{"powerHp":407.886,"massKg":1430,"torqueNm":460,"fuelBurnLPerKm":0.12}', 1, 'A coupe that was built to be fast.', 'Sports Coupe', null, 'Twin Turbo Petrol', 410, 460, 'Petrol', 1430, 'kerb', array['Sport class'], 'available', 'car_coupe_01', 470),
 ('car_lux_01', 'car', 'Obudu Regent', 100000, 0, 5, 80, 250, '{"powerHp":435.078,"massKg":1980,"torqueNm":620,"fuelBurnLPerKm":0.13}', 1, 'The car of chairmen: calm inside, very strong outside.', 'Luxury Saloon', null, 'V8 Petrol', 440, 620, 'Petrol', 1980, 'kerb', array['Sport class'], 'available', 'car_lux_01', 480),
 ('car_sport_01', 'car', 'Zuma GT', 150000, 0, 2, 72, 315, '{"powerHp":734.195,"massKg":1480,"torqueNm":830,"fuelBurnLPerKm":0.14}', 1, 'The strongest car in the game.', 'Supercar', null, 'V10 Petrol', 730, 830, 'Petrol', 1480, 'kerb', array['Super class'], 'available', 'car_sport_01', 490),
 ('aro_titan_40', 'truck', 'ARO Titan 40', 80000, 30000, 0, 600, 105, '{"powerHp":339.905,"massKg":7000,"torqueNm":1700,"fuelBurnLPerKm":0.34}', 4, 'The town head of the ARO Titan line.', 'Tractor Unit', '4x2', 'ARO Turbo Diesel', 340, 1700, 'Diesel', 7000, 'kerb', array['Medium duty'], 'available', 'aro_titan_40', 93),
 ('aro_titan_60', 'truck', 'ARO Titan 60', 84000, 32000, 0, 1200, 110, '{"powerHp":399.728,"massKg":9000,"torqueNm":1950,"fuelBurnLPerKm":0.35}', 5, 'A town head with three axles, a tall shield and a steel guard.', 'Tractor Unit', '6x4', 'ARO Turbo Diesel', 400, 1950, 'Diesel', 9000, 'kerb', array['Medium duty'], 'available', 'aro_titan_60', 94),
 ('aro_titan_440', 'truck', 'ARO Titan 440', 88000, 34000, 0, 800, 115, '{"powerHp":440.517,"massKg":7300,"torqueNm":2100,"fuelBurnLPerKm":0.36}', 7, 'A long-road head for containers and tanks.', 'Heavy Tractor Unit', '4x2', 'ARO D12 Turbo Diesel', 440, 2100, 'Diesel', 7300, 'kerb', array['Heavy duty'], 'available', 'aro_titan_440', 94),
 ('aro_titan_460', 'truck', 'ARO Titan 460', 92000, 38000, 0, 1000, 118, '{"powerHp":459.552,"massKg":8900,"torqueNm":2200,"fuelBurnLPerKm":0.37}', 8, 'A long-road head for heavy bodies.', 'Heavy Tractor Unit', '6x4', 'ARO D12 Turbo Diesel', 460, 2200, 'Diesel', 8900, 'kerb', array['Heavy duty'], 'available', 'aro_titan_460', 94),
 ('aro_titan_560', 'truck', 'ARO Titan 560', 110000, 43000, 0, 1200, 128, '{"powerHp":560.163,"massKg":9600,"torqueNm":2700,"fuelBurnLPerKm":0.42}', 12, 'The long-nose classic: chrome, two pipes and a deep voice.', 'Heavy Tractor Unit', '6x4', 'ARO D15 Turbo Diesel', 560, 2700, 'Diesel', 9600, 'kerb', array['Heavy duty'], 'available', 'aro_titan_560', 95),
 ('aro_titan_620', 'truck', 'ARO Titan 620', 120000, 46000, 0, 1200, 135, '{"powerHp":619.987,"massKg":9500,"torqueNm":3000,"fuelBurnLPerKm":0.41}', 15, 'The strongest head on African roads.', 'Heavy Tractor Unit', '6x4', 'ARO D16 Turbo Diesel', 620, 3000, 'Diesel', 9500, 'kerb', array['Heavy duty'], 'available', 'aro_titan_620', 96)
on conflict (id) do nothing;
update vehicle_definitions set availability = 'available', stats = '{"powerHp":479.946,"massKg":9200,"torqueNm":2300,"fuelBurnLPerKm":0.38}' where id = 'aro_titan_480';          -- its model is in the game now
update vehicle_definitions set stats = stats || '{"powerHp":183.549}', engine_hp = 180 where id = 'truck_light_01';
update vehicle_definitions set stats = stats || '{"powerHp":285.52}', engine_hp = 290 where id = 'truck_medium_01';
update vehicle_definitions set stats = stats || '{"powerHp":224.337}', engine_hp = 220 where id = 'bus_city_01';
insert into race_events(id, name, kind, prize, rivals_hp, sort_order) values
 ('danfo', 'Danfo run', 'race', 300, '{100,120,100}', 10),
 ('street', 'Street race', 'race', 500, '{140,160,230}', 20),
 ('city', 'Kano cup', 'race', 1500, '{290,330,440}', 30),
 ('kings', 'Kings of Kano', 'race', 4000, '{520,670,610}', 40),
 ('trial', 'Time trial', 'trial', 0, '{}', 100);
insert into race_times(hp, best_s) values
 (100, 52.71), (110, 51.11), (120, 49.72), (130, 48.49), (140, 47.38), (160, 45.47), (170, 44.63), (180, 43.86), 
 (200, 42.50), (220, 41.31), (230, 40.77), (240, 40.26), (260, 39.33), (280, 38.51), (290, 38.13), (300, 37.77), 
 (320, 37.11), (330, 36.80), (340, 36.50), (360, 35.95), (380, 35.44), (390, 35.20), (410, 34.74), (440, 34.12), 
 (460, 33.75), (490, 33.23), (520, 32.77), (570, 32.08), (610, 31.60), (670, 30.97), (720, 30.52), (730, 30.44), 
 (880, 29.40), (1030, 28.66), (1210, 28.01);
insert into style_parts(kind, id, share, least) values
 ('paint', 'white', 0.02, 300), ('paint', 'silver', 0.02, 300), ('paint', 'graphite', 0.02, 300), ('paint', 'black', 0.02, 300), ('paint', 'red', 0.02, 300), ('paint', 'orange', 0.02, 300), ('paint', 'yellow', 0.02, 300), ('paint', 'green', 0.02, 300), ('paint', 'teal', 0.02, 300), ('paint', 'blue', 0.02, 300), ('paint', 'purple', 0.02, 300), ('paint', 'gold', 0.04, 300),
 ('windows', 'dark', 0.01, 200), ('windows', 'black', 0.01, 200),
 ('wheels', 'star5', 0.04, 500), ('wheels', 'ten', 0.04, 500), ('wheels', 'mesh', 0.05, 500), ('wheels', 'turbine', 0.05, 500), ('wheels', 'dish', 0.06, 500),
 ('wheel_paint', 'silver', 0.01, 200), ('wheel_paint', 'graphite', 0.01, 200), ('wheel_paint', 'black', 0.01, 200), ('wheel_paint', 'white', 0.01, 200), ('wheel_paint', 'gold', 0.015, 200), ('wheel_paint', 'bronze', 0.01, 200), ('wheel_paint', 'red', 0.01, 200);
--@@END@@

-- ---------------------------------------------------------------- what a vehicle remembers
alter table vehicle_ownership
  add column engine_stage smallint not null default 0 check (engine_stage between 0 and 3),
  add column sold_by  uuid references profiles(id) on delete cascade,
  add column sold_at  timestamptz,
  add column sold_for bigint;
alter table vehicle_ownership alter column player_id drop not null;
alter table vehicle_ownership add constraint vehicle_ownership_owned_or_sold check ((player_id is not null and sold_by is null and sold_at is null) or (player_id is null and sold_by is not null and sold_at is not null));
create index vehicle_ownership_sold_by_idx on vehicle_ownership(sold_by) where sold_by is not null;

create table race_runs (
  id           uuid primary key default gen_random_uuid(),
  player_id    uuid not null references profiles(id) on delete cascade,
  event_id     text not null references race_events(id),
  vehicle_id   uuid references vehicle_ownership(id) on delete set null,
  definition_id text not null references vehicle_definitions(id),
  hp           integer not null check (hp > 0),
  class        text not null,
  started_at   timestamptz not null default now(),
  finished_at  timestamptz,
  seconds      numeric check (seconds > 0),
  place        smallint check (place between 1 and 8),
  prize        bigint not null default 0,
  taking_part  bigint not null default 0
);
create index race_runs_player_idx on race_runs(player_id, finished_at);
create table race_records (
  season        text not null check (season ~ '^\d{4}-\d{2}$'),
  class         text not null,
  player_id     uuid not null references profiles(id) on delete cascade,
  seconds       numeric not null check (seconds > 0),
  hp            integer not null,
  definition_id text not null references vehicle_definitions(id),
  driven_at     timestamptz not null default now(),
  primary key (season, class, player_id)
);
create index race_records_board_idx on race_records(season, class, seconds, driven_at);
create index race_records_player_idx on race_records(player_id);
create table season_prizes (
  season text not null, class text not null, player_id uuid not null references profiles(id) on delete cascade,
  rank integer not null, coins bigint not null, claimed_at timestamptz not null default now(),
  primary key (season, class, player_id)
);
create index season_prizes_player_idx on season_prizes(player_id);
alter table race_events enable row level security; alter table race_times enable row level security; alter table style_parts enable row level security;
alter table race_runs enable row level security; alter table race_records enable row level security; alter table season_prizes enable row level security;
revoke all on race_events, race_times, style_parts, race_runs, race_records, season_prizes from anon, authenticated;

insert into game_config(key, value, note) values
  ('race_taking_part', 150, 'coins for every finished race'), ('race_paid_a_day', 20, 'finished races a day that pay for taking part'),
  ('race_time_limit_s', 600, 'a started race that is not finished by then is over'),
  ('sell_vehicle_pct', 60, 'share of the price a dealer pays back'), ('sell_engine_pct', 50, 'share of the engine steps a dealer pays back'),
  ('season_min_racers', 3, 'a class with fewer drivers pays no season prize')
on conflict (key) do nothing;

alter table analytics_events drop constraint analytics_events_name_check;
alter table analytics_events add constraint analytics_events_name_check check (name in (
  'login','logout','job_accepted','job_completed','job_abandoned','route_unlocked','vehicle_purchased','vehicle_sold','race_finished',
  'convoy_created','convoy_joined','convoy_left','multiplayer_session_started','multiplayer_session_ended',
  'level_up','achievement_unlocked','challenge_completed','friend_added','convoy_started','convoy_disbanded'));

-- ---------------------------------------------------------------- small rules
create function _race_season(p_at timestamptz) returns text language sql immutable set search_path = public as $$ select to_char(p_at at time zone 'UTC', 'YYYY-MM') $$;
create function _engine_class(p_hp numeric) returns text language sql immutable set search_path = public as $$
  select case when p_hp >= 600 then 'super' when p_hp >= 400 then 'sport' when p_hp >= 250 then 'power' when p_hp >= 150 then 'road' else 'city' end $$;
create function _engine_times(p_stage integer) returns numeric language sql immutable set search_path = public as $$ select case p_stage when 0 then 1.0 when 1 then 1.2 when 2 then 1.4 when 3 then 1.65 end $$;
-- An engine's number is its horsepower, rounded to ten (EngineClasses.Number); stats.powerHp holds the exact figure of the stock engine.
create function _vehicle_hp(d vehicle_definitions, p_stage integer) returns integer language sql immutable set search_path = public as $$
  select (round(coalesce((d.stats->>'powerHp')::numeric, d.engine_hp) * _engine_times(p_stage) / 10) * 10)::integer $$;
create function _vehicle_worth(d vehicle_definitions) returns bigint language sql immutable set search_path = public as $$ select case when d.price > 0 then d.price else 40000 end $$;      -- the first lorry was free and counts as a small one
create function _engine_price(d vehicle_definitions, p_stage integer) returns bigint language sql immutable set search_path = public as $$
  select (round(_vehicle_worth(d) * (case p_stage when 1 then 0.10 when 2 then 0.20 when 3 then 0.35 end) / 100) * 100)::bigint $$;
create function _style_price(d vehicle_definitions, p_kind text, p_id text) returns bigint language sql stable set search_path = public as $$
  select case when p_id = '' then 0 else (select greatest(s.least, (round(_vehicle_worth(d) * s.share / 100) * 100)::bigint) from style_parts s where s.kind = p_kind and s.id = p_id) end $$;
create function _sell_price(v vehicle_ownership, d vehicle_definitions) returns bigint language sql stable set search_path = public as $$
  select greatest(0, (floor((d.price * cfg('sell_vehicle_pct') / 100 + coalesce((select sum(_engine_price(d, s)) from generate_series(1, v.engine_stage) s), 0) * cfg('sell_engine_pct') / 100
                             - ceil(v.damage_pct * 10)) / 100) * 100)::bigint) $$;
-- Why a vehicle cannot be sold now; null when it can.
create function _sell_block(v vehicle_ownership, d vehicle_definitions) returns text language plpgsql stable security definer set search_path = public as $$
declare v_busy boolean;
begin
  if d.price <= 0 or d.id = 'car_hatch_01' then return 'starter_vehicle'; end if;
  if exists (select 1 from job_assignments where vehicle_id = v.id and status in ('accepted','in_progress')) then return 'vehicle_on_job'; end if;
  if exists (select 1 from bus_runs where vehicle_id = v.id and status = 'active') then return 'vehicle_on_route'; end if;
  if to_regclass('public.contract_runs') is not null then                         -- the contracts between cities are a change of their own (20261229000001): it may come before this one, after it or never
    execute 'select exists (select 1 from contract_runs where vehicle_id = $1 and status in (''accepted'',''in_progress''))' into v_busy using v.id;
    if v_busy then return 'vehicle_on_job'; end if;
  end if;
  if exists (select 1 from convoy_members m join convoys c on c.id = m.convoy_id where m.player_id = v.player_id and c.phase = 'driving' and c.disbanded_at is null) then return 'in_convoy_drive'; end if;
  return null;
end $$;

-- The first car is a present: it is no purchase in the figures.
create or replace function _vehicle_acquired() returns trigger
language plpgsql security definer set search_path = public as $$
begin
  if (select price from vehicle_definitions where id = new.definition_id) > 0 and coalesce(current_setting('aro.present', true), '') <> '1' then
    perform _track(new.player_id, 'vehicle_purchased', jsonb_build_object('definition_id', new.definition_id));
  end if;
  return new;
end $$;
create function _give_first_car(p_player uuid) returns void language plpgsql security definer set search_path = public as $$
begin
  if exists (select 1 from vehicle_ownership where player_id = p_player and definition_id = 'car_hatch_01') then return; end if;
  perform set_config('aro.present', '1', true);
  insert into vehicle_ownership(player_id, definition_id, fuel_l, acquired_at) select p_player, id, fuel_capacity_l, clock_timestamp() from vehicle_definitions where id = 'car_hatch_01' on conflict do nothing;
  perform set_config('aro.present', '', true);
end $$;

-- ---------------------------------------------------------------- the race garage in one answer
create function get_race_garage() returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v_bal bigint; v_day timestamptz := date_trunc('day', now(), 'UTC');
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('vehicle_read', 120, 60);
  perform _give_first_car(v_uid);
  select balance into v_bal from player_wallets where player_id = v_uid;
  return jsonb_build_object('coins', coalesce(v_bal, 0), 'level', (select level from profiles where id = v_uid),
    'vehicles', coalesce((select jsonb_agg(jsonb_build_object('id', v.id, 'definition_id', v.definition_id, 'engine_stage', v.engine_stage, 'hp', _vehicle_hp(d, v.engine_stage),
                  'style', coalesce(v.customization->>'style', '///'), 'damage_pct', v.damage_pct, 'fuel_l', v.fuel_l, 'sell_price', _sell_price(v, d), 'sell_block', _sell_block(v, d)) order by v.acquired_at, v.id)
                from vehicle_ownership v join vehicle_definitions d on d.id = v.definition_id where v.player_id = v_uid), '[]'::jsonb),
    'races_paid_today', (select count(*)::int from race_runs where player_id = v_uid and finished_at >= v_day and taking_part > 0),
    'prizes_today', coalesce((select jsonb_object_agg(event_id, s) from (select event_id, sum(prize)::bigint as s from race_runs where player_id = v_uid and finished_at >= v_day group by event_id having sum(prize) > 0) x), '{}'::jsonb),
    'season', _race_season(now()), 'season_ends_at', (date_trunc('month', now() at time zone 'UTC') + interval '1 month') at time zone 'UTC', 'server_time', now());
end $$;

-- ---------------------------------------------------------------- engines and looks
create function buy_vehicle_engine(p_vehicle uuid, p_stage integer) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v vehicle_ownership; d vehicle_definitions; v_price bigint;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('vehicle_write', 30, 60);
  select * into v from vehicle_ownership where id = p_vehicle and player_id = v_uid for update;       -- a second click waits here and then finds the step done
  if not found then raise exception 'vehicle_not_owned'; end if;
  if p_stage is null or p_stage not between 1 and 3 then raise exception 'unknown_engine'; end if;
  if p_stage <= v.engine_stage then raise exception 'engine_fitted'; end if;
  if p_stage > v.engine_stage + 1 then raise exception 'engine_step_missing'; end if;
  select * into d from vehicle_definitions where id = v.definition_id;
  if _vehicle_hp(d, 0) is null then raise exception 'unknown_engine'; end if;
  v_price := _engine_price(d, p_stage);
  begin perform _apply_transaction(v_uid, 'ENGINE_PURCHASE', -v_price, 'engine:' || v.id || ':' || p_stage, 'vehicle', v.id);
  exception when check_violation then raise exception 'insufficient_funds'; end;
  update vehicle_ownership set engine_stage = p_stage where id = v.id;
  return jsonb_build_object('engine_stage', p_stage, 'hp', _vehicle_hp(d, p_stage), 'paid', v_price, 'coins', (select balance from player_wallets where player_id = v_uid));
end $$;

create function buy_vehicle_style(p_vehicle uuid, p_style text) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v vehicle_ownership; d vehicle_definitions; a text[]; b text[]; v_kind text[] := array['paint','windows','wheels','wheel_paint']; v_price bigint := 0; v_one bigint; i integer;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('vehicle_write', 30, 60);
  select * into v from vehicle_ownership where id = p_vehicle and player_id = v_uid for update;
  if not found then raise exception 'vehicle_not_owned'; end if;
  if p_style is null or p_style !~ '^[a-z0-9]*/[a-z0-9]*/[a-z0-9]*/[a-z0-9]*$' then raise exception 'unknown_style'; end if;
  select * into d from vehicle_definitions where id = v.definition_id;
  a := string_to_array(coalesce(v.customization->>'style', '///'), '/'); b := string_to_array(p_style, '/');
  if a = b then raise exception 'style_fitted'; end if;
  if b[3] <> '' and d.category in ('truck','bus') then raise exception 'keeps_own_wheels'; end if;                  -- lorries and buses: their wheels carry the load
  for i in 1..4 loop
    v_one := _style_price(d, v_kind[i], b[i]); if v_one is null then raise exception 'unknown_style'; end if;
    if a[i] <> b[i] then v_price := v_price + v_one; end if;
  end loop;
  if v_price > 0 then
    begin perform _apply_transaction(v_uid, 'STYLE_PURCHASE', -v_price, 'style:' || gen_random_uuid(), 'vehicle', v.id);
    exception when check_violation then raise exception 'insufficient_funds'; end;
  end if;
  update vehicle_ownership set customization = case when p_style = '///' then customization - 'style' else jsonb_set(customization, '{style}', to_jsonb(p_style)) end where id = v.id;
  return jsonb_build_object('style', p_style, 'paid', v_price, 'coins', (select balance from player_wallets where player_id = v_uid));
end $$;

-- ---------------------------------------------------------------- selling
create function sell_vehicle(p_vehicle uuid) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v vehicle_ownership; d vehicle_definitions; v_block text; v_price bigint;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('vehicle_write', 30, 60);
  select * into v from vehicle_ownership where id = p_vehicle and player_id = v_uid for update;      -- the second of two clicks finds no owner any more
  if not found then raise exception 'vehicle_not_owned'; end if;
  select * into d from vehicle_definitions where id = v.definition_id;
  v_block := _sell_block(v, d); if v_block is not null then raise exception '%', v_block; end if;
  v_price := _sell_price(v, d);
  update profiles set selected_vehicle_id = null where id = v_uid and selected_vehicle_id = v.id;
  update vehicle_ownership set player_id = null, sold_by = v_uid, sold_at = now(), sold_for = v_price where id = v.id;
  if v_price > 0 then perform _apply_transaction(v_uid, 'VEHICLE_SALE', v_price, 'sale:' || v.id, 'vehicle', v.id); end if;
  perform _track(v_uid, 'vehicle_sold', jsonb_build_object('definition_id', d.id));
  return jsonb_build_object('sold_for', v_price, 'coins', (select balance from player_wallets where player_id = v_uid));
end $$;

-- ---------------------------------------------------------------- races
create function start_race(p_event text, p_vehicle uuid) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); e race_events; v vehicle_ownership; d vehicle_definitions; v_hp integer; v_id uuid;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('race', 40, 60);
  select * into e from race_events where id = p_event; if not found then raise exception 'unknown_race'; end if;
  select * into v from vehicle_ownership where id = p_vehicle and player_id = v_uid; if not found then raise exception 'vehicle_not_owned'; end if;
  select * into d from vehicle_definitions where id = v.definition_id;
  v_hp := _vehicle_hp(d, v.engine_stage);
  if d.category not in ('car','van') or not exists (select 1 from race_times where hp = v_hp) then raise exception 'not_a_race_car'; end if;
  delete from race_runs where player_id = v_uid and finished_at is null;                              -- one race at a time: a new one gives up the old one
  insert into race_runs(player_id, event_id, vehicle_id, definition_id, hp, class) values (v_uid, e.id, v.id, d.id, v_hp, _engine_class(v_hp)) returning id into v_id;
  return jsonb_build_object('run_id', v_id, 'event', e.id, 'hp', v_hp, 'class', _engine_class(v_hp), 'server_time', now());
end $$;

create function finish_race(p_run uuid, p_seconds numeric, p_place integer default 1) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); r race_runs; e race_events; v_least numeric; v_place integer := 1; v_day timestamptz := date_trunc('day', now(), 'UTC'); v_full bigint := 0; v_had bigint; v_prize bigint := 0; v_part bigint := 0;
        v_season text; v_best numeric; v_first boolean := false; v_xp integer := 0; v_rank integer; v_secs numeric := round(p_seconds, 2);
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('race', 40, 60);
  perform pg_advisory_xact_lock(hashtextextended('race:' || v_uid::text, 0));                         -- two finishes at once must not both take the day's prize
  select * into r from race_runs where id = p_run and player_id = v_uid for update; if not found then raise exception 'unknown_run'; end if;
  if r.finished_at is not null then raise exception 'race_finished'; end if;
  if now() - r.started_at > make_interval(secs => cfg('race_time_limit_s')::double precision) then raise exception 'race_over'; end if;
  select * into e from race_events where id = r.event_id;
  select best_s into v_least from race_times where hp = r.hp;
  if v_secs is null or v_secs < v_least * 0.996 or extract(epoch from now() - r.started_at) < v_secs then raise exception 'time_not_possible'; end if;       -- faster than the engine, or than the clock on the wall
  if e.kind = 'race' then
    -- A rival can be beaten only if they could still have been behind: their slowest honest time is their engine's best and 0.6 s (reaction and lane changes).
    select 1 + count(*) into v_place from unnest(e.rivals_hp) h join race_times t on t.hp = h where t.best_s + 0.6 < v_secs;
    v_place := least(cardinality(e.rivals_hp) + 1, greatest(v_place, coalesce(p_place, v_place)));
    v_full := case v_place when 1 then e.prize when 2 then e.prize / 2 when 3 then e.prize / 4 else 0 end;
    select coalesce(sum(prize), 0) into v_had from race_runs where player_id = v_uid and event_id = e.id and finished_at >= v_day;
    v_prize := greatest(0, v_full - v_had);                                                            -- a better place later the same day pays the difference
  end if;
  if (select count(*) from race_runs where player_id = v_uid and finished_at >= v_day and taking_part > 0) < cfg('race_paid_a_day') then
    v_part := cfg('race_taking_part')::bigint; v_xp := case when e.kind = 'trial' then 10 when v_place = 1 then 25 when v_place = 2 then 18 when v_place = 3 then 14 else 10 end;
  end if;
  update race_runs set finished_at = now(), seconds = v_secs, place = case when e.kind = 'race' then v_place end, prize = v_prize, taking_part = v_part where id = r.id;
  if v_prize + v_part > 0 then perform _apply_transaction(v_uid, 'RACE_PRIZE', v_prize + v_part, 'race:' || r.id, 'race_run', r.id); end if;
  if v_xp > 0 then update profiles set experience = experience + v_xp, level = greatest(level, level_for_xp(experience + v_xp)) where id = v_uid; end if;
  if e.kind = 'trial' then
    v_season := _race_season(now()); select seconds into v_best from race_records where season = v_season and class = r.class and player_id = v_uid;
    if v_best is null or v_secs < v_best then
      insert into race_records(season, class, player_id, seconds, hp, definition_id) values (v_season, r.class, v_uid, v_secs, r.hp, r.definition_id)
        on conflict (season, class, player_id) do update set seconds = excluded.seconds, hp = excluded.hp, definition_id = excluded.definition_id, driven_at = now();
      v_first := true;
    end if;
    select 1 + count(*) into v_rank from race_records o, race_records m where m.season = v_season and m.class = r.class and m.player_id = v_uid and o.season = m.season and o.class = m.class and (o.seconds, o.driven_at, o.player_id) < (m.seconds, m.driven_at, m.player_id);
  end if;
  perform _track(v_uid, 'race_finished', jsonb_build_object('event', e.id, 'place', v_place, 'class', r.class));
  return jsonb_build_object('place', case when e.kind = 'race' then v_place else 0 end, 'seconds', v_secs, 'prize', v_prize, 'taking_part', v_part, 'xp', v_xp, 'had_today', coalesce(v_had, 0),
    'coins', (select balance from player_wallets where player_id = v_uid), 'record', v_first, 'before', coalesce(v_best, 0), 'rank', coalesce(v_rank, 0), 'class', r.class, 'season', v_season);
end $$;

-- ---------------------------------------------------------------- rankings and seasons
create function get_race_board(p_class text, p_season text default null, p_limit integer default 20, p_offset integer default 0) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v_season text := coalesce(p_season, _race_season(now())); v_lim integer := least(greatest(coalesce(p_limit, 20), 1), 100); v_off integer := greatest(coalesce(p_offset, 0), 0);
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('leaderboard', 60, 60);
  if p_class is null or p_class not in ('city','road','power','sport','super') then raise exception 'unknown_class'; end if;
  if v_season !~ '^\d{4}-\d{2}$' then raise exception 'unknown_season'; end if;
  return (with ranked as (select r.*, row_number() over (order by r.seconds, r.driven_at, r.player_id) as rank from race_records r where r.season = v_season and r.class = p_class)
    select jsonb_build_object('class', p_class, 'season', v_season, 'current', v_season = _race_season(now()), 'total', (select count(*)::int from ranked), 'limit', v_lim, 'offset', v_off,
      'ends_at', (to_date(v_season, 'YYYY-MM') + interval '1 month') at time zone 'UTC',
      'items', coalesce((select jsonb_agg(jsonb_build_object('rank', x.rank, 'player_id', x.player_id, 'display_name', p.display_name, 'username', p.username, 'level', p.level, 'country_code', p.country_code,
                  'seconds', x.seconds, 'hp', x.hp, 'definition_id', x.definition_id) order by x.rank) from (select * from ranked order by rank limit v_lim offset v_off) x join profiles p on p.id = x.player_id), '[]'::jsonb),
      'me', (select jsonb_build_object('rank', x.rank, 'seconds', x.seconds, 'hp', x.hp, 'definition_id', x.definition_id) from ranked x where x.player_id = v_uid), 'server_time', now()));
end $$;

create function _season_coins(p_rank bigint) returns bigint language sql immutable set search_path = public as $$ select case when p_rank = 1 then 10000 when p_rank = 2 then 6000 when p_rank = 3 then 3000 when p_rank <= 10 then 1000 else 0 end::bigint $$;

-- Pays every season prize the caller won and has not had yet (a season that is over cannot change any more, so nobody has to run at midnight).
create function claim_season_prizes() returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); s record; v_items jsonb := '[]'::jsonb; v_sum bigint := 0;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('race', 40, 60);
  for s in select x.season, x.class, x.rank, _season_coins(x.rank) as coins
             from (select r.season, r.class, r.player_id, row_number() over w as rank, count(*) over (partition by r.season, r.class) as n
                     from race_records r where r.season < _race_season(now()) and (r.season, r.class) in (select season, class from race_records where player_id = v_uid)
                   window w as (partition by r.season, r.class order by r.seconds, r.driven_at, r.player_id)) x
            where x.player_id = v_uid and x.n >= cfg('season_min_racers') and _season_coins(x.rank) > 0 order by x.season, x.class loop
    insert into season_prizes(season, class, player_id, rank, coins) values (s.season, s.class, v_uid, s.rank, s.coins) on conflict do nothing;
    if found then
      perform _apply_transaction(v_uid, 'SEASON_PRIZE', s.coins, 'season:' || s.season || ':' || s.class || ':' || v_uid, 'season', null);
      v_items := v_items || jsonb_build_object('season', s.season, 'class', s.class, 'rank', s.rank, 'coins', s.coins); v_sum := v_sum + s.coins;
    end if;
  end loop;
  return jsonb_build_object('items', v_items, 'sum', v_sum, 'coins', (select balance from player_wallets where player_id = v_uid));
end $$;

-- ---------------------------------------------------------------- lock-down (same convention as every migration)
do $$ declare r record;
begin
  for r in select p.oid::regprocedure as sig, p.proname from pg_proc p
            where p.pronamespace = 'public'::regnamespace and p.oid not in (select oid from _fn_before) loop
    execute format('revoke execute on function %s from public, anon, authenticated', r.sig);
    if r.proname in ('get_race_garage','buy_vehicle_engine','buy_vehicle_style','sell_vehicle','start_race','finish_race','get_race_board','claim_season_prizes') then
      execute format('grant execute on function %s to authenticated', r.sig);
    end if;
  end loop;
end $$;
