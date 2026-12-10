
namespace CollabSpace.Entities
{
    public class DeleteOperation : EditOperation
    {
        public string DeletedText { get; set; }
        public int Position { get; set; }

        public DeleteOperation()
        {
        }

        public DeleteOperation(int editOperationID, int documentID,
                               int userID, DateTime timestamp,
                               string deletedText, int position)
            : base(editOperationID, documentID, userID, timestamp)
        {
            DeletedText = deletedText;
            Position = position;
        }

        public override void ApplyOperation()
        {
            Console.WriteLine("Delete Operation");
            Console.WriteLine("Deleted Text: " + DeletedText);
            Console.WriteLine("Position: " + Position);
        }
    }
}
