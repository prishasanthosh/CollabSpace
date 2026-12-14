using CollabSpace.Entity;

namespace CollabSpace.Service;

public static class OperationTransformer
{
    public static EditOperation Transform(EditOperation incoming, EditOperation alreadyApplied)
    {
        return (incoming, alreadyApplied) switch
        {
            (InsertOperation insert, InsertOperation priorInsert) =>
                TransformInsertAgainstInsert(insert, priorInsert),
            (InsertOperation insert, DeleteOperation priorDelete) =>
                TransformInsertAgainstDelete(insert, priorDelete),
            (DeleteOperation delete, InsertOperation priorInsert) =>
                TransformDeleteAgainstInsert(delete, priorInsert),
            (DeleteOperation delete, DeleteOperation priorDelete) =>
                TransformDeleteAgainstDelete(delete, priorDelete),
            _ => throw new ArgumentException("Unsupported edit operation type.")
        };
    }

    private static EditOperation TransformInsertAgainstInsert(
        InsertOperation incoming,
        InsertOperation prior)
    {
        bool priorComesFirst = prior.PositionIndex < incoming.PositionIndex ||
            (prior.PositionIndex == incoming.PositionIndex && CompareOrder(prior, incoming) < 0);
        if (priorComesFirst)
            incoming.PositionIndex += prior.Content.Length;
        return incoming;
    }

    private static EditOperation TransformInsertAgainstDelete(
        InsertOperation incoming,
        DeleteOperation prior)
    {
        int priorEnd = prior.PositionIndex + prior.Content.Length;
        if (incoming.PositionIndex >= priorEnd)
            incoming.PositionIndex -= prior.Content.Length;
        else if (incoming.PositionIndex >= prior.PositionIndex)
            incoming.Content = "";
        return incoming;
    }

    private static EditOperation TransformDeleteAgainstInsert(
        DeleteOperation incoming,
        InsertOperation prior)
    {
        int start = incoming.PositionIndex;
        int end = start + incoming.Content.Length;
        if (prior.PositionIndex < start)
        {
            incoming.PositionIndex += prior.Content.Length;
        }
        else if (prior.PositionIndex < end)
        {
            incoming.Content = incoming.Content.Insert(
                prior.PositionIndex - start, prior.Content);
        }
        return incoming;
    }

    private static EditOperation TransformDeleteAgainstDelete(
        DeleteOperation incoming,
        DeleteOperation prior)
    {
        int start = incoming.PositionIndex;
        int end = start + incoming.Content.Length;
        int priorStart = prior.PositionIndex;
        int priorEnd = priorStart + prior.Content.Length;

        if (priorEnd <= start)
        {
            incoming.PositionIndex -= prior.Content.Length;
            return incoming;
        }
        if (priorStart >= end)
            return incoming;

        int retainedPrefixLength = Math.Max(0, priorStart - start);
        int removedPrefixLength = Math.Max(0, priorEnd - start);
        string transformedContent = retainedPrefixLength >= incoming.Content.Length
            ? ""
            : incoming.Content[..retainedPrefixLength] +
              (removedPrefixLength < incoming.Content.Length
                  ? incoming.Content[removedPrefixLength..]
                  : "");

        incoming.PositionIndex = priorStart < start ? priorStart : start;
        incoming.Content = transformedContent;
        return incoming;
    }

    private static int CompareOrder(EditOperation left, EditOperation right)
    {
        int sessionOrder = left.SessionID.CompareTo(right.SessionID);
        return sessionOrder != 0
            ? sessionOrder
            : left.ClientOperationId.CompareTo(right.ClientOperationId);
    }
}
