using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// During a play session the editor history is suspended: an Inspector write refused for that reason logs one warning, whether it is
/// refused by the history or before it (ADR-0318, D5). A document change applied without an entry logs nothing. The history and the
/// loggers are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PlayRefusalLogTests : IDisposable
{
    private const string Refusal = "ignored: the editor history is suspended during a play session";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "play-refusal-log-tests");

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { lock (Warnings) { Warnings.Add(msg); } }
        public void WriteError(string msg) { }

        public int RefusalCount()
        {
            lock (Warnings)
            {
                return Warnings.Count(warning => warning.Contains(Refusal, StringComparison.Ordinal));
            }
        }
    }

    private readonly CapturingLogger _logger = new();
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-play-refusal-" + Guid.NewGuid().ToString("N"));

    public PlayRefusalLogTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        Logs.AddLogger(_logger);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.IsSuspended = false;
        Logs.RemoveLogger(_logger);
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private static EntityDetailsPanel OpenPanel()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);
        var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = Context };
        panel.CreateContent();
        return panel;
    }

    private static IInspectorProperty<T> Property<T>(MGInspector inspector, string id)
    {
        Assert.True(inspector.Tree.TryFind(id, out InspectorNode node), id);
        return Assert.IsAssignableFrom<IInspectorProperty<T>>(node.Property);
    }

    [Fact]
    public void A_Component_Property_Refused_During_Play_Logs_One_Warning()
    {
        EntityDetailsPanel panel = OpenPanel();
        var light = new LightComponent();
        var entity = new Entity { Name = "e", RootComponent = light };
        panel.SyncSelection(entity, light);
        var position = Property<Vector3>(panel.ComponentInspector, "Transform/Position");

        EditorHistoryService.Current.IsSuspended = true;
        Assert.False(position.TrySetValue(new Vector3(1, 2, 3)));

        Assert.Equal(Vector3.Zero, light.LocalTransform.Position);
        Assert.Equal(1, _logger.RefusalCount());
    }

    [Fact]
    public void A_Reflected_Property_Refused_During_Play_Logs_One_Warning()
    {
        EntityDetailsPanel panel = OpenPanel();
        var light = new LightComponent();
        var entity = new Entity { Name = "e", RootComponent = light };
        panel.SyncSelection(entity, light);
        var intensity = Property<float>(panel.ComponentInspector, "Light/Intensity");
        float before = light.Intensity;

        EditorHistoryService.Current.IsSuspended = true;
        Assert.False(intensity.TrySetValue(before + 1f));

        Assert.Equal(before, light.Intensity);
        Assert.Equal(1, _logger.RefusalCount());
    }

    [Fact]
    public void An_Entity_Row_Refused_During_Play_Logs_One_Warning()
    {
        EntityDetailsPanel panel = OpenPanel();
        var entity = new Entity { Name = "e", RootComponent = new LightComponent() };
        panel.SyncSelection(entity, null);
        var visible = Property<bool>(panel.ComponentInspector, "entity/visibleInGame");
        bool before = entity.IsVisible;

        EditorHistoryService.Current.IsSuspended = true;
        Assert.False(visible.TrySetValue(!before));

        Assert.Equal(before, entity.IsVisible);
        Assert.Equal(1, _logger.RefusalCount());
    }

    [Fact]
    public void A_Document_Change_During_Play_Is_Applied_Without_An_Entry_And_Logs_Nothing()
    {
        int value = 0;
        var history = new DocumentInspectorHistory(EditorHistoryContextKind.Sound, _ => { }) { ContextId = "play-refusal-document" };
        try
        {
            EditorHistoryService.Current.IsSuspended = true;
            Assert.Equal(DocumentChangeOutcome.Untracked, history.Apply("Value", 0, 5, next => value = next));

            Assert.Equal(5, value);
            Assert.False(history.CanUndo);
            Assert.Equal(0, _logger.RefusalCount());
        }
        finally
        {
            EditorHistoryService.Current.Remove(history.Context);
            EditorDirtyStateService.Current.Remove(history.Context);
        }
    }
}
