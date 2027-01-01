namespace TinyAsrSharp;

/// <summary>The audio is not in a format that can be read.</summary>
public sealed class TinyAsrAudioFormatException : TinyAsrException
{
    /// <summary>Initializes a new instance of the <see cref="TinyAsrAudioFormatException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public TinyAsrAudioFormatException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
