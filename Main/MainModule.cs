using CollabSpace.Dao;
using CollabSpace.Entity;
using CollabSpace.Exceptions;
using CollabSpace.Pipeline;
using CollabSpace.Service;
using CollabSpace.Util;
using LivePipeline = CollabSpace.Pipeline.Pipeline;
using PresenceAggregator = CollabSpace.Pipeline.PresenceAggregator;
using StaleSessionSweeper = CollabSpace.Pipeline.StaleSessionSweeper;

namespace CollabSpace.Main;

public static class MainModule
{
    private const int _simulatedEditorCount = 30;
    private const int _sharedDocumentCount = 10;

    public static async Task Main(string[] args)
    {
        Console.WriteLine("CollabSpace - Real-Time Collaborative Document Editing");

        ICollabSpaceDao dao = new CollabSpaceDaoImpl();
        ICollabSpaceService service = new CollabSpaceServiceImpl(dao);
        var sessions = new List<Session>();
        var sessionRegistry = new SessionRegistry();
        var presenceAggregator = new PresenceAggregator(sessionRegistry);
        LivePipeline? pipeline = null;
        Task? pipelineTask = null;
        StaleSessionSweeper? staleSessionSweeper = null;

        try
        {
            IReadOnlyList<Document> documents = dao.GetDocuments();
            IReadOnlyList<User> users = dao.GetUsers();
            if (documents.Count < _sharedDocumentCount || users.Count == 0)
                throw new InvalidOperationException(
                    $"The live demo needs at least {_sharedDocumentCount} documents and one user in the database. " +
                    "Run sql/01_schema_and_data.sql to load the sample data.");

            Document[] sharedDocuments = documents.Take(_sharedDocumentCount).ToArray();
            sessions.AddRange(CreateEditorSessions(sharedDocuments, users, service, sessionRegistry));

            staleSessionSweeper = new StaleSessionSweeper(sessionRegistry, service);
            staleSessionSweeper.Start();
            pipeline = new LivePipeline(service, dao, sessions, sessionRegistry);
            pipelineTask = pipeline.RunAsync();

            while (true)
            {
                string choice = await ReadChoiceAsync(
                    dao, sharedDocuments, users, sessionRegistry, presenceAggregator, pipeline, pipelineTask);
                bool showResult = true;
                try
                {
                    switch (choice)
                    {
                        case "1":
                            showResult = false;
                            break;
                        case "2":
                            int viewId = ReadDocumentId();
                            Console.WriteLine(service.GetDocumentSnapshot(viewId));
                            break;
                        case "3":
                            int documentId = ReadDocumentId();
                            int snapshotId = ReadSnapshotId();
                            service.RestoreVersion(documentId, snapshotId);
                            Console.WriteLine("Document restored.");
                            break;
                        case "4":
                            RunDomainDemo();
                            break;
                        case "5":
                            RunAnalyticsDemo();
                            break;
                        case "6":
                            await RunSessionLifecycleDemoAsync(dao, sharedDocuments[0].DocumentID, users[0].UserID);
                            break;
                        case "0":
                            return;
                        default:
                            Console.WriteLine("Invalid option.");
                            break;
                    }
                }
                catch (DocumentNotFoundException ex)
                {
                    Console.WriteLine($"Error: {ex.Message}");
                }
                catch (SessionExpiredException ex)
                {
                    Console.WriteLine($"Error: {ex.Message}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error: {ex.Message}");
                }

                if (showResult && !Console.IsInputRedirected)
                {
                    Console.WriteLine("\nPress any key to return to the dashboard.");
                    Console.ReadKey(intercept: true);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Application error: {ex.Message}");
        }
        finally
        {
            staleSessionSweeper?.Stop();
            staleSessionSweeper?.Dispose();
            pipeline?.Stop();
            if (pipelineTask is not null)
            {
                try
                {
                    await pipelineTask;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Pipeline error: {ex.GetBaseException().Message}");
                }
            }

            foreach (Session session in sessions)
            {
                try
                {
                    service.CloseSession(session.SessionID);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Could not close session {session.SessionID}: {ex.Message}");
                }
            }
            DBConnection.Close();
        }
    }

    private static IReadOnlyList<Session> CreateEditorSessions(
        IReadOnlyList<Document> sharedDocuments,
        IReadOnlyList<User> users,
        ICollabSpaceService service,
        SessionRegistry sessionRegistry)
    {
        var sessions = new List<Session>(_simulatedEditorCount);
        for (int i = 0; i < _simulatedEditorCount; i++)
        {
            int documentIndex = i % _sharedDocumentCount;
            User user = users[(documentIndex + i / _sharedDocumentCount) % users.Count];
            Session session = service.OpenSession(sharedDocuments[documentIndex].DocumentID, user.UserID);
            sessions.Add(session);
            sessionRegistry.Add(session);
        }

        return sessions;
    }

    private static async Task<string> ReadChoiceAsync(
        ICollabSpaceDao dao,
        IReadOnlyList<Document> sharedDocuments,
        IReadOnlyList<User> users,
        SessionRegistry sessionRegistry,
        PresenceAggregator presenceAggregator,
        LivePipeline pipeline,
        Task pipelineTask)
    {
        if (Console.IsInputRedirected)
        {
            await RenderDashboardAsync(
                dao, sharedDocuments, users, sessionRegistry, presenceAggregator, pipeline);
            return Console.ReadLine()?.Trim() ?? "";
        }

        DateTime nextRefresh = DateTime.MinValue;
        while (true)
        {
            if (pipelineTask.IsFaulted)
                await pipelineTask;

            if (DateTime.UtcNow >= nextRefresh)
            {
                await RenderDashboardAsync(
                    dao, sharedDocuments, users, sessionRegistry, presenceAggregator, pipeline);
                nextRefresh = DateTime.UtcNow.AddSeconds(2);
            }

            if (Console.KeyAvailable)
            {
                char key = Console.ReadKey(intercept: true).KeyChar;
                Console.WriteLine(key);
                return key.ToString();
            }

            await Task.Delay(100);
        }
    }

    private static async Task RenderDashboardAsync(
        ICollabSpaceDao dao,
        IReadOnlyList<Document> sharedDocuments,
        IReadOnlyList<User> users,
        SessionRegistry sessionRegistry,
        PresenceAggregator presenceAggregator,
        LivePipeline pipeline)
    {
        if (!Console.IsOutputRedirected)
            Console.Clear();

        Console.WriteLine("CollabSpace - Live Collaborative Editing Dashboard");
        Console.WriteLine($"Updated: {DateTime.Now:T}");
        Console.WriteLine($"Active simulated sessions: {sharedDocuments.Sum(document => sessionRegistry.GetByDocument(document.DocumentID).Count)}");
        Console.WriteLine($"Operations merged/second: {pipeline.GetAndResetOperationsPerSecond():F1}");
        Console.WriteLine($"Maximum submit-to-broadcast latency: {pipeline.MaximumLatencyMs:F1} ms");
        Console.WriteLine($"Stale operations discarded after restore: {pipeline.DiscardedStaleOperations}");
        Console.WriteLine("\nLive presence (editors active in the last 2 minutes):");
        IReadOnlyDictionary<int, IReadOnlyList<string>> presence =
            await presenceAggregator.GetPresenceAsync(sharedDocuments.Select(document => document.DocumentID));
        Dictionary<string, string> userNames = users.ToDictionary(
            user => user.UserID.ToString(),
            user => $"{user.FirstName} {user.LastName}");

        foreach (Document document in sharedDocuments)
        {
            string[] names = presence.TryGetValue(document.DocumentID, out IReadOnlyList<string>? userIds)
                ? userIds.Select(id => userNames.TryGetValue(id, out string? name) ? name : $"User {id}").ToArray()
                : Array.Empty<string>();
            string editors = names.Length > 0 ? string.Join(", ", names) : "No active editors";
            Console.WriteLine($"  {document.DocumentID} - {document.Title}: {editors}");
        }

        Console.WriteLine("\n5 most recently active documents:");
        IReadOnlyList<int> recentDocumentIds = dao.GetRecentlyActiveDocumentIds(5);
        Console.WriteLine(recentDocumentIds.Count == 0
            ? "  No edit activity recorded."
            : $"  {string.Join(", ", recentDocumentIds)}");

        Console.WriteLine("\nMenu (press a number):");
        Console.WriteLine("1. Refresh dashboard");
        Console.WriteLine("2. View document snapshot");
        Console.WriteLine("3. Restore snapshot");
        Console.WriteLine("4. Run domain demo");
        Console.WriteLine("5. Run stale-session analytics");
        Console.WriteLine("6. Run session and lock lifecycle demo");
        Console.WriteLine("0. Exit");
        Console.Write("Choose: ");
    }

    private static int ReadDocumentId()
    {
        Console.Write("Document ID: ");
        if (!int.TryParse(Console.ReadLine(), out int documentId))
            throw new ArgumentException("Enter a valid document ID.");
        return documentId;
    }

    private static int ReadSnapshotId()
    {
        Console.Write("Snapshot ID: ");
        if (!int.TryParse(Console.ReadLine(), out int snapshotId))
            throw new ArgumentException("Enter a valid snapshot ID.");
        return snapshotId;
    }

    private static void RunDomainDemo()
    {
        var operations = new List<EditOperation>
        {
            new DeleteOperation { PositionIndex = 5, Content = " world" },
            new InsertOperation { PositionIndex = 5, Content = "!" }
        };
        string document = "Hello world";
        foreach (EditOperation operation in operations)
            document = operation.Apply(document);
        Console.WriteLine($"Polymorphic merge result: {document}");

        try
        {
            _ = new InsertOperation { PositionIndex = -1, Content = "x" };
            Console.WriteLine("Validation demo failed: a negative position was accepted.");
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine($"Invalid edit rejected: {ex.Message}");
        }
    }

    private static void RunAnalyticsDemo()
    {
        var sessions = new[]
        {
            new Session { SessionID = 1, Status = "Active", LastSeenAt = DateTime.UtcNow.AddSeconds(-119) },
            new Session { SessionID = 2, Status = "Active", LastSeenAt = DateTime.UtcNow.AddSeconds(-120) },
            new Session { SessionID = 3, Status = "Active", LastSeenAt = DateTime.UtcNow.AddSeconds(-121) }
        };
        var stale = CollabAnalytics.GetStaleSessions(sessions, DateTime.UtcNow, TimeSpan.FromMinutes(2));
        Console.WriteLine($"Stale sessions: {string.Join(", ", stale.Select(session => session.SessionID))}");
    }

    private static async Task RunSessionLifecycleDemoAsync(
        ICollabSpaceDao dao,
        int documentId,
        int userId)
    {
        TimeSpan demoTimeout = TimeSpan.FromSeconds(3);
        TimeSpan sweepInterval = TimeSpan.FromMilliseconds(200);
        var demoService = new CollabSpaceServiceImpl(dao, demoTimeout);
        var demoRegistry = new SessionRegistry();
        Session? sessionA = null;
        Session? sessionB = null;
        StaleSessionSweeper? sweeper = null;
        bool sessionBHasLock = false;

        try
        {
            sessionA = demoService.OpenSession(documentId, userId);
            sessionB = demoService.OpenSession(documentId, userId);
            demoRegistry.Add(sessionA);
            demoRegistry.Add(sessionB);

            Console.WriteLine($"Session A ({sessionA.SessionID}) opened for document {documentId}.");
            Console.WriteLine($"Session B ({sessionB.SessionID}) opened for document {documentId}.");

            if (!demoService.LockSection(documentId, 0, 5, sessionA.SessionID))
                throw new InvalidOperationException("Session A could not acquire the demonstration lock.");
            Console.WriteLine("Session A acquired section lock [0, 5).");

            if (demoService.LockSection(documentId, 0, 5, sessionB.SessionID))
                throw new InvalidOperationException("Session B acquired a section already locked by Session A.");
            Console.WriteLine("Session B was correctly denied the overlapping lock.");

            sweeper = new StaleSessionSweeper(
                demoRegistry, demoService, demoTimeout, sweepInterval);
            sweeper.Start();
            Console.WriteLine("Session A is idle. Waiting for the 3-second demo timeout...");

            DateTime deadline = DateTime.UtcNow.Add(demoTimeout + TimeSpan.FromSeconds(2));
            while (DateTime.UtcNow < deadline &&
                   demoRegistry.GetByDocument(documentId).Any(session => session.SessionID == sessionA.SessionID))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250));
                if (demoRegistry.GetByDocument(documentId).Any(session => session.SessionID == sessionB.SessionID))
                {
                    demoRegistry.Touch(sessionB.SessionID);
                    dao.UpdateHeartbeat(sessionB.SessionID, DateTime.UtcNow);
                }
            }

            if (demoRegistry.GetByDocument(documentId).Any(session => session.SessionID == sessionA.SessionID))
                throw new TimeoutException("The demo session did not expire within the expected time.");

            Console.WriteLine("Session A expired and its section lock was released.");
            sessionBHasLock = demoService.LockSection(documentId, 0, 5, sessionB.SessionID);
            Console.WriteLine(sessionBHasLock
                ? "Session B acquired the released section lock."
                : "Session B could not acquire the released section lock.");
            if (!sessionBHasLock)
                throw new InvalidOperationException("The released section lock was not available to Session B.");

            try
            {
                demoService.SubmitOperation(
                    sessionA.SessionID,
                    new InsertOperation { PositionIndex = 0, Content = "x" });
                Console.WriteLine("Unexpected: the expired session submitted an operation.");
            }
            catch (SessionExpiredException ex)
            {
                Console.WriteLine($"Expired session operation rejected: {ex.Message}");
            }
        }
        finally
        {
            sweeper?.Stop();
            sweeper?.Dispose();

            if (sessionBHasLock && sessionB is not null)
                demoService.UnlockSection(documentId, 0, 5);
            if (sessionA is not null)
                CloseDemoSession(demoService, sessionA.SessionID);
            if (sessionB is not null)
                CloseDemoSession(demoService, sessionB.SessionID);
        }
    }

    private static void CloseDemoSession(ICollabSpaceService service, int sessionId)
    {
        try
        {
            service.CloseSession(sessionId);
        }
        catch (SessionExpiredException)
        {
            Console.WriteLine($"Session {sessionId} was already closed.");
        }
    }
}
