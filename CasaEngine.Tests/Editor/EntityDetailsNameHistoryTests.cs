using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A name typed in the Inspector is one step of the history, not one per letter.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityDetailsNameHistoryTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "entity-details-name-history-tests");

    public EntityDetailsNameHistoryTests()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.SetActiveContext(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static (EntityDetailsPanel Panel, MGTextBox Name) OpenPanel()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var panel = new EntityDetailsPanel(window, includeComponentTree: false) { HistoryContext = Context };
        panel.CreateContent();
        var field = typeof(EntityDetailsPanel).GetField("_entityNameTextBox", BindingFlags.Instance | BindingFlags.NonPublic)!;
        return (panel, (MGTextBox)field.GetValue(panel)!);
    }

    [Fact]
    public void ATypedName_IsOneUndo()
    {
        var (panel, name) = OpenPanel();
        var entity = new Entity { Name = "Box" };
        panel.SyncSelection(entity, null);

        name.SetText("C");
        name.SetText("Cr");
        name.SetText("Crate");
        panel.SyncSelection(new Entity { Name = "Other" }, null);

        Assert.Equal("Crate", entity.Name);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal("Box", entity.Name);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void AnEmptyName_ChangesNothing()
    {
        var (panel, name) = OpenPanel();
        var entity = new Entity { Name = "Box" };
        panel.SyncSelection(entity, null);

        name.SetText("  ");
        panel.SyncSelection(new Entity { Name = "Other" }, null);

        Assert.Equal("Box", entity.Name);
        Assert.False(EditorHistoryService.Current.Undo());
    }
}
