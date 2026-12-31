namespace TinyAsrSharp;

/// <summary>Shortcuts to transcribe WAV files.</summary>
public static class TinyAsrEngineExtensions
{
    /// <summary>Transcribes a WAV file, converted as <see cref="TinyAsrAudio.ReadWavFileAsync"/> does.</summary>
    /// <param name="engine">The engine.</param>
    /// <param name="path">The path of the file. It is read into memory whole.</param>
    /// <param name="options">Settings for this transcription, or <see langword="null"/> for the engine's defaults.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The full transcript.</returns>
    /// <exception cref="TinyAsrAudioFormatException">The file is not a supported WAV file.</exception>
    /// <exception cref="TinyAsrLanguageNotSupportedException">The model does not have the requested language.</exception>
    public static async Task<TranscriptionResult> TranscribeWavFileAsync(
        this ITinyAsrEngine engine,
        string path,
        TranscriptionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(engine);
        var samples = await TinyAsrAudio.ReadWavFileAsync(path, cancellationToken).ConfigureAwait(false);
        return await engine.TranscribeAsync(samples, options, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Transcribes a WAV stream, converted as <see cref="TinyAsrAudio.ReadWavAsync"/> does.</summary>
    /// <param name="engine">The engine.</param>
    /// <param name="wav">The stream. It is read into memory whole and left open.</param>
    /// <param name="options">Settings for this transcription, or <see langword="null"/> for the engine's defaults.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    /// <returns>The full transcript.</returns>
    /// <exception cref="TinyAsrAudioFormatException">The stream is not a supported WAV file.</exception>
    /// <exception cref="TinyAsrLanguageNotSupportedException">The model does not have the requested language.</exception>
    public static async Task<TranscriptionResult> TranscribeWavAsync(
        this ITinyAsrEngine engine,
        Stream wav,
        TranscriptionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(engine);
        var samples = await TinyAsrAudio.ReadWavAsync(wav, cancellationToken).ConfigureAwait(false);
        return await engine.TranscribeAsync(samples, options, cancellationToken).ConfigureAwait(false);
    }
}
