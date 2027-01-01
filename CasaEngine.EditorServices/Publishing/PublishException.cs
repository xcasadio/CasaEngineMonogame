namespace CasaEngine.EditorServices.Publishing;

/// <summary>A publication that cannot be made; the message is for the author of the game.</summary>
public sealed class PublishException : Exception
{
    public PublishException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
