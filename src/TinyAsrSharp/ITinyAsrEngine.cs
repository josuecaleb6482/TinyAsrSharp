namespace TinyAsrSharp;

/// <summary>A loaded TinyASR model, ready to recognize speech.</summary>
/// <remarks>
/// <para>
/// Loading a model is expensive and an engine is safe for concurrent use, so create one and share it for the
/// lifetime of the application. Audio is always mono, 16 kHz, 32-bit float in the range [-1, 1]; see
/// <see cref="TinyAsrAudio"/> to convert from other formats.
/// </para>
/// <para>
/// This interface exists to consume and to mock the engine. New members may be added to it in minor versions.
/// </para>
/// </remarks>
public interface ITinyAsrEngine : IDisposable, IAsyncDisposable
{
    /// <summary>Gets the language codes that the loaded model can recognize, such as <c>es</c> or <c>uz-Cyrl</c>.</summary>
    IReadOnlyList<string> Languages { get; }

    /// <summary>Gets the length of audio that the model consumes per step when streaming.</summary>
    TimeSpan StreamingChunkDuration { get; }

    /// <summary>
    /// Gets a value indicating whether <see cref="DetectLanguageAsync"/> can be used, that is, whether
    /// <see cref="TinyAsrOptions.LanguageDetectionModelPath"/> was set.
    /// </summary>
    bool CanDetectLanguage { get; }

    /// <summary>Transcribes a complete recording held in memory.</summary>
    /// <param name="samples">Mono 16 kHz samples. The memory must not change until the task completes.</param>
    /// <param name="options">Settings for this transcription, or <see langword="null"/> for the engine's defaults.</param>
    /// <param name="cancellationToken">Cancels the work between two pieces of audio.</param>
    /// <returns>The full transcript. Its text is empty when no speech was heard.</returns>
    /// <exception cref="TinyAsrLanguageNotSupportedException">The model does not have the requested language.</exception>
    /// <exception cref="InvalidOperationException">No language was given here nor in <see cref="TinyAsrOptions.DefaultLanguage"/>.</exception>
    /// <exception cref="ObjectDisposedException">The engine was disposed.</exception>
    Task<TranscriptionResult> TranscribeAsync(
        ReadOnlyMemory<float> samples,
        TranscriptionOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Transcribes a recording that is read piece by piece and returns each segment as soon as it is decoded. Memory use
    /// does not grow with the length of the recording.
    /// </summary>
    /// <param name="audio">Consecutive blocks of mono 16 kHz samples, of any size.</param>
    /// <param name="options">Settings for this transcription, or <see langword="null"/> for the engine's defaults.</param>
    /// <param name="cancellationToken">Cancels the work between two pieces of audio.</param>
    /// <returns>The final segments, in order.</returns>
    /// <exception cref="TinyAsrLanguageNotSupportedException">The model does not have the requested language.</exception>
    /// <exception cref="InvalidOperationException">No language was given here nor in <see cref="TinyAsrOptions.DefaultLanguage"/>.</exception>
    /// <exception cref="ObjectDisposedException">The engine was disposed.</exception>
    IAsyncEnumerable<TranscriptionSegment> TranscribeSegmentsAsync(
        IAsyncEnumerable<ReadOnlyMemory<float>> audio,
        TranscriptionOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>Starts a live recognition, for example from a microphone.</summary>
    /// <param name="options">Settings for the session, or <see langword="null"/> for the engine's defaults.</param>
    /// <returns>A session that the caller must dispose.</returns>
    /// <exception cref="TinyAsrLanguageNotSupportedException">The model does not have the requested language.</exception>
    /// <exception cref="InvalidOperationException">No language was given here nor in <see cref="TinyAsrOptions.DefaultLanguage"/>.</exception>
    /// <exception cref="ObjectDisposedException">The engine was disposed.</exception>
    ITinyAsrStreamingSession CreateStreamingSession(StreamingOptions? options = null);

    /// <summary>Finds out which language is spoken, to pass it on to a transcription.</summary>
    /// <param name="samples">Mono 16 kHz samples. Only the first 30 seconds of speech are used, so the first minute of a
    /// recording is enough.</param>
    /// <param name="candidates">The language codes to choose from, or <see langword="null"/> for <see cref="Languages"/>.</param>
    /// <param name="cancellationToken">Cancels the work before it starts.</param>
    /// <returns>The most likely candidate, or <see langword="null"/> when there is no speech or no candidate is known.</returns>
    /// <exception cref="InvalidOperationException"><see cref="CanDetectLanguage"/> is <see langword="false"/>.</exception>
    /// <exception cref="ObjectDisposedException">The engine was disposed.</exception>
    Task<LanguageDetectionResult?> DetectLanguageAsync(
        ReadOnlyMemory<float> samples,
        IEnumerable<string>? candidates = null,
        CancellationToken cancellationToken = default);
}
