using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.JSInterop;

namespace TinyAsrSharp.Browser;

/// <summary>
/// Runs the official TinyASR engine, compiled to WebAssembly, in a Web Worker of the page. The audio never leaves the
/// browser. It has the same interface as the desktop and server engine.
/// </summary>
public sealed class BrowserTinyAsrEngine : ITinyAsrEngine
{
    /// <summary>Audio handed over at once: between two blocks a transcription can report segments and be cancelled.</summary>
    private const int BlockLength = 5 * TinyAsrAudio.SampleRate;

    /// <summary>What JSON needs of a type, so that trimming keeps it.</summary>
    private const DynamicallyAccessedMemberTypes Json = DynamicallyAccessedMemberTypes.PublicConstructors
        | DynamicallyAccessedMemberTypes.PublicFields | DynamicallyAccessedMemberTypes.PublicProperties;

    private const string Script = "./_content/TinyAsrSharp.Browser/tinyasr.js";

    private readonly IJSObjectReference _engine;
    private readonly string? _defaultLanguage;
    private bool _disposed;

    private BrowserTinyAsrEngine(IJSObjectReference engine, LoadedModel model, BrowserTinyAsrOptions options)
    {
        _engine = engine;
        _defaultLanguage = options.DefaultLanguage;
        CanDetectLanguage = !string.IsNullOrWhiteSpace(options.LanguageDetectionModelUrl);
        Languages = Array.AsReadOnly(model.Languages!);
        StreamingChunkDuration = TimeSpan.FromMilliseconds(model.ChunkMs);
        ThreadCount = model.Threads;
        IsInterpreted = model.Interpreted;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> Languages { get; }

    /// <inheritdoc/>
    public TimeSpan StreamingChunkDuration { get; }

    /// <summary>Gets the number of threads in use: 1 when the page is not cross-origin isolated.</summary>
    public int ThreadCount { get; }

    /// <summary>
    /// Gets a value indicating whether the browser runs WebAssembly without compiling it, which is too slow for live audio.
    /// Edge does so on sites under its enhanced security; the user can turn that off for the site.
    /// </summary>
    public bool IsInterpreted { get; }

    /// <inheritdoc/>
    public bool CanDetectLanguage { get; }

    /// <summary>Finds out whether the browser already has the models, so that loading them downloads nothing.</summary>
    /// <param name="js">The JavaScript runtime of the application.</param>
    /// <param name="options">The same options as for <see cref="LoadAsync"/>.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns><see langword="true"/> if every model of <paramref name="options"/> is in the browser.</returns>
    /// <exception cref="ArgumentException">An option is missing or not valid.</exception>
    public static async Task<bool> IsCachedAsync(
        IJSRuntime js, BrowserTinyAsrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        var urls = Urls(options);
        await using var module = await js.InvokeAsync<IJSObjectReference>("import", cancellationToken, Script);
        return await module.InvokeAsync<bool>("isCached", cancellationToken, [urls]);
    }

    /// <summary>Downloads the models, which the browser keeps for the next visits, and loads them.</summary>
    /// <param name="js">The JavaScript runtime of the application.</param>
    /// <param name="options">Where the models are and how the engine runs.</param>
    /// <param name="cancellationToken">Cancels the download and the load.</param>
    /// <returns>An engine that the caller must dispose.</returns>
    /// <exception cref="ArgumentException">An option is missing or not valid.</exception>
    /// <exception cref="TinyAsrModelLoadException">A model could not be downloaded or loaded.</exception>
    /// <exception cref="TinyAsrLanguageNotSupportedException">The model does not have <see cref="BrowserTinyAsrOptions.DefaultLanguage"/>.</exception>
    public static async Task<BrowserTinyAsrEngine> LoadAsync(
        IJSRuntime js, BrowserTinyAsrOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(js);
        var urls = Urls(options);
        using var progress = DotNetObjectReference.Create(new ProgressCallback(options.DownloadProgress));
        await using var module = await js.InvokeAsync<IJSObjectReference>("import", cancellationToken, Script);
        var engine = await module.InvokeAsync<IJSObjectReference>("createEngine", cancellationToken, progress);
        try
        {
            var model = await CallAsync<LoadedModel>(engine, "load", cancellationToken, urls, options.ThreadCount ?? 0);
            if (model.Error is not null)
            {
                throw new TinyAsrModelLoadException(
                    $"TinyASR could not load the model '{model.Url}': {model.Error}.", model.Url!);
            }

            var result = new BrowserTinyAsrEngine(engine, model, options);
            if (!string.IsNullOrWhiteSpace(options.DefaultLanguage))
            {
                result.ResolveLanguage(null); // fail now rather than at the first transcription
            }

            return result;
        }
        catch
        {
            await CloseAsync(engine);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<TranscriptionResult> TranscribeAsync(
        ReadOnlyMemory<float> samples, TranscriptionOptions? options = null, CancellationToken cancellationToken = default)
    {
        var language = ResolveLanguage(options);
        var segments = new List<TranscriptionSegment>();
        await foreach (var segment in TranscribeSegmentsAsync(Whole(samples), options, cancellationToken))
        {
            segments.Add(segment);
        }

        return new TranscriptionResult
        {
            Language = language,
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
        return IterateAsync(audio, ResolveLanguage(options), options ?? new TranscriptionOptions(), cancellationToken);
    }

    /// <inheritdoc/>
    public ITinyAsrStreamingSession CreateStreamingSession(StreamingOptions? options = null) =>
        new BrowserStreamingSession(this, ResolveLanguage(options), options ?? new StreamingOptions());

    /// <inheritdoc/>
    public Task<LanguageDetectionResult?> DetectLanguageAsync(
        ReadOnlyMemory<float> samples, IEnumerable<string>? candidates = null, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!CanDetectLanguage)
        {
            throw new InvalidOperationException(
                $"Set {nameof(BrowserTinyAsrOptions)}.{nameof(BrowserTinyAsrOptions.LanguageDetectionModelUrl)} to detect languages.");
        }

        var list = string.Join(',', candidates ?? Languages);
        if (string.IsNullOrWhiteSpace(list))
        {
            throw new ArgumentException("Give at least one candidate, or null for the languages of the model.", nameof(candidates));
        }

        return DetectAsync();

        async Task<LanguageDetectionResult?> DetectAsync()
        {
            if (samples.IsEmpty)
            {
                return null;
            }

            var found = await CallAsync<JsonElement>("detect", cancellationToken, ToBytes(samples), list);
            return found.ValueKind == JsonValueKind.Null ? null : new LanguageDetectionResult
            {
                Language = found.GetProperty("language").GetString()!,
                Probability = found.GetProperty("probability").GetSingle(),
            };
        }
    }

    /// <summary>Stops the worker and frees its memory. Unlike on the desktop, recognitions in progress fail.</summary>
    public void Dispose() => _ = DisposeAsync().AsTask();

    /// <summary>Stops the worker and frees its memory. Unlike on the desktop, recognitions in progress fail.</summary>
    /// <returns>A task that completes when the worker has stopped.</returns>
    public async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            await CloseAsync(_engine);
        }
    }

    internal static byte[] ToBytes(ReadOnlyMemory<float> samples) => MemoryMarshal.AsBytes(samples.Span).ToArray();

    internal Task<T> CallAsync<[DynamicallyAccessedMembers(Json)] T>(string operation, CancellationToken cancellationToken, params object?[] arguments)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return CallAsync<T>(_engine, operation, cancellationToken, arguments);
    }

    /// <summary>Frees a recognition. After the engine is disposed there is nothing left to free.</summary>
    internal async Task FreeAsync(string operation, int id)
    {
        if (!_disposed)
        {
            await CallAsync<object?>(operation, CancellationToken.None, id);
        }
    }

    private static async Task<T> CallAsync<[DynamicallyAccessedMembers(Json)] T>(
        IJSObjectReference engine, string operation, CancellationToken cancellationToken, params object?[] arguments)
    {
        try
        {
            // with a token, even an empty one, the call has no time limit: a download can be long
            return await engine.InvokeAsync<T>("call", cancellationToken, operation, arguments);
        }
        catch (JSException e)
        {
            throw new TinyAsrException(e.Message, e);
        }
    }

    private static string?[] Urls(BrowserTinyAsrOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.ModelUrl, nameof(options));
        ArgumentException.ThrowIfNullOrWhiteSpace(options.VadModelUrl, nameof(options));
        return [options.ModelUrl, options.VadModelUrl, NullIfBlank(options.ParagraphModelUrl), NullIfBlank(options.LanguageDetectionModelUrl)];

        static string? NullIfBlank(string? url) => string.IsNullOrWhiteSpace(url) ? null : url;
    }

    private static async Task CloseAsync(IJSObjectReference engine)
    {
        try
        {
            await engine.InvokeVoidAsync("close");
            await engine.DisposeAsync();
        }
        catch (JSDisconnectedException)
        {
            // the page is gone, and the worker with it
        }
    }

    private static async IAsyncEnumerable<ReadOnlyMemory<float>> Whole(ReadOnlyMemory<float> samples)
    {
        await Task.CompletedTask;
        yield return samples;
    }

    private async IAsyncEnumerable<TranscriptionSegment> IterateAsync(
        IAsyncEnumerable<ReadOnlyMemory<float>> audio,
        string language,
        TranscriptionOptions options,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // not cancellable: a recognition created after we stopped waiting would never be freed
        var context = options.Context;
        var id = await CallAsync<int>(
            "fileNew", CancellationToken.None, language, options.BeamWidth, context?.Title, context?.Description, context?.Caption, context?.Score ?? 0);
        try
        {
            await foreach (var block in audio.WithCancellation(cancellationToken))
            {
                for (var rest = block; !rest.IsEmpty; rest = rest[Math.Min(BlockLength, rest.Length)..])
                {
                    var pieces = await CallAsync<JsonElement>(
                        "filePush", cancellationToken, id, ToBytes(rest[..Math.Min(BlockLength, rest.Length)]));
                    foreach (var segment in Segments(pieces))
                    {
                        yield return segment;
                    }
                }
            }

            foreach (var segment in Segments(await CallAsync<JsonElement>("fileFinish", cancellationToken, id)))
            {
                yield return segment;
            }
        }
        finally
        {
            await FreeAsync("fileFree", id);
        }
    }

    private static IEnumerable<TranscriptionSegment> Segments(JsonElement pieces) =>
        pieces.EnumerateArray()
            .Select(EventReader.ReadWords)
            .Where(words => words.Count > 0)
            .Select(words => new TranscriptionSegment { Words = words });

    /// <summary>Same rule as the engine: the exact code in any case, or the first variant of a plain one ("uz").</summary>
    private string ResolveLanguage(TranscriptionOptions? options)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var language = string.IsNullOrWhiteSpace(options?.Language) ? _defaultLanguage : options.Language;
        if (string.IsNullOrWhiteSpace(language))
        {
            throw new InvalidOperationException(
                $"TinyASR does not guess the language. Set it to one of: {string.Join(", ", Languages)}.");
        }

        return Languages.FirstOrDefault(l => l.Equals(language, StringComparison.OrdinalIgnoreCase))
            ?? Languages.FirstOrDefault(l => l.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase))
            ?? throw new TinyAsrLanguageNotSupportedException(language, Languages);
    }

    private sealed record LoadedModel(string[]? Languages, int ChunkMs, int Threads, bool Interpreted, string? Error, string? Url);

    /// <summary>Called from JavaScript.</summary>
    internal sealed class ProgressCallback
    {
        private readonly IProgress<double>? _progress;

        public ProgressCallback(IProgress<double>? progress) => _progress = progress;

        /// <summary>Reports the progress of the download.</summary>
        [JSInvokable]
        public void Report(double value) => _progress?.Report(value);
    }
}
