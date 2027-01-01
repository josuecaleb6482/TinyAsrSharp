using System.Text.Json;

namespace TinyAsrSharp.Browser;

internal sealed class BrowserStreamingSession(BrowserTinyAsrEngine engine, string language, StreamingOptions options)
    : ITinyAsrStreamingSession
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int? _id;
    private bool _finished;
    private bool _disposed;

    public string Language => language;

    public Task<IReadOnlyList<TranscriptionUpdate>> PushAsync(
        ReadOnlyMemory<float> samples, CancellationToken cancellationToken = default) =>
        RunAsync("sessionPush", BrowserTinyAsrEngine.ToBytes(samples), cancellationToken);

    public Task<IReadOnlyList<TranscriptionUpdate>> FinishAsync(CancellationToken cancellationToken = default) =>
        RunAsync("sessionFinish", null, cancellationToken);

    public void Dispose() => _ = DisposeAsync().AsTask();

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _gate.WaitAsync();
        try
        {
            if (_id is { } id)
            {
                await engine.FreeAsync("sessionFree", id);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IReadOnlyList<TranscriptionUpdate>> RunAsync(
        string operation, byte[]? audio, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_finished)
            {
                throw new InvalidOperationException("The session is finished. Start a new one to recognize more audio.");
            }

            _finished = audio is null;

            // once started, a call runs to the end, or the audio would be lost
            _id ??= await engine.CallAsync<int>(
                "sessionNew", CancellationToken.None, language, options.BeamWidth, options.LowCpu, options.Context?.Title,
                options.Context?.Description, options.Context?.Caption, options.Context?.Score ?? 0);
            var events = await engine.CallAsync<JsonElement>(operation, CancellationToken.None, _id, audio);
            return EventReader.ReadEvents(events);
        }
        finally
        {
            _gate.Release();
        }
    }
}
