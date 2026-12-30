"""Mutants for the vehicle service (20261231000001): every rule broken once; the tests must notice."""


def make_service(sub):
    S = lambda a, b="": ("service", lambda t: sub(t, a, b))
    M = {}
    M["service: somebody else's vehicle"] = S("where id = p_vehicle and player_id = v_uid for update;", "where id = p_vehicle for update;")
    M["service: the quote of somebody else's vehicle"] = S("where id = p_vehicle and player_id = v_uid;", "where id = p_vehicle;")
    M["service: for nothing"] = S("'REPAIR', -v_cost, 'service:'", "'REPAIR', 0, 'service:'")
    M["service: any part name"] = S("if p_part is null or p_part not in ('oil', 'brakes', 'tyres', 'all') then raise exception 'invalid_part'; end if;")
    M["service: a new part is paid again"] = S("where p_part in (part, 'all') and wear_pct >= cfg('service_from_pct')", "where p_part in (part, 'all')")
    M["service: one part paid, all new"] = S("case when 'brakes' = any(v_done) then", "case when true then")
    M["service: paid and not done"] = S("case when 'oil'    = any(v_done) then odometer_km else oil_at_km end", "oil_at_km")
    M["service: more than worn out"] = S("least(100, greatest(0, v.odometer_km - p.at_km) / cfg('wear_' || p.part || '_km') * 100)", "greatest(0, v.odometer_km - p.at_km) / cfg('wear_' || p.part || '_km') * 100")
    M["service: a lorry pays like a moped"] = S(" * (1 + coalesce(d.weight_kg, (d.stats->>'massKg')::numeric, 0) / cfg('service_heavy_kg'))")
    M["service: always affordable in the quote"] = S("v_service > 0 and v_bal >= v_service", "v_service > 0")
    M["service: the raw error of an empty wallet"] = S("exception when check_violation then raise exception 'insufficient_funds';", "exception when division_by_zero then null;")
    M["service: to anon"] = ("service", lambda t: t + "\ngrant execute on function service_vehicle(uuid, text) to anon;\n")
    M["service: the parts function open to clients"] = ("service", lambda t: t + "\ngrant execute on function _vehicle_parts(vehicle_ownership) to authenticated;\n")
    M["service: vehicles of today start worn (40_upgrade.sh catches it, this suite starts empty: expected to SURVIVE)"] = S("update vehicle_ownership set oil_at_km = odometer_km, brakes_at_km = odometer_km, tyres_at_km = odometer_km where odometer_km > 0;")
    return M
