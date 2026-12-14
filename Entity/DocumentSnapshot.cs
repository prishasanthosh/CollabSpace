namespace CollabSpace.Entity;

public class DocumentSnapshot
{
    public DocumentSnapshot() { }
    public DocumentSnapshot(int snapshotId, int documentId, string snapshotContent, DateTime takenAt)
    {
        SnapshotID = snapshotId;
        DocumentID = documentId;
        SnapshotContent = snapshotContent;
        TakenAt = takenAt;
    }
    public int SnapshotID { get; set; }
    public int DocumentID { get; set; }
    public string SnapshotContent { get; set; } = "";
    public DateTime TakenAt { get; set; } = DateTime.UtcNow;
    public long Revision { get; set; }
}
