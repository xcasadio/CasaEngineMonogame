using CasaEngine.Core.Logging;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>
/// Projects/PluginSample as it is shipped: a copy without the editor module and without the sources, loaded with the rules of the
/// launcher (ADR-0393). The modules are built with the tests.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginSampleTests : IClassFixture<PluginSampleTests.ShippedSample>
{
    private readonly ShippedSample _sample;

    public PluginSampleTests(ShippedSample sample)
    {
        _sample = sample;
    }

    [Fact]
    public void WithoutItsEditorModule_TheSampleLoads_AndSaysNothingAboutIt()
    {
        var plugin = Assert.Single(_sample.Manager.Plugins);
        Assert.Equal(("Sample.Spinner", LoadedPluginState.Loaded), (plugin.Id, plugin.State));
        Assert.Contains("Spinner: runtime module started.", _sample.Logger.Messages);
        Assert.Empty(_sample.Logger.Problems);
    }

    [Theory]
    [InlineData("Slow", 45f)]
    [InlineData("Fast", -180f)]
    public void AfterOneSecond_TheAngleIsTheSame_At30And60FramesPerSecond(string entityName, float expectedDegrees)
    {
        foreach (int framesPerSecond in new[] { 30, 60 })
        {
            Entity entity = _sample.ReadEntity(entityName);
            EntityComponent spinner = Assert.Single(entity.Components);
            Assert.Equal("Spinner.SpinnerComponent", spinner.GetType().FullName);

            // The world asks this before each update; an entity that only shows a static model gets none.
            Assert.True(entity.GetResolvedPolicies().ShouldUpdateThisFrame);
            for (int frame = 0; frame < framesPerSecond; frame++)
            {
                spinner.Update(1f / framesPerSecond);
            }

            Assert.Equal(expectedDegrees, (float)spinner.GetType().GetProperty("TurnedDegrees")!.GetValue(spinner)!, 0.001f);
            float halfAngle = MathF.Abs(expectedDegrees) * MathF.PI / 360f;
            Assert.Equal(MathF.Sin(halfAngle), MathF.Abs(entity.RootComponent.LocalOrientation.Z), 0.0001f);
        }
    }

    /// <summary>Loaded once, as in a game: the context of the launcher is never unloaded.</summary>
    public sealed class ShippedSample : IDisposable
    {
        private readonly DirectoryInfo _shipped = Directory.CreateTempSubdirectory("casa-plugin-sample-");
        public PluginManager Manager { get; } = new();
        public CapturingLogger Logger { get; } = new();

        public ShippedSample()
        {
            string sample = FindSample();
            foreach (string file in Directory.EnumerateFiles(sample, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(sample, file).Replace('\\', '/');
                if (relative.Contains("/Binaries/Editor/") || relative.Contains("/Source/"))
                {
                    continue;
                }

                string target = Path.Combine(_shipped.FullName, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }

            Logs.AddLogger(Logger);
            Load();
        }

        public void Dispose()
        {
            Logger.IsActive = false;
            Manager.Unload();
            try
            {
                _shipped.Delete(recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // The launcher's context is never unloaded: the module keeps its file until the test process ends.
            }
        }

        private void Load()
        {
            var settings = new ProjectSettings();
            foreach (JToken plugin in Read("PluginSample.json")["Plugins"]!)
            {
                settings.Plugins.Add(new ProjectPluginReference { Path = (string)plugin["Path"] });
            }

            Manager.Load(settings, _shipped.FullName);
        }

        public Entity ReadEntity(string name)
        {
            JToken data = Read("SpinnerWorld.world")["entity_references"]!.Select(reference => reference["entity"]).Single(entity => (string)entity!["name"] == name);
            var entity = new Entity();
            entity.Load((JObject)data);
            return entity;
        }

        private JObject Read(string file) => JObject.Parse(File.ReadAllText(Path.Combine(_shipped.FullName, file)));

        private static string FindSample()
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !File.Exists(Path.Combine(folder.FullName, "CasaEngine.MonoGame.sln")))
            {
                folder = folder.Parent;
            }

            return Path.Combine(folder!.FullName, "Projects", "PluginSample");
        }
    }

    public sealed class CapturingLogger : ILogger
    {
        public bool IsActive { get; set; } = true;
        public List<string> Messages { get; } = new();
        public List<string> Problems { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) => Add(Messages, msg);
        public void WriteWarning(string msg) => Add(Problems, msg);
        public void WriteError(string msg) => Add(Problems, msg);

        private void Add(List<string> list, string msg)
        {
            if (IsActive)
            {
                list.Add(msg);
            }
        }
    }
}
