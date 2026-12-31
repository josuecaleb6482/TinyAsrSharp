using System.Runtime.CompilerServices;
using TinyAsrSharp.Internal;
using TinyAsrSharp.Internal.Native;

namespace TinyAsrSharp;

/// <summary>Loads TinyASR models and recognizes speech with them. This is the entry point of the library.</summary>
public sealed class TinyAsrEngine : ITinyAsrEngine
{
    /// <summary>Audio handed over at once, so that long recordings are neither copied whole nor hard to cancel.</summary>
    private const int BlockLength = 30 * TinyAsrAudio.SampleRate;

    private readonly ISpeechBackend _backend;
    private readonly string? _defaultLanguage;
    private volatile bool _disposed;

    internal TinyAsrEngine(ISpeechBackend backend, string? defaultLanguage)
    {
        _backend = backend;
        _defaultLanguage = defaultLanguage;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Languages => _backend.Languages;

    /// <inheritdoc/>
    public TimeSpan StreamingChunkDuration => TimeSpan.FromMilliseconds(_backend.ChunkMilliseconds);

    /// <inheritdoc/>
    public bool CanDetectLanguage => _backend.CanDetectLanguage;

    /// <summary>Loads the models. It blocks the calling thread; see <see cref="LoadAsync"/>.</summary>
    /// <param name="options">Where the model files are and how the engine runs. Later changes to it have no effect.</param>
    /// <returns>An engine that the caller must dispose.</returns>
    /// <exception cref="ArgumentException">An option is missing or not valid.</exception>
    /// <exception cref="TinyAsrModelLoadException">A model file could not be loaded.</exception>
    /// <exception cref="TinyAsrLanguageNotSupportedException">The model does not have <see cref="TinyAsrOptions.DefaultLanguage"/>.</exception>
    /// <exception cref="TinyAsrNativeLibraryException">The native library does not work on this platform.</exception>
    public static TinyAsrEngine Load(TinyAsrOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var errors = options.Validate();
        if (errors.Count > 0)
        {
            throw new ArgumentException(string.Join(" ", errors), nameof(options));
        }

        var language = string.IsNullOrWhiteSpace(options.DefaultLanguage) ? null : options.DefaultLanguage;
        var backend = NativeBackend.Load(options);
        try
        {
            if (language is not null)
            {
                // fail now rather than at the first transcription
                backend.CreateFileRecognizer(language, new TranscriptionOptions()).Dispose();
            }

            return new TinyAsrEngine(backend, language);
        }
        catch
        {
            backend.Dispose();
            throw;
        }
    }

    /// <summary>Loads the models on a background thread.</summary>
    /// <param name="options">Where the model files are and how the engine runs. Do not change it until the task completes.</param>
    /// <param name="cancellationToken">Cancels the load before it starts; once started, it runs to the end.</param>
    /// <returns>An engine that the caller must dispose.</returns>
    /// <exception cref="ArgumentException">An option is missing or not valid.</exception>
    /// <exception cref="TinyAsrModelLoadException">A model file could not be loaded.</exception>
    /// <exception cref="TinyAsrLanguageNotSupportedException">The model does not have <see cref="TinyAsrOptions.DefaultLanguage"/>.</exception>
    /// <exception cref="TinyAsrNativeLibraryException">The native library does not work on this platform.</exception>
    public static Task<TinyAsrEngine> LoadAsync(TinyAsrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Task.Run(() => Load(options), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<TranscriptionResult> TranscribeAsync(
        ReadOnlyMemory<float> samples,
        TranscriptionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        using var recognizer = CreateFileRecognizer(options);
        var segments = await Task.Run(
            () =>
            {
                var found = new List<TranscriptionSegment>();
                for (var rest = samples; !rest.IsEmpty; rest = rest[Math.Min(BlockLength, rest.Length)..])
                {
                    recognizer.Push(rest.Span[..Math.Min(BlockLength, rest.Length)]);
                    Drain(recognizer, found, cancellationToken);
                }

                recognizer.Finish();
                Drain(recognizer, found, cancellationToken);
                return found;
            },
            cancellationToken).ConfigureAwait(false);

        return new TranscriptionResult
        {
            Language = recognizer.Language,
            Segments = segments,
            Duration = TimeSpan.FromSeconds((double)samples.Length / TinyAsrAudio.SampleRate),
        };
    }

    /// <inheritdoc/>
    public IAsyncEnumerable<TranscriptionSegment> TranscribeSegmentsAsync(
        IAsyncEnumerable<ReadOnlyMemory<float>> audio,
        TranscriptionOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audio);
        ObjectDisposedException.ThrowIf(_disposed, this);
        return Iterate(audio, options, cancellationToken);
    }

    /// <inheritdoc/>
    public ITinyAsrStreamingSession CreateStreamingSession(StreamingOptions? options = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        options ??= new StreamingOptions();
        return new StreamingSession(_backend.CreateLiveRecognizer(ResolveLanguage(options), options));
    }

    /// <inheritdoc/>
    public Task<LanguageDetectionResult?> DetectLanguageAsync(
        ReadOnlyMemory<float> samples,
        IEnumerable<string>? candidates = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!CanDetectLanguage)
        {
            throw new InvalidOperationException(
                $"Set {nameof(TinyAsrOptions)}.{nameof(TinyAsrOptions.LanguageDetectionModelPath)} to detect languages.");
        }

        var list = string.Join(',', candidates ?? Languages);
        if (string.IsNullOrWhiteSpace(list))
        {
            throw new ArgumentException("Give at least one candidate, or null for the languages of the model.", nameof(candidates));
        }

        return Task.Run(() => _backend.DetectLanguage(samples.Span, list), cancellationToken);
    }

    /// <summary>Releases the models. Recognitions already started can still end.</summary>
    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _backend.Dispose();
        }
    }

    /// <summary>Releases the models. Recognitions already started can still end.</summary>
    /// <returns>A completed task.</returns>
    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    private static void Drain(IFileRecognizer recognizer, List<TranscriptionSegment> segments, CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (recognizer.Next() is not { } words)
            {
                return;
            }

            if (words.Count > 0)
            {
                segments.Add(new TranscriptionSegment { Words = words });
            }
        }
    }

    private async IAsyncEnumerable<TranscriptionSegment> Iterate(
        IAsyncEnumerable<ReadOnlyMemory<float>> audio,
        TranscriptionOptions? options,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var recognizer = CreateFileRecognizer(options);
        await foreach (var block in audio.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            for (var rest = block; !rest.IsEmpty; rest = rest[Math.Min(BlockLength, rest.Length)..])
            {
                recognizer.Push(rest.Span[..Math.Min(BlockLength, rest.Length)]);
                foreach (var segment in await DrainAsync().ConfigureAwait(false))
                {
                    yield return segment;
                }
            }
        }

        recognizer.Finish();
        while (await Task.Run(recognizer.Next, cancellationToken).ConfigureAwait(false) is { } words)
        {
            if (words.Count > 0)
            {
                yield return new TranscriptionSegment { Words = words };
            }
        }

        Task<List<TranscriptionSegment>> DrainAsync() => Task.Run(
            () =>
            {
                var found = new List<TranscriptionSegment>();
                Drain(recognizer, found, cancellationToken);
                return found;
            },
            cancellationToken);
    }

    private IFileRecognizer CreateFileRecognizer(TranscriptionOptions? options)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        options ??= new TranscriptionOptions();
        return _backend.CreateFileRecognizer(ResolveLanguage(options), options);
    }

    private string ResolveLanguage(TranscriptionOptions options)
    {
        var language = string.IsNullOrWhiteSpace(options.Language) ? _defaultLanguage : options.Language;
        return language ?? throw new InvalidOperationException(
            $"TinyASR does not guess the language. Set {nameof(TranscriptionOptions)}.{nameof(TranscriptionOptions.Language)} "
            + $"or {nameof(TinyAsrOptions)}.{nameof(TinyAsrOptions.DefaultLanguage)} to one of: {string.Join(", ", Languages)}.");
    }
}
