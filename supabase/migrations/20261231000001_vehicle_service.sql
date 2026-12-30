-- Vehicle service: tyres, brakes and engine oil wear with the distance the server itself has counted (vehicle_ownership.odometer_km).
--   * nothing new is reported by the client: a part's wear is only (odometer - odometer at its last service) / its life, so it cannot be faked and no other function has to change
--   * a vehicle that exists today starts with new parts; a vehicle bought later starts at 0 km, so with new parts too
--   * service_vehicle does one part ('oil', 'brakes', 'tyres') or every part that is worn ('all'), for coins, in one transaction; the price of a part grows with the vehicle's weight
--   * lives and prices are in game_config; the game uses the same lives (tests/NetCore.Tests/VehicleWearTests.cs fails when they differ)
--   * list_my_vehicles and get_vehicle_service_quote answer the wear and the prices as well; everything they answered before stays
create temp table _fn_before as select oid from pg_proc where pronamespace = 'public'::regnamespace;

alter table vehicle_ownership
  add column oil_at_km    numeric not null default 0 check (oil_at_km >= 0),
  add column brakes_at_km numeric not null default 0 check (brakes_at_km >= 0),
  add column tyres_at_km  numeric not null default 0 check (tyres_at_km >= 0);
update vehicle_ownership set oil_at_km = odometer_km, brakes_at_km = odometer_km, tyres_at_km = odometer_km where odometer_km > 0;

insert into game_config(key, value, note) values
  ('wear_oil_km',      250, 'km until the engine oil is worn out'),
  ('wear_brakes_km',   400, 'km until the brake pads are worn out'),
  ('wear_tyres_km',    600, 'km until the tyres are worn out'),
  ('service_oil',      120, 'coins for oil and filter, vehicle of 0 kg; the price grows with the weight'),
  ('service_brakes',   200, 'coins for brake pads, vehicle of 0 kg'),
  ('service_tyres',    320, 'coins for a set of tyres, vehicle of 0 kg'),
  ('service_heavy_kg', 5000, 'every this many kg add the base price of a part once more'),
  ('service_from_pct', 5, 'a part with less wear than this is as good as new and is not changed')
on conflict (key) do nothing;

-- one place that knows the wear of a vehicle's parts and what each costs
create function _vehicle_parts(v vehicle_ownership) returns table(part text, wear_pct numeric, price bigint)
language sql stable security definer set search_path = public as $$
  select p.part, round(least(100, greatest(0, v.odometer_km - p.at_km) / cfg('wear_' || p.part || '_km') * 100), 1),
         ceil(cfg('service_' || p.part) * (1 + coalesce(d.weight_kg, (d.stats->>'massKg')::numeric, 0) / cfg('service_heavy_kg')))::bigint
    from (values ('oil', v.oil_at_km), ('brakes', v.brakes_at_km), ('tyres', v.tyres_at_km)) p(part, at_km)
    join vehicle_definitions d on d.id = v.definition_id $$;

create function _vehicle_wear_json(v vehicle_ownership) returns jsonb
language sql stable security definer set search_path = public as $$
  select jsonb_build_object('wear_known', true) || jsonb_object_agg(part || '_wear_pct', wear_pct) from _vehicle_parts(v) $$;

create or replace function _vehicle_json(v vehicle_ownership, d vehicle_definitions, p_selected uuid) returns jsonb
language plpgsql stable security definer set search_path = public as $$
begin
  return jsonb_build_object(
    'id', v.id, 'definition_id', d.id, 'name', coalesce(v.nickname, d.name), 'model', d.name, 'nickname', v.nickname,
    'category', d.category, 'status', _vehicle_status(v, d), 'selected', v.id = p_selected,
    'condition_pct', round(100 - v.damage_pct, 1), 'damage_pct', v.damage_pct,
    'fuel_l', v.fuel_l, 'fuel_capacity_l', d.fuel_capacity_l,
    'fuel_pct', round(case when d.fuel_capacity_l > 0 then v.fuel_l / d.fuel_capacity_l * 100 else 0 end, 1),
    'mileage_km', round(v.odometer_km, 1), 'top_speed_kmh', d.max_speed_kmh,
    'cargo_capacity_kg', d.cargo_capacity_kg, 'passenger_capacity', d.passenger_capacity,
    'customization', v.customization, 'acquired_at', v.acquired_at) || _vehicle_wear_json(v);
end $$;

create or replace function get_vehicle_service_quote(p_vehicle uuid) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v_veh vehicle_ownership; v_cap numeric; v_price numeric := cfg('fuel_price_per_l')::numeric; v_bal bigint;
        v_repair bigint; v_missing numeric; v_refuel bigint; v_parts jsonb; v_service bigint;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('vehicle_read', 120, 60);
  select * into v_veh from vehicle_ownership where id = p_vehicle and player_id = v_uid;
  if not found then raise exception 'vehicle_not_owned'; end if;
  select fuel_capacity_l into v_cap from vehicle_definitions where id = v_veh.definition_id;
  select coalesce(balance, 0) into v_bal from player_wallets where player_id = v_uid; v_bal := coalesce(v_bal, 0);
  v_repair := case when v_veh.damage_pct > 0 then ceil(v_veh.damage_pct * 10) else 0 end;             -- the formula repair_vehicle charges
  v_missing := greatest(v_cap - v_veh.fuel_l, 0); v_refuel := case when v_missing > 0 then ceil(v_missing * v_price) else 0 end;   -- the price buy_fuel charges
  select jsonb_object_agg(part || '_cost', price), coalesce(sum(price) filter (where wear_pct >= cfg('service_from_pct')), 0) into v_parts, v_service from _vehicle_parts(v_veh);
  return jsonb_build_object('vehicle_id', p_vehicle, 'condition_pct', round(100 - v_veh.damage_pct, 1), 'damage_pct', v_veh.damage_pct,
    'fuel_l', v_veh.fuel_l, 'fuel_capacity_l', v_cap, 'fuel_price_per_l', v_price, 'balance', v_bal,
    'repair_needed', v_veh.damage_pct > 0, 'repair_cost', v_repair, 'can_repair', v_veh.damage_pct > 0 and v_bal >= v_repair,
    'refuel_liters', v_missing, 'refuel_cost', v_refuel, 'can_refuel', v_missing > 0 and v_bal >= v_refuel, 'server_time', now(),
    'service_needed', v_service > 0, 'service_cost', v_service, 'can_service', v_service > 0 and v_bal >= v_service) || _vehicle_wear_json(v_veh) || v_parts;
end $$;

create function service_vehicle(p_vehicle uuid, p_part text default 'all') returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v_veh vehicle_ownership; v_cost bigint; v_done text[];
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  if p_part is null or p_part not in ('oil', 'brakes', 'tyres', 'all') then raise exception 'invalid_part'; end if;
  perform _rate_limit('vehicle_write', 30, 60);
  select * into v_veh from vehicle_ownership where id = p_vehicle and player_id = v_uid for update;
  if not found then raise exception 'vehicle_not_owned'; end if;
  select coalesce(sum(price), 0), array_agg(part) into v_cost, v_done from _vehicle_parts(v_veh) where p_part in (part, 'all') and wear_pct >= cfg('service_from_pct');
  if v_done is null then raise exception 'nothing_to_service'; end if;
  begin
    perform _apply_transaction(v_uid, 'REPAIR', -v_cost, 'service:' || gen_random_uuid(), 'vehicle', p_vehicle);
  exception when check_violation then raise exception 'insufficient_funds';
  end;
  update vehicle_ownership set oil_at_km    = case when 'oil'    = any(v_done) then odometer_km else oil_at_km end,
                               brakes_at_km = case when 'brakes' = any(v_done) then odometer_km else brakes_at_km end,
                               tyres_at_km  = case when 'tyres'  = any(v_done) then odometer_km else tyres_at_km end
   where id = p_vehicle returning * into v_veh;
  return jsonb_build_object('cost', v_cost, 'balance', (select balance from player_wallets where player_id = v_uid)) || _vehicle_wear_json(v_veh);
end $$;

-- ---------------------------------------------------------------- lock-down (same convention as every migration)
do $$ declare r record;
begin
  for r in select p.oid::regprocedure as sig, p.proname from pg_proc p where p.pronamespace = 'public'::regnamespace and p.oid not in (select oid from _fn_before) loop
    execute format('revoke execute on function %s from public, anon, authenticated', r.sig);
    if r.proname = 'service_vehicle' then execute format('grant execute on function %s to authenticated', r.sig); end if;
  end loop;
end $$;
drop table _fn_before;
