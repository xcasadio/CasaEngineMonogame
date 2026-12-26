using System.Text.RegularExpressions;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Configuration.Project;
using Xunit;
using Size = CasaEngine.Core.Math.Size;

namespace CasaEngine.Tests.Assets;

/// <summary>A text of a project file that looks like a date is read as it is written (ADR-0535).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DateLikeTextTests : IDisposable
{
    private const string Utc = "2026-12-26T10:00:00Z";
    private const string Local = "2026-12-26T10:00:00.1230000+02:00";

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-date-text-");
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;

    public DateLikeTextTests() => EngineEnvironment.ProjectPath = _root.FullName;

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _root.Delete(recursive: true);
    }

    [Fact]
    public void AnAsset_KeepsItsDateLikeTexts_AndIsSavedAgainIdentical()
    {
        const string fileName = "map.tileMap";
        var map = new TileMapData { Name = Utc, MapSize = new Size(1, 1), TileSetDataAssetId = Guid.NewGuid() };
        map.CustomProperties["utc"] = Utc;
        map.CustomProperties["local"] = Local;
        var layer = new TileMapLayerData { Name = Local };
        layer.tiles.Add(0);
        map.Layers.Add(layer);
        EditorAssetWriterService.SaveAsset(fileName, map);
        string written = File.ReadAllText(Path.Combine(_root.FullName, fileName));

        var info = new AssetInfo(map.Id) { FileName = fileName, Name = map.Name };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _root.FullName, id => id == map.Id ? info : null),
        };
        AssetLoaderRegistry.RegisterLoaders(manager);
        var loaded = manager.LoadCopy<TileMapData>(map.Id);

        Assert.Equal(Utc, loaded.CustomProperties["utc"]);
        Assert.Equal(Local, loaded.CustomProperties["local"]);
        Assert.Equal(Local, loaded.Layers[0].Name);

        EditorAssetWriterService.SaveAsset(fileName, loaded);
        Assert.Equal(written, File.ReadAllText(Path.Combine(_root.FullName, fileName)));
    }

    [Fact]
    public void TheProjectFile_KeepsItsDateLikeTexts()
    {
        var settings = GameSettings.ProjectSettings;
        string title = settings.WindowTitle;
        string name = settings.ProjectName;
        string fileName = Path.Combine(_root.FullName, "project.json");
        try
        {
            settings.WindowTitle = Utc;
            settings.ProjectName = Local;
            ProjectSettingsHelper.Save(fileName);
            settings.WindowTitle = string.Empty;
            settings.ProjectName = string.Empty;

            ProjectSettingsHelper.Load(fileName);

            Assert.Equal(Utc, settings.WindowTitle);
            Assert.Equal(Local, settings.ProjectName);
        }
        finally
        {
            settings.WindowTitle = title;
            settings.ProjectName = name;
        }
    }

    // The reads that turn a text into a date are refused in the engine and the editor: JsonHelper.ParseObject replaces them.
    [Fact]
    public void NoReadOfTheEngineOrTheEditor_TurnsTextsIntoDates()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "CasaEngine.MonoGame.sln")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var converting = new Regex(@"\b(JObject|JArray|JToken)\.(Parse|ReadFrom)\b|\bJsonConvert\.DeserializeObject<J");
        var found = new[] { "CasaEngine", "CasaEngine.EditorServices", "CasaEngine.Editor", "CasaEngine.Demos" }
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root.FullName, project), "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                           && !path.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar))
            .Where(path => File.ReadLines(path).Any(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal) && converting.IsMatch(line)))
            .Select(path => Path.GetRelativePath(root.FullName, path))
            .ToList();

        Assert.True(found.Count == 0, "Use JsonHelper.ParseObject in:\n" + string.Join("\n", found));
    }
}
