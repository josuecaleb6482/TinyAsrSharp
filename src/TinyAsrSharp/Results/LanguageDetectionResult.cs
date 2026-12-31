namespace TinyAsrSharp;

/// <summary>The language that was heard in a recording.</summary>
public sealed class LanguageDetectionResult
{
    /// <summary>Gets the language code, to use as <see cref="TranscriptionOptions.Language"/>.</summary>
    public required string Language { get; init; }

    /// <summary>
    /// Gets the probability, from 0 to 1, among the candidates. It is low when the speech is in none of them.
    /// </summary>
    public float Probability { get; init; }
}
