using System.Data;
using Microsoft.Data.SqlClient;
using CollabSpace.Entity;
using CollabSpace.Util;

namespace CollabSpace.Dao;

public class CollabSpaceDaoImpl : ICollabSpaceDao
{
    private static readonly object _connectionLock = new();

    public bool DocumentExists(int documentId)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                "SELECT COUNT(*) FROM Document WHERE DocumentID=@DocumentID", connection);
            command.Parameters.AddWithValue("@DocumentID", documentId);
            return (int)command.ExecuteScalar()! > 0;
        }
    }

    public IReadOnlyList<Document> GetDocuments()
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                "SELECT DocumentID, Title, OwnerID, CreatedAt FROM Document ORDER BY DocumentID",
                connection);
            using SqlDataReader reader = command.ExecuteReader();
            var documents = new List<Document>();
            while (reader.Read())
            {
                documents.Add(new Document
                {
                    DocumentID = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    OwnerID = reader.GetInt32(2),
                    CreatedAt = reader.GetDateTime(3)
                });
            }
            return documents;
        }
    }

    public IReadOnlyList<User> GetUsers()
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                "SELECT UserID, FirstName, LastName, Email FROM [User] ORDER BY UserID",
                connection);
            using SqlDataReader reader = command.ExecuteReader();
            var users = new List<User>();
            while (reader.Read())
            {
                users.Add(new User
                {
                    UserID = reader.GetInt32(0),
                    FirstName = reader.GetString(1),
                    LastName = reader.GetString(2),
                    Email = reader.GetString(3)
                });
            }
            return users;
        }
    }

    public IReadOnlyList<int> GetRecentlyActiveDocumentIds(int topN)
    {
        if (topN <= 0) return Array.Empty<int>();
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                @"SELECT TOP (@TopN) DocumentID
                  FROM EditOperation
                  GROUP BY DocumentID
                  ORDER BY MAX(AppliedAt) DESC, DocumentID ASC", connection);
            command.Parameters.AddWithValue("@TopN", topN);
            using SqlDataReader reader = command.ExecuteReader();
            var documentIds = new List<int>();
            while (reader.Read())
                documentIds.Add(reader.GetInt32(0));
            return documentIds;
        }
    }

    public int CloseStaleSessions(DateTime staleBefore)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                @"UPDATE [Session]
                  SET Status = 'Closed', LastSeenAt = SYSUTCDATETIME()
                  WHERE Status = 'Active' AND LastSeenAt <= @StaleBefore", connection);
            command.Parameters.AddWithValue("@StaleBefore", staleBefore);
            return command.ExecuteNonQuery();
        }
    }

    public DocumentRevisionState GetRevisionState(int documentId)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                @"SELECT CurrentRevision, MinimumSupportedBaseRevision
                  FROM Document WHERE DocumentID=@DocumentID", connection);
            command.Parameters.AddWithValue("@DocumentID", documentId);
            using SqlDataReader reader = command.ExecuteReader();
            if (!reader.Read())
                throw new InvalidOperationException($"Document {documentId} no longer exists.");
            return new DocumentRevisionState(reader.GetInt64(0), reader.GetInt64(1));
        }
    }

    public IReadOnlyList<EditOperation> GetOperationsAfterRevision(int documentId, long revision)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                @"SELECT OperationID, DocumentID, SessionID, OpType, PositionIndex, Content,
                         AppliedAt, BaseRevision, AppliedRevision, ClientOperationId
                  FROM EditOperation
                  WHERE DocumentID=@DocumentID AND AppliedRevision>@Revision
                  ORDER BY AppliedRevision, OperationID", connection);
            command.Parameters.AddWithValue("@DocumentID", documentId);
            command.Parameters.AddWithValue("@Revision", revision);
            using SqlDataReader reader = command.ExecuteReader();
            var operations = new List<EditOperation>();
            while (reader.Read())
            {
                EditOperation operation = reader.GetString(3) switch
                {
                    "Insert" => new InsertOperation(),
                    "Delete" => new DeleteOperation(),
                    string opType => throw new InvalidOperationException(
                        $"Unsupported edit operation type '{opType}' in the database.")
                };
                operation.OperationID = reader.GetInt64(0);
                operation.DocumentID = reader.GetInt32(1);
                operation.SessionID = reader.GetInt32(2);
                operation.PositionIndex = reader.GetInt32(4);
                operation.Content = reader.GetString(5);
                operation.AppliedAt = reader.GetDateTime(6);
                operation.BaseRevision = reader.GetInt64(7);
                operation.AppliedRevision = reader.GetInt64(8);
                operation.ClientOperationId = reader.GetGuid(9);
                operations.Add(operation);
            }
            return operations;
        }
    }

    public DocumentSnapshot? GetLatestSnapshot(int documentId)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                @"SELECT TOP 1 SnapshotID, DocumentID, SnapshotContent, TakenAt, Revision
                  FROM DocumentSnapshot
                  WHERE DocumentID=@DocumentID
                  ORDER BY TakenAt DESC, SnapshotID DESC", connection);
            command.Parameters.AddWithValue("@DocumentID", documentId);
            using SqlDataReader reader = command.ExecuteReader();
            if (!reader.Read()) return null;
            return new DocumentSnapshot
            {
                SnapshotID = reader.GetInt32(0),
                DocumentID = reader.GetInt32(1),
                SnapshotContent = reader.GetString(2),
                TakenAt = reader.GetDateTime(3),
                Revision = reader.GetInt64(4)
            };
        }
    }

    public Session? GetSession(int sessionId)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                "SELECT SessionID, DocumentID, UserID, ConnectedAt, LastSeenAt, Status FROM [Session] WHERE SessionID=@SessionID",
                connection);
            command.Parameters.AddWithValue("@SessionID", sessionId);
            using SqlDataReader reader = command.ExecuteReader();
            if (!reader.Read()) return null;
            return new Session
            {
                SessionID = reader.GetInt32(0), DocumentID = reader.GetInt32(1),
                UserID = reader.GetInt32(2), ConnectedAt = reader.GetDateTime(3),
                LastSeenAt = reader.GetDateTime(4), Status = reader.GetString(5)
            };
        }
    }

    public Session OpenSession(int documentId, int userId)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                @"INSERT INTO [Session](DocumentID,UserID,ConnectedAt,LastSeenAt,Status)
                  OUTPUT INSERTED.SessionID, INSERTED.DocumentID, INSERTED.UserID,
                         INSERTED.ConnectedAt, INSERTED.LastSeenAt, INSERTED.Status
                  VALUES(@DocumentID,@UserID,SYSUTCDATETIME(),SYSUTCDATETIME(),'Active')", connection);
            command.Parameters.AddWithValue("@DocumentID", documentId);
            command.Parameters.AddWithValue("@UserID", userId);
            using SqlDataReader reader = command.ExecuteReader();
            reader.Read();
            return new Session
            {
                SessionID = reader.GetInt32(0), DocumentID = reader.GetInt32(1),
                UserID = reader.GetInt32(2), ConnectedAt = reader.GetDateTime(3),
                LastSeenAt = reader.GetDateTime(4), Status = reader.GetString(5)
            };
        }
    }

    public void CloseSession(int sessionId)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                "UPDATE [Session] SET Status='Closed', LastSeenAt=SYSUTCDATETIME() WHERE SessionID=@SessionID",
                connection);
            command.Parameters.AddWithValue("@SessionID", sessionId);
            command.ExecuteNonQuery();
        }
    }

    public void UpdateHeartbeat(int sessionId, DateTime seenAt)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                "UPDATE [Session] SET LastSeenAt=@SeenAt WHERE SessionID=@SessionID", connection);
            command.Parameters.AddWithValue("@SeenAt", seenAt);
            command.Parameters.AddWithValue("@SessionID", sessionId);
            command.ExecuteNonQuery();
        }
    }

    public void InsertOperation(EditOperation operation)
        => InsertOperations(new[] { operation });

    public void InsertOperations(IEnumerable<EditOperation> operations)
    {
        EditOperation[] batch = operations.ToArray();
        if (batch.Length == 0) return;

        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlTransaction transaction = connection.BeginTransaction();
            try
            {
                foreach (EditOperation[] chunk in batch.Chunk(200))
                {
                    InsertOperationBatch(connection, transaction, chunk);
                }

                foreach (IGrouping<int, EditOperation> documentOperations in
                         batch.GroupBy(operation => operation.DocumentID))
                    UpdateDocumentRevision(connection, transaction, documentOperations);

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }

    public string GetSnapshotContent(int documentId)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                @"SELECT TOP 1 SnapshotContent FROM DocumentSnapshot
                  WHERE DocumentID=@DocumentID ORDER BY TakenAt DESC", connection);
            command.Parameters.AddWithValue("@DocumentID", documentId);
            return command.ExecuteScalar() as string ?? "";
        }
    }

    public DocumentSnapshot? GetSnapshot(int snapshotId)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlCommand command = new(
                "SELECT SnapshotID,DocumentID,SnapshotContent,TakenAt,Revision FROM DocumentSnapshot WHERE SnapshotID=@SnapshotID",
                connection);
            command.Parameters.AddWithValue("@SnapshotID", snapshotId);
            using SqlDataReader reader = command.ExecuteReader();
            if (!reader.Read()) return null;
            return new DocumentSnapshot
            {
                SnapshotID = reader.GetInt32(0), DocumentID = reader.GetInt32(1),
                SnapshotContent = reader.GetString(2), TakenAt = reader.GetDateTime(3),
                Revision = reader.GetInt64(4)
            };
        }
    }

    public DocumentRevisionState SetDocumentContent(int documentId, string content)
    {
        lock (_connectionLock)
        {
            SqlConnection connection = DBConnection.GetConnection();
            using SqlTransaction transaction = connection.BeginTransaction();
            try
            {
                using (SqlCommand backup = new(
                    @"INSERT INTO DocumentSnapshot(DocumentID,SnapshotContent,TakenAt,Revision)
                      SELECT DocumentID,SnapshotContent,SYSUTCDATETIME(),Revision FROM DocumentSnapshot
                      WHERE SnapshotID=(SELECT MAX(SnapshotID) FROM DocumentSnapshot WHERE DocumentID=@DocumentID)",
                    connection, transaction))
                {
                    backup.Parameters.AddWithValue("@DocumentID", documentId);
                    backup.ExecuteNonQuery();
                }
                using SqlCommand updateRevision = new(
                    @"UPDATE Document
                      SET CurrentRevision = CurrentRevision + 1,
                          MinimumSupportedBaseRevision = CurrentRevision + 1
                      OUTPUT INSERTED.CurrentRevision, INSERTED.MinimumSupportedBaseRevision
                      WHERE DocumentID=@DocumentID", connection, transaction);
                updateRevision.Parameters.AddWithValue("@DocumentID", documentId);
                using SqlDataReader reader = updateRevision.ExecuteReader();
                if (!reader.Read())
                    throw new InvalidOperationException($"Document {documentId} no longer exists.");
                var revisionState = new DocumentRevisionState(reader.GetInt64(0), reader.GetInt64(1));
                reader.Close();

                using SqlCommand restore = new(
                    @"INSERT INTO DocumentSnapshot(DocumentID,SnapshotContent,TakenAt,Revision)
                      VALUES(@DocumentID,@Content,SYSUTCDATETIME(),@Revision)", connection, transaction);
                restore.Parameters.AddWithValue("@DocumentID", documentId);
                restore.Parameters.AddWithValue("@Content", content);
                restore.Parameters.AddWithValue("@Revision", revisionState.CurrentRevision);
                restore.ExecuteNonQuery();

                transaction.Commit();
                return revisionState;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }

    private static void InsertOperationBatch(
        SqlConnection connection,
        SqlTransaction transaction,
        IReadOnlyList<EditOperation> operations)
    {
        var valueRows = new string[operations.Count];
        using SqlCommand command = new("", connection, transaction);
        for (int i = 0; i < operations.Count; i++)
        {
            EditOperation operation = operations[i];
            valueRows[i] =
                $"(@DocumentID{i},@SessionID{i},@OpType{i},@PositionIndex{i},@Content{i}," +
                $"@AppliedAt{i},@BaseRevision{i},@AppliedRevision{i},@ClientOperationId{i})";
            command.Parameters.AddWithValue($"@DocumentID{i}", operation.DocumentID);
            command.Parameters.AddWithValue($"@SessionID{i}", operation.SessionID);
            command.Parameters.AddWithValue($"@OpType{i}", operation.OpType);
            command.Parameters.AddWithValue($"@PositionIndex{i}", operation.PositionIndex);
            command.Parameters.AddWithValue($"@Content{i}", operation.Content);
            command.Parameters.AddWithValue($"@AppliedAt{i}", operation.AppliedAt);
            command.Parameters.AddWithValue($"@BaseRevision{i}", operation.BaseRevision);
            command.Parameters.AddWithValue($"@AppliedRevision{i}", operation.AppliedRevision);
            command.Parameters.AddWithValue($"@ClientOperationId{i}", operation.ClientOperationId);
        }

        command.CommandText =
            @"INSERT INTO EditOperation(
                  DocumentID, SessionID, OpType, PositionIndex, Content, AppliedAt,
                  BaseRevision, AppliedRevision, ClientOperationId)
              VALUES " + string.Join(",", valueRows);
        command.ExecuteNonQuery();
    }

    private static void UpdateDocumentRevision(
        SqlConnection connection,
        SqlTransaction transaction,
        IGrouping<int, EditOperation> operations)
    {
        EditOperation[] ordered = operations.OrderBy(operation => operation.AppliedRevision).ToArray();
        long expectedRevision = ordered[0].AppliedRevision - 1;
        long currentRevision = ordered[^1].AppliedRevision;
        using SqlCommand command = new(
            @"UPDATE Document
              SET CurrentRevision=@CurrentRevision
              WHERE DocumentID=@DocumentID AND CurrentRevision=@ExpectedRevision",
            connection, transaction);
        command.Parameters.AddWithValue("@DocumentID", operations.Key);
        command.Parameters.AddWithValue("@ExpectedRevision", expectedRevision);
        command.Parameters.AddWithValue("@CurrentRevision", currentRevision);
        if (command.ExecuteNonQuery() != 1)
            throw new DBConcurrencyException(
                $"Document {operations.Key} changed while operations were being persisted.");
    }
}
