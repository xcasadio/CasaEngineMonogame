using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Shaders;
using CasaEngine.Tests.Scene;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0297: <see cref="ProjectEffectCache"/> compiles a project's <c>.fx</c> source into <c>.cache/effects/&lt;path&gt;.cfx</c>,
/// marked with the SHA-256 of the source and of its includes under the project root. The compiling tests run <c>mgfxc</c> on a
/// copy of <c>Projects/SourceEffectSample</c>.
/// </summary>
public class ProjectEffectCacheTests
{
    [Fact]
    public void GetCachePath_PutsTheDerivedFileUnderTheCacheFolder_WithTheSourcePathAndTheCfxExtension()
    {
        string root = Path.Combine(Path.GetTempPath(), "project-root");

        string path = ProjectEffectCache.GetCachePath(root, "fx/swirl.fx");
        string fromBackslashes = ProjectEffectCache.GetCachePath(root, @"fx\swirl.fx");

        Assert.Equal(Path.Combine(Path.GetFullPath(root), ".cache", "effects", "fx", "swirl.fx.cfx"), path);
        Assert.Equal(path, fromBackslashes);
    }

    [Theory]
    [InlineData("../outside.fx")]
    [InlineData("fx/../../outside.fx")]
    [InlineData("")]
    public void GetCachePath_RefusesAPathThatDoesNotNameAFileUnderTheRoot(string relativePath)
    {
        Assert.ThrowsAny<ArgumentException>(() => ProjectEffectCache.GetCachePath(Path.GetTempPath(), relativePath));
    }

    // A derived file written before the compiler changed holds older code with unchanged sources: its version must refuse it.
    [Fact]
    public void ADerivedFileOfFormatVersion1_IsStaleForTheEditor_AndRefusedByTheRuntime()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            ProjectEffectCompileResult result = ProjectEffectCache.Compile(root, "Effects/Ripple.fx", TargetPlatform.DesktopGL);
            Assert.True(result.Succeeded, result.Logs);
            byte[] bytes = File.ReadAllBytes(result.CachePath);
            bytes[4] = 1; // the version follows the four magic bytes, little-endian
            bytes[5] = 0;
            File.WriteAllBytes(result.CachePath, bytes);

            Assert.False(ProjectEffectCache.IsUpToDate(root, "Effects/Ripple.fx"));
            var error = Assert.Throws<InvalidOperationException>(() => CompiledEffectCacheFile.ReadByteCode(
                root, Path.Combine(root, "Effects", "Ripple.fx"), CompiledEffectCacheFile.DesktopGLProfile));
            Assert.Contains("written for another version of the engine (format version 1, expected 2)", error.Message);
            Assert.Contains("open the project in the editor", error.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    // mgfxc writes into the compiled code the source path as it is given to it.
    [Fact]
    public void TheDerivedFile_HoldsNoPathOfTheMachine_AndDoesNotDependOnTheProjectFolder()
    {
        string first = SourceEffectSampleCopy.Create();
        string second = SourceEffectSampleCopy.Create();
        try
        {
            ProjectEffectCompileResult one = ProjectEffectCache.Compile(first, "Effects/Ripple.fx", TargetPlatform.DesktopGL);
            ProjectEffectCompileResult two = ProjectEffectCache.Compile(second, "Effects/Ripple.fx", TargetPlatform.DesktopGL);
            Assert.True(one.Succeeded, one.Logs);
            Assert.True(two.Succeeded, two.Logs);

            byte[] bytes = File.ReadAllBytes(one.CachePath);
            string text = System.Text.Encoding.Latin1.GetString(bytes);
            Assert.DoesNotContain(Path.GetFileName(first), text);
            Assert.DoesNotContain(Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetTempPath())) + "/", text.Replace('\\', '/'));
            Assert.Equal(bytes, File.ReadAllBytes(two.CachePath));
            Assert.Equal(new[] { "Effects/Ripple.fx", "Effects/Ripple.fxh" }, one.Sources);
        }
        finally
        {
            Directory.Delete(first, true);
            Directory.Delete(second, true);
        }
    }

    [Fact]
    public void TheHeader_ReadsBackWhatWasWritten()
    {
        string root = SourceEffectSampleCopy.CreateEmptyDirectory();
        try
        {
            string cachePath = ProjectEffectCache.GetCachePath(root, "fx/swirl.fx");
            byte[] firstHash = Enumerable.Range(0, 32).Select(i => (byte)i).ToArray();
            byte[] secondHash = Enumerable.Range(100, 32).Select(i => (byte)i).ToArray();

            ProjectEffectCache.WriteCacheFile(
                cachePath,
                (ushort)TargetPlatform.DesktopGL,
                new[] { "fx/swirl.fx", "fx/é-include.fxh" },
                new[] { firstHash, secondHash },
                new byte[] { 1, 2, 3, 4, 5 });

            Assert.True(ProjectEffectCache.TryReadHeader(cachePath, out ushort profile, out var sources, out var hashes));
            Assert.Equal((ushort)TargetPlatform.DesktopGL, profile);
            Assert.Equal(new[] { "fx/swirl.fx", "fx/é-include.fxh" }, sources);
            Assert.Equal(firstHash, hashes[0]);
            Assert.Equal(secondHash, hashes[1]);
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(cachePath)!, "*.tmp"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Compile_WritesTheDerivedFile_WithTheSourceThenItsInclude_AndItIsUpToDate()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            ProjectEffectCompileResult result = ProjectEffectCache.Compile(root, SourceEffectSampleCopy.EffectFileName, TargetPlatform.DesktopGL);

            Assert.True(result.Succeeded, result.Logs);
            Assert.True(File.Exists(result.CachePath));
            Assert.Equal(ProjectEffectCache.GetCachePath(root, "Effects/Ripple.fx"), result.CachePath);
            Assert.Equal(new[] { "Effects/Ripple.fx", "Effects/Ripple.fxh" }, result.Sources);
            Assert.Empty(result.IgnoredDependencies);
            Assert.Equal(result.Sources, ProjectEffectCache.ReadSources(root, "Effects/Ripple.fx"));
            Assert.True(ProjectEffectCache.IsUpToDate(root, "Effects/Ripple.fx"));
            Assert.False(ProjectEffectCache.IsUpToDate(root, "Effects/Ripple.fx", TargetPlatform.Windows));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData("Effects/Ripple.fx")]
    [InlineData("Effects/Ripple.fxh")]
    public void TheDerivedFile_IsStale_AfterTheSourceOrItsIncludeChanges(string changedFile)
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            Assert.True(ProjectEffectCache.Compile(root, "Effects/Ripple.fx", TargetPlatform.DesktopGL).Succeeded);

            File.AppendAllText(Path.Combine(root, changedFile), Environment.NewLine + "// edited" + Environment.NewLine);

            Assert.False(ProjectEffectCache.IsUpToDate(root, "Effects/Ripple.fx"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void TheDerivedFile_IsStale_WhenItIsMissing_OrWhenAListedSourceIsMissing()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            Assert.False(ProjectEffectCache.IsUpToDate(root, "Effects/Ripple.fx"));
            Assert.Empty(ProjectEffectCache.ReadSources(root, "Effects/Ripple.fx"));

            Assert.True(ProjectEffectCache.Compile(root, "Effects/Ripple.fx", TargetPlatform.DesktopGL).Succeeded);
            File.Delete(Path.Combine(root, "Effects", "Ripple.fxh"));

            Assert.False(ProjectEffectCache.IsUpToDate(root, "Effects/Ripple.fx"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void AFailedCompilation_ReturnsTheDiagnosticsWithTheLine_AndLeavesThePreviousDerivedFile()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            ProjectEffectCompileResult good = ProjectEffectCache.Compile(root, "Effects/Ripple.fx", TargetPlatform.DesktopGL);
            Assert.True(good.Succeeded, good.Logs);
            byte[] goodBytes = File.ReadAllBytes(good.CachePath);

            string sourcePath = Path.Combine(root, "Effects", "Ripple.fx");
            File.WriteAllText(sourcePath, File.ReadAllText(sourcePath).Replace("return float4(scene.rgb, 1.0f);", "return float4(scene.rgb, 1.0f)"));

            ProjectEffectCompileResult failed = ProjectEffectCache.Compile(root, "Effects/Ripple.fx", TargetPlatform.DesktopGL);

            Assert.False(failed.Succeeded);
            Assert.Contains("Ripple.fx(", failed.Logs);
            Assert.Empty(failed.Sources);
            Assert.Equal(goodBytes, File.ReadAllBytes(good.CachePath));
            Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(good.CachePath)!, "*.tmp"));
            Assert.False(ProjectEffectCache.IsUpToDate(root, "Effects/Ripple.fx"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Compile_OfAMissingSource_FailsWithoutWritingAnything()
    {
        string root = SourceEffectSampleCopy.CreateEmptyDirectory();
        try
        {
            ProjectEffectCompileResult result = ProjectEffectCache.Compile(root, "Effects/Missing.fx", TargetPlatform.DesktopGL);

            Assert.False(result.Succeeded);
            Assert.Contains("does not exist", result.Logs);
            Assert.False(File.Exists(result.CachePath));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}

/// <summary>A disposable copy of <c>Projects/SourceEffectSample</c> (ADR-0297), so a test may edit its sources.</summary>
internal static class SourceEffectSampleCopy
{
    public const string EffectFileName = @"Effects\Ripple.fx";

    /// <summary>The catalogue id of <c>Effects/Ripple.fx</c> in <c>AssetInfos.json</c>.</summary>
    public static readonly Guid EffectId = Guid.Parse("48430434-e7e3-4bc0-aaf2-8b09a2df3980");

    public static string Create()
    {
        string source = Path.Combine(LegacyCameraEntityDataTests.FindRepositoryRoot(), "Projects", "SourceEffectSample");
        string destination = CreateEmptyDirectory();
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            if (relative.StartsWith(ProjectEffectCache.CacheDirectoryName, StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith(".casaeditor", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        return destination;
    }

    public static string CreateEmptyDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-source-effect-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
