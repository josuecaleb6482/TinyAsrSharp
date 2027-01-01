using System.Runtime.InteropServices;
using Microsoft.JSInterop;

namespace TinyAsrSharp.Browser;

/// <summary>Gets audio from the browser in the format that TinyASR needs: mono, 16 kHz.</summary>
public sealed class BrowserAudio : IAsyncDisposable
{
    private readonly IJSObjectReference _module;

    private BrowserAudio(IJSObjectReference module) => _module = module;

    /// <summary>Loads the JavaScript part.</summary>
    /// <param name="js">The JavaScript runtime of the application.</param>
    /// <returns>An object that the caller must dispose.</returns>
    public static async Task<BrowserAudio> CreateAsync(IJSRuntime js) =>
        new(await js.InvokeAsync<IJSObjectReference>("import", "./_content/TinyAsrSharp.Browser/audio.js"));

    /// <summary>Decodes a file in any format that the browser plays, such as WAV, MP3, M4A or OGG.</summary>
    /// <param name="file">The content of the file.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>Its samples, mono and at 16 kHz.</returns>
    /// <exception cref="TinyAsrAudioFormatException">The browser cannot decode the file.</exception>
    public async Task<float[]> DecodeAsync(byte[] file, CancellationToken cancellationToken = default)
    {
        try
        {
            return ToSamples(await _module.InvokeAsync<byte[]>("decode", cancellationToken, file));
        }
        catch (JSException e)
        {
            throw new TinyAsrAudioFormatException("The browser could not decode the audio: " + e.Message, e);
        }
    }

    /// <summary>Opens the microphone (the browser asks for permission) and calls back with every block of audio.</summary>
    /// <param name="onAudio">Receives the samples. It is called again once its task completes: what is said meanwhile comes
    /// in a longer block.</param>
    /// <returns>The recording. Disposing it stops the microphone, after the last block has been handled.</returns>
    /// <exception cref="TinyAsrException">The microphone could not be opened, for example because it was not allowed.</exception>
    public async Task<IAsyncDisposable> RecordAsync(Func<float[], Task> onAudio)
    {
        ArgumentNullException.ThrowIfNull(onAudio);
        var callback = DotNetObjectReference.Create(new AudioCallback(onAudio));
        try
        {
            return new Recording(await _module.InvokeAsync<IJSObjectReference>("record", callback), callback);
        }
        catch (JSException e)
        {
            callback.Dispose();
            throw new TinyAsrException("The microphone could not be opened: " + e.Message, e);
        }
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _module.DisposeAsync();

    private static float[] ToSamples(byte[] bytes) => MemoryMarshal.Cast<byte, float>(bytes).ToArray();

    private sealed class Recording(IJSObjectReference recorder, DotNetObjectReference<AudioCallback> callback) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await recorder.InvokeVoidAsync("stop");
            await recorder.DisposeAsync();
            callback.Dispose();
        }
    }

    /// <summary>Called from JavaScript.</summary>
    internal sealed class AudioCallback
    {
        private readonly Func<float[], Task> _onAudio;

        public AudioCallback(Func<float[], Task> onAudio) => _onAudio = onAudio;

        /// <summary>Receives a block of audio.</summary>
        [JSInvokable]
        public Task Push(byte[] audio) => _onAudio(ToSamples(audio));
    }
}
