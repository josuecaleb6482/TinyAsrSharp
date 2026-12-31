namespace TinyAsrSharp;

/// <summary>A live recognition of one stream of audio in one language.</summary>
/// <remarks>
/// Calls are processed one at a time, in order. New members may be added to this interface in minor versions.
/// </remarks>
public interface ITinyAsrStreamingSession : IDisposable, IAsyncDisposable
{
    /// <summary>Gets the model's code for the language being recognized.</summary>
    string Language { get; }

    /// <summary>Feeds audio and returns what changed.</summary>
    /// <param name="samples">Mono 16 kHz samples, of any length. The memory must not change until the task completes.</param>
    /// <param name="cancellationToken">Cancels the call before the audio is consumed; once started, it runs to the end.</param>
    /// <returns>The updates, in order. Often there are none.</returns>
    /// <exception cref="InvalidOperationException">The session was finished.</exception>
    /// <exception cref="ObjectDisposedException">The session was disposed.</exception>
    Task<IReadOnlyList<TranscriptionUpdate>> PushAsync(
        ReadOnlyMemory<float> samples,
        CancellationToken cancellationToken = default);

    /// <summary>Marks the end of the audio and returns the last updates, after which every word is final.</summary>
    /// <param name="cancellationToken">Cancels the call before it starts.</param>
    /// <returns>The last updates, in order.</returns>
    /// <exception cref="InvalidOperationException">The session was already finished.</exception>
    /// <exception cref="ObjectDisposedException">The session was disposed.</exception>
    Task<IReadOnlyList<TranscriptionUpdate>> FinishAsync(CancellationToken cancellationToken = default);
}
