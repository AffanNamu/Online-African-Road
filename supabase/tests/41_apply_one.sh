#!/usr/bin/env bash
# supabase/apply_one.sh on the state the live database is in (the 23 migrations of 2026-10-13): the room plan alone goes in, nothing else; the rest can follow later in any order.
set -euo pipefail
cd "$(dirname "$0")/.."; SRC="$PWD"; DB="aro_one_$$"; TMP="$(mktemp -d)"; M=20261224000001_room_plan.sql
export PGHOST="${PGHOST:-localhost}" PGUSER="${PGUSER:-postgres}" PGPASSWORD="${PGPASSWORD:-postgres}"; URL="postgresql://$PGUSER:$PGPASSWORD@$PGHOST/$DB"
trap 'rm -rf "$TMP"; psql -q -d postgres -c "drop database if exists $DB" >/dev/null 2>&1' EXIT
q() { psql -X -q -At -v ON_ERROR_STOP=1 -d "$DB" "$@"; }; fail() { echo "APPLY-ONE TEST FAILED: $*"; exit 1; }
psql -q -d postgres -c "create database $DB" >/dev/null; q -f tests/00_auth_stub.sql >/dev/null
DATABASE_URL="$URL" bash apply_one.sh "$M" >/dev/null 2>&1 && fail "ran on a database that is not ours"
mkdir -p "$TMP/old/migrations"; cp seed*.sql api_surface.txt apply.sh "$TMP/old/"; for f in migrations/202610{09,10,11,12}*.sql; do cp "$f" "$TMP/old/migrations/"; done
sed '/bans and suspensions must be enforced/,/^  end if;$/d' verify_live.sql > "$TMP/old/verify_live.sql"; DATABASE_URL="$URL" bash "$TMP/old/apply.sh" >/dev/null 2>&1
[ "$(q -c 'select count(*) from _aro_migrations')" = 23 ] || fail "expected the 23 migrations of October"
q -f tests/01_testkit.sql >/dev/null; q -c "select testkit.make_user('Lead')" >/dev/null
waits=$(DATABASE_URL="$URL" bash apply_one.sh --list | grep -c '^waits'); [ "$waits" = "$(( $(ls migrations/*.sql | wc -l) - 23 ))" ] || fail "$waits wait"
DATABASE_URL="$URL" bash apply_one.sh 'nothing.sql' >/dev/null 2>&1 && fail "took an unknown name"
# a change that breaks a rule leaves no trace
cp -r "$SRC" "$TMP/bad"; echo "grant insert on convoys to authenticated;" >> "$TMP/bad/migrations/$M"; DATABASE_URL="$URL" bash "$TMP/bad/apply_one.sh" "$M" >/dev/null 2>&1 && fail "a client could write a table"
[ "$(q -c "select to_regprocedure('set_room_plan(text,text,uuid,text)') is null and not exists (select 1 from _aro_migrations where name = '$M')")" = t ] || fail "the refused change left something behind"
out=$(DATABASE_URL="$URL" bash apply_one.sh "$M" 2>/dev/null); grep -q '^rows   as before' <<<"$out" && grep -q '^DONE' <<<"$out" || fail "$out"
[ "$(q -c 'select count(*) from _aro_migrations')" = 24 ] || fail "more than one was applied"
[ "$(q -c "select to_regclass('admin_users') is null")" = t ] || fail "another change came along"
q -f tests/41_convoy_lobby.sql >/dev/null 2>&1 || fail "the convoy lobby no longer works"; q -f tests/55_room_plan.sql >/dev/null 2>&1 || fail "the room plan does not work"
DATABASE_URL="$URL" bash apply_one.sh "$M" | grep -q '^skip' || fail "applied twice"
# the races and the garage on the 24 live ones, without the five that still wait: a player who has a lorry and coins keeps both
R1=20261228000001_ledger_race_kinds.sql; R2=20261228000002_races_and_garage.sql; before=$(q -c "select md5(string_agg(t, ',' order by t)) from (select id::text || player_id || definition_id || fuel_l || damage_pct || odometer_km as t from vehicle_ownership union all select player_id::text || balance from player_wallets union all select id::text || amount || kind::text from transactions) x")
for R in $R1 $R2; do out=$(DATABASE_URL="$URL" bash apply_one.sh "$R" 2>&1); grep -q '^rows   as before' <<<"$out" && grep -q '^DONE' <<<"$out" || fail "$R: $out"; done
[ "$(q -c "select md5(string_agg(t, ',' order by t)) from (select id::text || player_id || definition_id || fuel_l || damage_pct || odometer_km as t from vehicle_ownership union all select player_id::text || balance from player_wallets union all select id::text || amount || kind::text from transactions) x")" = "$before" ] || fail "the garage touched what a player had"
q -f tests/56_races_and_garage.sql >/tmp/r56.$$ 2>&1 || fail "the races and the garage do not work there: $(tail -3 /tmp/r56.$$)"; rm -f /tmp/r56.$$
DATABASE_URL="$URL" bash apply.sh >/dev/null 2>&1 || fail "the others cannot follow"; [ "$(q -c 'select count(*) from _aro_migrations')" = "$(ls migrations/*.sql | wc -l)" ] || fail "not all followed"
echo "APPLY-ONE TEST PASSED: the room plan alone on the 23 live migrations, a bad change leaves no trace, the races and the garage on top of it, the others follow later"
