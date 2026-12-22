SELECT tablename, tableowner, rowsecurity,
       has_table_privilege('anon',format('%I.%I',schemaname,tablename),'SELECT') AS anon_read,
       has_table_privilege('authenticated',format('%I.%I',schemaname,tablename),'SELECT') AS authenticated_read
FROM pg_tables WHERE schemaname='examslot' ORDER BY tablename;
