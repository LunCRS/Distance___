-- 004 / Distance 0.11.2. Run once after 003. Safe to re-run.
begin;
create table if not exists distance_private.areas(
 link uuid not null references distance_private.links(link_id) on delete cascade,
 sender uuid not null references auth.users(id) on delete cascade,
 lease uuid not null default gen_random_uuid(),
 gx int not null, gy int not null check(gy between 0 and 39999),
 uncertainty int not null check(uncertainty in (25,50,100,200,500)),
 sampled timestamptz not null, until_at timestamptz not null,
 primary key(link,sender)
);
alter table distance_private.areas enable row level security;
revoke all on distance_private.areas from public,anon,authenticated;

-- A city change or withdrawal from a legacy client also ends its area grant.
create or replace function public.distance_people(op text, target uuid default null, city integer default null)
returns jsonb language plpgsql security definer set search_path=''
as $$
declare
 me uuid := auth.uid();
 items jsonb;
begin
 if me is null then raise exception 'authentication required'; end if;
 if op='unlink' then
   delete from distance_private.links where link_id=target and me in (a,b);
 elsif op='share' then
   if city is not null and city not in (1816670,1792947,1795270,1793511,2036892,2034937,2038180,2037013,1796236,1799962,1808926,1808722,1810821,1800163,1805753,1784658,1791247,1815577,1809858,1799869,1809078,1814906,1815286,1809461,1804651,1280737,1790630,1804430,1788852,1786657,1529102,1668341,1819729,1821274,1850147,1835848,1880252,1609350,2643743,2179537) then
     raise exception 'unknown city';
   end if;
   perform 1 from distance_private.links l where l.link_id=target and me in (l.a,l.b) for update;
   delete from distance_private.areas where link=target and sender=me;
   update distance_private.links
   set city_a=case when a=me then city else city_a end,
       city_b=case when b=me then city else city_b end
   where link_id=target and me in (a,b);
   if not found then raise exception 'link unavailable'; end if;
 elsif op is distinct from 'list' then
   raise exception 'unknown operation';
 end if;
 select jsonb_agg(jsonb_build_object(
   'id',link_id,
   'mine',coalesce(case when me=a then city_a else city_b end,0),
   'theirs',coalesce(case when me=a then city_b else city_a end,0)
 ) order by link_id) into items from distance_private.links where me in (a,b);
 return jsonb_build_object('items',coalesce(items,'[]'::jsonb));
end $$;
revoke all on function public.distance_people(text,uuid,integer) from public,anon;
grant execute on function public.distance_people(text,uuid,integer) to authenticated;

-- v2 keeps the 003 response keys. A lease belongs only to its sender.
create or replace function public.distance_areas(
 op text, target uuid default null, city integer default null,
 gx integer default null, gy integer default null, uncertainty integer default null,
 age_s integer default null, lease uuid default null
) returns jsonb language plpgsql security definer set search_path=''
as $$
declare
 me uuid := auth.uid();
 instant timestamptz := clock_timestamp();
 items jsonb;
 columns_count integer;
begin
 if me is null then raise exception 'authentication required'; end if;
 if op is distinct from 'list' then
   perform 1 from distance_private.links l where l.link_id=target and me in (l.a,l.b) for update;
   if not found then raise exception 'link unavailable'; end if;
   instant := clock_timestamp();
 end if;
 if op in ('share','unlink') then
   perform public.distance_people(op,target,city);
 elsif op in ('area','refresh') then
   if gy is null or gy not between 0 and 39999 or gx is null or
      uncertainty is null or uncertainty not in (25,50,100,200,500) or
      age_s is null or age_s not between 0 and 120 then raise exception 'invalid area'; end if;
   columns_count:=greatest(1,round(80000*cos(radians((gy+.5)*180.0/40000-90)))::int);
   if gx<0 or gx>=columns_count then raise exception 'invalid cell'; end if;
   if op='area' then
     perform public.distance_people('share',target,null);
     insert into distance_private.areas(link,sender,gx,gy,uncertainty,sampled,until_at)
     values(target,me,gx,gy,uncertainty,instant-age_s*interval '1 second',instant+interval '24 hours');
   else
     update distance_private.areas a
       set gx=distance_areas.gx,gy=distance_areas.gy,uncertainty=distance_areas.uncertainty,
           sampled=instant-age_s*interval '1 second'
       where a.link=target and a.sender=me and a.lease=distance_areas.lease and a.until_at>instant
         and a.sampled<=instant-age_s*interval '1 second';
     if not found then raise exception 'expired or obsolete area'; end if;
   end if;
 elsif op is distinct from 'list' then raise exception 'unknown operation'; end if;
 delete from distance_private.areas a using distance_private.links l
   where a.link=l.link_id and me in(l.a,l.b) and a.until_at<=instant;
 select jsonb_agg(jsonb_build_object(
   'id',l.link_id,
   'mine',coalesce(case when me=l.a then l.city_a else l.city_b end,0),
   'theirs',coalesce(case when me=l.a then l.city_b else l.city_a end,0),
   'lease',coalesce(m.lease::text,''),
   'mineLeft',coalesce(floor(extract(epoch from m.until_at-instant))::int,0),
   'areaLeft',coalesce(floor(extract(epoch from r.until_at-instant))::int,0),
   'age',coalesce(ceil(extract(epoch from instant-r.sampled))::int,0),
   'gx',coalesce(r.gx,0),'gy',coalesce(r.gy,0),'uncertainty',coalesce(r.uncertainty,0)
 ) order by l.link_id) into items
 from distance_private.links l
 left join distance_private.areas m on m.link=l.link_id and m.sender=me and m.until_at>instant
 left join distance_private.areas r on r.link=l.link_id and r.sender=case when me=l.a then l.b else l.a end and r.until_at>instant
 where me in (l.a,l.b);
 return jsonb_build_object('items',coalesce(items,'[]'::jsonb),'protocol',4);
end $$;
revoke all on function public.distance_areas(text,uuid,int,int,int,int,int,uuid) from public,anon;
grant execute on function public.distance_areas(text,uuid,int,int,int,int,int,uuid) to authenticated;
notify pgrst, 'reload schema';
commit;
