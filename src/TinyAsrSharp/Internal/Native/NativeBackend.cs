using System.Runtime.InteropServices;

namespace TinyAsrSharp.Internal.Native;

/// <summary>Runs TinyASR through its C API.</summary>
internal sealed unsafe class NativeBackend : ISpeechBackend
{
    private const int ErrorLength = 512;

    private readonly ModelHandle _model;
    private readonly LanguageModelHandle? _languageModel;

    private NativeBackend(ModelHandle model, LanguageModelHandle? languageModel)
    {
        _model = model;
        _languageModel = languageModel;
        ChunkMilliseconds = (int)NativeMethods.tinyasr_chunk_ms(model);
        var languages = new string[NativeMethods.tinyasr_lang_count(model)];
        for (var i = 0; i < languages.Length; i++)
        {
            languages[i] = ReadString(NativeMethods.tinyasr_lang(model, (uint)i));
        }

        Languages = Array.AsReadOnly(languages);
    }

    public IReadOnlyList<string> Languages { get; }

    public int ChunkMilliseconds { get; }

    public bool CanDetectLanguage => _languageModel is not null;

    public static NativeBackend Load(TinyAsrOptions options)
    {
        CheckLibrary();
        ModelHandle? model = null;
        LanguageModelHandle? languageModel = null;
        try
        {
            var vad = ModelFile.ReadAllBytes(options.VadModelPath);
            model = LoadModel(options, vad);
            NativeMethods.tinyasr_set_threads(model, (uint)options.ThreadCount);
            if (!string.IsNullOrWhiteSpace(options.ParagraphModelPath))
            {
                LoadParagraphModel(model, options.ParagraphModelPath);
            }

            if (!string.IsNullOrWhiteSpace(options.LanguageDetectionModelPath))
            {
                languageModel = LoadLanguageModel(options, vad);
            }

            return new NativeBackend(model, languageModel);
        }
        catch
        {
            languageModel?.Dispose();
            model?.Dispose();
            throw;
        }
    }

    public IFileRecognizer CreateFileRecognizer(string language, TranscriptionOptions options)
    {
        FileHandle handle;
        using (var model = new ModelReference(_model))
        {
            var error = stackalloc byte[ErrorLength];
            var file = NativeMethods.tinyasr_file_new(_model, language, (uint)options.BeamWidth, error, ErrorLength);
            handle = new FileHandle(CheckCreated(file, language), model.Transfer());
        }

        if (options.Context is { } context)
        {
            NativeMethods.tinyasr_file_set_context(handle, context.Title, context.Description, context.Caption, context.Score ?? 0);
        }

        return new NativeFileRecognizer(handle);
    }

    public ILiveRecognizer CreateLiveRecognizer(string language, StreamingOptions options)
    {
        SessionHandle handle;
        using (var model = new ModelReference(_model))
        {
            var error = stackalloc byte[ErrorLength];

            // without a clock of ours, TinyASR uses its own
            var session = NativeMethods.tinyasr_session_new(
                _model, language, clock: 0, (uint)options.BeamWidth, options.LowCpu ? 1 : 0, error, ErrorLength);
            handle = new SessionHandle(CheckCreated(session, language), model.Transfer());
        }

        if (options.Context is { } context)
        {
            NativeMethods.tinyasr_session_set_context(handle, context.Title, context.Description, context.Caption, context.Score ?? 0);
        }

        return new NativeLiveRecognizer(handle);
    }

    public LanguageDetectionResult? DetectLanguage(ReadOnlySpan<float> samples, string candidates)
    {
        if (samples.IsEmpty)
        {
            return null;
        }

        var language = stackalloc byte[64];
        float probability;
        int found;
        fixed (float* audio = samples)
        {
            found = NativeMethods.tinylid_detect(_languageModel!, audio, (nuint)samples.Length, candidates, language, 64, &probability);
        }

        return found switch
        {
            1 => new LanguageDetectionResult { Language = ReadString(language), Probability = probability },
            0 => null,
            _ => throw new TinyAsrException("TinyASR could not run the language detection."),
        };
    }

    public void Dispose()
    {
        _languageModel?.Dispose();
        _model.Dispose();
    }

    internal static string ReadString(byte* text) => Marshal.PtrToStringUTF8((nint)text) ?? string.Empty;

    private static void CheckLibrary()
    {
        uint version;
        try
        {
            version = NativeMethods.tinyasr_version();
        }
        catch (Exception e) when (e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            throw new TinyAsrNativeLibraryException(
                $"The native TinyASR library could not be loaded on '{RuntimeInformation.RuntimeIdentifier}'. "
                + "See the supported platforms in the documentation of TinyAsrSharp.",
                e);
        }

        if (version != NativeMethods.SupportedVersion)
        {
            throw new TinyAsrNativeLibraryException(
                $"The native TinyASR library is version {version}, but this package needs version {NativeMethods.SupportedVersion}.");
        }
    }

    private static ModelHandle LoadModel(TinyAsrOptions options, byte[] vad)
    {
        var error = stackalloc byte[ErrorLength];
        nint model;
        if (!ModelFile.IsCompressed(options.ModelPath) && !ModelFile.IsCompressed(options.VadModelPath))
        {
            // reads one tensor at a time, so it needs less memory
            model = NativeMethods.tinyasr_load_file(options.ModelPath, options.VadModelPath, error, ErrorLength);
        }
        else
        {
            var asr = ModelFile.ReadAllBytes(options.ModelPath);
            fixed (byte* asrBytes = asr, vadBytes = vad)
            {
                model = NativeMethods.tinyasr_load(asrBytes, (nuint)asr.Length, vadBytes, (nuint)vad.Length, error, ErrorLength);
            }
        }

        if (model == 0)
        {
            // the reason names the file only when it is about the VAD
            var reason = ReadString(error);
            var isVad = reason.Contains("vad", StringComparison.OrdinalIgnoreCase)
                || reason.Contains("onnx", StringComparison.OrdinalIgnoreCase);
            throw LoadError(isVad ? options.VadModelPath : options.ModelPath, reason);
        }

        return new ModelHandle(model);
    }

    private static void LoadParagraphModel(ModelHandle model, string path)
    {
        var bytes = ReadNotEmpty(path);
        var error = stackalloc byte[ErrorLength];
        fixed (byte* data = bytes)
        {
            if (NativeMethods.tinyasr_set_para(model, data, (nuint)bytes.Length, error, ErrorLength) != 1)
            {
                throw LoadError(path, ReadString(error));
            }
        }
    }

    private static LanguageModelHandle LoadLanguageModel(TinyAsrOptions options, byte[] vad)
    {
        var path = options.LanguageDetectionModelPath!;
        var bytes = ReadNotEmpty(path);
        nint pointer;
        fixed (byte* data = bytes)
        {
            pointer = NativeMethods.tinylid_load(data, (nuint)bytes.Length);
        }

        if (pointer == 0)
        {
            throw LoadError(path, "not a valid tinylid model");
        }

        var model = new LanguageModelHandle(pointer);
        fixed (byte* data = vad)
        {
            if (NativeMethods.tinylid_set_vad(model, data, (nuint)vad.Length) != 0)
            {
                model.Dispose();
                throw LoadError(options.VadModelPath, "not a Silero VAD v5 or v6 model");
            }
        }

        NativeMethods.tinylid_set_threads(model, (uint)options.ThreadCount);
        return model;
    }

    /// <summary>Reads a file that TinyASR would silently ignore if it were empty.</summary>
    private static byte[] ReadNotEmpty(string path)
    {
        var bytes = ModelFile.ReadAllBytes(path);
        return bytes.Length > 0 ? bytes : throw LoadError(path, "the file is empty");
    }

    private static TinyAsrModelLoadException LoadError(string path, string reason) =>
        new($"TinyASR could not load the model '{path}': {reason}.", path);

    /// <summary>With a loaded model, the language is the only reason not to create a recognition.</summary>
    private nint CheckCreated(nint pointer, string language) =>
        pointer != 0 ? pointer : throw new TinyAsrLanguageNotSupportedException(language, Languages);

    /// <summary>A reference that keeps the model alive, released unless it is transferred to a handle.</summary>
    private ref struct ModelReference
    {
        private readonly ModelHandle _model;
        private bool _owned;

        public ModelReference(ModelHandle model)
        {
            _model = model;
            model.DangerousAddRef(ref _owned);
        }

        public ModelHandle Transfer()
        {
            _owned = false;
            return _model;
        }

        public void Dispose()
        {
            if (_owned)
            {
                _model.DangerousRelease();
                _owned = false;
            }
        }
    }
}
