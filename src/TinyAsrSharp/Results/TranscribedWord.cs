namespace TinyAsrSharp;

/// <summary>A recognized word with its times.</summary>
public sealed class TranscribedWord
{
    /// <summary>Gets the word, with its punctuation.</summary>
    public required string Text { get; init; }

    /// <summary>Gets when the word starts, from the start of the audio.</summary>
    public TimeSpan Start { get; init; }

    /// <summary>Gets when the word ends, from the start of the audio.</summary>
    public TimeSpan End { get; init; }

    /// <summary>
    /// Gets a value indicating whether the word is written without a space before it, as Chinese characters and Khmer
    /// syllables are.
    /// </summary>
    public bool IsJoinedToPrevious { get; init; }

    /// <summary>
    /// Gets a value indicating whether this is not a word but a line or paragraph break. There are breaks only when
    /// <see cref="TinyAsrOptions.ParagraphModelPath"/> is set.
    /// </summary>
    public bool IsLineBreak => Text.Length > 0 && Text.All(static c => c == '\n');

    /// <summary>Returns <see cref="Text"/>.</summary>
    /// <returns>The word.</returns>
    public override string ToString() => Text;
}
