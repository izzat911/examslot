create table if not exists users (
 email text primary key, name text not null, role text not null check(role in ('admin','student')),
 student_id text unique, department text, password_hash text not null
);
create table if not exists schedules (
 email text primary key references users(email), version integer not null default 0,
 payload jsonb
);
create table if not exists requests (
 id bigint generated always as identity primary key, email text not null references users(email),
 details jsonb not null, status text not null default 'Pending',
 submitted timestamptz not null default now(), remarks text not null default 'Awaiting review'
);
create index if not exists pending_requests on requests(id) where status='Pending';

alter table users add column if not exists active boolean not null default true;
create table if not exists notices(
 id bigint generated always as identity primary key, recipient text references users(email),
 kind text not null, body text not null, created timestamptz default now(), seen boolean default false
);
create index if not exists recipient_feed on notices(recipient,id desc);
create table if not exists catalog (id integer primary key, data jsonb not null, revision integer default 1);
insert into catalog(id,data) values (1,'{"branches":["Computer Science & Engineering","Software Engineering","Data Science & Artificial Intelligence","Electrical Engineering","Mechanical Engineering","Business Administration"],"courses":[{"id":"cs-301","code":"CS-301","title":"Design & Analysis of Algorithms","timeId":"0900","date":"2026-12-14","hall":"A-102","status":"none"},{"id":"cs-304","code":"CS-304","title":"Operating Systems","timeId":"1000","date":"2026-12-14","hall":"C-301","status":"none"},{"id":"cs-312","code":"CS-312","title":"Database Management Systems","timeId":"1030","date":"2026-12-15","hall":"B-108","status":"none","hint":true},{"id":"cs-318","code":"CS-318","title":"Computer Networks","timeId":"0900","date":"2026-12-17","hall":"B-202","status":"none"},{"id":"cs-322","code":"CS-322","title":"Software Engineering","timeId":"1400","date":"2026-12-18","hall":"A-105","status":"none"}],"halls":[{"id":"A-102","capacity":60},{"id":"A-105","capacity":60},{"id":"B-108","capacity":60},{"id":"B-202","capacity":60},{"id":"C-301","capacity":60}],"dates":["2026-12-14","2026-12-15","2026-12-16","2026-12-17","2026-12-18"],"times":["0900","1000","1030","1100","1400"]}') on conflict do nothing;
create or replace function notify_office() returns trigger language plpgsql as $$
declare who text;
begin
 select name || ' (' || student_id || ')' into who from users where email=new.email;
 if tg_table_name='users' then
   insert into notices(recipient,kind,body) select email,'Registration',who || ' registered.' from users where role='admin';
 elsif tg_table_name='requests' then
   if tg_op='INSERT' then
     insert into notices(recipient,kind,body) select email,'Request',who || ' submitted #' || new.id || ' · ' || coalesce(new.details->>'requestType','Change request') from users where role='admin';
   else
     insert into notices(recipient,kind,body) values(new.email,'Decision','Request #' || new.id || ' · ' || new.status || '. ' || new.remarks);
   end if;
 else
   if new.payload#>>'{profile,branchLocked}'='true' and old.payload#>>'{profile,branchLocked}' is distinct from 'true' then
     insert into notices(recipient,kind,body) select email,'Branch',who || ' selected ' || (new.payload#>>'{profile,branch}') from users where role='admin';
   end if;
   if new.payload#>>'{dateSheet,isLocked}'='true' and old.payload#>>'{dateSheet,isLocked}' is distinct from 'true' then
     insert into notices(recipient,kind,body) select email,'Timetable',who || ' confirmed and locked their datesheet.' from users where role='admin';
   elsif new.payload#>>'{dateSheet,isLocked}'='false' and old.payload#>>'{dateSheet,isLocked}'='true' then
     insert into notices(recipient,kind,body) values(new.email,'Timetable','Your datesheet is unlocked. You can edit your slots.');
   end if;
 end if;
 return new;
end $$;
create or replace trigger registration after insert on users for each row when(new.role='student') execute function notify_office();
create or replace trigger decisions after insert or update of status on requests for each row execute function notify_office();
create or replace trigger booking after update of payload on schedules for each row execute function notify_office();

create table if not exists waitlist(
 ticket bigint generated always as identity primary key,
 email text unique not null references users(email),
 created timestamptz default now()
);
create table if not exists audit(
 id bigint generated always as identity primary key,
 actor text not null, action text not null, created timestamptz default now()
);
create unique index if not exists sheet_reference on schedules ((payload#>>'{dateSheet,referenceId}'))
 where payload#>>'{dateSheet,isLocked}'='true';
alter table users add column if not exists auth_version int not null default 0;
alter table users add column if not exists verified boolean not null default false;
create table if not exists account_tokens(
 email text references users(email), purpose text, digest text not null,
 expires timestamptz not null, primary key(email,purpose)
);
alter table users enable row level security;
alter table schedules enable row level security;
alter table requests enable row level security;
alter table notices enable row level security;
alter table catalog enable row level security;
alter table waitlist enable row level security;
alter table audit enable row level security;
alter table account_tokens enable row level security;
