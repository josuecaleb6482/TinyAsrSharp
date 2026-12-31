using TinyAsrSharp.Internal;

namespace TinyAsrSharp;

/// <summary>A consecutive part of a transcript, cut at a pause.</summary>
public sealed class TranscriptionSegment
{
    /// <summary>Gets the words of the segment.</summary>
    public required IReadOnlyList<TranscribedWord> Words { get; init; }

    /// <summary>Gets the text of the segment.</summary>
    public string Text => WordJoiner.Join(Words).Trim();

    /// <summary>Gets when the first word starts.</summary>
    public TimeSpan Start => Words.FirstOrDefault(static w => !w.IsLineBreak)?.Start ?? TimeSpan.Zero;

    /// <summary>Gets when the last word ends.</summary>
    public TimeSpan End => Words.LastOrDefault(static w => !w.IsLineBreak)?.End ?? TimeSpan.Zero;

    /// <summary>Returns <see cref="Text"/>.</summary>
    /// <returns>The text of the segment.</returns>
    public override string ToString() => Text;
}
