using CollabSpace.Entity;

namespace CollabSpace.Service;

public interface ICollabSpaceService
{
    Session OpenSession(int documentId, int userId);
    void CloseSession(int sessionId);
    EditOperation? SubmitOperation(int sessionId, EditOperation op);
    IReadOnlyList<EditOperation> SubmitOperations(IReadOnlyList<EditOperation> operations);
    EditOperation? MergeOperation(int documentId, EditOperation op);
    IReadOnlyList<EditOperation> MergeOperations(IReadOnlyList<EditOperation> operations);
    string GetDocumentSnapshot(int documentId);
    (string Content, long Revision) GetDocumentSnapshotAndRevision(int documentId);
    long GetDocumentRevision(int documentId);
    bool LockSection(int documentId, int startIndex, int endIndex, int sessionId);
    void UnlockSection(int documentId, int startIndex, int endIndex);
    void RestoreVersion(int documentId, int snapshotId);
}
