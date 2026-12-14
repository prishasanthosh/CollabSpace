namespace CollabSpace.Exceptions;

public class SessionExpiredException : Exception
{
    public SessionExpiredException(int sessionId)
        : base($"Session with ID {sessionId} has expired.") { }
}
