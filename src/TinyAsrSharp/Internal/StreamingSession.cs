namespace TinyAsrSharp.Internal;

internal sealed class StreamingSession(ILiveRecognizer recognizer) : ITinyAsrStreamingSession
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _finished;
    private volatile bool _disposed;

    public string Language { get; } = recognizer.Language;

    public Task<IReadOnlyList<TranscriptionUpdate>> PushAsync(
        ReadOnlyMemory<float> samples,
        CancellationToken cancellationToken = default) =>
        RunAsync(() => recognizer.Push(samples.Span), cancellationToken);

    public Task<IReadOnlyList<TranscriptionUpdate>> FinishAsync(CancellationToken cancellationToken = default) =>
        RunAsync(
            () =>
            {
                _finished = true;
                return recognizer.Finish();
            },
            cancellationToken);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // calls that are waiting see this and fail; the one that is running ends first
        _disposed = true;
        _gate.Wait();
        try
        {
            recognizer.Dispose();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            recognizer.Dispose();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IReadOnlyList<TranscriptionUpdate>> RunAsync(
        Func<IReadOnlyList<TranscriptionUpdate>> work,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_finished)
            {
                throw new InvalidOperationException("The session is finished. Start a new one to recognize more audio.");
            }

            return await Task.Run(work, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }
}
