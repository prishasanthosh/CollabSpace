using CollabSpace.Entities;
namespace CollabSpace.ConsoleApp
{
    internal class Program
    {
        static void Main(string[] args)
        {
            // 1. Create a User
            User user = new User(
                1,
                "Prisha",
                "prisha@example.com",
                "hashed_password",
                DateTime.Now
            );

            Console.WriteLine("===== USER DETAILS =====");
            user.DisplayUser();


            // 2. Create a Document
            Document document = new Document(
                101,
                "CollabSpace Project",
                "Collaborative document editing system",
                user.UserID,
                DateTime.Now,
                DateTime.Now
            );

            Console.WriteLine("\n===== DOCUMENT DETAILS =====");
            document.DisplayDocument();


            // 3. Create a Session
            Session session = new Session(
                1,
                user.UserID,
                document.DocumentID,
                DateTime.Now,
                null,
                true
            );

            Console.WriteLine("\n===== SESSION DETAILS =====");
            session.DisplaySession();


            // 4. Demonstrate Polymorphism
            List<EditOperation> operations = new List<EditOperation>();

            operations.Add(new InsertOperation(
                1, 101, 1, DateTime.Now, "Hello!", 0
            ));

            operations.Add(new DeleteOperation(
                2, 101, 1, DateTime.Now, "Old Text", 5
            ));

            Console.WriteLine("\n===== EDIT OPERATIONS =====");

            foreach (EditOperation operation in operations)
            {
                operation.ApplyOperation();
                Console.WriteLine("--------------------");
            }


            // 5. Create a Document Snapshot
            DocumentSnapshot snapshot = new DocumentSnapshot(
                1,
                document.DocumentID,
                document.Content,
                DateTime.Now
            );

            Console.WriteLine("\n===== DOCUMENT SNAPSHOT =====");
            snapshot.DisplaySnapshot();


            // 6. Demonstrate Encapsulation
            Console.WriteLine("\n===== VALIDATION TEST =====");

            try
            {
                document.Title = "";
            }
            catch (ArgumentException ex)
            {
                Console.WriteLine(ex.Message);
            }


        }
    }
}
