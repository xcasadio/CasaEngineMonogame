#nullable enable
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The view showing the selection of the editor again, as after a command or a play session.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportShowSelectionTests
{
    [Fact]
    public void AComponentBelowTheRoot_KeepsTheRestOfTheSelection()
    {
        var world = new World { Name = "TestWorld" };
        var first = ViewportSelectionRig.NewEntity("first");
        var second = ViewportSelectionRig.NewEntity("second");
        var part = new TransformComponent();
        first.RootComponent!.AddChildComponent(part);
        EditorWorldEditingService.AddEntity(world, first);
        EditorWorldEditingService.AddEntity(world, second);
        using var rig = new ViewportSelectionRig(world);
        rig.Panel.SetSelectedComponent(part);
        rig.Component.AddToSelection(second.RootComponent!);

        rig.Panel.ShowSelection(first, part);

        Assert.Equal([part, second.RootComponent!], rig.Selection);
    }
}
