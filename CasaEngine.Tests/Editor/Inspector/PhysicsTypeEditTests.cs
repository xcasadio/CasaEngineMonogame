using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.Engine.Physics;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PhysicsTypeEditTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "physics-type-edit-tests");

    public PhysicsTypeEditTests() => EditorHistoryService.Current.Remove(Context);

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(4f, 4f)]
    public void SwitchingToDynamicGivesAMassAndOneUndoRestoresBoth(float mass, float expected)
    {
        var collision = new CollisionComponent();
        collision.PhysicsDefinition.Mass = mass;
        var tree = ComponentEditorRegistry.Create(null, collision, null, Context).BuildTree();
        Assert.True(tree.TryFind("Physics/PhysicsType", out var node));
        var type = Assert.IsAssignableFrom<IInspectorProperty<PhysicsType>>(node.Property);

        Assert.True(type.TrySetValue(PhysicsType.Dynamic));

        Assert.Equal(PhysicsType.Dynamic, collision.PhysicsDefinition.PhysicsType);
        Assert.Equal(expected, collision.PhysicsDefinition.Mass);
        var stack = EditorHistoryService.Current.GetOrCreate(Context);
        stack.Undo();
        Assert.Equal(PhysicsType.Static, collision.PhysicsDefinition.PhysicsType);
        Assert.Equal(mass, collision.PhysicsDefinition.Mass);
        Assert.False(stack.CanUndo);
    }
}
