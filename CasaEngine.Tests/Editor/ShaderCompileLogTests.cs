using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// A shader that fails to compile is told in the Logs tab (<see cref="Logs"/>), once per save, and told again when it is
/// repaired. Compiles with mgfxc; no graphics device.
/// </summary>
public sealed class ShaderCompileLogTests
{
    private const string ValidEffect = """
        float4 MainPS(float4 position : SV_Position) : COLOR0 { return float4(1, 0, 0, 1); }
        technique Main { pass P0 { PixelShader = compile ps_3_0 MainPS(); } }
        """;

    private const string BrokenEffect = """
        float4 MainPS(float4 position : SV_Position) : COLOR0 { return float4(1, 0, 0, 1) }
        technique Main { pass P0 { PixelShader = compile ps_3_0 MainPS(); } }
        """;

    private sealed class CapturingLogger : ILogger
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

    private static readonly CapturingLogger Logger = CreateLogger();

    private static CapturingLogger CreateLogger()
    {
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        return logger;
    }

    [Fact]
    public void AProjectEffect_IsToldOncePerSave_AndWhenItIsRepaired()
    {
        CapturingLogger logger = Logger;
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

            var (verbosity, message) = Assert.Single(logger.About(name));
            Assert.Equal(LogVerbosity.Error, verbosity);
            Assert.Contains($"{name} line 1:", message);

            Save(path, BrokenEffect, 2);
            set.Apply(entry, set.Compile(entry));
            Assert.Equal(2, logger.About(name).Length);

            Save(path, ValidEffect, 3);
            // The manager has no graphics device: the load that follows the good compilation is not the subject.
            Record.Exception(() => set.Apply(entry, set.Compile(entry)));
            Assert.Contains(logger.About(name), e => e.Verbosity == LogVerbosity.Info && e.Message.Contains("compiles again"));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ABuiltInShader_IsToldOncePerSave_AndThatTheLastValidOneStays()
    {
        CapturingLogger logger = Logger;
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

            var (verbosity, message) = Assert.Single(logger.About(Path.GetFileName(path)));
            Assert.Equal(LogVerbosity.Error, verbosity);
            Assert.Contains("line 1:", message);
            Assert.Contains("last valid shader stays displayed", message);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static void Save(string path, string content, int minute)
    {
        File.WriteAllText(path, content);
        File.SetLastWriteTimeUtc(path, new DateTime(2026, 1, 1, 0, minute, 0, DateTimeKind.Utc));
    }

    private static void Set(object target, string field, object value)
        => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
}
