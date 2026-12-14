namespace CollabSpace.Entity;

public class DeleteOperation : EditOperation
{
    public override string OpType => "Delete";

    public override string Apply(string document)
    {
        int position = Math.Clamp(PositionIndex, 0, document.Length);
        int length = Math.Min(Content.Length, document.Length - position);
        return document.Remove(position, length);
    }
}
