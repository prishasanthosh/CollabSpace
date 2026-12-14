namespace CollabSpace.Entity;

public abstract class EditOperation
{
    private int _positionIndex;
    public long OperationID { get; set; }
    public int DocumentID { get; set; }
    public int SessionID { get; set; }
    public long BaseRevision { get; set; } = -1;
    public long AppliedRevision { get; set; }
    public Guid ClientOperationId { get; set; } = Guid.NewGuid();
    public int PositionIndex
    {
        get => _positionIndex;
        set => _positionIndex = value >= 0
            ? value
            : throw new ArgumentException("Position index cannot be negative.");
    }
    public string Content { get; set; } = "";
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;

    public abstract string OpType { get; }
    public abstract string Apply(string document);
}
