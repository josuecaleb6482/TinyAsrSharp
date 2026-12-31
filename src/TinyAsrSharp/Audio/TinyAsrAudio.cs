using System.Buffers.Binary;
using TinyAsrSharp.Internal;

namespace TinyAsrSharp;

/// <summary>Converts audio to what TinyASR takes: mono, 16 kHz, 32-bit float samples in the range [-1, 1].</summary>
public static class TinyAsrAudio
{
    /// <summary>The sample rate, in hertz, of all the audio given to the engine.</summary>
    public const int SampleRate = 16_000;

    /// <summary>Converts 16-bit little-endian PCM, the usual format of microphones, to float samples.</summary>
    /// <param name="pcm">The bytes of the samples. The sample rate and the channels do not change.</param>
    /// <returns>The samples.</returns>
    /// <exception cref="ArgumentException">The number of bytes is odd.</exception>
    public static float[] FromPcm16(ReadOnlySpan<byte> pcm)
    {
        if (pcm.Length % 2 != 0)
        {
            throw new ArgumentException("16-bit samples need an even number of bytes.", nameof(pcm));
        }

        var samples = new float[pcm.Length / 2];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = BinaryPrimitives.ReadInt16LittleEndian(pcm[(2 * i)..]) / 32768f;
        }

        return samples;
    }

    /// <summary>Changes the sample rate of mono audio to <see cref="SampleRate"/>, filtering what does not fit in it.</summary>
    /// <param name="samples">The mono samples.</param>
    /// <param name="sampleRate">Their sample rate, in hertz, from 1000 to 768000.</param>
    /// <returns>The samples at 16 kHz. It is a new array even if the rate was already right.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The sample rate is out of range.</exception>
    public static float[] Resample(ReadOnlySpan<float> samples, int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 1_000);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(sampleRate, 768_000);
        return sampleRate == SampleRate ? samples.ToArray() : Resampler.Resample(samples, sampleRate, SampleRate);
    }

    /// <summary>
    /// Reads a WAV file (PCM of 8, 16, 24 or 32 bits, or float of 32 bits), mixes its channels and changes its sample rate
    /// to 16 kHz.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The samples, ready for the engine.</returns>
    /// <exception cref="TinyAsrAudioFormatException">The file is not a supported WAV file.</exception>
    public static async Task<float[]> ReadWavFileAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
        return WavParser.Parse(bytes);
    }

    /// <summary>
    /// Reads a WAV stream (PCM of 8, 16, 24 or 32 bits, or float of 32 bits), mixes its channels and changes its sample
    /// rate to 16 kHz.
    /// </summary>
    /// <param name="stream">The stream, read from its current position to its end and left open.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The samples, ready for the engine.</returns>
    /// <exception cref="TinyAsrAudioFormatException">The stream is not a supported WAV file.</exception>
    public static async Task<float[]> ReadWavAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        return WavParser.Parse(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
    }
}
