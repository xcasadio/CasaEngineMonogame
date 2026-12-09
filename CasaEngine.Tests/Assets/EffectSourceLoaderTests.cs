using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Shaders;
using CasaEngine.Tests.Rendering;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>
/// ADR-0297, decisions D1 and D4: the runtime reads the compiled code of an effect catalogued as its <c>.fx</c> source from
/// the derived file that <see cref="ProjectEffectCache"/> wrote, and refuses a missing, invalid, foreign or stale one with a
/// message that names the source, the derived file and the cause. No device is needed: the reader is called directly.
/// </summary>
public class EffectSourceLoaderTests
{
    [Fact]
    public void TheLoader_AcceptsTheCompiledEffect_AndTheEffectSource()
    {
        var loader = new EffectLoader();

        Assert.True(loader.IsFileSupported("fx/swirl.mgfxc"));
        Assert.True(loader.IsFileSupported(@"Effects\Ripple.fx"));
        Assert.True(loader.IsFileSupported("Effects/RIPPLE.FX"));
        Assert.False(loader.IsFileSupported("Effects/Ripple.fxh"));
        Assert.False(loader.IsFileSupported("Effects/Ripple.fx.cfx"));
    }

    [Fact]
    public void TheRuntimeReader_AndTheWriter_AgreeOnTheLayout()
    {
        Assert.Equal((ushort)TargetPlatform.DesktopGL, CompiledEffectCacheFile.DesktopGLProfile);
        Assert.Equal(ProjectEffectCache.FormatVersion, CompiledEffectCacheFile.FormatVersion);
        Assert.Equal(ProjectEffectCache.CacheDirectoryName, CompiledEffectCacheFile.CacheDirectoryName);
        Assert.Equal(ProjectEffectCache.EffectsDirectoryName, CompiledEffectCacheFile.EffectsDirectoryName);
        Assert.Equal(ProjectEffectCache.CacheFileExtension, CompiledEffectCacheFile.CacheFileExtension);

        string root = Path.GetFullPath(Path.GetTempPath());
        Assert.Equal(ProjectEffectCache.GetCachePath(root, "fx/swirl.fx"), CompiledEffectCacheFile.GetCachePath(root, "fx/swirl.fx"));
    }

    [Fact]
    public void ACompiledEffect_ReadsBackTheCodeTheWriterRecorded()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            ProjectEffectCompileResult result = ProjectEffectCache.Compile(root, "Effects/Ripple.fx", TargetPlatform.DesktopGL);
            Assert.True(result.Succeeded, result.Logs);

            byte[] code = CompiledEffectCacheFile.ReadByteCode(root, SourcePath(root), CompiledEffectCacheFile.DesktopGLProfile);

            byte[] file = File.ReadAllBytes(result.CachePath);
            Assert.NotEmpty(code);
            Assert.Equal(file.AsSpan(file.Length - code.Length).ToArray(), code);
            Assert.Equal(code.Length, BitConverter.ToInt32(file, file.Length - code.Length - sizeof(int)));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void AMissingDerivedFile_IsRefused_WithWhatToDo()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            var error = Assert.Throws<InvalidOperationException>(
                () => CompiledEffectCacheFile.ReadByteCode(root, SourcePath(root), CompiledEffectCacheFile.DesktopGLProfile));

            AssertNamesSourceAndCache(error, root);
            Assert.Contains("the derived file does not exist", error.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData("Effects/Ripple.fx")]
    [InlineData("Effects/Ripple.fxh")]
    public void AStaleDerivedFile_IsRefused_AndNamesTheChangedSource(string changedFile)
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            Assert.True(ProjectEffectCache.Compile(root, "Effects/Ripple.fx", TargetPlatform.DesktopGL).Succeeded);
            File.AppendAllText(Path.Combine(root, changedFile), Environment.NewLine + "// edited" + Environment.NewLine);

            var error = Assert.Throws<InvalidOperationException>(
                () => CompiledEffectCacheFile.ReadByteCode(root, SourcePath(root), CompiledEffectCacheFile.DesktopGLProfile));

            AssertNamesSourceAndCache(error, root);
            Assert.Contains($"it is stale: '{changedFile}' changed since it was compiled", error.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ADerivedFileOfAnotherProfile_IsRefused()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            WriteHandMadeDerivedFile(root, (ushort)TargetPlatform.Windows);

            var error = Assert.Throws<InvalidOperationException>(
                () => CompiledEffectCacheFile.ReadByteCode(root, SourcePath(root), CompiledEffectCacheFile.DesktopGLProfile));

            AssertNamesSourceAndCache(error, root);
            Assert.Contains($"it was compiled for profile {(ushort)TargetPlatform.Windows}, expected {(ushort)TargetPlatform.DesktopGL}", error.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(8)]
    [InlineData(20)]
    public void ATruncatedHeader_IsRefused(int keptBytes)
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            string cachePath = WriteHandMadeDerivedFile(root, CompiledEffectCacheFile.DesktopGLProfile);
            byte[] bytes = File.ReadAllBytes(cachePath);
            File.WriteAllBytes(cachePath, bytes.AsSpan(0, keptBytes).ToArray());

            var error = Assert.Throws<InvalidOperationException>(
                () => CompiledEffectCacheFile.ReadByteCode(root, SourcePath(root), CompiledEffectCacheFile.DesktopGLProfile));

            AssertNamesSourceAndCache(error, root);
            Assert.True(
                error.Message.Contains("the header is truncated") || error.Message.Contains("the header is invalid"),
                error.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ATruncatedCode_IsRefused()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            string cachePath = WriteHandMadeDerivedFile(root, CompiledEffectCacheFile.DesktopGLProfile);
            byte[] bytes = File.ReadAllBytes(cachePath);
            File.WriteAllBytes(cachePath, bytes.AsSpan(0, bytes.Length - 1).ToArray());

            var error = Assert.Throws<InvalidOperationException>(
                () => CompiledEffectCacheFile.ReadByteCode(root, SourcePath(root), CompiledEffectCacheFile.DesktopGLProfile));

            Assert.Contains("the compiled code is truncated or has a wrong length", error.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ASourceOutsideTheProjectRoot_IsRefused()
    {
        string root = SourceEffectSampleCopy.CreateEmptyDirectory();
        try
        {
            string outside = Path.Combine(Path.GetTempPath(), "outside-" + Guid.NewGuid().ToString("N") + ".fx");

            var error = Assert.Throws<InvalidOperationException>(
                () => CompiledEffectCacheFile.ReadByteCode(root, outside, CompiledEffectCacheFile.DesktopGLProfile));

            Assert.Contains("is outside the project root", error.Message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string SourcePath(string root) => Path.Combine(root, "Effects", "Ripple.fx");

    // A derived file whose hashes match the sources but whose code is a few made-up bytes: enough for the header checks.
    private static string WriteHandMadeDerivedFile(string root, ushort profile)
    {
        string cachePath = ProjectEffectCache.GetCachePath(root, "Effects/Ripple.fx");
        ProjectEffectCache.WriteCacheFile(
            cachePath,
            profile,
            new[] { "Effects/Ripple.fx", "Effects/Ripple.fxh" },
            new[]
            {
                ProjectEffectCache.HashFile(Path.Combine(root, "Effects", "Ripple.fx")),
                ProjectEffectCache.HashFile(Path.Combine(root, "Effects", "Ripple.fxh")),
            },
            new byte[] { 1, 2, 3, 4 });
        return cachePath;
    }

    private static void AssertNamesSourceAndCache(InvalidOperationException error, string root)
    {
        Assert.Contains(Path.GetFullPath(SourcePath(root)), error.Message);
        Assert.Contains(ProjectEffectCache.GetCachePath(root, "Effects/Ripple.fx"), error.Message);
        Assert.Contains("open the project in the editor", error.Message);
    }
}
