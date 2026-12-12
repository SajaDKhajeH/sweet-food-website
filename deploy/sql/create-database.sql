/*
  Creates the ORAK database with the collation of DATABASE.md §1. Run once per environment, BEFORE the
  first migration, with a login that may create databases. Safe to run again: an existing database is
  left untouched. The collation is not changed by a migration because ALTER DATABASE ... COLLATE breaks
  the pooled connections of the process that runs it.

  LocalDB:  sqlcmd -S "(localdb)\MSSQLLocalDB" -b -i deploy/sql/create-database.sql
*/
IF DB_ID(N'OrakWeb') IS NULL
BEGIN
    DECLARE @collation sysname = CASE
        WHEN CAST(SERVERPROPERTY('ProductMajorVersion') AS int) >= 15 THEN N'Latin1_General_100_CI_AS_SC_UTF8'
        ELSE N'Latin1_General_100_CI_AS' END;

    EXEC (N'CREATE DATABASE [OrakWeb] COLLATE ' + @collation);
    ALTER DATABASE [OrakWeb] SET READ_COMMITTED_SNAPSHOT ON;
END
