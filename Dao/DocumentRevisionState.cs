namespace CollabSpace.Dao;

public sealed record DocumentRevisionState(long CurrentRevision, long MinimumSupportedBaseRevision);
