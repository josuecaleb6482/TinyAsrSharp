using System.Runtime.InteropServices;

namespace TinyAsrSharp.Internal.Native;

/// <summary>The functions of <c>tinyasr.h</c> and <c>tinylid.h</c> that this library uses.</summary>
internal static unsafe partial class NativeMethods
{
    /// <summary>The value of <c>tinyasr_version()</c> that these declarations were written for.</summary>
    public const uint SupportedVersion = 10;

    private const string Library = "tinyasrsharp_native";

    [LibraryImport(Library)]
    public static partial uint tinyasr_version();

    [LibraryImport(Library)]
    public static partial nint tinyasr_load(byte* asr, nuint asrLength, byte* vad, nuint vadLength, byte* error, nuint errorLength);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint tinyasr_load_file(string asrPath, string vadPath, byte* error, nuint errorLength);

    [LibraryImport(Library)]
    public static partial int tinyasr_set_para(ModelHandle model, byte* paragraph, nuint paragraphLength, byte* error, nuint errorLength);

    [LibraryImport(Library)]
    public static partial void tinyasr_set_threads(ModelHandle model, uint threads);

    [LibraryImport(Library)]
    public static partial void tinyasr_free(nint model);

    [LibraryImport(Library)]
    public static partial uint tinyasr_chunk_ms(ModelHandle model);

    [LibraryImport(Library)]
    public static partial uint tinyasr_lang_count(ModelHandle model);

    [LibraryImport(Library)]
    public static partial byte* tinyasr_lang(ModelHandle model, uint index);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint tinyasr_session_new(ModelHandle model, string language, nint clock, uint beam, int lowCpu, byte* error, nuint errorLength);

    [LibraryImport(Library)]
    public static partial byte* tinyasr_session_push(SessionHandle session, float* samples, nuint length);

    [LibraryImport(Library)]
    public static partial byte* tinyasr_session_finish(SessionHandle session);

    [LibraryImport(Library)]
    public static partial byte* tinyasr_session_lang(SessionHandle session);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial void tinyasr_session_set_context(SessionHandle session, string? title, string? description, string? caption, float score);

    [LibraryImport(Library)]
    public static partial void tinyasr_session_free(nint session);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint tinyasr_file_new(ModelHandle model, string language, uint beam, byte* error, nuint errorLength);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial void tinyasr_file_set_context(FileHandle file, string? title, string? description, string? caption, float score);

    [LibraryImport(Library)]
    public static partial void tinyasr_file_push(FileHandle file, float* samples, nuint length);

    [LibraryImport(Library)]
    public static partial void tinyasr_file_finish(FileHandle file);

    [LibraryImport(Library)]
    public static partial byte* tinyasr_file_lang(FileHandle file);

    [LibraryImport(Library)]
    public static partial byte* tinyasr_file_next(FileHandle file);

    [LibraryImport(Library)]
    public static partial void tinyasr_file_free(nint file);

    [LibraryImport(Library)]
    public static partial nint tinylid_load(byte* model, nuint length);

    [LibraryImport(Library)]
    public static partial int tinylid_set_vad(LanguageModelHandle model, byte* vad, nuint length);

    [LibraryImport(Library)]
    public static partial void tinylid_set_threads(LanguageModelHandle model, uint threads);

    [LibraryImport(Library, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int tinylid_detect(LanguageModelHandle model, float* samples, nuint length, string candidates, byte* language, nuint languageLength, float* probability);

    [LibraryImport(Library)]
    public static partial void tinylid_free(nint model);
}
