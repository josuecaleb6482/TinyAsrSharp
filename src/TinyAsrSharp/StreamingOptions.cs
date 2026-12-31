namespace TinyAsrSharp;

/// <summary>Settings for a live recognition.</summary>
public sealed class StreamingOptions : TranscriptionOptions
{
    /// <summary>Gets a value indicating whether to save processor time, at the cost of less precise partial results.</summary>
    public bool LowCpu { get; init; }
}
