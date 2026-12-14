namespace CollabSpace.Entity;

public class Session
{
    public Session() { }
    public Session(int sessionId, int documentId, int userId, DateTime connectedAt,
        DateTime lastSeenAt, string status)
    {
        SessionID = sessionId;
        DocumentID = documentId;
        UserID = userId;
        ConnectedAt = connectedAt;
        LastSeenAt = lastSeenAt;
        Status = status;
    }
    public int SessionID { get; set; }
    public int DocumentID { get; set; }
    public int UserID { get; set; }
    public DateTime ConnectedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = "Active";
}
