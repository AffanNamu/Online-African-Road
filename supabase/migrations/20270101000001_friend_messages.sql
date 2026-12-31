-- Friends write to each other (the Message button of the Friends page, docs/PLACEHOLDERS.md P-69).
--   Only friends, never a stranger: who removes or blocks a friend is not written to any more. Plain text, 300 characters, the last 200 lines of each pair are kept.
--   A line can be reported: whoever reports it does not see it any more, and the report keeps the text for whoever looks into it (the admin site's part comes with it later).
--   The bell rings once for the unread lines of a friend, not once for every line.
-- Nothing that exists is changed: two new tables and four new functions.
create temp table _fn_before as select oid from pg_proc where pronamespace = 'public'::regnamespace;

create table friend_messages (
  id          bigint generated always as identity primary key,
  sender_id   uuid not null references profiles(id) on delete cascade,
  receiver_id uuid not null references profiles(id) on delete cascade,
  body        text not null check (char_length(body) between 1 and 300),
  created_at  timestamptz not null default now(),
  read_at     timestamptz,
  check (sender_id <> receiver_id)
);
create index friend_messages_pair_idx on friend_messages (least(sender_id, receiver_id), greatest(sender_id, receiver_id), id);
create index friend_messages_unread_idx on friend_messages (receiver_id, sender_id) where read_at is null;
alter table friend_messages enable row level security;
revoke all on friend_messages from anon, authenticated;

create table friend_message_reports (
  id          bigint generated always as identity primary key,
  message_id  bigint references friend_messages(id) on delete set null,       -- the line may be tidied away; the report stays
  reporter_id uuid not null references profiles(id) on delete cascade,
  sender_id   uuid not null references profiles(id) on delete cascade,
  body        text not null,
  reason      text not null check (reason in ('spam','abuse','harassment','other')),
  created_at  timestamptz not null default now(),
  unique (message_id, reporter_id)
);
create index friend_message_reports_sender_idx on friend_message_reports (sender_id, created_at desc);
alter table friend_message_reports enable row level security;
revoke all on friend_message_reports from anon, authenticated;

create function send_friend_message(p_player uuid, p_body text) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v_body text; v_id bigint; v_at timestamptz; v_first boolean; v_name text;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('friend_chat', 20, 30);
  if p_player is null or _friend_status(v_uid, p_player) <> 'friends' then raise exception 'not_friends'; end if;
  if exists (select 1 from player_blocks where (blocker_id = v_uid and blocked_id = p_player) or (blocker_id = p_player and blocked_id = v_uid)) then raise exception 'not_friends'; end if;
  v_body := trim(regexp_replace(regexp_replace(coalesce(p_body, ''), '[\x01-\x1f\x7f]+', ' ', 'g'), '[<>]', '', 'g'));
  if char_length(v_body) < 1 or char_length(v_body) > 300 then raise exception 'invalid_message'; end if;
  v_first := not exists (select 1 from friend_messages where receiver_id = p_player and sender_id = v_uid and read_at is null);
  insert into friend_messages(sender_id, receiver_id, body) values (v_uid, p_player, v_body) returning id, created_at into v_id, v_at;
  delete from friend_messages where id in (
    select id from friend_messages where least(sender_id, receiver_id) = least(v_uid, p_player) and greatest(sender_id, receiver_id) = greatest(v_uid, p_player) order by id desc offset 200);
  if v_first then
    select display_name into v_name from profiles where id = v_uid;
    perform _notify(p_player, 'friend_event', 'Message from ' || v_name, v_name || ' has written to you.', jsonb_build_object('from_player_id', v_uid, 'chat', true), 'fmsg:' || v_id);
  end if;
  return jsonb_build_object('id', v_id, 'created_at', v_at);
end $$;

-- The lines with one friend, oldest first; reading them marks the friend's lines as read; read_to: the friend has read the caller's lines up to this one. p_after = 0: the newest ones.
create function list_friend_messages(p_player uuid, p_after bigint default 0, p_limit integer default 50) returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); v_items jsonb;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('friend_chat_read', 120, 60);
  if p_player is null or _friend_status(v_uid, p_player) <> 'friends' then raise exception 'not_friends'; end if;
  select coalesce(jsonb_agg(jsonb_build_object('id', x.id, 'mine', x.sender_id = v_uid, 'body', x.body, 'created_at', x.created_at) order by x.id), '[]'::jsonb) into v_items
    from (select * from friend_messages m
           where least(m.sender_id, m.receiver_id) = least(v_uid, p_player) and greatest(m.sender_id, m.receiver_id) = greatest(v_uid, p_player) and m.id > greatest(coalesce(p_after, 0), 0)
             and not exists (select 1 from friend_message_reports r where r.message_id = m.id and r.reporter_id = v_uid)
           order by case when coalesce(p_after, 0) <= 0 then -m.id else m.id end limit least(greatest(coalesce(p_limit, 50), 1), 100)) x;
  update friend_messages set read_at = now() where receiver_id = v_uid and sender_id = p_player and read_at is null;
  return jsonb_build_object('items', v_items, 'read_to', coalesce((select max(id) from friend_messages where sender_id = v_uid and receiver_id = p_player and read_at is not null), 0), 'server_time', now());
end $$;

-- How many unread lines from each friend (friends only: somebody removed is not listed).
create function list_friend_chats() returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid();
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('friend_chat_read', 120, 60);
  return jsonb_build_object('items', coalesce((
      select jsonb_agg(jsonb_build_object('player_id', x.sender_id, 'unread', x.n) order by x.last desc)
        from (select sender_id, count(*)::int as n, max(id) as last from friend_messages where receiver_id = v_uid and read_at is null group by sender_id) x
       where _friend_status(v_uid, x.sender_id) = 'friends'), '[]'::jsonb), 'server_time', now());
end $$;

create function report_friend_message(p_message bigint, p_reason text default 'other') returns jsonb
language plpgsql security definer set search_path = public as $$
declare v_uid uuid := auth.uid(); m friend_messages;
begin
  if v_uid is null then raise exception 'not_authenticated'; end if;
  perform _rate_limit('chat_report', 10, 3600);
  if p_reason is null or p_reason not in ('spam','abuse','harassment','other') then raise exception 'invalid_reason'; end if;
  select * into m from friend_messages where id = p_message and v_uid in (sender_id, receiver_id);
  if not found then raise exception 'message_not_found'; end if;
  if m.sender_id = v_uid then raise exception 'cannot_report_self'; end if;
  begin insert into friend_message_reports(message_id, reporter_id, sender_id, body, reason) values (m.id, v_uid, m.sender_id, m.body, p_reason);
  exception when unique_violation then raise exception 'already_reported'; end;
  return jsonb_build_object('status', 'received');
end $$;

-- ---------------------------------------------------------------- lock-down (same convention as every migration)
do $$ declare r record;
begin
  for r in select p.oid::regprocedure as sig, p.proname from pg_proc p
            where p.pronamespace = 'public'::regnamespace and p.oid not in (select oid from _fn_before) loop
    execute format('revoke execute on function %s from public, anon, authenticated', r.sig);
    if r.proname in ('send_friend_message','list_friend_messages','list_friend_chats','report_friend_message') then execute format('grant execute on function %s to authenticated', r.sig); end if;
  end loop;
end $$;
