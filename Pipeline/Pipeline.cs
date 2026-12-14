using System.Diagnostics;
using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Threading.Channels;
using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Service;

namespace CollabSpace.Pipeline;

public sealed class Pipeline
{
    private const string _simulatedUpdatePrefix = "\nLive update: ";
    private static readonly string[] _simulatedUpdates =
    {
        "The team shared the latest project notes.",
        "Editors reviewed the document and agreed on the next steps.",
        "Project members added a clear update for the team."
    };

    private readonly ICollabSpaceService _service;
    private readonly ICollabSpaceDao _dao;
    private readonly IReadOnlyList<Session> _sessions;
    private readonly SessionRegistry _sessionRegistry;
    private readonly ConcurrentDictionary<int, string> _lastBroadcastSnapshots = new();
    private readonly ConcurrentDictionary<int, byte> _sessionsWithMergedOperations = new();
    private readonly IReadOnlyDictionary<int, Channel<BroadcastMessage>> _outboxes;
    private readonly CancellationTokenSource _cts = new();
    private readonly object _throughputLock = new();
    private readonly Channel<QueuedOperation> _channel =
        Channel.CreateBounded<QueuedOperation>(new BoundedChannelOptions(500)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        });
    private int _mergedOperations;
    private int _persistedBatchCount;
    private int _broadcastCount;
    private int _discardedStaleOperations;
    private double _maximumLatencyMs;
    private int _sampleOperationCount;
    private long _sampleStartedAt = Stopwatch.GetTimestamp();

    public int MergedOperations => Volatile.Read(ref _mergedOperations);
    public int PersistedBatchCount => Volatile.Read(ref _persistedBatchCount);
    public int BroadcastCount => Volatile.Read(ref _broadcastCount);
    public int DiscardedStaleOperations => Volatile.Read(ref _discardedStaleOperations);
    public int SessionsWithMergedOperations => _sessionsWithMergedOperations.Count;
    public double MaximumLatencyMs => Volatile.Read(ref _maximumLatencyMs);
    public string? GetLastBroadcastSnapshot(int sessionId) =>
        _lastBroadcastSnapshots.TryGetValue(sessionId, out string? snapshot) ? snapshot : null;

    public Pipeline(
        ICollabSpaceService service,
        ICollabSpaceDao dao,
        IReadOnlyList<Session> sessions,
        SessionRegistry sessionRegistry)
    {
        _service = service;
        _dao = dao;
        _sessions = sessions;
        _sessionRegistry = sessionRegistry;
        _outboxes = sessions.ToDictionary(
            session => session.SessionID,
            _ => Channel.CreateBounded<BroadcastMessage>(
                new BoundedChannelOptions(500)
                {
                    FullMode = BoundedChannelFullMode.DropOldest,
                    SingleReader = true,
                    SingleWriter = false
                }));
    }

    public double GetAndResetOperationsPerSecond()
    {
        lock (_throughputLock)
        {
            long now = Stopwatch.GetTimestamp();
            double elapsedSeconds = Stopwatch.GetElapsedTime(_sampleStartedAt, now).TotalSeconds;
            int operations = _sampleOperationCount;
            _sampleOperationCount = 0;
            _sampleStartedAt = now;
            return elapsedSeconds > 0 ? operations / elapsedSeconds : 0;
        }
    }

    public async Task RunAsync()
    {
        if (_sessions.Count == 0)
            throw new InvalidOperationException("The live pipeline requires at least one active editor session.");

        Task[] receivers = _sessions.Select(ReceiveBroadcastsAsync).ToArray();
        Task[] producers = _sessions.Select(ProduceAsync).ToArray();
        Task[] workers = Enumerable.Range(0, 4).Select(_ => ConsumeAsync()).ToArray();
        Task sweeper = RunSweepAsync();
        Exception? failure = null;

        try
        {
            await Task.WhenAll(producers);
        }
        catch (Exception ex)
        {
            failure = ex;
        }
        finally
        {
            _cts.Cancel();
            _channel.Writer.TryComplete();
        }

        try
        {
            await Task.WhenAll(workers);
        }
        catch (Exception ex)
        {
            failure ??= ex;
        }

        try
        {
            await sweeper;
        }
        catch (Exception ex)
        {
            failure ??= ex;
        }

        foreach (Channel<BroadcastMessage> outbox in _outboxes.Values)
            outbox.Writer.TryComplete();

        try
        {
            await Task.WhenAll(receivers);
        }
        catch (Exception ex)
        {
            failure ??= ex;
        }

        if (failure is not null)
            ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private async Task ProduceAsync(Session session)
    {
        try
        {
            while (!_cts.IsCancellationRequested)
            {
                (string content, long revision) =
                    _service.GetDocumentSnapshotAndRevision(session.DocumentID);
                EditOperation operation = CreateSimulatedOperation(content);
                operation.DocumentID = session.DocumentID;
                operation.SessionID = session.SessionID;
                operation.BaseRevision = revision;
                await _channel.Writer.WriteAsync(
                    new QueuedOperation(session, operation, Stopwatch.GetTimestamp()),
                    _cts.Token);
                await Task.Delay(Random.Shared.Next(200, 300), _cts.Token);
            }
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
        }
        catch
        {
            _cts.Cancel();
            throw;
        }
    }

    private static EditOperation CreateSimulatedOperation(string document)
    {
        int lastUpdateStart = document.LastIndexOf(
            _simulatedUpdatePrefix, StringComparison.Ordinal);
        if (lastUpdateStart >= 0)
        {
            return new DeleteOperation
            {
                PositionIndex = lastUpdateStart,
                Content = document[lastUpdateStart..]
            };
        }

        return new InsertOperation
        {
            PositionIndex = document.Length,
            Content = _simulatedUpdatePrefix +
                _simulatedUpdates[Random.Shared.Next(_simulatedUpdates.Length)]
        };
    }

    private async Task ConsumeAsync()
    {
        try
        {
            while (await _channel.Reader.WaitToReadAsync())
            {
                var batch = new List<QueuedOperation>(50);
                if (!_channel.Reader.TryRead(out QueuedOperation? first))
                    continue;
                batch.Add(first);

                await Task.Delay(5);
                while (batch.Count < 50 && _channel.Reader.TryRead(out QueuedOperation? next))
                    batch.Add(next);

                IReadOnlyList<EditOperation> mergedOperations =
                    _service.SubmitOperations(batch.Select(item => item.Operation).ToArray());
                int discardedCount = batch.Count - mergedOperations.Count;
                if (discardedCount > 0)
                {
                    Interlocked.Add(ref _discardedStaleOperations, discardedCount);
                    var acceptedOperations = new HashSet<EditOperation>(mergedOperations);
                    batch = batch.Where(item => acceptedOperations.Contains(item.Operation)).ToList();
                }
                if (batch.Count == 0)
                    continue;

                Interlocked.Increment(ref _persistedBatchCount);
                var operationsByDocument = batch.GroupBy(item => item.Session.DocumentID).ToArray();
                var latestSnapshots = operationsByDocument.ToDictionary(
                    group => group.Key,
                    group => _service.GetDocumentSnapshot(group.Key));
                var recipients = operationsByDocument.SelectMany(group =>
                        _sessionRegistry.GetByDocument(group.Key)
                            .Where(peer => group.Any(item => item.Session.SessionID != peer.SessionID))
                            .Select(peer => new { DocumentId = group.Key, Peer = peer }))
                    .ToArray();
                await Task.WhenAll(recipients.Select(target =>
                    BroadcastAsync(target.Peer.SessionID, latestSnapshots[target.DocumentId])));
                int logicalBroadcasts = batch.Sum(item =>
                    _sessionRegistry.GetByDocument(item.Session.DocumentID)
                        .Count(peer => peer.SessionID != item.Session.SessionID));
                Interlocked.Add(ref _broadcastCount, logicalBroadcasts);

                foreach (QueuedOperation item in batch)
                {
                    _sessionRegistry.Touch(item.Session.SessionID);
                    double latencyMs = Stopwatch.GetElapsedTime(item.SubmittedAt).TotalMilliseconds;
                    UpdateMaximumLatency(latencyMs);
                    Interlocked.Increment(ref _mergedOperations);
                    _sessionsWithMergedOperations.TryAdd(item.Session.SessionID, 0);
                    lock (_throughputLock)
                        _sampleOperationCount++;
                }
            }
        }
        catch
        {
            _cts.Cancel();
            throw;
        }
    }

    private async Task BroadcastAsync(int sessionId, string snapshot)
    {
        await _outboxes[sessionId].Writer.WriteAsync(
            new BroadcastMessage(snapshot));
    }

    private async Task ReceiveBroadcastsAsync(Session session)
    {
        await foreach (BroadcastMessage message in _outboxes[session.SessionID].Reader.ReadAllAsync())
            _lastBroadcastSnapshots[session.SessionID] = message.Snapshot;
    }

    private async Task RunSweepAsync()
    {
        try
        {
            using PeriodicTimer timer = new(TimeSpan.FromSeconds(30));
            while (await timer.WaitForNextTickAsync(_cts.Token))
                _dao.CloseStaleSessions(DateTime.UtcNow.AddMinutes(-2));
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
        }
        catch
        {
            _cts.Cancel();
            throw;
        }
    }

    private void UpdateMaximumLatency(double latencyMs)
        => UpdateMaximum(ref _maximumLatencyMs, latencyMs);

    private void UpdateMaximum(ref double target, double value)
    {
        double current;
        do
        {
            current = Volatile.Read(ref target);
            if (value <= current) return;
        }
        while (Interlocked.CompareExchange(ref target, value, current) != current);
    }

    public void Stop() => _cts.Cancel();

    private sealed record QueuedOperation(Session Session, EditOperation Operation, long SubmittedAt);
    private sealed record BroadcastMessage(string Snapshot);
}
