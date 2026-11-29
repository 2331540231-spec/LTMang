IF DB_ID(N'SecureVault') IS NULL CREATE DATABASE [SecureVault];
GO
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'vaultapp')
    CREATE LOGIN [vaultapp] WITH PASSWORD = '$(APP_DB_PASSWORD)', CHECK_POLICY = ON;
GO
USE [SecureVault];
GO
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'vaultapp')
    CREATE USER [vaultapp] FOR LOGIN [vaultapp];
GO
-- Pilot only, for EF EnsureCreated. Production must use separate migration identity.
IF IS_ROLEMEMBER('db_owner','vaultapp') <> 1 ALTER ROLE [db_owner] ADD MEMBER [vaultapp];
GO
