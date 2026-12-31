using System.Runtime.InteropServices;

namespace TinyAsrSharp.Internal.Native;

internal sealed unsafe class NativeFileRecognizer : IFileRecognizer
{
    private readonly FileHandle _file;

    public NativeFileRecognizer(FileHandle file)
    {
        _file = file;
        Language = NativeBackend.ReadString(NativeMethods.tinyasr_file_lang(file));
    }

    public string Language { get; }

    public void Push(ReadOnlySpan<float> samples)
    {
        fixed (float* audio = samples)
        {
            NativeMethods.tinyasr_file_push(_file, audio, (nuint)samples.Length);
        }
    }

    public void Finish() => NativeMethods.tinyasr_file_finish(_file);

    public IReadOnlyList<TranscribedWord>? Next()
    {
        // the text belongs to the native object and is valid until its next call; this class is used by one caller at a time
        var json = NativeMethods.tinyasr_file_next(_file);
        return json == null ? null : EventParser.ParseWords(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(json));
    }

    public void Dispose() => _file.Dispose();
}

internal sealed unsafe class NativeLiveRecognizer : ILiveRecognizer
{
    private readonly SessionHandle _session;

    public NativeLiveRecognizer(SessionHandle session)
    {
        _session = session;
        Language = NativeBackend.ReadString(NativeMethods.tinyasr_session_lang(session));
    }

    public string Language { get; }

    public IReadOnlyList<TranscriptionUpdate> Push(ReadOnlySpan<float> samples)
    {
        fixed (float* audio = samples)
        {
            return Parse(NativeMethods.tinyasr_session_push(_session, audio, (nuint)samples.Length));
        }
    }

    public IReadOnlyList<TranscriptionUpdate> Finish() => Parse(NativeMethods.tinyasr_session_finish(_session));

    public void Dispose() => _session.Dispose();

    private static List<TranscriptionUpdate> Parse(byte* json) =>
        json == null ? [] : EventParser.ParseEvents(MemoryMarshal.CreateReadOnlySpanFromNullTerminated(json));
}
