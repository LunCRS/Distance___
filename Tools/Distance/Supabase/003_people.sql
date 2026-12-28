-- Requires 002_links. Each direction has independent, explicit city sharing.
begin;
alter table distance_private.links
 add column if not exists link_id uuid not null default gen_random_uuid() unique,
 add column if not exists city_a integer,
 add column if not exists city_b integer;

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
commit;
