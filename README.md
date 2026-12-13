# ExamSlot integration build

## Run locally

1. Install Docker Desktop with Compose. Copy .env.example to .env alongside compose.yaml.
2. Set DB_PASSWORD and JWT_KEY to different random hexadecimal strings. Generate each with `openssl rand -hex 32`. Set ADMIN_EMAIL to a Gmail address and ADMIN_PASSWORD to a new password of 12 or more characters. Keep .env private.
3. Run `docker compose up --build` and open http://localhost:8080/signup. The first build downloads dependencies. Use a fresh database. The API creates its tables and first admin on startup. Changing the environment password later does not update an existing account.
4. Choose a branch, lock it, then select and confirm each course. CS-301 and CS-304 initially overlap. Move CS-304 to 11 AM for a boundary handoff. Confirm the sheet, then submit a change request.
5. Open /login in a private browser window, flip the card to Administrator and use the configured credentials. Process requests oldest first. Approval unlocks the full sheet for the student to edit. It does not assign the requested slot automatically. Reload the student portal after a decision.
6. Stop with `docker compose down`. The named volume retains data.

## Verification

With Node 22 and an empty local test queue, run `node --env-file=.env verify.mjs` after starting Compose. The test creates a student and processes two synthetic requests. Only run it against a disposable local database. It checks access control, duplicate signup, overlap and boundary cases, version conflicts, locking, FIFO order and decisions.

## Components

- React and Vite in frontend. The server hosts the built site. During development run the API on port 5000 with the environment variables in compose.yaml (use an accessible PostgreSQL host), then run npm ci and npm run dev inside frontend.
- ASP.NET Core 10, Dapper and PostgreSQL. Program.cs handles authentication. Portal.cs checks schedule constraints, uses optimistic versioning and locks the oldest pending database row during review. schema.sql initializes new tables. Request history is retained. Existing local demo data does not migrate.
- Optional Windows Forms client requires the .NET 10 Windows desktop SDK. In PowerShell set `$env:EXAMSLOT_API='http://localhost:8080'` then run `dotnet run --project ExamSlot.Admin/ExamSlot.Admin.csproj`. The queue loads at sign-in. Sign in again to refresh. Without EXAMSLOT_API the client runs the original offline demo. Branch and course management, overview statistics and student lists still use sample data. Processed history in the desktop app is session-only.

## Hosting and limits

Build the root Dockerfile for a container host with HTTPS and port 8080. Provision a separate private PostgreSQL database and set Db__ConnectionString, Jwt__Key, Admin__Email and Admin__Password in the host secret manager. Use a new database and a dedicated database user with permission to create the tables. Never deploy the original credentials. Rotate them and check Git history for old copies.

This is a class demo seeded with five courses, December 2026 dates and five halls with 60 seats each. The web admin can change branches, courses, dates and times. There is no university identity verification. Do not use real student records. Browser request drafts stay local. Students must refresh when another client changes their sheet. The queue is ordered by database ID. The overlap check uses half-open two-hour intervals and pairwise comparisons. A queue of end times counts concurrent hall bookings.


## Web exam office

Use Administrator on the login card. Students can register immediately. The notification bell checks PostgreSQL history every 2.5 seconds. Registration, branch confirmation, timetable lock and new requests alert administrators. Decisions and unlocks alert students. Click a decision to reload your sheet. Announcements support all active students, one student, department, selected branch or courses on saved sheets. No email is sent.

The web administrator now has three horizontal pages. Use the top tabs, mouse wheel, arrow keys or swipe. A long list scrolls vertically before a wheel gesture moves to another page.

- Overview shows student and pending request totals over the original animated campus background.
- Management has a selector for branches, courses, students, exam slots, announcements, verification, waiting list and activity. Under Students, choose View to inspect one record, unlock a datesheet or issue a recovery code. The student list exports to CSV. The catalog covers one cohort. Existing halls remain available to students. The dedicated admin hall editor and scheduling dashboard are hidden.
- Requests displays the oldest pending request and filterable history. Accept unlocks the full sheet. Decline leaves it unchanged. Review later leaves the request at the head of the queue and moves it to Requests. Administrators see a registration popup for new registrations during their session. Request and decision alerts use short polling intervals. Older activity remains in the bell.

Use verify.mjs only on a fresh development database with the default catalog. It generates test accounts and notifications. The Windows app remains a separate client with only the request queue connected.

## Version 2 review

See [Project report, diagrams and viva guide](PROJECT.md). Use Branch & Slots to select each exam manually. Seats are assigned automatically when locking the sheet. Use a new database for this release. Earlier locks without seat assignments must be unlocked and rebooked before using the affected halls.

The admin web portal accepts UTF-8 CSV files with headers `code,title` for courses and `name,studentId,department,email` for students. Imported students use password recovery for first access. Confirm identity before issuing a one-time recovery code under Students → View. Transfer it privately. Never include it in announcements. Each code expires in 15 minutes. Optional SMTP uses MAIL_HOST, MAIL_FROM, MAIL_USER, MAIL_PASSWORD and MAIL_PORT (STARTTLS, default 587). Email verification confirms mailbox access only. Administrator recovery requires configured email. The Windows client has no account management UI.

The expanded suite changes the entire catalog and booking deadline during its last-seat test. **Use a separate, disposable local database only**. Start a new Compose project against an unused port 8080 and a fresh named volume, then run `ISOLATED_TEST=yes node --env-file=.env verify.mjs` in a POSIX shell. On PowerShell set `$env:ISOLATED_TEST="yes"` before running Node. This test also creates accounts and changes a test password. Avoid using real mail settings when testing.

## Shared Supabase database

Use one fresh team project. Keep the examslot schema outside the exposed API schemas. Only trusted backend maintainers should receive the app role password. It permits reading and modifying all ExamSlot data. Never distribute the project owner password or put secrets in frontend code.

1. Once per project, run supabase-setup.sql in the Supabase SQL Editor as postgres. Save the returned random password privately. If the editor hides the result, reset the examslot_app role password in database settings. The script deliberately fails if the role already exists.
2. Copy .env.supabase.example to .env.supabase. From Connect → Session pooler (5432), enter the hostname alone and the project reference after the dot in postgres.PROJECT_REF. Put the generated role password in APP_DB_PASSWORD. Generate a private JWT_KEY with at least 32 random bytes. For first startup only, set ADMIN_EMAIL and a unique ADMIN_PASSWORD of at least 12 characters. Clear these two fields after bootstrap and recreate the container. Use the same project reference and pooler on each trusted backend.
3. Stop any local service occupying 8080. Run `docker compose --env-file .env.supabase -p examslot-team -f compose.supabase.yaml up --build -d`. This runs only the web app locally. Startup creates the tables inside examslot. The session pooler connection requires a valid TLS certificate.
4. In SQL Editor check `select count(*) from examslot.users`. Register a synthetic student locally, restart the web container, and check that login works from a second team instance. Never run verify.mjs against this database. Local preview records are separate.
5. Keep encrypted backups outside the project. With a PostgreSQL client matching the server version and the session pooler settings, use `pg_dump -h HOST -p 5432 -U examslot_app.PROJECT_REF -d postgres -W -Fc -n examslot -f examslot.dump` with PGSSLMODE=verify-full. Test restores in a separate empty database. Check the provider's retention and inactivity rules before the presentation.
