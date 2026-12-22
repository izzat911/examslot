-- Run once in a fresh Supabase project's SQL Editor. Save the result privately.
begin;
create role examslot_app login nosuperuser nocreatedb nocreaterole noinherit;
grant examslot_app to postgres;
create schema examslot authorization examslot_app;
revoke all on schema examslot from public, anon, authenticated, service_role;
alter role examslot_app set search_path = examslot;
create temporary table setup_result(password text) on commit preserve rows;
do $$
declare secret text := replace(gen_random_uuid()::text || gen_random_uuid()::text, '-', '');
begin
  execute format('alter role examslot_app password %L', secret);
  insert into setup_result values(secret);
end $$;
commit;
select password from setup_result;
