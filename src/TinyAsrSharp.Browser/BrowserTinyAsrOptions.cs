namespace TinyAsrSharp.Browser;

/// <summary>Where the models are and how the engine runs in the browser.</summary>
public sealed class BrowserTinyAsrOptions
{
    private readonly int? _threadCount;

    /// <summary>Gets the address of the recognition model (<c>.tzf</c> or <c>.tzf.gz</c>), absolute or relative to the page.</summary>
    public required string ModelUrl { get; init; }

    /// <summary>Gets the address of the Silero VAD model (<c>.onnx</c> or <c>.onnx.gz</c>).</summary>
    public required string VadModelUrl { get; init; }

    /// <summary>Gets the address of the paragraph model (<c>tinypar.tpar.gz</c>), or <see langword="null"/> for no paragraphs.</summary>
    public string? ParagraphModelUrl { get; init; }

    /// <summary>
    /// Gets the address of the language detection model (<c>tinylid.bin.gz</c>), or <see langword="null"/> if
    /// <see cref="BrowserTinyAsrEngine.DetectLanguageAsync"/> is not needed.
    /// </summary>
    public string? LanguageDetectionModelUrl { get; init; }

    /// <summary>Gets the language to use when a transcription does not say one.</summary>
    public string? DefaultLanguage { get; init; }

    /// <summary>
    /// Gets the number of threads to use, or <see langword="null"/> for up to 4. More than one needs a cross-origin isolated page
    /// (COOP and COEP headers); without it the engine runs on one thread.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than 1.</exception>
    public int? ThreadCount
    {
        get => _threadCount;
        init
        {
            if (value is { } count)
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(count, 1, nameof(value));
            }

            _threadCount = value;
        }
    }

    /// <summary>Gets what receives the progress of the model download, from 0 to 1.</summary>
    public IProgress<double>? DownloadProgress { get; init; }
}
