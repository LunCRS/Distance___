-- Run as the project owner in Supabase SQL Editor. No locations or diary data.
begin;
create schema if not exists distance_private;
revoke all on schema distance_private from public, anon, authenticated;
create table if not exists distance_private.invites(
 owner_id uuid primary key references auth.users(id) on delete cascade,
 code text unique not null,
 expires_at timestamptz not null
);
create table if not exists distance_private.links(
 a uuid references auth.users(id) on delete cascade,
 b uuid references auth.users(id) on delete cascade,
 primary key(a,b), check(a<b)
);
alter table distance_private.invites enable row level security;
alter table distance_private.links enable row level security;
revoke all on distance_private.invites,distance_private.links from public,anon,authenticated;

create or replace function public.distance_link(action text, ticket text default '')
returns jsonb language plpgsql security definer set search_path = ''
as $$
declare
 me uuid := auth.uid();
 peer uuid;
 pin text;
 n integer;
 remaining integer;
begin
 if me is null then raise exception 'authentication required'; end if;
 if action='issue' then
   pin:=upper(left(replace(gen_random_uuid()::text,'-',''),12));
   insert into distance_private.invites values(me,pin,now()+interval '10 minutes')
   on conflict(owner_id) do update set code=excluded.code,expires_at=excluded.expires_at;
 elsif action='accept' then
   delete from distance_private.invites
   where code=upper(trim(ticket)) and owner_id<>me and expires_at>now()
   returning owner_id into peer;
   if peer is null then return jsonb_build_object('status','invalid'); end if;
   insert into distance_private.links values(least(me,peer),greatest(me,peer))
   on conflict do nothing;
 elsif action='cancel' then
   delete from distance_private.invites where owner_id=me;
 elsif action is distinct from 'status' then
   raise exception 'invalid action';
 end if;
 select count(*) into n from distance_private.links where a=me or b=me;
 select code, floor(extract(epoch from expires_at-clock_timestamp()))::integer
 into pin,remaining from distance_private.invites where owner_id=me and expires_at>clock_timestamp();
 return jsonb_build_object('status','ok','count',n,'remaining',coalesce(remaining,0),'code',coalesce(pin,''));
end $$;
revoke all on function public.distance_link(text,text) from public,anon;
grant execute on function public.distance_link(text,text) to authenticated;
commit;
