using System.Security.Cryptography;
using System.Text;

namespace CasaEngine.Framework.Assets.Loaders;

/// <summary>
/// Reads the derived file of an effect that a project catalogues as its <c>.fx</c> source (ADR-0297), and checks it against
/// the sources before handing out the compiled code. The runtime never compiles: a missing, invalid or stale file is an error
/// that says to open the project in the editor, or to run again the tool that wrote it.
/// <para/>
/// The layout is the one <c>CasaEngine.Shaders.ProjectEffectCache</c> writes (little-endian): magic <c>CFX1</c>, version
/// <c>uint16</c> = 2, profile <c>uint16</c>, source count <c>uint16</c>, then per source a path relative to the project root
/// (<c>uint16</c> length, UTF-8, <c>/</c> separators) and its SHA-256 (32 bytes), then the code length (<c>int32</c>) and the
/// compiled code. A round-trip test keeps the writer and this reader in step.
/// </summary>
internal static class CompiledEffectCacheFile
{
    public const string CacheDirectoryName = ".cache";
    public const string EffectsDirectoryName = "effects";
    public const string CacheFileExtension = ".cfx";
    public const ushort FormatVersion = 2;

    /// <summary>
    /// The profile of the desktop runtime: the value of <c>TargetPlatform.DesktopGL</c> in <c>CasaEngine.Shaders</c>, which
    /// the runtime does not reference. A test checks that both values agree.
    /// </summary>
    public const ushort DesktopGLProfile = 4;

    private const int HashLength = 32;
    private static readonly byte[] Magic = { (byte)'C', (byte)'F', (byte)'X', (byte)'1' };

    /// <summary>The full path of the derived file of <paramref name="sourceRelativePath"/> (<c>/</c> separators).</summary>
    public static string GetCachePath(string projectRoot, string sourceRelativePath)
    {
        return Path.Combine(
            projectRoot,
            CacheDirectoryName,
            EffectsDirectoryName,
            sourceRelativePath.Replace('/', Path.DirectorySeparatorChar) + CacheFileExtension);
    }

    /// <summary>
    /// The compiled code of the effect whose source is <paramref name="sourceFullPath"/>, read from its derived file under
    /// <paramref name="projectRoot"/> once every listed source matches its recorded SHA-256.
    /// </summary>
    /// <exception cref="InvalidOperationException">The source lies outside the project root, or the derived file is missing,
    /// invalid, of another profile, or stale. The message names the source, the derived file and the cause.</exception>
    public static byte[] ReadByteCode(string projectRoot, string sourceFullPath, ushort expectedProfile)
    {
        string root = Path.GetFullPath(projectRoot);
        string source = Path.GetFullPath(sourceFullPath);
        string relative = Path.GetRelativePath(root, source);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The effect source '{source}' is outside the project root '{root}': its derived file cannot be located.");
        }

        relative = relative.Replace('\\', '/');
        string cachePath = GetCachePath(root, relative);

        if (!File.Exists(cachePath))
        {
            throw Refuse(source, cachePath, "the derived file does not exist");
        }

        using var stream = new FileStream(cachePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: false);
        try
        {
            byte[] magic = reader.ReadBytes(Magic.Length);
            if (!magic.AsSpan().SequenceEqual(Magic))
            {
                throw Refuse(source, cachePath, "the header is invalid (not a derived effect file)");
            }

            ushort version = reader.ReadUInt16();
            if (version != FormatVersion)
            {
                throw Refuse(source, cachePath, $"it was written for another version of the engine (format version {version}, expected {FormatVersion})");
            }

            ushort profile = reader.ReadUInt16();
            if (profile != expectedProfile)
            {
                throw Refuse(source, cachePath, $"it was compiled for profile {profile}, expected {expectedProfile}");
            }

            int count = reader.ReadUInt16();
            if (count == 0)
            {
                throw Refuse(source, cachePath, "the header lists no source");
            }

            for (int i = 0; i < count; i++)
            {
                int length = reader.ReadUInt16();
                byte[] pathBytes = ReadExactly(reader, length, source, cachePath);
                byte[] recordedHash = ReadExactly(reader, HashLength, source, cachePath);
                string listedRelative = Encoding.UTF8.GetString(pathBytes);

                if (i == 0 && !string.Equals(listedRelative, relative, StringComparison.OrdinalIgnoreCase))
                {
                    throw Refuse(source, cachePath, $"it was written for the source '{listedRelative}'");
                }

                string listedFullPath = Path.GetFullPath(Path.Combine(root, listedRelative.Replace('/', Path.DirectorySeparatorChar)));
                if (!File.Exists(listedFullPath))
                {
                    throw Refuse(source, cachePath, $"its source '{listedRelative}' does not exist");
                }

                if (!HashFile(listedFullPath).AsSpan().SequenceEqual(recordedHash))
                {
                    throw Refuse(source, cachePath, $"it is stale: '{listedRelative}' changed since it was compiled");
                }
            }

            int codeLength = reader.ReadInt32();
            if (codeLength <= 0 || stream.Length - stream.Position != codeLength)
            {
                throw Refuse(source, cachePath, "the compiled code is truncated or has a wrong length");
            }

            return reader.ReadBytes(codeLength);
        }
        catch (EndOfStreamException)
        {
            throw Refuse(source, cachePath, "the header is truncated");
        }
    }

    private static byte[] ReadExactly(BinaryReader reader, int count, string source, string cachePath)
    {
        byte[] bytes = reader.ReadBytes(count);
        if (bytes.Length != count)
        {
            throw Refuse(source, cachePath, "the header is truncated");
        }

        return bytes;
    }

    private static byte[] HashFile(string fullPath)
    {
        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return SHA256.HashData(stream);
    }

    private static InvalidOperationException Refuse(string source, string cachePath, string cause)
    {
        return new InvalidOperationException(
            $"Cannot load the effect '{source}' from its derived file '{cachePath}': {cause}. The runtime does not compile "
            + "effects: open the project in the editor, which compiles it, or run again the tool that wrote the project.");
    }
}
