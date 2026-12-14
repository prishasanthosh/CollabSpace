namespace CollabSpace.Entity;

public class InsertOperation : EditOperation
{
    public override string OpType => "Insert";

    public override string Apply(string document)
    {
        int position = Math.Clamp(PositionIndex, 0, document.Length);
        return document.Insert(position, Content);
    }
}
