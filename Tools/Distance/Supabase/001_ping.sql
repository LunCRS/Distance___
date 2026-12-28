-- Only a constant is public. No account, table, or user information is needed.
begin;
create or replace function public.distance_ping()
returns integer language sql stable security invoker
set search_path = ''
as $$ select 1; $$;
revoke all on function public.distance_ping() from public;
grant execute on function public.distance_ping() to anon, authenticated;
commit;
