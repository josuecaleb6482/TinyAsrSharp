namespace TinyAsrSharp.Internal;

/// <summary>
/// The operations this library needs from TinyASR, whatever runs it. The only implementation calls the C API; another
/// one (such as WebAssembly) can be added without changing the public API. Tests use a fake.
/// </summary>
internal interface ISpeechBackend : IDisposable
{
    IReadOnlyList<string> Languages { get; }

    int ChunkMilliseconds { get; }

    bool CanDetectLanguage { get; }

    /// <summary>Throws <see cref="TinyAsrLanguageNotSupportedException"/> if the model lacks the language.</summary>
    IFileRecognizer CreateFileRecognizer(string language, TranscriptionOptions options);

    /// <summary>Throws <see cref="TinyAsrLanguageNotSupportedException"/> if the model lacks the language.</summary>
    ILiveRecognizer CreateLiveRecognizer(string language, StreamingOptions options);

    LanguageDetectionResult? DetectLanguage(ReadOnlySpan<float> samples, string candidates);
}

/// <summary>Recognizes a recording. Not thread-safe.</summary>
internal interface IFileRecognizer : IDisposable
{
    string Language { get; }

    void Push(ReadOnlySpan<float> samples);

    void Finish();

    /// <summary>Returns the next piece, or null if it needs more audio or, once finished, if there are no more.</summary>
    IReadOnlyList<TranscribedWord>? Next();
}

/// <summary>Recognizes live audio. Not thread-safe.</summary>
internal interface ILiveRecognizer : IDisposable
{
    string Language { get; }

    IReadOnlyList<TranscriptionUpdate> Push(ReadOnlySpan<float> samples);

    IReadOnlyList<TranscriptionUpdate> Finish();
}
