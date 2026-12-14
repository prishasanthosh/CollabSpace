namespace CollabSpace.Entity;

public class Document
{
    private string _title = "";
    public Document() { }
    public Document(int documentId, string title, int ownerId, DateTime createdAt)
    {
        DocumentID = documentId;
        Title = title;
        OwnerID = ownerId;
        CreatedAt = createdAt;
    }
    public int DocumentID { get; set; }
    public string Title
    {
        get => _title;
        set => _title = !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : throw new ArgumentException("Document title is required.");
    }
    public int OwnerID { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
