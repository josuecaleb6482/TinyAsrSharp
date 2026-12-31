namespace TinyAsrSharp;

/// <summary>The base class of the errors specific to this library.</summary>
public class TinyAsrException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="TinyAsrException"/> class.</summary>
    public TinyAsrException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TinyAsrException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    public TinyAsrException(string? message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="TinyAsrException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public TinyAsrException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
