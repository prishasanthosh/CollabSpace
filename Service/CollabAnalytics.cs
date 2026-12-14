using CollabSpace.Entity;

namespace CollabSpace.Service;

public record DocumentActivity(int DocumentId, int OperationCount);

public static class CollabAnalytics
{
    public static IReadOnlyList<Session> GetSessionsByStatus(IEnumerable<Session> sessions, string status) =>
        sessions.Where(s => s.Status.Equals(status, StringComparison.OrdinalIgnoreCase)).ToList();

    public static IReadOnlyDictionary<string, int> GetOperationCountByType(IEnumerable<EditOperation> operations) =>
        operations.GroupBy(op => op.OpType).ToDictionary(g => g.Key, g => g.Count());

    public static IReadOnlyList<Session> GetStaleSessions(
        IEnumerable<Session> sessions, DateTime now, TimeSpan timeout) =>
        sessions.Where(s => s.Status == "Active" && now - s.LastSeenAt >= timeout).ToList();

    public static IReadOnlyList<DocumentActivity> GetMostActiveDocuments(
        IEnumerable<Document> documents, IEnumerable<EditOperation> operations, int topN)
    {
        if (topN <= 0) return Array.Empty<DocumentActivity>();
        var counts = operations.GroupBy(op => op.DocumentID)
            .Where(g => documents.Any(d => d.DocumentID == g.Key))
            .Select(g => new DocumentActivity(g.Key, g.Count()))
            .OrderByDescending(x => x.OperationCount)
            .ThenBy(x => x.DocumentId)
            .Take(topN)
            .ToList();
        return counts;
    }
}
