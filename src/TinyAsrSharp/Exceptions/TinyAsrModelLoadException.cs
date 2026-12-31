namespace TinyAsrSharp;

/// <summary>A model file could not be read, is damaged, or is for another version of TinyASR.</summary>
public sealed class TinyAsrModelLoadException : TinyAsrException
{
    internal TinyAsrModelLoadException(string message, string modelPath, Exception? innerException = null)
        : base(message, innerException) => ModelPath = modelPath;

    /// <summary>Gets the path of the model that failed to load.</summary>
    public string ModelPath { get; }
}
