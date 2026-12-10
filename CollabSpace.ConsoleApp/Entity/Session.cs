
namespace CollabSpace.Entities
{
    public class Session
    {
        public int SessionID { get; set; }
        public int UserID { get; set; }
        public int DocumentID { get; set; }
        public DateTime StartedAt { get; set; }
        public DateTime? EndedAt { get; set; }
        public bool IsActive { get; set; }

        public Session()
        {
        }

        public Session(int sessionID, int userID, int documentID,
                       DateTime startedAt, DateTime? endedAt, bool isActive)
        {
            SessionID = sessionID;
            UserID = userID;
            DocumentID = documentID;
            StartedAt = startedAt;
            EndedAt = endedAt;
            IsActive = isActive;
        }

        public void DisplaySession()
        {
            Console.WriteLine("Session ID: " + SessionID);
            Console.WriteLine("User ID: " + UserID);
            Console.WriteLine("Document ID: " + DocumentID);
            Console.WriteLine("Started At: " + StartedAt);
            Console.WriteLine("Ended At: " + (EndedAt.HasValue ? EndedAt.Value.ToString() : "Not ended"));
            Console.WriteLine("Is Active: " + IsActive);
        }
    }
}
