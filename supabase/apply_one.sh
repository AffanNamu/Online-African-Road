#!/usr/bin/env bash
# Adds ONE named migration to the database in $DATABASE_URL and nothing else: no other pending migration, no seed, no jobs. For a change the owner has said yes to while others still wait for theirs.
# Usage: supabase/apply_one.sh --list                    what is applied and what waits (reads only)
#        supabase/apply_one.sh <file name in migrations>  adds it, all or nothing, and checks it
set -euo pipefail
: "${DATABASE_URL:?set DATABASE_URL (Supabase connection string, never commit it)}"
cd "$(dirname "$0")"
q() { psql "$DATABASE_URL" -X -q -v ON_ERROR_STOP=1 "$@"; }
[ "$(q -At -c "select to_regclass('public._aro_migrations') is not null")" = "t" ] || { echo "REFUSING TO RUN: this database was not made by supabase/apply.sh."; exit 1; }
has() { [ "$(q -At -c "select exists (select 1 from public._aro_migrations where name = '$1')")" = "t" ]; }

if [ "${1:-}" = "--list" ]; then
  for f in migrations/*.sql; do n=$(basename "$f"); if has "$n"; then echo "applied  $n"; else echo "waits    $n"; fi; done; exit 0
fi

n="${1:?name one file of supabase/migrations, or --list}"
[[ "$n" =~ ^[0-9]{14}_[a-z0-9_]+\.sql$ ]] && [ -f "migrations/$n" ] || { echo "No such migration: $n"; exit 1; }
if has "$n"; then echo "skip   $n (already applied)"; exit 0; fi
# Counted before and after: a change of the schema must not lose a row.
count() { q -At -c "select concat_ws(' ', (select count(*) from profiles), (select count(*) from player_wallets), (select coalesce(sum(balance), 0) from player_wallets), (select count(*) from vehicle_ownership), (select count(*) from job_assignments), (select count(*) from convoys), (select count(*) from convoy_members))"; }
check() { cat <<'SQL'
do $$ declare bad text; begin
  select string_agg(c.relname, ',') into bad from pg_class c join pg_namespace s on s.oid = c.relnamespace where s.nspname = 'public' and c.relkind = 'r' and not c.relrowsecurity;
  if bad is not null then raise exception 'RLS disabled on: %', bad; end if;
  select string_agg(distinct table_name, ',') into bad from information_schema.role_table_grants where table_schema = 'public' and (grantee = 'anon' or grantee = 'authenticated' and privilege_type in ('INSERT','UPDATE','DELETE','TRUNCATE'));
  if bad is not null then raise exception 'clients can write or anon can read: %', bad; end if;
  select string_agg(p.oid::regprocedure::text, ', ') into bad from pg_proc p join pg_namespace s on s.oid = p.pronamespace
   where s.nspname = 'public' and has_function_privilege('authenticated', p.oid, 'execute') and p.proname <> all (string_to_array(trim(current_setting('aro.api')), ' '));
  if bad is not null then raise exception 'unexpected client-executable functions: %', bad; end if;
  select string_agg(p.proname, ',') into bad from pg_proc p join pg_namespace s on s.oid = p.pronamespace where s.nspname = 'public' and p.prosecdef and not coalesce(p.proconfig::text like '%search_path=public%', false);
  if bad is not null then raise exception 'SECURITY DEFINER without pinned search_path: %', bad; end if;
end $$;
SQL
}
api=$(grep -v '^#' api_surface.txt | tr '\n' ' ')
echo "apply  $n (alone)"
# one transaction: the change, its entry in the list and the checks. If any of them fails, the database stays as it was.
before=$(count)
{ echo "begin; set local lock_timeout = '10s';"; cat "migrations/$n"; echo; echo "insert into public._aro_migrations(name) values ('$n'); select set_config('aro.api', '$api', true) is not null as ok \\gset"; check; echo "commit;"; } | q -f -
[ "$before" = "$(count)" ] && echo "rows   as before" || echo "rows   changed while this ran (players are online): before [$before], after [$(count)]"
has "$n" && echo "DONE   $n is applied; every other waiting migration still waits"
