namespace CollabSpace.Exceptions;

public class DocumentNotFoundException : Exception
{
    public DocumentNotFoundException(int documentId)
        : base($"Document with ID {documentId} was not found.") { }

    public DocumentNotFoundException(string message, Exception? innerException = null)
        : base(message, innerException) { }
}
