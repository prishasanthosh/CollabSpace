
/*
    Project : CollabSpace
    Database: CollabSpaceDB
    Sprint  : 1 - Task S1-T3
    Purpose : Create all five tables and their relationships
*/

-- 1. Create the database
IF DB_ID('CollabSpaceDB') IS NULL
BEGIN
    CREATE DATABASE CollabSpaceDB;
END
GO

USE CollabSpaceDB;
GO

-- 2. USER TABLE
CREATE TABLE dbo.[User]
(
    UserID INT IDENTITY(1,1) NOT NULL,
    FirstName NVARCHAR(50) NOT NULL,
    LastName NVARCHAR(50) NOT NULL,
    Email NVARCHAR(100) NOT NULL,

    CONSTRAINT PK_User PRIMARY KEY (UserID),
    CONSTRAINT UQ_User_Email UNIQUE (Email)
);
GO

-- 3. DOCUMENT TABLE
CREATE TABLE dbo.Document
(
    DocumentID INT IDENTITY(1,1) NOT NULL,
    Title NVARCHAR(150) NOT NULL,
    OwnerID INT NOT NULL,
    CreatedAt DATETIME2(6) NOT NULL,

    CONSTRAINT PK_Document PRIMARY KEY (DocumentID),

    CONSTRAINT FK_Document_User
        FOREIGN KEY (OwnerID)
        REFERENCES dbo.[User](UserID)
);
GO

-- 4. SESSION TABLE
CREATE TABLE dbo.[Session]
(
    SessionID INT IDENTITY(1,1) NOT NULL,
    DocumentID INT NOT NULL,
    UserID INT NOT NULL,
    ConnectedAt DATETIME2(6) NOT NULL,
    LastSeenAt DATETIME2(6) NOT NULL,
    Status NVARCHAR(20) NOT NULL
        CONSTRAINT DF_Session_Status DEFAULT ('Active'),

    CONSTRAINT PK_Session PRIMARY KEY (SessionID),

    CONSTRAINT FK_Session_Document
        FOREIGN KEY (DocumentID)
        REFERENCES dbo.Document(DocumentID),

    CONSTRAINT FK_Session_User
        FOREIGN KEY (UserID)
        REFERENCES dbo.[User](UserID)
);
GO

-- 5. EDIT OPERATION TABLE
CREATE TABLE dbo.EditOperation
(
    OperationID BIGINT IDENTITY(1,1) NOT NULL,
    DocumentID INT NOT NULL,
    SessionID INT NOT NULL,
    OpType NVARCHAR(10) NOT NULL,
    PositionIndex INT NOT NULL,
    Content NVARCHAR(500) NOT NULL,
    AppliedAt DATETIME2(6) NOT NULL,

    CONSTRAINT PK_EditOperation PRIMARY KEY (OperationID),

    CONSTRAINT FK_EditOperation_Document
        FOREIGN KEY (DocumentID)
        REFERENCES dbo.Document(DocumentID),

    CONSTRAINT FK_EditOperation_Session
        FOREIGN KEY (SessionID)
        REFERENCES dbo.[Session](SessionID),

    -- Additional validation: operations are Insert or Delete
    CONSTRAINT CK_EditOperation_OpType
        CHECK (OpType IN ('INSERT', 'DELETE'))
);
GO

-- 6. DOCUMENT SNAPSHOT TABLE
CREATE TABLE dbo.DocumentSnapshot
(
    SnapshotID INT IDENTITY(1,1) NOT NULL,
    DocumentID INT NOT NULL,
    SnapshotContent NVARCHAR(MAX) NOT NULL,
    TakenAt DATETIME2(6) NOT NULL,

    CONSTRAINT PK_DocumentSnapshot PRIMARY KEY (SnapshotID),

    CONSTRAINT FK_DocumentSnapshot_Document
        FOREIGN KEY (DocumentID)
        REFERENCES dbo.Document(DocumentID)
);
GO

-- 7. INDEX FOR EDIT OPERATION LOOKUPS
CREATE NONCLUSTERED INDEX IX_EditOperation_DocumentID_AppliedAt
ON dbo.EditOperation (DocumentID, AppliedAt);
GO

-- 8. VERIFY TABLES
SELECT TABLE_NAME
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_TYPE = 'BASE TABLE'
ORDER BY TABLE_NAME;
GO
