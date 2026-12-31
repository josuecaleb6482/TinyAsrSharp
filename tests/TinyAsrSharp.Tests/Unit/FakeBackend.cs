using TinyAsrSharp.Internal;

namespace TinyAsrSharp.Tests.Unit;

/// <summary>Emits one word per second of audio, and records what it was asked.</summary>
internal sealed class FakeBackend : ISpeechBackend
{
    public IReadOnlyList<string> Languages { get; } = ["en", "es"];

    public int ChunkMilliseconds => 320;

    public bool CanDetectLanguage { get; init; } = true;

    public bool Disposed { get; private set; }

    public string? Candidates { get; private set; }

    public FakeRecognizer? Last { get; private set; }

    public Action OnPush { get; init; } = static () => { };

    public IFileRecognizer CreateFileRecognizer(string language, TranscriptionOptions options) => Create(language);

    public ILiveRecognizer CreateLiveRecognizer(string language, StreamingOptions options) => Create(language);

    public LanguageDetectionResult? DetectLanguage(ReadOnlySpan<float> samples, string candidates)
    {
        Candidates = candidates;
        return samples.IsEmpty ? null : new LanguageDetectionResult { Language = "es", Probability = 0.9f };
    }

    public void Dispose() => Disposed = true;

    private FakeRecognizer Create(string language) =>
        Last = Languages.Contains(language)
            ? new FakeRecognizer(language, OnPush)
            : throw new TinyAsrLanguageNotSupportedException(language, Languages);

    internal sealed class FakeRecognizer(string language, Action onPush) : IFileRecognizer, ILiveRecognizer
    {
        private int _pending;
        private int _emitted;
        private int _active;

        public string Language => language;

        public bool Finished { get; private set; }

        public bool Disposed { get; private set; }

        public bool Overlapped { get; private set; }

        public List<int> Pushes { get; } = [];

        public void Push(ReadOnlySpan<float> samples)
        {
            Overlapped |= Interlocked.Increment(ref _active) != 1;
            onPush();
            Pushes.Add(samples.Length);
            _pending += samples.Length;
            Interlocked.Decrement(ref _active);
        }

        public void Finish() => Finished = true;

        public IReadOnlyList<TranscribedWord>? Next()
        {
            if (_pending < TinyAsrAudio.SampleRate)
            {
                return null;
            }

            _pending -= TinyAsrAudio.SampleRate;
            return [new TranscribedWord { Text = $"w{_emitted++}" }];
        }

        public void Dispose() => Disposed = true;

        IReadOnlyList<TranscriptionUpdate> ILiveRecognizer.Push(ReadOnlySpan<float> samples)
        {
            Push(samples);
            return [];
        }

        IReadOnlyList<TranscriptionUpdate> ILiveRecognizer.Finish()
        {
            Finish();
            return [];
        }
    }
}
