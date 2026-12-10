
namespace CollabSpace.Entities
{
    public abstract class EditOperation
    {
        public int EditOperationID { get; set; }
        public int DocumentID { get; set; }
        public int UserID { get; set; }
        public DateTime Timestamp { get; set; }

        public EditOperation()
        {
        }

        public EditOperation(int editOperationID, int documentID,
                             int userID, DateTime timestamp)
        {
            EditOperationID = editOperationID;
            DocumentID = documentID;
            UserID = userID;
            Timestamp = timestamp;
        }

        public abstract void ApplyOperation();
    }
}
