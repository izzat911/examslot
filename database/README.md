# Database check

For a Windows demonstration, follow START-HERE.txt in the project root. The default profile starts a private PostgreSQL instance and creates its schema. It stores the database and generated credentials under %LOCALAPPDATA%\ExamSlot\AdminLocal16.

## Optional Supabase deployment

Only use supabase-setup.sql with a separate Supabase project that you administer. Skip setup if the examslot schema and app role already exist. Configure a private password for the role and provide it to the backend through the environment. After startup, run check.sql in the Supabase SQL Editor. Expect eight rows owned by examslot_app with row security enabled and both API reads false. Keep examslot outside exposed API schemas.

The API enforces student and administrator access. Keep passwords, private configuration and database exports outside the repository.
