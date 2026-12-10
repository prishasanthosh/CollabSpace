
namespace CollabSpace.Entities
{
    public class Document
    {
        public int DocumentID { get; set; }
        private string _title = string.Empty;

        public string Title
        {
            get
            {
                return _title;
            }
            set
            {
                if (string.IsNullOrWhiteSpace(value))
                {
                    throw new ArgumentException("Document title cannot be empty.");
                }

                _title = value;
            }
        }
        public string Content { get; set; }
        public int OwnerID { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public Document()
        {
        }

        public Document(int documentID, string title, string content,
                        int ownerID, DateTime createdAt, DateTime updatedAt)
        {
            DocumentID = documentID;
            Title = title;
            Content = content;
            OwnerID = ownerID;
            CreatedAt = createdAt;
            UpdatedAt = updatedAt;
        }

        public void DisplayDocument()
        {
            Console.WriteLine("Document ID: " + DocumentID);
            Console.WriteLine("Title: " + Title);
            Console.WriteLine("Content: " + Content);
            Console.WriteLine("Owner ID: " + OwnerID);
            Console.WriteLine("Created At: " + CreatedAt);
            Console.WriteLine("Updated At: " + UpdatedAt);
        }
    }
}
