-- REFERENCE ONLY. The local pilot creates its schema via EF EnsureCreated.
-- Do not run both on the same database. Production: review and use migrations.
CREATE TABLE dbo.Users (
    Id uniqueidentifier NOT NULL PRIMARY KEY,
    Email nvarchar(254) NOT NULL,
    NormalizedEmail nvarchar(254) NOT NULL,
    DisplayName nvarchar(120) NOT NULL,
    PasswordHash nvarchar(512) NOT NULL,
    Role nvarchar(16) NOT NULL CHECK (Role IN ('Admin','Member','Auditor')),
    Active bit NOT NULL,
    MustChangePassword bit NOT NULL,
    SecurityStamp uniqueidentifier NOT NULL,
    CreatedAt datetimeoffset NOT NULL,
    Version rowversion NOT NULL
);
CREATE UNIQUE INDEX IX_Users_NormalizedEmail ON dbo.Users(NormalizedEmail);
CREATE TABLE dbo.Files (
    Id uniqueidentifier NOT NULL PRIMARY KEY,
    OwnerId uniqueidentifier NOT NULL REFERENCES dbo.Users(Id),
    Name nvarchar(220) NOT NULL,
    RemotePath nvarchar(100) NOT NULL,
    Sha256 nvarchar(64) NOT NULL,
    SizeBytes bigint NOT NULL CHECK (SizeBytes > 0),
    State nvarchar(20) NOT NULL CHECK (State IN ('Pending','Ready','Failed','Deleting','DeleteFailed','Deleted')),
    CreatedAt datetimeoffset NOT NULL,
    UpdatedAt datetimeoffset NOT NULL,
    Version rowversion NOT NULL
);
CREATE UNIQUE INDEX IX_Files_RemotePath ON dbo.Files(RemotePath);
CREATE INDEX IX_Files_OwnerId_State_UpdatedAt ON dbo.Files(OwnerId,State,UpdatedAt);
CREATE TABLE dbo.AuditEvents (
    Id bigint IDENTITY(1,1) NOT NULL PRIMARY KEY,
    ActorId uniqueidentifier NULL REFERENCES dbo.Users(Id),
    FileId uniqueidentifier NULL REFERENCES dbo.Files(Id),
    ActorName nvarchar(254) NOT NULL,
    Action nvarchar(32) NOT NULL,
    Target nvarchar(254) NOT NULL,
    Success bit NOT NULL,
    Detail nvarchar(100) NULL,
    Ip nvarchar(64) NULL,
    CreatedAt datetimeoffset NOT NULL
);
CREATE INDEX IX_AuditEvents_CreatedAt ON dbo.AuditEvents(CreatedAt);
CREATE INDEX IX_AuditEvents_ActorId_CreatedAt ON dbo.AuditEvents(ActorId,CreatedAt);
