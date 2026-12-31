using System.Buffers.Binary;

namespace TinyAsrSharp.Tests.Unit;

public class AudioTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public void Pcm16_covers_the_whole_range()
    {
        Assert.Equal([0f, 32767 / 32768f, -1f], TinyAsrAudio.FromPcm16([0, 0, 0xFF, 0x7F, 0x00, 0x80]));
        Assert.Throws<ArgumentException>(() => TinyAsrAudio.FromPcm16([1]));
    }

    [Theory]
    [InlineData(1, 8, new byte[] { 192 })]
    [InlineData(1, 16, new byte[] { 0, 0x40 })]
    [InlineData(1, 24, new byte[] { 0, 0, 0x40 })]
    [InlineData(1, 32, new byte[] { 0, 0, 0, 0x40 })]
    [InlineData(3, 32, new byte[] { 0, 0, 0, 0x3F })]
    public async Task Wav_encodings_give_the_same_sample(int encoding, int bits, byte[] half)
    {
        using var wav = new MemoryStream(Wav(encoding, 1, 16_000, bits, half));
        Assert.Equal(new[] { 0.5f }, await TinyAsrAudio.ReadWavAsync(wav, Token));
    }

    [Fact]
    public async Task Wav_channels_are_mixed()
    {
        using var wav = new MemoryStream(Wav(1, 2, 16_000, 16, [0, 0x40, 0, 0]));
        Assert.Equal(new[] { 0.25f }, await TinyAsrAudio.ReadWavAsync(wav, Token));
    }

    [Fact]
    public async Task Wav_of_a_pipe_has_no_size_but_is_read()
    {
        var bytes = Wav(1, 1, 16_000, 16, [0, 0x40]);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(bytes.Length - 6), uint.MaxValue);
        using var wav = new MemoryStream(bytes);
        Assert.Equal(new[] { 0.5f }, await TinyAsrAudio.ReadWavAsync(wav, Token));
    }

    [Fact]
    public async Task Bad_wav_files_give_a_specific_error()
    {
        byte[][] files =
        [
            [],
            "this is not a WAV file"u8.ToArray(),
            Wav(1, 1, 16_000, 16, [])[..36],
            Wav(6, 1, 8_000, 8, [0]),
            Wav(1, 0, 16_000, 16, [0, 0]),
            Wav(1, 1, 0, 16, [0, 0]),
        ];
        foreach (var file in files)
        {
            using var wav = new MemoryStream(file);
            await Assert.ThrowsAsync<TinyAsrAudioFormatException>(() => TinyAsrAudio.ReadWavAsync(wav, Token));
        }
    }

    [Theory]
    [InlineData(8_000)]
    [InlineData(22_050)]
    [InlineData(44_100)]
    [InlineData(48_000)]
    public void Resample_keeps_a_tone(int rate)
    {
        var output = TinyAsrAudio.Resample(Tone(1_000, rate), rate);
        var expected = Tone(1_000, 16_000);
        Assert.Equal(expected.Length, output.Length);
        for (var i = 200; i < output.Length - 200; i++)
        {
            Assert.Equal(expected[i], output[i], 0.01f);
        }
    }

    [Fact]
    public void Resample_removes_what_does_not_fit()
    {
        var output = TinyAsrAudio.Resample(Tone(12_000, 48_000), 48_000);
        Assert.All(output[200..^200], s => Assert.InRange(s, -0.01f, 0.01f));
    }

    private static float[] Tone(double frequency, int rate) =>
        [.. Enumerable.Range(0, rate).Select(i => (float)Math.Sin(2 * Math.PI * frequency * i / rate))];

    private static byte[] Wav(int encoding, int channels, int rate, int bits, byte[] data)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + data.Length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)encoding);
        writer.Write((short)channels);
        writer.Write(rate);
        writer.Write(rate * channels * bits / 8);
        writer.Write((short)(channels * bits / 8));
        writer.Write((short)bits);
        writer.Write("data"u8);
        writer.Write(data.Length);
        writer.Write(data);
        return stream.ToArray();
    }
}
