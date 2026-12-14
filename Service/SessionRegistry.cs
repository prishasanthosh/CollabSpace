using System.Collections.Concurrent;
using CollabSpace.Entity;

namespace CollabSpace.Service;

public sealed class SessionRegistry
{
    private readonly ConcurrentDictionary<int, Session> _sessions = new();

    public void Add(Session session) => _sessions[session.SessionID] = session;

    public void Touch(int sessionId) =>
        _sessions.AddOrUpdate(sessionId,
            _ => throw new InvalidOperationException("Session is not registered."),
            (_, session) =>
            {
                session.LastSeenAt = DateTime.UtcNow;
                return session;
            });

    public void Close(int sessionId) =>
        _sessions.TryRemove(sessionId, out _);

    public IReadOnlyList<Session> GetByDocument(int documentId) =>
        _sessions.Values.Where(s => s.DocumentID == documentId && s.Status == "Active").ToList();

    public IReadOnlyList<Session> GetStale(DateTime now, TimeSpan timeout) =>
        CollabAnalytics.GetStaleSessions(_sessions.Values, now, timeout).ToList();
}
