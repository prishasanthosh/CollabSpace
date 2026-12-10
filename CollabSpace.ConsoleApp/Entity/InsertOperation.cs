
namespace CollabSpace.Entities
{
    public class InsertOperation : EditOperation
    {
        public string InsertedText { get; set; }
        public int Position { get; set; }

        public InsertOperation()
        {
        }

        public InsertOperation(int editOperationID, int documentID,
                               int userID, DateTime timestamp,
                               string insertedText, int position)
            : base(editOperationID, documentID, userID, timestamp)
        {
            InsertedText = insertedText;
            Position = position;
        }

        public override void ApplyOperation()
        {
            Console.WriteLine("Insert Operation");
            Console.WriteLine("Inserted Text: " + InsertedText);
            Console.WriteLine("Position: " + Position);
        }
    }
}
