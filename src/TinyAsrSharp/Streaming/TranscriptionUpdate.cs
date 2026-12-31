using TinyAsrSharp.Internal;

namespace TinyAsrSharp;

/// <summary>
/// Something that changed in a live recognition. Ignore the types you do not know: later versions may add more.
/// </summary>
public abstract class TranscriptionUpdate
{
    private protected TranscriptionUpdate()
    {
    }
}

/// <summary>Final words, to append to the transcript.</summary>
public sealed class TranscriptionCommitted : TranscriptionUpdate
{
    /// <summary>Gets the final words.</summary>
    public required IReadOnlyList<TranscribedWord> Words { get; init; }

    /// <summary>Gets the text of <see cref="Words"/>.</summary>
    public string Text => WordJoiner.Join(Words);
}

/// <summary>
/// The whole transcript again, now with paragraphs. It replaces every word committed before, and is only sent at the end
/// of a session when <see cref="TinyAsrOptions.ParagraphModelPath"/> is set.
/// </summary>
public sealed class TranscriptionReplaced : TranscriptionUpdate
{
    /// <summary>Gets all the words of the session.</summary>
    public required IReadOnlyList<TranscribedWord> Words { get; init; }

    /// <summary>Gets the text of <see cref="Words"/>.</summary>
    public string Text => WordJoiner.Join(Words);
}

/// <summary>Words that are not final yet. They replace those of the previous <see cref="TranscriptionPartial"/>.</summary>
public sealed class TranscriptionPartial : TranscriptionUpdate
{
    /// <summary>Gets the words of the open sentence, already decoded with full context.</summary>
    public required IReadOnlyList<TranscribedWord> Words { get; init; }

    /// <summary>Gets the newest words, which follow <see cref="Words"/> and are the most likely to change.</summary>
    public required IReadOnlyList<TranscribedWord> TentativeWords { get; init; }

    /// <summary>Gets the text of <see cref="Words"/> followed by <see cref="TentativeWords"/>.</summary>
    public string Text => WordJoiner.Join(Words.Concat(TentativeWords));
}

/// <summary>An estimate, made at a pause, of whether the speaker has finished.</summary>
public sealed class EndOfTurnEstimated : TranscriptionUpdate
{
    /// <summary>Gets the time of the pause, from the start of the audio.</summary>
    public required TimeSpan Position { get; init; }

    /// <summary>Gets the probability, from 0 to 1, that the speaker has finished.</summary>
    public required float Probability { get; init; }

    /// <summary>Gets a value indicating whether TinyASR takes the sentence as finished.</summary>
    public bool IsEndOfTurn => Probability > 0.5f;
}
