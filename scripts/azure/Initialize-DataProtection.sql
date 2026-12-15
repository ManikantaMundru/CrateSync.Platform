-- Run once as the migration principal against the approved dev database.
-- This infrastructure table is deliberately outside the EF model.
IF DB_NAME() <> N'cratesync-dev'
    THROW 51000, 'Expected cratesync-dev. Refusing to modify another database.', 1;

IF SCHEMA_ID(N'identity') IS NULL
    EXEC(N'CREATE SCHEMA [identity]');

IF OBJECT_ID(N'identity.DataProtectionKeys', N'U') IS NULL
BEGIN
    CREATE TABLE [identity].[DataProtectionKeys]
    (
        [Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [FriendlyName] nvarchar(256) NOT NULL,
        [Xml] nvarchar(max) NOT NULL
    );
END;
-- Grant SELECT and INSERT on this table to the dedicated runtime principals.
-- Do not grant UPDATE or DELETE, and never truncate a deployed key ring.
