namespace TinyAsrSharp;

/// <summary>Raw text related to the audio. TinyASR extracts the rare words from it and favors them.</summary>
public sealed class ContextHints
{
    private readonly float? _score;

    /// <summary>Gets the title, such as the name of a meeting or a contact. It has the highest priority.</summary>
    public string? Title { get; init; }

    /// <summary>Gets the caption of the recording. It has medium priority.</summary>
    public string? Caption { get; init; }

    /// <summary>Gets a longer description. It has the lowest priority.</summary>
    public string? Description { get; init; }

    /// <summary>Gets how strongly to favor the words, or <see langword="null"/> for TinyASR's default.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a positive, finite number.</exception>
    public float? Score
    {
        get => _score;
        init
        {
            if (value is { } score && (!float.IsFinite(score) || score <= 0))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The score must be a positive, finite number.");
            }

            _score = value;
        }
    }
}
