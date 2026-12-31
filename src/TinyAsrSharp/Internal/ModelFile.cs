using System.IO.Compression;

namespace TinyAsrSharp.Internal;

/// <summary>Reads model files, compressed with gzip or not.</summary>
internal static class ModelFile
{
    public static bool IsCompressed(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            return IsCompressed(file);
        }
        catch (Exception e) when (IsReadError(e))
        {
            throw Unreadable(path, e);
        }
    }

    public static byte[] ReadAllBytes(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            var compressed = IsCompressed(file);
            file.Position = 0;
            if (!compressed)
            {
                var bytes = new byte[file.Length];
                file.ReadExactly(bytes);
                return bytes;
            }

            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var output = new MemoryStream();
            gzip.CopyTo(output);
            return output.ToArray();
        }
        catch (Exception e) when (IsReadError(e))
        {
            throw Unreadable(path, e);
        }
    }

    private static bool IsCompressed(FileStream file) => file.ReadByte() == 0x1F && file.ReadByte() == 0x8B;

    private static bool IsReadError(Exception e) =>
        e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException or ArgumentException;

    private static TinyAsrModelLoadException Unreadable(string path, Exception cause) =>
        new($"The model file '{path}' could not be read: {cause.Message}", path, cause);
}
