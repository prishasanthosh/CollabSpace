
/*
    Project  : CollabSpace
    Database : CollabSpaceDB
    Sprint   : 1 - Task S1-T4
    Purpose  : Insert sample data into all five tables
*/

USE CollabSpaceDB;
GO

SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    -- Stop if sample data already exists.
    IF EXISTS (SELECT 1 FROM dbo.[User])
       OR EXISTS (SELECT 1 FROM dbo.Document)
       OR EXISTS (SELECT 1 FROM dbo.[Session])
       OR EXISTS (SELECT 1 FROM dbo.EditOperation)
       OR EXISTS (SELECT 1 FROM dbo.DocumentSnapshot)
    BEGIN
        THROW 50001,
            'Tables already contain data. This sample-data script is intended for an empty database.',
            1;
    END;

    -- Store generated IDs for safe foreign-key mapping.
    DECLARE @Users TABLE
    (
        UserID INT,
        Email NVARCHAR(100)
    );

    DECLARE @Documents TABLE
    (
        DocumentID INT,
        Title NVARCHAR(150)
    );

    DECLARE @Sessions TABLE
    (
        SessionID INT,
        DocumentID INT,
        UserID INT
    );

    ------------------------------------------------
    -- 1. INSERT 10 USERS
    ------------------------------------------------

    INSERT INTO dbo.[User] (FirstName, LastName, Email)
    OUTPUT inserted.UserID, inserted.Email
    INTO @Users (UserID, Email)
    VALUES
    ('Prisha', 'Santhosh', 'prisha@example.com'),
    ('Arun', 'Kumar', 'arun@example.com'),
    ('Meera', 'Ravi', 'meera@example.com'),
    ('Rahul', 'Sharma', 'rahul@example.com'),
    ('Ananya', 'Krishnan', 'ananya@example.com'),
    ('Vikram', 'Raj', 'vikram@example.com'),
    ('Divya', 'Mohan', 'divya@example.com'),
    ('Karthik', 'Suresh', 'karthik@example.com'),
    ('Sneha', 'Nair', 'sneha@example.com'),
    ('Adithya', 'Menon', 'adithya@example.com');

    ------------------------------------------------
    -- 2. INSERT 10 DOCUMENTS
    ------------------------------------------------

    INSERT INTO dbo.Document
        (Title, OwnerID, CreatedAt)
    OUTPUT inserted.DocumentID, inserted.Title
    INTO @Documents (DocumentID, Title)
    SELECT
        v.Title,
        u.UserID,
        DATEADD(DAY, -v.DayOffset, SYSDATETIME())
    FROM
    (
        VALUES
        ('Project Proposal', 'prisha@example.com', 10),
        ('Technical Documentation', 'arun@example.com', 9),
        ('Meeting Notes', 'meera@example.com', 8),
        ('Sprint Planning', 'rahul@example.com', 7),
        ('Architecture Design', 'ananya@example.com', 6),
        ('Database Specification', 'vikram@example.com', 5),
        ('Testing Strategy', 'divya@example.com', 4),
        ('API Documentation', 'karthik@example.com', 3),
        ('Release Notes', 'sneha@example.com', 2),
        ('User Requirements', 'adithya@example.com', 1)
    ) AS v(Title, Email, DayOffset)
    INNER JOIN @Users u ON u.Email = v.Email;

    ------------------------------------------------
    -- 3. INSERT 10 SESSIONS
    ------------------------------------------------

    INSERT INTO dbo.[Session]
        (DocumentID, UserID, ConnectedAt, LastSeenAt)
    OUTPUT
        inserted.SessionID,
        inserted.DocumentID,
        inserted.UserID
    INTO @Sessions (SessionID, DocumentID, UserID)
    SELECT
        d.DocumentID,
        u.UserID,
        DATEADD(MINUTE, -30, SYSDATETIME()),
        SYSDATETIME()
    FROM @Documents d
    INNER JOIN @Users u
        ON u.Email =
            CASE d.Title
                WHEN 'Project Proposal' THEN 'prisha@example.com'
                WHEN 'Technical Documentation' THEN 'arun@example.com'
                WHEN 'Meeting Notes' THEN 'meera@example.com'
                WHEN 'Sprint Planning' THEN 'rahul@example.com'
                WHEN 'Architecture Design' THEN 'ananya@example.com'
                WHEN 'Database Specification' THEN 'vikram@example.com'
                WHEN 'Testing Strategy' THEN 'divya@example.com'
                WHEN 'API Documentation' THEN 'karthik@example.com'
                WHEN 'Release Notes' THEN 'sneha@example.com'
                WHEN 'User Requirements' THEN 'adithya@example.com'
            END;

    ------------------------------------------------
    -- 4. INSERT 10 DOCUMENT SNAPSHOTS
    ------------------------------------------------

    INSERT INTO dbo.DocumentSnapshot
        (DocumentID, SnapshotContent, TakenAt)
    SELECT
        DocumentID,
        CONCAT('Initial snapshot content for: ', Title),
        SYSDATETIME()
    FROM @Documents;

    ------------------------------------------------
    -- 5. INSERT 200 EDIT OPERATIONS
    -- 20 operations for each of the 10 sessions
    ------------------------------------------------

    ;WITH SessionNumbers AS
    (
        SELECT
            SessionID,
            DocumentID,
            ROW_NUMBER() OVER (ORDER BY SessionID) AS SessionNumber
        FROM @Sessions
    ),
    Numbers AS
    (
        SELECT 1 AS OperationNumber

        UNION ALL

        SELECT OperationNumber + 1
        FROM Numbers
        WHERE OperationNumber < 200
    )
    INSERT INTO dbo.EditOperation
    (
        DocumentID,
        SessionID,
        OpType,
        PositionIndex,
        Content,
        AppliedAt
    )
    SELECT
        s.DocumentID,
        s.SessionID,

        CASE
            WHEN n.OperationNumber % 2 = 0
                THEN 'DELETE'
            ELSE 'INSERT'
        END,

        n.OperationNumber % 50,

        CONCAT(
            'Sample operation number ',
            n.OperationNumber
        ),

        DATEADD(
            SECOND,
            n.OperationNumber,
            SYSDATETIME()
        )

    FROM Numbers n
    INNER JOIN SessionNumbers s
        ON s.SessionNumber =
            ((n.OperationNumber - 1) / 20) + 1

    OPTION (MAXRECURSION 200);

    COMMIT TRANSACTION;

    PRINT 'Sample data inserted successfully!';

END TRY
BEGIN CATCH

    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    THROW;

END CATCH;
GO

------------------------------------------------
-- 6. VERIFY ROW COUNTS
------------------------------------------------

SELECT 'User' AS TableName, COUNT(*) AS TotalRows
FROM dbo.[User]

UNION ALL

SELECT 'Document', COUNT(*)
FROM dbo.Document

UNION ALL

SELECT 'Session', COUNT(*)
FROM dbo.[Session]

UNION ALL

SELECT 'EditOperation', COUNT(*)
FROM dbo.EditOperation

UNION ALL

SELECT 'DocumentSnapshot', COUNT(*)
FROM dbo.DocumentSnapshot;
GO
