namespace TinyAsrSharp;

/// <summary>A model file could not be read, is damaged, or is for another version of TinyASR.</summary>
public sealed class TinyAsrModelLoadException : TinyAsrException
{
    /// <summary>Initializes a new instance of the <see cref="TinyAsrModelLoadException"/> class.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="modelPath">The path, or the address, of the model that failed to load.</param>
    /// <param name="innerException">The cause.</param>
    public TinyAsrModelLoadException(string message, string modelPath, Exception? innerException = null)
        : base(message, innerException) => ModelPath = modelPath;

    /// <summary>Gets the path, or the address, of the model that failed to load.</summary>
    public string ModelPath { get; }
}
