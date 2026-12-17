SET NOCOUNT ON;
IF DB_ID(N'IncidentTracker') IS NULL
BEGIN
    CREATE DATABASE IncidentTracker;
    -- What Entity Framework sets when it creates a database itself; Express also closes idle databases by default.
    ALTER DATABASE IncidentTracker SET READ_COMMITTED_SNAPSHOT ON;
    ALTER DATABASE IncidentTracker SET AUTO_CLOSE OFF;
END
GO
IF SUSER_ID(N'incidenttracker') IS NULL
    CREATE LOGIN incidenttracker WITH PASSWORD = N'$(APP_DB_PASSWORD)';
ELSE
    ALTER LOGIN incidenttracker WITH PASSWORD = N'$(APP_DB_PASSWORD)';
GO
USE IncidentTracker;
GO
IF USER_ID(N'incidenttracker') IS NULL
    CREATE USER incidenttracker FOR LOGIN incidenttracker;
ELSE
    -- After restoring a backup on another server the user no longer points at the login.
    ALTER USER incidenttracker WITH LOGIN = incidenttracker;
-- Owner of this database only: enough for the migrations, nothing on the server.
ALTER ROLE db_owner ADD MEMBER incidenttracker;
GO
