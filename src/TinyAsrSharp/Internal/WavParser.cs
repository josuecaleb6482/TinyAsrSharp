using System.Buffers.Binary;

namespace TinyAsrSharp.Internal;

internal static class WavParser
{
    private const int FormatPcm = 1;
    private const int FormatFloat = 3;
    private const int FormatExtensible = 0xFFFE;

    public static float[] Parse(ReadOnlySpan<byte> wav)
    {
        if (wav.Length < 12 || !wav[..4].SequenceEqual("RIFF"u8) || !wav[8..12].SequenceEqual("WAVE"u8))
        {
            throw new TinyAsrAudioFormatException("The audio is not a WAV file.");
        }

        ReadOnlySpan<byte> format = default;
        var rest = wav[12..];
        while (rest.Length >= 8)
        {
            var id = rest[..4];
            var declared = BinaryPrimitives.ReadUInt32LittleEndian(rest[4..]);
            rest = rest[8..];

            // a recorder that writes to a pipe cannot know the size, and leaves 0 or the maximum
            var length = (int)Math.Min(declared, (uint)rest.Length);
            if (id.SequenceEqual("fmt "u8))
            {
                format = rest[..length];
            }
            else if (id.SequenceEqual("data"u8))
            {
                return Convert(format, rest[..length]);
            }

            // chunks are aligned to 2 bytes
            rest = rest[Math.Min(length + (length & 1), rest.Length)..];
        }

        throw new TinyAsrAudioFormatException("The WAV file has no audio data.");
    }

    private static float[] Convert(ReadOnlySpan<byte> format, ReadOnlySpan<byte> data)
    {
        if (format.Length < 16)
        {
            throw new TinyAsrAudioFormatException("The WAV file does not describe its format.");
        }

        int encoding = BinaryPrimitives.ReadUInt16LittleEndian(format);
        int channels = BinaryPrimitives.ReadUInt16LittleEndian(format[2..]);
        var sampleRate = BinaryPrimitives.ReadUInt32LittleEndian(format[4..]);
        int bits = BinaryPrimitives.ReadUInt16LittleEndian(format[14..]);
        if (encoding == FormatExtensible && format.Length >= 26)
        {
            encoding = BinaryPrimitives.ReadUInt16LittleEndian(format[24..]);
        }

        if (channels == 0 || sampleRate is < 1_000 or > 768_000)
        {
            throw new TinyAsrAudioFormatException($"The WAV file has {channels} channels at {sampleRate} Hz, which is not supported.");
        }

        if ((encoding, bits) is not ((FormatPcm, 8 or 16 or 24 or 32) or (FormatFloat, 32)))
        {
            throw new TinyAsrAudioFormatException(
                $"The WAV file uses encoding {encoding} with {bits} bits. Only PCM of 8, 16, 24 or 32 bits and float of 32 bits are supported.");
        }

        var width = bits / 8;
        var mono = new float[data.Length / (width * channels)];
        for (var i = 0; i < mono.Length; i++)
        {
            var sum = 0f;
            for (var c = 0; c < channels; c++)
            {
                sum += ReadSample(data[(((i * channels) + c) * width)..], encoding, bits);
            }

            mono[i] = sum / channels;
        }

        return TinyAsrAudio.Resample(mono, (int)sampleRate);
    }

    private static float ReadSample(ReadOnlySpan<byte> data, int encoding, int bits) => (encoding, bits) switch
    {
        (FormatFloat, _) => BinaryPrimitives.ReadSingleLittleEndian(data),
        (_, 8) => (data[0] - 128) / 128f,
        (_, 16) => BinaryPrimitives.ReadInt16LittleEndian(data) / 32768f,
        (_, 24) => ((data[0] << 8) | (data[1] << 16) | (data[2] << 24)) / 2147483648f,
        _ => BinaryPrimitives.ReadInt32LittleEndian(data) / 2147483648f,
    };
}
