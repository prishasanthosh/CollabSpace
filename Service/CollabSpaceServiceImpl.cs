using System.Collections.Concurrent;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Exceptions;

namespace CollabSpace.Service;

public class CollabSpaceServiceImpl : ICollabSpaceService
{
    private readonly ICollabSpaceDao _dao;
    private readonly ConcurrentDictionary<int, ConcurrentDictionary<string, int>> _locks = new();
    private readonly ConcurrentDictionary<int, Session> _sessions = new();
    private readonly Dictionary<int, DocumentState> _documents = new();
    private readonly object _mergeLock = new();
    private readonly object _sectionLockGate = new();
    private readonly TimeSpan _sessionTimeout;

    public CollabSpaceServiceImpl(ICollabSpaceDao dao, TimeSpan? sessionTimeout = null)
    {
        _dao = dao;
        _sessionTimeout = sessionTimeout ?? TimeSpan.FromMinutes(2);
        if (_sessionTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(sessionTimeout), "Session timeout must be greater than zero.");
    }

    public Session OpenSession(int documentId, int userId)
    {
        if (!_dao.DocumentExists(documentId))
            throw new DocumentNotFoundException(documentId);
        Session session = _dao.OpenSession(documentId, userId);
        _sessions[session.SessionID] = session;
        return session;
    }

    public void CloseSession(int sessionId)
    {
        Session? session = _sessions.TryGetValue(sessionId, out Session? cachedSession)
            ? cachedSession
            : _dao.GetSession(sessionId);
        if (session is null)
        {
            ReleaseLocksForSession(sessionId);
            throw new SessionExpiredException(sessionId);
        }
        _dao.CloseSession(sessionId);
        session.Status = "Closed";
        session.LastSeenAt = DateTime.UtcNow;
        _sessions.TryRemove(sessionId, out _);
        ReleaseLocksForSession(sessionId);
    }

    public EditOperation? SubmitOperation(int sessionId, EditOperation op)
    {
        op.SessionID = sessionId;
        return SubmitOperations(new[] { op }).SingleOrDefault();
    }

    public IReadOnlyList<EditOperation> SubmitOperations(IReadOnlyList<EditOperation> operations)
    {
        if (operations.Count == 0) return Array.Empty<EditOperation>();

        DateTime heartbeat = DateTime.UtcNow;
        var sessionsById = new Dictionary<int, Session>();
        foreach (EditOperation operation in operations)
        {
            if (!sessionsById.TryGetValue(operation.SessionID, out Session? session))
            {
                session = _sessions.TryGetValue(operation.SessionID, out Session? cachedSession)
                    ? cachedSession
                    : _dao.GetSession(operation.SessionID);
                if (session is null || session.Status != "Active")
                {
                    ReleaseLocksForSession(operation.SessionID);
                    throw new SessionExpiredException(operation.SessionID);
                }
                if (heartbeat - session.LastSeenAt >= _sessionTimeout)
                {
                    _dao.CloseSession(operation.SessionID);
                    session.Status = "Closed";
                    session.LastSeenAt = heartbeat;
                    _sessions.TryRemove(operation.SessionID, out _);
                    ReleaseLocksForSession(operation.SessionID);
                    throw new SessionExpiredException(operation.SessionID);
                }

                _sessions[session.SessionID] = session;
                sessionsById.Add(session.SessionID, session);
            }

            operation.DocumentID = session.DocumentID;
            operation.SessionID = session.SessionID;
            if (operation.BaseRevision < 0)
                operation.BaseRevision = GetDocumentRevision(session.DocumentID);
        }

        foreach (int sessionId in sessionsById.Keys)
        {
            Session session = sessionsById[sessionId];
            session.LastSeenAt = heartbeat;
            _dao.UpdateHeartbeat(sessionId, heartbeat);
        }

        return MergeOperationsCore(operations, discardPreRestoreOperations: true);
    }

    public EditOperation? MergeOperation(int documentId, EditOperation op)
    {
        op.DocumentID = documentId;
        return MergeOperations(new[] { op }).SingleOrDefault();
    }

    public IReadOnlyList<EditOperation> MergeOperations(IReadOnlyList<EditOperation> operations)
        => MergeOperationsCore(operations, discardPreRestoreOperations: false);

    private IReadOnlyList<EditOperation> MergeOperationsCore(
        IReadOnlyList<EditOperation> operations,
        bool discardPreRestoreOperations)
    {
        if (operations.Count == 0) return Array.Empty<EditOperation>();

        lock (_mergeLock)
        {
            var workingDocuments = new Dictionary<int, DocumentState>();
            var acceptedOperations = new List<EditOperation>(operations.Count);
            foreach (EditOperation operation in operations)
            {
                if (!workingDocuments.TryGetValue(operation.DocumentID, out DocumentState? state))
                {
                    state = CloneState(GetDocumentState(operation.DocumentID));
                    workingDocuments.Add(operation.DocumentID, state);
                }

                if (operation.BaseRevision < 0)
                    operation.BaseRevision = state.CurrentRevision;
                if (operation.BaseRevision < state.MinimumSupportedBaseRevision)
                {
                    if (discardPreRestoreOperations)
                        continue;
                    throw new InvalidOperationException(
                        $"Operation base revision {operation.BaseRevision} predates the restored document state.");
                }
                if (operation.BaseRevision > state.CurrentRevision)
                    throw new InvalidOperationException(
                        $"Operation base revision {operation.BaseRevision} is ahead of the current document revision.");

                foreach (EditOperation prior in state.History
                             .Where(item => item.AppliedRevision > operation.BaseRevision)
                             .OrderBy(item => item.AppliedRevision))
                    OperationTransformer.Transform(operation, prior);

                state.Content = operation.Apply(state.Content);
                operation.AppliedRevision = ++state.CurrentRevision;
                state.History.Add(CloneOperation(operation));
                acceptedOperations.Add(operation);
            }

            if (acceptedOperations.Count == 0)
                return Array.Empty<EditOperation>();

            _dao.InsertOperations(acceptedOperations);
            foreach ((int documentId, DocumentState state) in workingDocuments)
                _documents[documentId] = state;
            return acceptedOperations;
        }
    }

    public string GetDocumentSnapshot(int documentId)
    {
        lock (_mergeLock)
            return GetDocumentState(documentId).Content;
    }

    public (string Content, long Revision) GetDocumentSnapshotAndRevision(int documentId)
    {
        lock (_mergeLock)
        {
            DocumentState state = GetDocumentState(documentId);
            return (state.Content, state.CurrentRevision);
        }
    }

    public long GetDocumentRevision(int documentId)
    {
        lock (_mergeLock)
            return GetDocumentState(documentId).CurrentRevision;
    }

    public bool LockSection(int documentId, int startIndex, int endIndex, int sessionId)
    {
        if (startIndex < 0 || endIndex < startIndex)
            throw new ArgumentException("Invalid section range.");
        if (!_dao.DocumentExists(documentId))
            throw new DocumentNotFoundException(documentId);

        lock (_sectionLockGate)
        {
            var documentLocks = _locks.GetOrAdd(documentId, _ => new ConcurrentDictionary<string, int>());
            foreach (var existing in documentLocks)
            {
                string[] parts = existing.Key.Split(':');
                int existingStart = int.Parse(parts[0]);
                int existingEnd = int.Parse(parts[1]);
                if (startIndex < existingEnd && existingStart < endIndex)
                    return false;
            }
            documentLocks[$"{startIndex}:{endIndex}"] = sessionId;
            return true;
        }
    }

    public void UnlockSection(int documentId, int startIndex, int endIndex)
    {
        lock (_sectionLockGate)
        {
            if (_locks.TryGetValue(documentId, out var documentLocks))
                documentLocks.TryRemove($"{startIndex}:{endIndex}", out _);
        }
    }

    public void RestoreVersion(int documentId, int snapshotId)
    {
        lock (_mergeLock)
        {
            _ = GetDocumentState(documentId);
            DocumentSnapshot? snapshot = _dao.GetSnapshot(snapshotId);
            if (snapshot is null || snapshot.DocumentID != documentId)
                throw new InvalidOperationException("The snapshot does not belong to this document.");

            DocumentRevisionState revisionState = _dao.SetDocumentContent(documentId, snapshot.SnapshotContent);
            _documents[documentId] = new DocumentState(
                snapshot.SnapshotContent,
                revisionState.CurrentRevision,
                revisionState.MinimumSupportedBaseRevision,
                new List<EditOperation>());
        }
    }

    private DocumentState GetDocumentState(int documentId)
    {
        if (_documents.TryGetValue(documentId, out DocumentState? state))
            return state;
        if (!_dao.DocumentExists(documentId))
            throw new DocumentNotFoundException(documentId);

        DocumentRevisionState revisionState = _dao.GetRevisionState(documentId);
        DocumentSnapshot? snapshot = _dao.GetLatestSnapshot(documentId);
        IReadOnlyList<EditOperation> history =
            _dao.GetOperationsAfterRevision(documentId, revisionState.MinimumSupportedBaseRevision)
            ?? Array.Empty<EditOperation>();
        string content = snapshot?.SnapshotContent ?? "";
        long snapshotRevision = snapshot?.Revision ?? 0;
        foreach (EditOperation operation in history
                     .Where(item => item.AppliedRevision > snapshotRevision)
                     .OrderBy(item => item.AppliedRevision))
            content = operation.Apply(content);
        state = new DocumentState(
            content,
            revisionState.CurrentRevision,
            revisionState.MinimumSupportedBaseRevision,
            history.Select(CloneOperation).ToList());
        _documents.Add(documentId, state);
        return state;
    }

    private void ReleaseLocksForSession(int sessionId)
    {
        lock (_sectionLockGate)
        {
            foreach (ConcurrentDictionary<string, int> documentLocks in _locks.Values)
            {
                foreach (KeyValuePair<string, int> sectionLock in documentLocks)
                {
                    if (sectionLock.Value == sessionId)
                        documentLocks.TryRemove(sectionLock.Key, out _);
                }
            }
        }
    }

    private static DocumentState CloneState(DocumentState state) =>
        new(state.Content, state.CurrentRevision, state.MinimumSupportedBaseRevision,
            state.History.Select(CloneOperation).ToList());

    private static EditOperation CloneOperation(EditOperation operation)
    {
        EditOperation clone = operation switch
        {
            InsertOperation => new InsertOperation(),
            DeleteOperation => new DeleteOperation(),
            _ => throw new ArgumentException("Unsupported edit operation type.")
        };
        clone.OperationID = operation.OperationID;
        clone.DocumentID = operation.DocumentID;
        clone.SessionID = operation.SessionID;
        clone.BaseRevision = operation.BaseRevision;
        clone.AppliedRevision = operation.AppliedRevision;
        clone.ClientOperationId = operation.ClientOperationId;
        clone.PositionIndex = operation.PositionIndex;
        clone.Content = operation.Content;
        clone.AppliedAt = operation.AppliedAt;
        return clone;
    }

    private sealed class DocumentState(
        string content,
        long currentRevision,
        long minimumSupportedBaseRevision,
        List<EditOperation> history)
    {
        public string Content { get; set; } = content;
        public long CurrentRevision { get; set; } = currentRevision;
        public long MinimumSupportedBaseRevision { get; } = minimumSupportedBaseRevision;
        public List<EditOperation> History { get; } = history;
    }
}
