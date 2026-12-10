
namespace CollabSpace.Entities
{
    public class User
    {
        public int UserID { get; set; }
        public string Username { get; set; }
        public string Email { get; set; }
        public string PasswordHash { get; set; }
        public DateTime CreatedAt { get; set; }

        public User()
        {
        }

        public User(int userID, string username, string email,
                    string passwordHash, DateTime createdAt)
        {
            UserID = userID;
            Username = username;
            Email = email;
            PasswordHash = passwordHash;
            CreatedAt = createdAt;
        }

        public void DisplayUser()
        {
            Console.WriteLine("User ID: " + UserID);
            Console.WriteLine("Username: " + Username);
            Console.WriteLine("Email: " + Email);
            Console.WriteLine("Created At: " + CreatedAt);
        }
    }
}
