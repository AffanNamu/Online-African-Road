\set ON_ERROR_STOP on
-- Friends write to each other (migration 20270101000001_friend_messages.sql).
create temp table fx(k text primary key, v text);
insert into fx select k, testkit.make_user(n)::text from (values ('A','FmA'),('B','FmB'),('S','FmS')) t(k, n);
create function pg_temp.u(k text) returns uuid language sql as $$ select v::uuid from fx where fx.k = $1 $$;
create function pg_temp.j(k text, p_sql text) returns jsonb language sql as $$ select testkit.as_user(pg_temp.u(k), p_sql)::jsonb $$;
create function pg_temp.refused(k text, p_sql text, p_msg text) returns void language sql as $$ select testkit.expect_error('authenticated', pg_temp.u(k), p_sql, p_msg) $$;
create function pg_temp.write(k text, t text, b text) returns jsonb language sql as $$ select pg_temp.j(k, format('select send_friend_message(%L, %L)::text', pg_temp.u(t), b)) $$;
create function pg_temp.lines(k text, t text, a bigint default 0) returns jsonb language sql as $$ select pg_temp.j(k, format('select list_friend_messages(%L, %s)::text', pg_temp.u(t), a))->'items' $$;
create function pg_temp.fresh() returns void language sql as $$ delete from api_rate_limits $$;
insert into friendships(requester_id, addressee_id, status, responded_at) values (pg_temp.u('A'), pg_temp.u('B'), 'accepted', now());
insert into friendships(requester_id, addressee_id, status) values (pg_temp.u('S'), pg_temp.u('A'), 'pending');

do $$ declare j jsonb; n integer; r bigint;
begin
  -- strangers, a request that nobody has answered, and oneself: no
  perform pg_temp.refused('S', format('select send_friend_message(%L, ''hi'')', pg_temp.u('A')), 'not_friends'); perform pg_temp.refused('S', format('select send_friend_message(%L, ''hi'')', pg_temp.u('B')), 'not_friends');
  perform pg_temp.refused('A', format('select send_friend_message(%L, ''hi'')', pg_temp.u('A')), 'not_friends'); perform pg_temp.refused('A', 'select send_friend_message(null, ''hi'')', 'not_friends'); perform pg_temp.refused('S', format('select list_friend_messages(%L)', pg_temp.u('A')), 'not_friends');
  perform testkit.expect_error('anon', null, format('select send_friend_message(%L, ''hi'')', pg_temp.u('A')), 'permission denied');
  -- friends: written, cleaned, counted, one bell for the unread ones, read
  perform pg_temp.write('A', 'B', E'  Meet me <b>in</b>\n Kano  '); perform pg_temp.write('A', 'B', 'At 8'); 
  if (select body from friend_messages order by id limit 1) <> 'Meet me bin/b  Kano' then raise exception 'not cleaned: %', (select body from friend_messages order by id limit 1); end if;
  j := pg_temp.j('B', 'select list_friend_chats()::text')->'items'; if jsonb_array_length(j) <> 1 or (j->0->>'unread')::int <> 2 or (j->0->>'player_id')::uuid <> pg_temp.u('A') then raise exception 'unread: %', j; end if;
  select count(*) into n from notifications where player_id = pg_temp.u('B') and metadata ? 'chat'; if n <> 1 then raise exception 'the bell rang % times', n; end if;
  if (select message from notifications where player_id = pg_temp.u('B') and metadata ? 'chat') like '%Kano%' then raise exception 'the bell tells what was written'; end if;
  j := pg_temp.lines('B', 'A'); if jsonb_array_length(j) <> 2 or (j->0->>'mine')::boolean or j->1->>'body' <> 'At 8' then raise exception 'lines: %', j; end if;
  if jsonb_array_length(pg_temp.j('B', 'select list_friend_chats()::text')->'items') <> 0 then raise exception 'still unread'; end if;
  j := pg_temp.j('A', format('select list_friend_messages(%L)::text', pg_temp.u('B'))); if (j->>'read_to')::bigint <> (j->'items'->1->>'id')::bigint then raise exception 'the writer does not see that it was read: %', j; end if; j := j->'items'; if not (j->0->>'mine')::boolean then raise exception 'mine: %', j; end if;
  perform pg_temp.write('A', 'B', 'Again'); select count(*) into n from notifications where player_id = pg_temp.u('B') and metadata ? 'chat'; if n <> 2 then raise exception 'a new batch rings again: %', n; end if;
  j := pg_temp.lines('B', 'A', (j->1->>'id')::bigint); if jsonb_array_length(j) <> 1 or j->0->>'body' <> 'Again' then raise exception 'after: %', j; end if;
  -- too long, empty, too fast
  perform pg_temp.refused('A', format('select send_friend_message(%L, repeat(''x'', 301))', pg_temp.u('B')), 'invalid_message'); perform pg_temp.refused('A', format('select send_friend_message(%L, '' <> '')', pg_temp.u('B')), 'invalid_message'); perform pg_temp.fresh();
  for i in 1..20 loop perform pg_temp.write('B', 'A', 'n' || i); end loop; perform pg_temp.refused('B', format('select send_friend_message(%L, ''one more'')', pg_temp.u('A')), 'rate_limited');
  -- only the last 200 lines of a pair stay
  insert into friend_messages(sender_id, receiver_id, body) select pg_temp.u('A'), pg_temp.u('B'), 'old' from generate_series(1, 230); perform pg_temp.fresh(); perform pg_temp.write('A', 'B', 'last'); select count(*) into n from friend_messages; if n <> 200 then raise exception '% lines kept', n; end if;
  if jsonb_array_length(pg_temp.j('B', format('select list_friend_messages(%L, 0, 9999)::text', pg_temp.u('A')))->'items') <> 100 then raise exception 'more than 100 at once'; end if;
  -- reporting
  select max(id) into r from friend_messages; perform pg_temp.refused('A', format('select report_friend_message(%s, ''abuse'')', r), 'cannot_report_self'); perform pg_temp.refused('S', format('select report_friend_message(%s, ''abuse'')', r), 'message_not_found'); perform pg_temp.refused('B', format('select report_friend_message(%s, ''rude'')', r), 'invalid_reason');
  perform pg_temp.j('B', format('select report_friend_message(%s, ''abuse'')::text', r)); perform pg_temp.refused('B', format('select report_friend_message(%s, ''abuse'')', r), 'already_reported');
  if exists (select 1 from jsonb_array_elements(pg_temp.lines('B', 'A')) x where (x->>'id')::bigint = r) then raise exception 'a reported line is still shown'; end if; delete from friend_messages where id = r; if (select body from friend_message_reports) <> 'last' then raise exception 'the report lost the text'; end if;
  -- blocked, and no friend any more
  perform pg_temp.fresh(); insert into player_blocks(blocker_id, blocked_id) values (pg_temp.u('B'), pg_temp.u('A')); perform pg_temp.refused('A', format('select send_friend_message(%L, ''hi'')', pg_temp.u('B')), 'not_friends'); delete from player_blocks;
  perform pg_temp.write('A', 'B', 'bye'); delete from friendships where status = 'accepted'; perform pg_temp.refused('B', format('select list_friend_messages(%L)', pg_temp.u('A')), 'not_friends'); if jsonb_array_length(pg_temp.j('B', 'select list_friend_chats()::text')->'items') <> 0 then raise exception 'somebody removed is still listed'; end if;
  -- nobody reads the tables themselves
  perform pg_temp.refused('A', 'select count(*) from friend_messages', 'permission denied'); perform pg_temp.refused('A', 'select count(*) from friend_message_reports', 'permission denied');
end $$;
select 'friend messages: ok';
