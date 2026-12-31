using System.Runtime.InteropServices;

namespace TinyAsrSharp.Internal.Native;

/// <summary>A native object that is freed once, and never while a call is using it.</summary>
internal abstract class NativeHandle : SafeHandle
{
    protected NativeHandle(nint handle)
        : base(0, ownsHandle: true) => SetHandle(handle);

    public override bool IsInvalid => handle == 0;
}

internal sealed class ModelHandle(nint handle) : NativeHandle(handle)
{
    protected override bool ReleaseHandle()
    {
        NativeMethods.tinyasr_free(handle);
        return true;
    }
}

internal sealed class LanguageModelHandle(nint handle) : NativeHandle(handle)
{
    protected override bool ReleaseHandle()
    {
        NativeMethods.tinylid_free(handle);
        return true;
    }
}

/// <summary>An object that uses the model, so it keeps the model alive: the model is freed after the last of them.</summary>
internal abstract class ModelUserHandle : NativeHandle
{
    private readonly ModelHandle _model;

    /// <summary>Takes over a reference to the model that the caller has already added.</summary>
    protected ModelUserHandle(nint handle, ModelHandle model)
        : base(handle) => _model = model;

    protected sealed override bool ReleaseHandle()
    {
        Free(handle);
        _model.DangerousRelease();
        return true;
    }

    protected abstract void Free(nint handle);
}

internal sealed class SessionHandle(nint handle, ModelHandle model) : ModelUserHandle(handle, model)
{
    protected override void Free(nint handle) => NativeMethods.tinyasr_session_free(handle);
}

internal sealed class FileHandle(nint handle, ModelHandle model) : ModelUserHandle(handle, model)
{
    protected override void Free(nint handle) => NativeMethods.tinyasr_file_free(handle);
}
