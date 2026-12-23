using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Video;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The group camera (ADR-0413) in the editor: its Inspector, what the editor writes and the framing in the edited world. The
/// editor history is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TargetGroupCameraComponentEditorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "target-group-camera-editor-tests");

    //  The rig sets the policy of an edited world.
    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0]));

    public TargetGroupCameraComponentEditorTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        _rig.Dispose();
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    private static TargetGroupCameraComponentEditor Editor(TargetGroupCameraComponent group) => new(null, group) { HistoryContext = Context };

    private static Entity CreateCamera(TargetGroupCameraComponent group)
    {
        var entity = new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() };
        entity.AddComponent(new OrbitCameraComponent { Yaw = 0f });
        entity.AddComponent(group);
        return entity;
    }

    private Entity Add(Entity entity)
    {
        _rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
        return entity;
    }

    private Entity AddLight(string name, Vector3 position)
        => Add(new Entity { Name = name, RootComponent = new LightComponent { LocalPosition = position } });

    private TargetGroupCameraComponent AddCameraWith(params CameraGroupTargetData[] targets)
    {
        var group = new TargetGroupCameraComponent();
        group.SetNamedTargets(targets);
        Add(CreateCamera(group));
        return group;
    }

    private static IInspectorProperty<T> Property<T>(InspectorTree tree, string id)
    {
        Assert.True(tree.TryFind(id, out InspectorNode node), id);
        return Assert.IsAssignableFrom<IInspectorProperty<T>>(node.Property);
    }

    [Fact]
    public void AddAndRemove_AreOneUndoableEntryEach()
    {
        AddLight("A", Vector3.Zero);
        AddLight("B", Vector3.Zero);
        TargetGroupCameraComponent group = AddCameraWith();
        TargetGroupCameraComponentEditor editor = Editor(group);

        Assert.True(editor.AddTargetEntry());
        Assert.True(editor.AddTargetEntry());
        Assert.Equal([new("A", 1f), new("B", 1f)], group.GetNamedTargets());

        // The camera itself is not offered.
        Assert.False(editor.AddTargetEntry());

        Stack.Undo();
        Assert.Equal([new("A", 1f)], group.GetNamedTargets());
        Stack.Redo();
        Assert.Equal([new("A", 1f), new("B", 1f)], group.GetNamedTargets());

        Assert.True(editor.RemoveTargetEntry(0));
        Assert.False(editor.RemoveTargetEntry(1));
        Assert.Equal([new("B", 1f)], group.GetNamedTargets());
        Stack.Undo();
        Assert.Equal([new("A", 1f), new("B", 1f)], group.GetNamedTargets());
        Stack.Redo();
        Assert.Equal([new("B", 1f)], group.GetNamedTargets());
    }

    [Fact]
    public void TheEntityAndTheRadius_AreWrittenAndUndone_AndANameTheWorldLacksIsKept()
    {
        AddLight("A", Vector3.Zero);
        AddLight("B", Vector3.Zero);
        TargetGroupCameraComponent group = AddCameraWith(new("Ghost", 2f), new("B", 1f));
        InspectorTree tree = Editor(group).BuildTree();
        var entity = Property<CutsceneChoice>(tree, "Targets/target0/entity");
        var radius = Property<float>(tree, "Targets/target0/radius");
        var choices = ((ICutsceneChoiceSource)entity).Choices;

        Assert.Equal("Ghost (missing)", entity.GetValue().Label);
        Assert.Equal(["A", "B"], choices.Select(choice => choice.Label));
        Assert.True(entity.TrySetValue(entity.GetValue()));
        Assert.False(entity.TrySetValue(choices[1]));
        Assert.False(radius.TrySetValue(-1f));
        Assert.False(Stack.CanUndo);

        Assert.True(entity.TrySetValue(choices[0]));
        Assert.True(radius.TrySetValue(3f));
        Assert.Equal([new("A", 3f), new("B", 1f)], group.GetNamedTargets());
        Stack.Undo();
        Stack.Undo();
        Assert.Equal([new("Ghost", 2f), new("B", 1f)], group.GetNamedTargets());
        Stack.Redo();
        Assert.Equal([new("A", 2f), new("B", 1f)], group.GetNamedTargets());
    }

    [Fact]
    public void ASetting_IsWrittenAndUndone_AndARefusedValueWritesNothing()
    {
        TargetGroupCameraComponent group = AddCameraWith();
        InspectorTree tree = Editor(group).BuildTree();
        var size = Property<Vector2>(tree, "Framing/Framing Size");
        var maximum = Property<float>(tree, "Framing/Max Distance");
        var blend = Property<float>(tree, "Motion/Member Blend Seconds");

        Assert.False(size.TrySetValue(new Vector2(0f, 1f)));
        Assert.False(maximum.TrySetValue(0.5f));
        Assert.False(blend.TrySetValue(-1f));
        Assert.False(Stack.CanUndo);

        Assert.True(size.TrySetValue(new Vector2(0.5f, 1f)));
        Assert.True(maximum.TrySetValue(20f));
        Assert.Equal(new Vector2(0.5f, 1f), group.FramingSize);
        Assert.Equal(20f, group.MaxDistance);
        Stack.Undo();
        Stack.Undo();
        Assert.Equal(new Vector2(0.8f, 0.8f), group.FramingSize);
        Assert.Equal(1000f, group.MaxDistance);
    }

    [Fact]
    public void ASuspendedHistory_RefusesEveryGesture()
    {
        AddLight("A", Vector3.Zero);
        AddLight("B", Vector3.Zero);
        TargetGroupCameraComponent group = AddCameraWith(new CameraGroupTargetData("A", 1f));
        TargetGroupCameraComponentEditor editor = Editor(group);
        InspectorTree tree = editor.BuildTree();
        var entity = Property<CutsceneChoice>(tree, "Targets/target0/entity");

        EditorHistoryService.Current.IsSuspended = true;

        Assert.False(editor.AddTargetEntry());
        Assert.False(editor.RemoveTargetEntry(0));
        Assert.False(entity.TrySetValue(((ICutsceneChoiceSource)entity).Choices[1]));
        Assert.False(Property<float>(tree, "Targets/target0/radius").TrySetValue(3f));
        Assert.False(Property<float>(tree, "Framing/Min Distance").TrySetValue(3f));
        Assert.Equal([new("A", 1f)], group.GetNamedTargets());
        Assert.Equal(1f, group.MinDistance);
    }

    [Fact]
    public void TheRegistry_GivesThisEditorToTheGroupCamera()
    {
        Assert.IsType<TargetGroupCameraComponentEditor>(ComponentEditorRegistry.Create(null, new TargetGroupCameraComponent()));
    }

    // ---- the edited world

    [Fact]
    public void InTheEditedWorld_TheFramingIsFinal_AtEachUpdate_EvenWithoutTime()
    {
        Entity first = AddLight("A", new Vector3(-10f, 0f, 0f));
        AddLight("B", new Vector3(10f, 0f, 0f));
        TargetGroupCameraComponent group = AddCameraWith(new CameraGroupTargetData("A", 1f));
        group.TargetHalfLifeSeconds = 10f;
        OrbitCameraComponent orbit = group.Owner.GetComponent<OrbitCameraComponent>();

        _rig.World.Update(1f / 60f);
        Assert.Equal(-10f, orbit.Target.X, 1e-3f);

        first.RootComponent.LocalPosition = new Vector3(-20f, 0f, 0f);
        _rig.World.Update(0f);
        Assert.Equal(-20f, orbit.Target.X, 1e-3f);

        Assert.True(Editor(group).AddTargetEntry());
        _rig.World.Update(1f / 60f);
        Assert.Equal(-5f, orbit.Target.X, 1e-3f);
        Assert.False(Stack.CanRedo);

        Stack.Undo();
        _rig.World.Update(1f / 60f);
        Assert.Equal(-20f, orbit.Target.X, 1e-3f);
    }

    // ---- what the editor writes

    private static TargetGroupCameraComponent CreateFullGroup()
    {
        var group = new TargetGroupCameraComponent
        {
            Name = "Group",
            TargetOffset = new Vector3(1f, 2f, 3f),
            FramingSize = new Vector2(0.5f, 0.6f),
            ScreenPosition = new Vector2(-0.1f, 0.2f),
            TargetHalfLifeSeconds = 0.3f,
            DistanceHalfLifeSeconds = 0.4f,
            MemberBlendSeconds = 0.7f,
        };
        group.SetDistanceRange(3f, 30f);
        group.SetNamedTargets([new("zed", 2f), new("ann", 0f)]);
        group.AddTarget(new Entity { Name = "given" });
        return group;
    }

    private static void AssertFullGroup(TargetGroupCameraComponent group)
    {
        Assert.Equal([new("zed", 2f), new("ann", 0f)], group.GetNamedTargets());
        Assert.Equal(2, group.Targets.Count);
        Assert.Equal(new Vector3(1f, 2f, 3f), group.TargetOffset);
        Assert.Equal(new Vector2(0.5f, 0.6f), group.FramingSize);
        Assert.Equal(new Vector2(-0.1f, 0.2f), group.ScreenPosition);
        Assert.Equal(3f, group.MinDistance);
        Assert.Equal(30f, group.MaxDistance);
        Assert.Equal(0.3f, group.TargetHalfLifeSeconds);
        Assert.Equal(0.4f, group.DistanceHalfLifeSeconds);
        Assert.Equal(0.7f, group.MemberBlendSeconds);
    }

    [Fact]
    public void AnEntity_KeepsEveryValueAndTheOrderOfTheTargets()
    {
        var saved = new JObject();
        EditorEntityJsonSerializer.SaveEntity(CreateCamera(CreateFullGroup()), saved);

        var loaded = new Entity();
        loaded.Load(saved);
        AssertFullGroup(loaded.GetComponent<TargetGroupCameraComponent>());

        var again = new JObject();
        EditorEntityJsonSerializer.SaveEntity(loaded, again);
        Assert.Equal(saved.ToString(), again.ToString());
    }

    [Fact]
    public void AWorld_KeepsEveryValue_AndAWorldWithoutTheComponentIsWrittenBackUnchanged()
    {
        Entity plain = CreateCamera(new TargetGroupCameraComponent());
        plain.RemoveComponent(plain.GetComponent<TargetGroupCameraComponent>());

        JObject without = SaveLoadSave([plain, new Entity { Name = "Sun", RootComponent = new LightComponent() }], out _);
        Assert.DoesNotContain("member_blend_seconds", without.ToString());

        JObject with = SaveLoadSave([CreateCamera(CreateFullGroup())], out World world);
        Assert.Contains("member_blend_seconds", with.ToString());
        AssertFullGroup(Assert.Single(EditorEntityJsonSerializer.GetEntityReferences(world)).Entity.GetComponent<TargetGroupCameraComponent>());
    }

    private static JObject SaveLoadSave(IReadOnlyList<Entity> entities, out World loaded)
    {
        var references = entities.Select(entity => new EntityReference { AssetId = Guid.Empty, Entity = entity }).ToList();
        var saved = new JObject();
        EditorEntityJsonSerializer.SaveWorld(new World { Name = "Saved" }, references, saved);

        loaded = new World();
        loaded.Load(saved);
        foreach (EntityReference reference in EditorEntityJsonSerializer.GetEntityReferences(loaded))
        {
            // An inline entity needs no asset manager.
            reference.Load((AssetContentManager)null);
        }

        var again = new JObject();
        EditorEntityJsonSerializer.SaveWorld(loaded, again);
        Assert.Equal(saved.ToString(), again.ToString());
        return again;
    }
}
