"""Mutants for the room plan (20261224000001). That migration replaces accept_job, set_my_ready, start_convoy_drive, _convoy_json and list_open_convoys, so the older mutants of those five now break the NEW definitions
(breaking the replaced ones would change nothing), and each new rule gets a mutant of its own."""

MOVED = ["ownership check removed in accept_job", "expiry check removed", "category check removed", "accept_job: bus-run exclusivity removed", "accept_job (6): search_path unpinned",
         "lobby: ready toggled after the start", "lobby: ready check outside a convoy", "lobby: ready flag set for every member", "lobby: start with members not ready", "lobby: start on a closed route",
         "lobby: start not stamped", "lobby: members not told of the start", "lobby: the leader is notified of their own start", "lobby: start not tracked", "spec: connection state ignores the heartbeat window",
         "spec: invited list shows expired invites", "spec: start with members offline",
         "lobby: open list shows private convoys", "lobby: open list tag filter ignored", "lobby: open list search ignores the route", "lobby: open list tag not validated", "lobby: open list lobbies not first", "lobby: open list total ignores the filter", "lobby: full convoys reported joinable", "spec: convoy list ignores the viewer's rank"]


def make_room(old, sub):
    R = lambda a, b="": ("room", lambda t: sub(t, a, b))
    M = {n: ("room", old[n][1]) for n in MOVED}
    # the same protections as before, whose text changed
    M["job_full check removed"] = R(">= v_job.max_participants\n     and not exists", ">= 999\n     and not exists")
    M["lobby: ready without a route"] = R("if p_ready and c.route_code is null and c.place is null then raise exception 'route_required'; end if;")
    M["lobby: start without a route"] = R("if c.route_code is null then raise exception 'route_required'; end if;")
    M["lobby: start ignores member levels"] = R("r.id is not null and m.level < r.unlock_level or ")
    M["lobby: start twice"] = R("if c.phase <> 'lobby' then raise exception 'convoy_driving'; end if;\n  if c.place is null", "if c.place is null")
    # the plan
    M["room: any player plans"] = R("  c := _my_led_convoy();\n  if c.phase <> 'lobby' then raise exception 'convoy_driving'; end if;\n  if p_activity", "  select cv.* into c from convoys cv where disbanded_at is null order by created_at desc limit 1;\n  if c.phase <> 'lobby' then raise exception 'convoy_driving'; end if;\n  if p_activity")
    M["room: plan changed while driving"] = R("if c.phase <> 'lobby' then raise exception 'convoy_driving'; end if;\n  if p_activity", "if p_activity")
    M["room: a race without a race"] = R("(p_activity = 'race') <> (p_race is not null) or ")
    M["room: a job on a drive plan"] = R(" or (p_activity <> 'job' and p_job is not null)")
    M["room: any text as a place"] = R(" check (place ~ '^[a-z0-9][a-z0-9-]{2,39}$')")
    M["room: an expired job can be planned"] = R("if j.status <> 'open' or j.expires_at <= now() then raise exception 'job_unavailable'; end if;\n    v_reason", "v_reason")
    M["room: a job the leader cannot take is planned"] = R("if v_reason is not null then raise exception '%', v_reason; end if;")
    M["room: a new plan keeps the ready flags"] = R("update convoy_members set ready = false where convoy_id = c.id;               -- the ready check is about THIS plan")
    M["room: ready for a job nobody chose"] = R("if p_ready and c.activity = 'job' and c.job_id is null then raise exception 'job_required'; end if;")
    M["room: start without the job"] = R("if c.job_id is null then raise exception 'job_required'; end if;")
    M["room: start with an expired job"] = R("if j.status <> 'open' or j.expires_at <= now() then raise exception 'job_unavailable'; end if;\n    if (select", "if (select")
    M["room: start with a job somebody else has"] = R(">= j.max_participants then raise exception 'job_full'", ">= 999 then raise exception 'job_full'")
    M["room: start ignores the job's level"] = R(" or j.id is not null and m.level < j.min_level")
    M["room: start with a member on another job"] = R("raise exception 'member_busy'", "null")
    M["room: start with a member without the truck"] = R("raise exception 'member_no_vehicle'", "null")
    M["room: everybody may take a full job"] = R("where m.player_id = v_uid and c.disbanded_at is null and c.phase = 'driving'", "where c.disbanded_at is null and c.phase = 'driving'")
    M["room: a member may take any full job"] = R(" and c.job_id = p_job) then", ") then")
    M["room: the shared job before the start"] = R(" and c.phase = 'driving' and c.activity", " and c.activity")
    M["room: the list does not say what a convoy does"] = R("'activity', c.activity, 'place', c.place, 'race', c.race_code, 'cargo',", "'cargo',")
    M["room: the list tells the cargo of another job"] = R("where j.id = c.job_id) end,", "where j.id <> c.job_id limit 1) end,")
    M["room: set_room_plan to anon"] = ("room", lambda t: t + "\ngrant execute on function set_room_plan(text, text, uuid, text) to anon;\n")
    return M
