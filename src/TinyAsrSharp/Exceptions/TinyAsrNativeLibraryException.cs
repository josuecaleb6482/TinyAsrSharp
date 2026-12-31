namespace TinyAsrSharp;

/// <summary>The native TinyASR library is missing for this platform, or is not the version that this package needs.</summary>
public sealed class TinyAsrNativeLibraryException : TinyAsrException
{
    internal TinyAsrNativeLibraryException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
