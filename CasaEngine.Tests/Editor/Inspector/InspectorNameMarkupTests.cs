using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Text;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>Names typed by the author are displayed as they are, brackets included, never read as MGUI markup.</summary>
public sealed class InspectorNameMarkupTests
{
    public static TheoryData<string> Names => new()
    {
        "Mur",
        "[b]Mur",
        "a[b[c]]d",
        "Mur]",
        "[[Mur]]",
        @"C:\[Mur]",
        "[]",
        "",
        @"Mur\",
    };

    [Theory]
    [MemberData(nameof(Names))]
    public void ComponentTitle_ShowsTheNameAsItIs(string name)
    {
        var component = new StaticModelSubMeshComponent { Name = name };
        var content = Show(new Entity { Name = "e", RootComponent = component }, component, includeComponentTree: false);

        Assert.Equal(EntityDetailsPanel.GetComponentLabel(component), VisibleTitle(content));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void ComponentTree_ShowsTheNameAsItIs(string name)
    {
        var component = new StaticModelSubMeshComponent { Name = name };
        var content = Show(new Entity { Name = "e", RootComponent = component }, null, includeComponentTree: true);

        Assert.Contains(EntityDetailsPanel.GetComponentLabel(component), VisibleTexts(content));
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void EntityTitle_ShowsTheNameAsItIs(string name)
    {
        var content = Show(new Entity { Name = name }, null, includeComponentTree: false);

        Assert.Equal(name.Length == 0 ? "Entity" : name, VisibleTitle(content));
    }

    [Fact]
    public void CameraPreviewLabel_ShowsTheNameAsItIs()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 200, 100);
        var label = WorldViewportPanel.CreateCameraPreviewLabel(window);

        WorldViewportPanel.SetCameraPreviewName(label, "[b]Cam [1]");

        Assert.Equal("[b]Cam [1]", VisibleText(label));
    }

    private static MGElement Show(Entity entity, EntityComponent component, bool includeComponentTree)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var panel = new EntityDetailsPanel(window, includeComponentTree);
        var content = panel.CreateContent();
        panel.SyncSelection(entity, component);
        return content;
    }

    // The inspector title is the bold block: the name field above it shows the raw name whatever the title does.
    private static string VisibleTitle(MGElement content)
        => VisibleText(Assert.Single(content.TraverseVisualTree<MGTextBlock>(),
            block => block.Text?.StartsWith("[b]", StringComparison.Ordinal) == true));

    private static List<string> VisibleTexts(MGElement content)
        => content.TraverseVisualTree<MGTextBlock>()
            .Select(VisibleText)
            .ToList();

    private static string VisibleText(MGTextBlock block)
        => string.Concat(block.Runs?.OfType<MGTextRunText>().Select(run => run.Text) ?? []);
}
