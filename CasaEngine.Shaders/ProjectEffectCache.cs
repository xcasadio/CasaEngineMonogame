using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace CasaEngine.Shaders;

/// <summary>
/// Compiles an effect that a project catalogues as its text source (<c>.fx</c>) into a derived file of the project's cache,
/// marked with the SHA-256 of its sources (ADR-0297). The runtime loads that derived file and never compiles.
/// <para/>
/// Location: <c>&lt;project root&gt;/.cache/effects/&lt;relative path of the .fx&gt;.cfx</c>.
/// <para/>
/// Format, little-endian: magic <c>CFX1</c> (4 ASCII bytes), version <c>uint16</c> = 2, profile <c>uint16</c> (the
/// <see cref="TargetPlatform"/> value used), source count <c>n</c> (<c>uint16</c>), then <c>n</c> times the path relative to
/// the project root (<c>uint16</c> length, UTF-8, <c>/</c> as separator) and the SHA-256 of the file (32 bytes). The first
/// source is the effect source itself; the next ones are its dependencies under the project root. Then the length of the
/// compiled code (<c>int32</c>) and the compiled code as <c>mgfxc</c> writes it. The runtime reader
/// (<c>CompiledEffectCacheFile</c> in <c>CasaEngine</c>) reads the same layout; a round-trip test keeps both in step.
/// </summary>
public static class ProjectEffectCache
{
    public const string CacheDirectoryName = ".cache";
    public const string EffectsDirectoryName = "effects";
    public const string CacheFileExtension = ".cfx";
    // 2: the code of mgfxc 3.8.5.1. A file of version 1 holds code of the older compiler with unchanged sources (ADR-0522).
    public const ushort FormatVersion = 2;

    internal const int HashLength = 32;
    internal static readonly byte[] Magic = { (byte)'C', (byte)'F', (byte)'X', (byte)'1' };

    /// <summary>
    /// The full path of the derived file of <paramref name="sourceRelativePath"/>, for example
    /// <c>&lt;root&gt;/.cache/effects/fx/swirl.fx.cfx</c> for <c>fx/swirl.fx</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The path is empty, rooted, or leaves the project root.</exception>
    public static string GetCachePath(string projectRoot, string sourceRelativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectRoot);
        string normalized = NormalizeRelativePath(sourceRelativePath);
        return Path.Combine(
            Path.GetFullPath(projectRoot),
            CacheDirectoryName,
            EffectsDirectoryName,
            normalized.Replace('/', Path.DirectorySeparatorChar) + CacheFileExtension);
    }

    /// <summary>
    /// A path relative to the project root with <c>/</c> as separator, as the derived file records it.
    /// </summary>
    /// <exception cref="ArgumentException">The path is empty, rooted, or leaves the project root.</exception>
    public static string NormalizeRelativePath(string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);

        string normalized = relativePath.Replace('\\', '/');
        if (Path.IsPathRooted(normalized))
        {
            throw new ArgumentException($"The effect source path '{relativePath}' must be relative to the project root.", nameof(relativePath));
        }

        while (normalized.StartsWith("./", StringComparison.Ordinal))
        {
            normalized = normalized.Substring(2);
        }

        string[] segments = normalized.Split('/');
        for (int i = 0; i < segments.Length; i++)
        {
            if (segments[i].Length == 0 || segments[i] == "." || segments[i] == "..")
            {
                throw new ArgumentException($"The effect source path '{relativePath}' must name a file under the project root.", nameof(relativePath));
            }
        }

        return normalized;
    }

    /// <summary>
    /// Compiles <paramref name="sourceRelativePath"/> with <see cref="ShaderCompiler"/> and, on success, writes its derived
    /// file through a temporary file of the same folder, then replaces the previous one. On failure the previous derived file
    /// is left as it is and the result carries the compiler's diagnostics. Dependencies outside the project root are not
    /// recorded; they are listed in <see cref="ProjectEffectCompileResult.IgnoredDependencies"/>.
    /// </summary>
    public static ProjectEffectCompileResult Compile(string projectRoot, string sourceRelativePath, TargetPlatform platform)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectRoot);
        string root = Path.GetFullPath(projectRoot);
        string relative = NormalizeRelativePath(sourceRelativePath);
        string cachePath = GetCachePath(root, relative);
        string sourceFullPath = ToFullPath(root, relative);

        if (!File.Exists(sourceFullPath))
        {
            return Failed(relative, cachePath, $"The effect source '{sourceFullPath}' does not exist.");
        }

        // The source is hashed before it is compiled: a save made during the compilation leaves the derived file stale,
        // never marked up to date with older code.
        byte[] sourceHash = HashFile(sourceFullPath);

        ShaderCompiled compiled;
        try
        {
            compiled = ShaderCompiler.Compile(sourceFullPath, string.Empty, platform, EffectProcessorDebugMode.Optimize);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException)
        {
            // ShaderCompiler reports a failed build by throwing, with the formatted diagnostics in the message. A compiler
            // that Windows does not start (TimeoutException) is reported the same way: a project still opens.
            return Failed(relative, cachePath, ex.Message);
        }

        if (compiled.ByteCode == null || compiled.ByteCode.Length == 0)
        {
            return Failed(relative, cachePath, string.IsNullOrWhiteSpace(compiled.Logs)
                ? $"The compiler returned no code for '{sourceFullPath}'."
                : compiled.Logs);
        }

        var sources = new List<string> { relative };
        var hashes = new List<byte[]> { sourceHash };
        var ignored = new List<string>();
        for (int i = 0; i < compiled.Dependencies.Count; i++)
        {
            string dependency = compiled.Dependencies[i].Trim();
            if (dependency.Length == 0)
            {
                continue;
            }

            string dependencyFullPath = Path.GetFullPath(Path.IsPathRooted(dependency) ? dependency : Path.Combine(Path.GetDirectoryName(sourceFullPath)!, dependency));
            if (!TryGetRelativePathUnderRoot(root, dependencyFullPath, out string dependencyRelative))
            {
                ignored.Add(dependencyFullPath);
                continue;
            }

            if (ContainsPath(sources, dependencyRelative))
            {
                continue;
            }

            sources.Add(dependencyRelative);
            hashes.Add(HashFile(dependencyFullPath));
        }

        WriteCacheFile(cachePath, (ushort)platform, sources, hashes, compiled.ByteCode);
        return new ProjectEffectCompileResult(relative, cachePath, true, compiled.Logs, sources, ignored);
    }

    /// <summary>
    /// True when the derived file of <paramref name="sourceRelativePath"/> exists, has a valid header of profile
    /// <paramref name="platform"/>, and every source it lists still exists with the same SHA-256.
    /// </summary>
    public static bool IsUpToDate(string projectRoot, string sourceRelativePath, TargetPlatform platform = TargetPlatform.DesktopGL)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectRoot);
        string root = Path.GetFullPath(projectRoot);
        string relative = NormalizeRelativePath(sourceRelativePath);
        if (!TryReadHeader(GetCachePath(root, relative), out ushort profile, out List<string> sources, out List<byte[]> hashes)
            || profile != (ushort)platform
            || sources.Count == 0
            || !string.Equals(sources[0], relative, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        for (int i = 0; i < sources.Count; i++)
        {
            string fullPath;
            try
            {
                fullPath = ToFullPath(root, NormalizeRelativePath(sources[i]));
            }
            catch (ArgumentException)
            {
                return false;
            }

            if (!File.Exists(fullPath) || !HashFile(fullPath).AsSpan().SequenceEqual(hashes[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// The sources listed in the derived file of <paramref name="sourceRelativePath"/>, relative to the project root, or an
    /// empty list when the file is missing or its header is invalid. The editor uses it to find the effects an include
    /// file belongs to.
    /// </summary>
    public static IReadOnlyList<string> ReadSources(string projectRoot, string sourceRelativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectRoot);
        return TryReadHeader(GetCachePath(projectRoot, sourceRelativePath), out _, out List<string> sources, out _)
            ? sources
            : Array.Empty<string>();
    }

    private static ProjectEffectCompileResult Failed(string relative, string cachePath, string logs)
    {
        return new ProjectEffectCompileResult(relative, cachePath, false, logs, Array.Empty<string>(), Array.Empty<string>());
    }

    private static string ToFullPath(string root, string normalizedRelativePath)
    {
        return Path.GetFullPath(Path.Combine(root, normalizedRelativePath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static bool TryGetRelativePathUnderRoot(string root, string fullPath, out string relative)
    {
        string candidate = Path.GetRelativePath(root, fullPath);
        if (Path.IsPathRooted(candidate) || candidate == ".." || candidate.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || candidate.StartsWith("../", StringComparison.Ordinal))
        {
            relative = string.Empty;
            return false;
        }

        relative = candidate.Replace('\\', '/');
        return true;
    }

    private static bool ContainsPath(List<string> paths, string path)
    {
        for (int i = 0; i < paths.Count; i++)
        {
            if (string.Equals(paths[i], path, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static byte[] HashFile(string fullPath)
    {
        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return SHA256.HashData(stream);
    }

    internal static void WriteCacheFile(string cachePath, ushort profile, IReadOnlyList<string> sources, IReadOnlyList<byte[]> hashes, byte[] byteCode)
    {
        if (sources.Count > ushort.MaxValue)
        {
            throw new InvalidOperationException($"Too many sources ({sources.Count}) for the derived effect file '{cachePath}'.");
        }

        string directory = Path.GetDirectoryName(cachePath)!;
        Directory.CreateDirectory(directory);
        string temporaryPath = Path.Combine(directory, Path.GetFileName(cachePath) + "." + Guid.NewGuid().ToString("N") + ".tmp");

        try
        {
            using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: false))
            {
                writer.Write(Magic);
                writer.Write(FormatVersion);
                writer.Write(profile);
                writer.Write((ushort)sources.Count);
                for (int i = 0; i < sources.Count; i++)
                {
                    byte[] pathBytes = Encoding.UTF8.GetBytes(sources[i]);
                    if (pathBytes.Length > ushort.MaxValue)
                    {
                        throw new InvalidOperationException($"The source path '{sources[i]}' is too long for the derived effect file '{cachePath}'.");
                    }

                    if (hashes[i].Length != HashLength)
                    {
                        throw new InvalidOperationException($"The hash of '{sources[i]}' is not a SHA-256.");
                    }

                    writer.Write((ushort)pathBytes.Length);
                    writer.Write(pathBytes);
                    writer.Write(hashes[i]);
                }

                writer.Write(byteCode.Length);
                writer.Write(byteCode);
            }

            File.Move(temporaryPath, cachePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    internal static bool TryReadHeader(string cachePath, out ushort profile, out List<string> sources, out List<byte[]> hashes)
    {
        profile = 0;
        sources = new List<string>();
        hashes = new List<byte[]>();
        if (!File.Exists(cachePath))
        {
            return false;
        }

        try
        {
            using var stream = new FileStream(cachePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: false);
            byte[] magic = reader.ReadBytes(Magic.Length);
            if (!magic.AsSpan().SequenceEqual(Magic) || reader.ReadUInt16() != FormatVersion)
            {
                return false;
            }

            profile = reader.ReadUInt16();
            int count = reader.ReadUInt16();
            for (int i = 0; i < count; i++)
            {
                int length = reader.ReadUInt16();
                byte[] pathBytes = reader.ReadBytes(length);
                byte[] hash = reader.ReadBytes(HashLength);
                if (pathBytes.Length != length || hash.Length != HashLength)
                {
                    return false;
                }

                sources.Add(Encoding.UTF8.GetString(pathBytes));
                hashes.Add(hash);
            }

            int codeLength = reader.ReadInt32();
            return codeLength > 0 && stream.Length - stream.Position == codeLength;
        }
        catch (EndOfStreamException)
        {
            return false;
        }
    }
}
