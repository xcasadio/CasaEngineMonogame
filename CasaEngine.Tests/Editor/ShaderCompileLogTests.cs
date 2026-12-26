using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Shaders;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// A shader that fails to compile is told in the Logs tab (<see cref="Logs"/>), once per save, and told again when it is
/// repaired. Compiles with mgfxc; no graphics device.
/// </summary>
/// <remarks>
/// <see cref="Logs"/> is global and many tests call <see cref="Logs.Close"/>, which detaches every logger: each test attaches its
/// own, and the class runs without any other test beside it.
/// </remarks>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ShaderCompileLogTests : IDisposable
{
    private const string ValidEffect = """
        float4 MainPS(float4 position : SV_Position) : COLOR0 { return float4(1, 0, 0, 1); }
        technique Main { pass P0 { PixelShader = compile ps_3_0 MainPS(); } }
        """;

    private const string BrokenEffect = """
        float4 MainPS(float4 position : SV_Position) : COLOR0 { return float4(1, 0, 0, 1) }
        technique Main { pass P0 { PixelShader = compile ps_3_0 MainPS(); } }
        """;

    internal sealed class CapturingLogger : ILogger
    {
        private readonly List<(LogVerbosity Verbosity, string Message)> _entries = new();

        public void Close() { }
        public void WriteTrace(string msg) => Add(LogVerbosity.Trace, msg);
        public void WriteDebug(string msg) => Add(LogVerbosity.Debug, msg);
        public void WriteInfo(string msg) => Add(LogVerbosity.Info, msg);
        public void WriteWarning(string msg) => Add(LogVerbosity.Warning, msg);
        public void WriteError(string msg) => Add(LogVerbosity.Error, msg);

        public (LogVerbosity Verbosity, string Message)[] About(string file)
        {
            lock (_entries)
            {
                return _entries.Where(entry => entry.Message.Contains(file)).ToArray();
            }
        }

        private void Add(LogVerbosity verbosity, string message)
        {
            lock (_entries)
            {
                _entries.Add((verbosity, message));
            }
        }
    }

    private readonly CapturingLogger _logger = new();

    public ShaderCompileLogTests() => Logs.AddLogger(_logger);

    public void Dispose() => Logs.Close();

    [Fact]
    public void AProjectEffect_IsToldOncePerSave_AndWhenItIsRepaired()
    {
        string root = Directory.CreateTempSubdirectory("casa-shader-log").FullName;
        try
        {
            string name = $"Tint{Guid.NewGuid():N}.fx";
            string path = Path.Combine(root, name);
            var info = new AssetInfo(Guid.NewGuid()) { Name = "tint", FileName = name };
            using var set = new ProjectEffectSet(new AssetContentManager(), root, new[] { info }, null);
            ProjectEffectSet.Entry entry = Assert.Single(set.Entries);

            Save(path, BrokenEffect, 1);
            set.Apply(entry, set.Compile(entry));
            set.Apply(entry, set.Compile(entry));

            var (verbosity, message) = Assert.Single(_logger.About(name));
            Assert.Equal(LogVerbosity.Error, verbosity);
            Assert.Contains($"{name} line 1:", message);

            Save(path, BrokenEffect, 2);
            set.Apply(entry, set.Compile(entry));
            Assert.Equal(2, _logger.About(name).Length);

            // The manager has no graphics device: the good compilation cannot be loaded, so nothing is repaired, and it is told once.
            Save(path, ValidEffect, 3);
            set.Apply(entry, set.Compile(entry));
            set.Apply(entry, set.Compile(entry));
            Assert.Equal(3, _logger.About(name).Length);
            Assert.DoesNotContain(_logger.About(name), e => e.Message.Contains("compiles again"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ABuiltInShader_IsToldOncePerSave_AndThatTheLastValidOneStays()
    {
        string root = Directory.CreateTempSubdirectory("casa-shader-log").FullName;
        try
        {
            string relative = CasaEngine.Framework.Rendering.Shaders.BuiltInShaderCatalog.RuntimeShaders[0].SourceRelativePath;
            string path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Save(path, BrokenEffect, 1);

            var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
            using var service = new EditorShaderSourceHotReloadService(runtime);
            Set(service, "_contentSourceRoot", root);
            MethodInfo reload = typeof(EditorShaderSourceHotReloadService)
                .GetMethod("ReloadRootShader", BindingFlags.Instance | BindingFlags.NonPublic)!;

            reload.Invoke(service, new object[] { relative });
            reload.Invoke(service, new object[] { relative });

            var (verbosity, message) = Assert.Single(_logger.About(Path.GetFileName(path)));
            Assert.Equal(LogVerbosity.Error, verbosity);
            Assert.Contains("line 1:", message);
            Assert.Contains("last valid shader stays displayed", message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData("(7,29,7,32)")]
    [InlineData("(7,29-31)")]
    [InlineData("(7,29)")]
    public void TheMessage_KeepsTheFileAndTheLine_WhateverThePositionForm(string position)
    {
        // Its own logger: many tests call Logs.Close, which detaches every logger.
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        string source = $"Span{Guid.NewGuid():N}.fx";

        new ShaderCompileLog().Failed(source, 1, $"E:/Project/fx/Part.fxh{position}: error X3000: broken", false);

        var (_, message) = Assert.Single(logger.About(source));
        Assert.Contains($"{source}, in Part.fxh line 7: error X3000: broken", message);
    }

    [Fact]
    public void AReopenedProject_WithABrokenShader_DoesNotSayThatOneStaysDisplayed()
    {
        string root = Directory.CreateTempSubdirectory("casa-shader-log").FullName;
        try
        {
            string name = $"Tint{Guid.NewGuid():N}.fx";
            string path = Path.Combine(root, name);
            var info = new AssetInfo(Guid.NewGuid()) { Name = "tint", FileName = name };

            // An earlier session compiled it; it is broken when the project is opened again.
            Save(path, ValidEffect, 1);
            Assert.True(ProjectEffectCache.Compile(root, name, TargetPlatform.DesktopGL).Succeeded);
            Save(path, BrokenEffect, 2);

            using var reopened = new ProjectEffectSet(new AssetContentManager(), root, new[] { info }, null);
            reopened.CompileStaleAndAcquire();

            var (_, message) = Assert.Single(_logger.About(name));
            Assert.Contains("No valid version of this shader is available.", message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void AnotherErrorOfTheSameSave_IsToldToo()
    {
        var log = new ShaderCompileLog();
        string name = $"Tint{Guid.NewGuid():N}.fx";

        log.Failed(name, 1, "The process cannot access the file because it is being used.", false);
        log.Failed(name, 1, $"{name}(3,5): error X3000: syntax error", false);
        log.Failed(name, 1, $"{name}(3,5): error X3000: syntax error", false);

        Assert.Equal(2, _logger.About(name).Length);
    }

    [Fact]
    public void AMessageWithoutALine_NamesTheSourceOnce_AndEndsWithOnePeriod()
    {
        var log = new ShaderCompileLog();
        string name = $"Tint{Guid.NewGuid():N}.fx";
        string fullPath = Path.Combine(Path.GetTempPath(), "fx", name);

        log.Failed(name, 1, $"Compile shader {fullPath}: the effect has no technique.", false);

        var (_, message) = Assert.Single(_logger.About(name));
        Assert.Equal($"Shader {name}: the effect has no technique. No valid version of this shader is available.", message);
    }

    [Fact]
    public void ABuiltInShader_ThatCompilesButIsRefusedAtLoad_IsNotToldRepaired()
    {
        string root = Directory.CreateTempSubdirectory("casa-shader-log").FullName;
        try
        {
            // Another built-in shader than the other test uses: the captured log is shared.
            string relative = CasaEngine.Framework.Rendering.Shaders.BuiltInShaderCatalog.RuntimeShaders[1].SourceRelativePath;
            string path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
            using var service = new EditorShaderSourceHotReloadService(runtime);
            Set(service, "_contentSourceRoot", root);

            Save(path, BrokenEffect, 1);
            Reload(service, relative);
            // The adapter has no game: the load of the repaired shader throws.
            Save(path, ValidEffect, 2);
            Reload(service, relative);

            Assert.DoesNotContain(_logger.About(Path.GetFileName(path)), e => e.Message.Contains("compiles again"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ARepairedBuiltInShader_IsToldOnce()
    {
        string root = Directory.CreateTempSubdirectory("casa-shader-log").FullName;
        try
        {
            string relative = CasaEngine.Framework.Rendering.Shaders.BuiltInShaderCatalog.RuntimeShaders[3].SourceRelativePath;
            string path = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var service = new EditorShaderSourceHotReloadService(
                (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter)));
            Set(service, "_contentSourceRoot", root);
            Set(service, "_reloadBuiltInShader", (Func<string, byte[], ShaderHotReloadMetrics>)((_, _) => default));

            Save(path, BrokenEffect, 1);
            Reload(service, relative);
            Save(path, ValidEffect, 2);
            Reload(service, relative);
            Reload(service, relative);

            Assert.Single(_logger.About(Path.GetFileName(path)), e => e.Message.Contains("compiles again"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Theory]
    [InlineData("the shader is too big!", "the shader is too big!")]
    [InlineData("why is this here?.", "why is this here?")]
    [InlineData("the effect has no technique..", "the effect has no technique.")]
    public void AMessage_EndsWithOnePunctuationMark(string output, string ending)
    {
        var log = new ShaderCompileLog();
        string name = $"Tint{Guid.NewGuid():N}.fx";

        log.Failed(name, 1, output, false);

        var (_, message) = Assert.Single(_logger.About(name));
        Assert.Equal($"Shader {name}: {ending} No valid version of this shader is available.", message);
    }

    [Fact]
    public void ABuiltInShaderSourceFolder_ThatIsGone_IsReportedWithoutThrowing()
    {
        using var service = new EditorShaderSourceHotReloadService(
            (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter)));
        Set(service, "_contentSourceRoot", Path.Combine(Path.GetTempPath(), "casa-gone-" + Guid.NewGuid().ToString("N")));

        Reload(service, CasaEngine.Framework.Rendering.Shaders.BuiltInShaderCatalog.RuntimeShaders[2].SourceRelativePath);
    }

    [Fact]
    public void ABrokenInclude_OfAnEffectThatNeverCompiled_IsFollowed()
    {
        string root = Directory.CreateTempSubdirectory("casa-shader-log").FullName;
        try
        {
            string name = $"Tint{Guid.NewGuid():N}.fx";
            string include = $"Part{Guid.NewGuid():N}.fxh";
            Directory.CreateDirectory(Path.Combine(root, "fx"));
            string includePath = Path.Combine(root, "shared", include);
            Directory.CreateDirectory(Path.GetDirectoryName(includePath)!);
            var info = new AssetInfo(Guid.NewGuid()) { Name = "tint", FileName = "fx/" + name };
            Save(Path.Combine(root, "fx", name), $"#include \"../shared/{include}\"\n{ValidEffect}", 1);
            Save(includePath, "float4 Broken(", 1);
            using var set = new ProjectEffectSet(new AssetContentManager(), root, new[] { info }, null);
            ProjectEffectSet.Entry entry = Assert.Single(set.Entries);

            set.Apply(entry, set.Compile(entry));
            var affected = new List<ProjectEffectSet.Entry>();
            set.CollectAffected("shared/" + include, affected);

            Assert.Equal(new[] { entry }, affected);
            // The include dates the save: saved again, the same error is told again.
            int told = _logger.About(name).Length;
            Save(includePath, "float4 Broken(", 2);
            set.Apply(entry, set.Compile(entry));
            Assert.Equal(told + 1, _logger.About(name).Length);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void Reload(EditorShaderSourceHotReloadService service, string relative)
        => typeof(EditorShaderSourceHotReloadService)
            .GetMethod("ReloadRootShader", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(service, new object[] { relative });

    private static void Save(string path, string content, int minute)
    {
        File.WriteAllText(path, content);
        File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 1, 0, minute, 0, DateTimeKind.Utc));
    }

    private static void Set(object target, string field, object value)
        => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
}
