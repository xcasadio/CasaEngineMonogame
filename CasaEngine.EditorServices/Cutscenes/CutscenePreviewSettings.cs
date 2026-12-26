using CasaEngine.Core.Serialization;
using CasaEngine.Core.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The editor-side memory of the cutscene preview: the world chosen for each cutscene, kept per project in
/// <c>.casaeditor/cutscene-preview.editor.json</c> (ADR-0135), and the 2D or 3D view chosen for it (ADR-0313). It is never part of an asset.
/// </summary>
public sealed class CutscenePreviewSettings
{
    /// <summary>Name of the settings file inside the project's <c>.casaeditor</c> folder.</summary>
    public const string FileName = "cutscene-preview.editor.json";

    private const string WorldsKey = "worlds";
    private const string ViewsKey = "views";
    private const string View3d = "3D";
    private const string View2d = "2D";

    private readonly Dictionary<Guid, Guid> _worldByCutscene = [];
    private readonly Dictionary<Guid, bool> _view3dByCutscene = [];

    /// <summary>
    /// The view remembered for a cutscene (ADR-0313): true for 3D, false for 2D, null when the user never chose, so the preview
    /// takes its default (3D when the world binds the cutscene).
    /// </summary>
    public bool? GetView3d(Guid cutsceneAssetId)
        => _view3dByCutscene.TryGetValue(cutsceneAssetId, out bool is3d) ? is3d : null;

    /// <summary>Remembers the view of a cutscene; null forgets it.</summary>
    public void SetView3d(Guid cutsceneAssetId, bool? is3d)
    {
        if (is3d.HasValue)
        {
            _view3dByCutscene[cutsceneAssetId] = is3d.Value;
        }
        else
        {
            _view3dByCutscene.Remove(cutsceneAssetId);
        }
    }

    /// <summary>The world remembered for a cutscene, or <see cref="Guid.Empty"/> when none.</summary>
    public Guid GetWorldId(Guid cutsceneAssetId)
        => _worldByCutscene.TryGetValue(cutsceneAssetId, out Guid worldId) ? worldId : Guid.Empty;

    /// <summary>Remembers the world of a cutscene; <see cref="Guid.Empty"/> forgets it.</summary>
    public void SetWorldId(Guid cutsceneAssetId, Guid worldId)
    {
        if (worldId == Guid.Empty)
        {
            _worldByCutscene.Remove(cutsceneAssetId);
        }
        else
        {
            _worldByCutscene[cutsceneAssetId] = worldId;
        }
    }

    /// <summary>The path of the settings file of a project folder.</summary>
    public static string GetPath(string projectDirectory)
        => Path.Combine(projectDirectory, ".casaeditor", FileName);

    /// <summary>
    /// Loads the settings of a project folder. A missing file gives empty settings; an unreadable one gives empty
    /// settings and a warning in the log.
    /// </summary>
    public static CutscenePreviewSettings Load(string projectDirectory)
    {
        string path = GetPath(projectDirectory);
        var settings = new CutscenePreviewSettings();
        if (!File.Exists(path))
        {
            return settings;
        }

        try
        {
            var root = JsonHelper.ParseObject(File.ReadAllText(path));
            if (root[WorldsKey] is JObject worlds)
            {
                foreach (JProperty property in worlds.Properties())
                {
                    if (Guid.TryParse(property.Name, out Guid cutsceneId)
                        && property.Value.Type == JTokenType.String
                        && Guid.TryParse((string)property.Value, out Guid worldId))
                    {
                        settings.SetWorldId(cutsceneId, worldId);
                    }
                }
            }

            if (root[ViewsKey] is JObject views)
            {
                foreach (JProperty property in views.Properties())
                {
                    if (Guid.TryParse(property.Name, out Guid cutsceneId) && property.Value.Type == JTokenType.String)
                    {
                        string view = (string)property.Value;
                        if (view == View3d || view == View2d)
                        {
                            settings.SetView3d(cutsceneId, view == View3d);
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Logs.WriteWarning($"Cutscene preview: the settings file '{path}' could not be read, empty settings are used: {exception.Message}");
            return new CutscenePreviewSettings();
        }

        return settings;
    }

    /// <summary>Writes the settings in the <c>.casaeditor</c> folder of a project, creating it when needed.</summary>
    public void Save(string projectDirectory)
    {
        string path = GetPath(projectDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var worlds = new JObject();
        foreach (KeyValuePair<Guid, Guid> pair in _worldByCutscene.OrderBy(p => p.Key))
        {
            worlds[pair.Key.ToString()] = pair.Value.ToString();
        }

        var root = new JObject { [WorldsKey] = worlds };

        // Written only when a view was chosen, so a project that never chose one keeps its file as before.
        if (_view3dByCutscene.Count > 0)
        {
            var views = new JObject();
            foreach (KeyValuePair<Guid, bool> pair in _view3dByCutscene.OrderBy(p => p.Key))
            {
                views[pair.Key.ToString()] = pair.Value ? View3d : View2d;
            }

            root[ViewsKey] = views;
        }

        File.WriteAllText(path, root.ToString(Formatting.Indented));
    }
}
