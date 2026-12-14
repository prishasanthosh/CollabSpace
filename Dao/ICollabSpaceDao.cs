using CollabSpace.Entity;

namespace CollabSpace.Dao;

public interface ICollabSpaceDao
{
    bool DocumentExists(int documentId);
    IReadOnlyList<Document> GetDocuments();
    IReadOnlyList<User> GetUsers();
    IReadOnlyList<int> GetRecentlyActiveDocumentIds(int topN);
    int CloseStaleSessions(DateTime staleBefore);
    DocumentRevisionState GetRevisionState(int documentId);
    IReadOnlyList<EditOperation> GetOperationsAfterRevision(int documentId, long revision);
    DocumentSnapshot? GetLatestSnapshot(int documentId);
    Session? GetSession(int sessionId);
    Session OpenSession(int documentId, int userId);
    void CloseSession(int sessionId);
    void UpdateHeartbeat(int sessionId, DateTime seenAt);
    void InsertOperation(EditOperation operation);
    void InsertOperations(IEnumerable<EditOperation> operations);
    string GetSnapshotContent(int documentId);
    DocumentSnapshot? GetSnapshot(int snapshotId);
    DocumentRevisionState SetDocumentContent(int documentId, string content);
}
