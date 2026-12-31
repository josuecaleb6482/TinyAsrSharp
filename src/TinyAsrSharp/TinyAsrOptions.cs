namespace TinyAsrSharp;

/// <summary>Where the model files are and how the engine runs.</summary>
/// <remarks>
/// Every path accepts the file as distributed by TinyASR (<c>.gz</c>) or already uncompressed. An uncompressed
/// recognition model needs less memory while it loads.
/// </remarks>
public sealed class TinyAsrOptions
{
    /// <summary>Gets or sets the path of the recognition model (<c>.tzf</c> or <c>.tzf.gz</c>). Required.</summary>
    public string ModelPath { get; set; } = string.Empty;

    /// <summary>Gets or sets the path of the Silero VAD model (<c>silero_vad.onnx</c> or <c>silero_vad.onnx.gz</c>). Required.</summary>
    public string VadModelPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the path of the optional paragraph model (<c>tinypar.tpar</c> or <c>tinypar.tpar.gz</c>), which adds
    /// line and paragraph breaks to long texts.
    /// </summary>
    public string? ParagraphModelPath { get; set; }

    /// <summary>
    /// Gets or sets the path of the optional language identification model (<c>tinylid.bin</c> or <c>tinylid.bin.gz</c>),
    /// required by <see cref="ITinyAsrEngine.DetectLanguageAsync"/>.
    /// </summary>
    public string? LanguageDetectionModelPath { get; set; }

    /// <summary>
    /// Gets or sets the language to recognize when a transcription does not name one. TinyASR never guesses the language.
    /// </summary>
    public string? DefaultLanguage { get; set; }

    /// <summary>
    /// Gets or sets how many threads one recognition may use. The default is 1. The result is the same for any number; the
    /// fastest is usually the number of performance cores or less.
    /// </summary>
    public int ThreadCount { get; set; } = 1;

    /// <summary>Returns what is wrong with these options, or an empty list.</summary>
    internal List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(ModelPath))
        {
            errors.Add($"{nameof(ModelPath)} is required.");
        }

        if (string.IsNullOrWhiteSpace(VadModelPath))
        {
            errors.Add($"{nameof(VadModelPath)} is required.");
        }

        if (ThreadCount < 1)
        {
            errors.Add($"{nameof(ThreadCount)} must be at least 1.");
        }

        return errors;
    }
}
