namespace TinyAsrSharp;

/// <summary>Settings for one transcription.</summary>
public class TranscriptionOptions
{
    /// <summary>The beam width that TinyASR uses unless another one is set.</summary>
    public const int DefaultBeamWidth = 4;

    private readonly int _beamWidth = DefaultBeamWidth;

    /// <summary>
    /// Gets the one language to recognize, as listed in <see cref="ITinyAsrEngine.Languages"/>, or <see langword="null"/>
    /// for <see cref="TinyAsrOptions.DefaultLanguage"/>.
    /// </summary>
    public string? Language { get; init; }

    /// <summary>Gets the beam width of the full-context pass. 1 is the fastest. The default is 4.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int BeamWidth
    {
        get => _beamWidth;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _beamWidth = value;
        }
    }

    /// <summary>Gets text related to the audio, which helps to recognize names and rare words.</summary>
    public ContextHints? Context { get; init; }
}
