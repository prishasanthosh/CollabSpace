using System.Timers;
using CollabSpace.Service;

namespace CollabSpace.Pipeline;

public sealed class StaleSessionSweeper : IDisposable
{
    private readonly System.Timers.Timer _timer;
    private readonly SessionRegistry _registry;
    private readonly ICollabSpaceService _service;
    private readonly TimeSpan _inactivityTimeout;

    public StaleSessionSweeper(
        SessionRegistry registry,
        ICollabSpaceService service,
        TimeSpan? inactivityTimeout = null,
        TimeSpan? sweepInterval = null)
    {
        _registry = registry;
        _service = service;
        _inactivityTimeout = inactivityTimeout ?? TimeSpan.FromMinutes(2);
        TimeSpan interval = sweepInterval ?? TimeSpan.FromSeconds(30);
        if (_inactivityTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(inactivityTimeout), "Session timeout must be greater than zero.");
        if (interval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(sweepInterval), "Sweep interval must be greater than zero.");
        _timer = new System.Timers.Timer(interval.TotalMilliseconds);
        _timer.Elapsed += Sweep;
        _timer.AutoReset = true;
    }

    public void Start() => _timer.Start();
    public void Stop() => _timer.Stop();

    private void Sweep(object? sender, ElapsedEventArgs e)
    {
        foreach (var session in _registry.GetStale(DateTime.UtcNow, _inactivityTimeout))
        {
            _service.CloseSession(session.SessionID);
            session.Status = "Closed";
            _registry.Close(session.SessionID);
        }
    }

    public void Dispose() => _timer.Dispose();
}
