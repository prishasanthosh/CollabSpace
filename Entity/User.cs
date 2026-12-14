namespace CollabSpace.Entity;

public class User
{
    private string _firstName = "";
    private string _lastName = "";
    private string _email = "";
    public User() { }
    public User(int userId, string firstName, string lastName, string email)
    {
        UserID = userId;
        FirstName = firstName;
        LastName = lastName;
        Email = email;
    }

    public int UserID { get; set; }
    public string FirstName
    {
        get => _firstName;
        set => _firstName = !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : throw new ArgumentException("First name is required.");
    }
    public string LastName
    {
        get => _lastName;
        set => _lastName = !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : throw new ArgumentException("Last name is required.");
    }
    public string Email
    {
        get => _email;
        set => _email = value.Contains('@') ? value.Trim()
            : throw new ArgumentException("Email must contain '@'.");
    }
}
