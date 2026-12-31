namespace TinyAsrSharp;

/// <summary>The audio is not in a format that <see cref="TinyAsrAudio"/> can read.</summary>
public sealed class TinyAsrAudioFormatException : TinyAsrException
{
    internal TinyAsrAudioFormatException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
