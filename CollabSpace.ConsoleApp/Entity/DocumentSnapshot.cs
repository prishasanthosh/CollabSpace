
namespace CollabSpace.Entities
{
    public class DocumentSnapshot
    {
        public int SnapshotID { get; set; }
        public int DocumentID { get; set; }
        public string SnapshotContent { get; set; }
        public DateTime TakenAt { get; set; }

        public DocumentSnapshot()
        {
        }

        public DocumentSnapshot(int snapshotID, int documentID,
                                string snapshotContent, DateTime takenAt)
        {
            SnapshotID = snapshotID;
            DocumentID = documentID;
            SnapshotContent = snapshotContent;
            TakenAt = takenAt;
        }

        public void DisplaySnapshot()
        {
            Console.WriteLine("Snapshot ID: " + SnapshotID);
            Console.WriteLine("Document ID: " + DocumentID);
            Console.WriteLine("Snapshot Content: " + SnapshotContent);
            Console.WriteLine("Taken At: " + TakenAt);
        }
    }
}