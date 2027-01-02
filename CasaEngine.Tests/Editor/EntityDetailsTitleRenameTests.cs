using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The title above the properties of an entity follows its name, whatever renamed it.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityDetailsTitleRenameTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "entity-details-title-rename-tests");

    public EntityDetailsTitleRenameTests()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.SetActiveContext(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static (EntityDetailsPanel Panel, Entity Entity) ShowEntity()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = Context };
        panel.CreateContent();
        var entity = new Entity { Name = "camera" };
        panel.SyncSelection(entity, null);
        return (panel, entity);
    }

    private static string Title(EntityDetailsPanel panel) => TestReflection.GetField<MGTextBlock>(typeof(EntityDetailsPanel), panel, "_componentHeaderText").Text;

    [Fact]
    public void ANameTypedInTheField_IsTheTitle_AndSoAfterUndoAndRedo()
    {
        var (panel, _) = ShowEntity();
        var tree = panel.ComponentInspector.Tree;

        TestReflection.GetField<MGTextBox>(typeof(EntityDetailsPanel), panel, "_entityNameTextBox").SetText("cameraz");
        panel.CommitPendingName();
        Assert.Contains("cameraz", Title(panel));

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.DoesNotContain("cameraz", Title(panel));
        Assert.Contains("camera", Title(panel));

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Contains("cameraz", Title(panel));

        // The title alone changed: the properties were not built again.
        Assert.Same(tree, panel.ComponentInspector.Tree);
    }

    // The Hierarchy and the remote command set the name of the entity itself.
    [Fact]
    public void ANameSetOnTheEntity_IsTheTitle()
    {
        var (panel, entity) = ShowEntity();

        entity.Name = "Lamp";

        Assert.Contains("Lamp", Title(panel));
    }
}
