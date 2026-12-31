using TinyAsrSharp.Internal;

namespace TinyAsrSharp;

/// <summary>The transcript of a recording.</summary>
public sealed class TranscriptionResult
{
    /// <summary>Gets the model's code for the recognized language.</summary>
    public required string Language { get; init; }

    /// <summary>Gets the segments, in order.</summary>
    public required IReadOnlyList<TranscriptionSegment> Segments { get; init; }

    /// <summary>Gets the length of the audio.</summary>
    public TimeSpan Duration { get; init; }

    /// <summary>Gets the words of all the segments.</summary>
    public IEnumerable<TranscribedWord> Words => Segments.SelectMany(static s => s.Words);

    /// <summary>Gets the whole text. It is empty when no speech was heard.</summary>
    public string Text => WordJoiner.Join(Words).Trim();

    /// <summary>Returns <see cref="Text"/>.</summary>
    /// <returns>The whole text.</returns>
    public override string ToString() => Text;
}
