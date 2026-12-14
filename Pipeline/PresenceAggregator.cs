using CollabSpace.Service;

namespace CollabSpace.Pipeline;

public sealed class PresenceAggregator
{
    private readonly SessionRegistry _registry;

    public PresenceAggregator(SessionRegistry registry) => _registry = registry;

    public async Task<IReadOnlyDictionary<int, IReadOnlyList<string>>> GetPresenceAsync(
        IEnumerable<int> documentIds)
    {
        var tasks = documentIds.Distinct().Select(documentId => Task.Run(() =>
            new KeyValuePair<int, IReadOnlyList<string>>(
                documentId,
                _registry.GetByDocument(documentId)
                    .OrderBy(session => session.UserID)
                    .Select(session => session.UserID.ToString())
                    .ToList())));
        var results = await Task.WhenAll(tasks);
        return results.ToDictionary(x => x.Key, x => x.Value);
    }
}
