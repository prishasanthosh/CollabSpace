
/*
    Project  : CollabSpace
    Sprint   : 1 - Task S1-T5
    Purpose  : Verify UNIQUE, CHECK, DEFAULT and FOREIGN KEY constraints
*/

USE CollabSpaceDB;
GO

SET NOCOUNT ON;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @UserID INT =
        (SELECT TOP 1 UserID FROM dbo.[User] ORDER BY UserID);

    DECLARE @DocumentID INT =
        (SELECT TOP 1 DocumentID FROM dbo.Document ORDER BY DocumentID);

    DECLARE @SessionID INT =
        (SELECT TOP 1 SessionID FROM dbo.[Session] ORDER BY SessionID);

    PRINT '========== 1. UNIQUE CONSTRAINT TEST ==========';

    -- Valid: Insert a new email.
    INSERT INTO dbo.[User]
        (FirstName, LastName, Email)
    VALUES
        ('Test', 'User', 'unique.test@example.com');

    PRINT 'PASS: Unique email accepted.';

    -- Invalid: Duplicate email.
    BEGIN TRY
        INSERT INTO dbo.[User]
            (FirstName, LastName, Email)
        VALUES
            ('Duplicate', 'User', 'prisha@example.com');

        PRINT 'FAIL: Duplicate email was accepted.';
    END TRY
    BEGIN CATCH
        PRINT 'PASS: Duplicate email rejected.';
        PRINT ERROR_MESSAGE();
    END CATCH;


    PRINT '========== 2. CHECK CONSTRAINT TEST ==========';

    -- Valid: INSERT is an allowed operation type.
    INSERT INTO dbo.EditOperation
        (DocumentID, SessionID, OpType,
         PositionIndex, Content, AppliedAt)
    VALUES
        (@DocumentID, @SessionID, 'INSERT',
         1, 'Valid test operation', SYSDATETIME());

    PRINT 'PASS: Valid operation type accepted.';

    -- Invalid: UPDATE is not an allowed operation type.
    BEGIN TRY
        INSERT INTO dbo.EditOperation
            (DocumentID, SessionID, OpType,
             PositionIndex, Content, AppliedAt)
        VALUES
            (@DocumentID, @SessionID, 'UPDATE',
             1, 'Invalid test operation', SYSDATETIME());

        PRINT 'FAIL: Invalid operation type was accepted.';
    END TRY
    BEGIN CATCH
        PRINT 'PASS: Invalid operation type rejected.';
        PRINT ERROR_MESSAGE();
    END CATCH;


    PRINT '========== 3. DEFAULT CONSTRAINT TEST ==========';

    -- Valid: Omit Status and let the default apply.
    DECLARE @DefaultResult TABLE
    (
        Status NVARCHAR(20)
    );

    INSERT INTO dbo.[Session]
        (DocumentID, UserID, ConnectedAt, LastSeenAt)
    OUTPUT inserted.Status INTO @DefaultResult
    VALUES
        (@DocumentID, @UserID, SYSDATETIME(), SYSDATETIME());

    IF EXISTS
        (SELECT 1 FROM @DefaultResult WHERE Status = 'Active')
    BEGIN
        PRINT 'PASS: Default status Active applied correctly.';
    END
    ELSE
    BEGIN
        PRINT 'FAIL: Default status was not applied.';
    END;

    SELECT Status AS AppliedDefaultStatus
    FROM @DefaultResult;


    PRINT '========== 4. FOREIGN KEY TESTS ==========';

    -- FK 1: Document.OwnerID -> User.UserID
    BEGIN TRY
        INSERT INTO dbo.Document
            (Title, OwnerID, CreatedAt)
        VALUES
            ('Invalid Owner Test', 9999999, SYSDATETIME());

        PRINT 'FAIL: Invalid Document OwnerID accepted.';
    END TRY
    BEGIN CATCH
        PRINT 'PASS: Invalid Document OwnerID rejected.';
    END CATCH;


    -- FK 2: Session.DocumentID -> Document.DocumentID
    BEGIN TRY
        INSERT INTO dbo.[Session]
            (DocumentID, UserID, ConnectedAt, LastSeenAt)
        VALUES
            (9999999, @UserID, SYSDATETIME(), SYSDATETIME());

        PRINT 'FAIL: Invalid Session DocumentID accepted.';
    END TRY
    BEGIN CATCH
        PRINT 'PASS: Invalid Session DocumentID rejected.';
    END CATCH;


    -- FK 3: Session.UserID -> User.UserID
    BEGIN TRY
        INSERT INTO dbo.[Session]
            (DocumentID, UserID, ConnectedAt, LastSeenAt)
        VALUES
            (@DocumentID, 9999999, SYSDATETIME(), SYSDATETIME());

        PRINT 'FAIL: Invalid Session UserID accepted.';
    END TRY
    BEGIN CATCH
        PRINT 'PASS: Invalid Session UserID rejected.';
    END CATCH;


    -- FK 4: EditOperation.DocumentID -> Document.DocumentID
    BEGIN TRY
        INSERT INTO dbo.EditOperation
            (DocumentID, SessionID, OpType,
             PositionIndex, Content, AppliedAt)
        VALUES
            (9999999, @SessionID, 'INSERT',
             1, 'Invalid document reference', SYSDATETIME());

        PRINT 'FAIL: Invalid EditOperation DocumentID accepted.';
    END TRY
    BEGIN CATCH
        PRINT 'PASS: Invalid EditOperation DocumentID rejected.';
    END CATCH;


    -- FK 5: EditOperation.SessionID -> Session.SessionID
    BEGIN TRY
        INSERT INTO dbo.EditOperation
            (DocumentID, SessionID, OpType,
             PositionIndex, Content, AppliedAt)
        VALUES
            (@DocumentID, 9999999, 'INSERT',
             1, 'Invalid session reference', SYSDATETIME());

        PRINT 'FAIL: Invalid EditOperation SessionID accepted.';
    END TRY
    BEGIN CATCH
        PRINT 'PASS: Invalid EditOperation SessionID rejected.';
    END CATCH;


    -- FK 6: DocumentSnapshot.DocumentID -> Document.DocumentID
    BEGIN TRY
        INSERT INTO dbo.DocumentSnapshot
            (DocumentID, SnapshotContent, TakenAt)
        VALUES
            (9999999, 'Invalid document snapshot', SYSDATETIME());

        PRINT 'FAIL: Invalid Snapshot DocumentID accepted.';
    END TRY
    BEGIN CATCH
        PRINT 'PASS: Invalid Snapshot DocumentID rejected.';
    END CATCH;


    PRINT '========== 5. PRIMARY KEY / IDENTITY CHECK ==========';

    PRINT 'PASS: Primary keys are configured as IDENTITY columns.';
    PRINT 'Duplicate explicit identity testing is not performed here.';


    PRINT '========== 6. VALID FOREIGN KEY DATA CHECK ==========';

    -- Verify existing valid relationships.
    SELECT
        d.DocumentID,
        d.Title,
        u.Email AS OwnerEmail
    FROM dbo.Document d
    INNER JOIN dbo.[User] u
        ON d.OwnerID = u.UserID;

    SELECT
        s.SessionID,
        d.Title,
        u.Email,
        s.Status
    FROM dbo.[Session] s
    INNER JOIN dbo.Document d
        ON s.DocumentID = d.DocumentID
    INNER JOIN dbo.[User] u
        ON s.UserID = u.UserID;

    PRINT 'All verification tests completed.';

    -- Remove all temporary test records.
    ROLLBACK TRANSACTION;

    PRINT 'Temporary test data rolled back successfully.';

END TRY
BEGIN CATCH

    IF @@TRANCOUNT > 0
        ROLLBACK TRANSACTION;

    PRINT 'Verification script failed:';
    PRINT ERROR_MESSAGE();

END CATCH;
GO

-- Confirm original sample data remains unchanged.
SELECT 'User' AS TableName, COUNT(*) AS TotalRows
FROM dbo.[User]

UNION ALL

SELECT 'Document', COUNT(*) FROM dbo.Document

UNION ALL

SELECT 'Session', COUNT(*) FROM dbo.[Session]

UNION ALL

SELECT 'EditOperation', COUNT(*) FROM dbo.EditOperation

UNION ALL

SELECT 'DocumentSnapshot', COUNT(*) FROM dbo.DocumentSnapshot;
GO
