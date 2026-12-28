-- After 004. Only one active focus per listener. No audio, coordinates or diary text.
begin;
create table if not exists distance_private.listening (
 listener uuid primary key references auth.users(id) on delete cascade,
 link uuid not null references distance_private.links(link_id) on delete cascade,
 visit uuid not null, touched timestamptz not null, pulse uuid, sent timestamptz
);
alter table distance_private.listening enable row level security;
revoke all on distance_private.listening from public,anon,authenticated;

create or replace function public.distance_mutual(target uuid, visit_id uuid, listening boolean default true, reply uuid default null)
returns jsonb language plpgsql security definer set search_path=''
as $$
declare
 me uuid := auth.uid();
 peer uuid;
 tick timestamptz;
 together boolean:=false;
 echoed uuid;
begin
 if me is null or visit_id is null or target is null then raise exception 'missing identity'; end if;
 if listening is not true then
   delete from distance_private.listening where listener=me and link=target and visit=visit_id;
   return jsonb_build_object('together',false);
 end if;
 select case when a=me then b else a end into peer from distance_private.links
   where link_id=target and me in (a,b) for key share;
 if peer is null then raise exception 'link unavailable'; end if;
 tick:=clock_timestamp();
 -- Expired rows never qualify. Opportunistic cleanup also covers a crashed client.
 delete from distance_private.listening where touched<tick-interval '30 seconds';
 select true,case when l.sent>tick-interval '3 seconds' then l.pulse end into together,echoed
 -- 给断线留一个四秒窗口。对方直接关掉应用时，即使没有收到退出请求，旧状态也会失效。
 from distance_private.listening l where l.listener=peer and l.link=target and l.touched>tick-interval '4 seconds';
 if together is not true then reply:=null; end if;
 insert into distance_private.listening as old(listener,link,visit,touched,pulse,sent)
 values(me,target,visit_id,tick,reply,case when reply is not null then tick end)
 on conflict(listener) do update set link=target,visit=visit_id,touched=tick,
 pulse=case when old.visit<>visit_id or old.link<>target then reply
   when reply is not null and (old.sent is null or old.sent<tick-interval '1 second') then reply else old.pulse end,
 sent=case when old.visit<>visit_id or old.link<>target then excluded.sent
   when reply is not null and (old.sent is null or old.sent<tick-interval '1 second') then tick else old.sent end;
 return jsonb_build_object('together',coalesce(together,false),'echo',coalesce(echoed::text,''));
end $$;
revoke all on function public.distance_mutual(uuid,uuid,boolean,uuid) from public,anon;
grant execute on function public.distance_mutual(uuid,uuid,boolean,uuid) to authenticated;
notify pgrst,'reload schema';
commit;
