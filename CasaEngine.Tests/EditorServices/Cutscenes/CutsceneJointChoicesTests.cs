using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Cutscenes;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// The joints a <c>bone</c> of a cutscene action offers in the preview (ADR-0381): the five bone properties say they name a joint
/// of the entity of another property, and the choices are the joints of that entity, resolved as the runtime resolves it.
/// The meshes are the CPU-only two-joint ones of <see cref="PlaySoundAtEntityCutsceneActionTests"/> ("Root", "Hand"), or the
/// attach point rig of <see cref="AttachPointJointTests"/> to tell them apart.
/// </summary>
public sealed class CutsceneJointChoicesTests
{
    [Theory]
    [InlineData(CutsceneActionTypes.PlaySound, "bone", "entity", null)]
    [InlineData(CutsceneActionTypes.PlayEffect, "bone", "entity", null)]
    [InlineData(CutsceneActionTypes.PlayCameraTrack, "bone", "follow", null)]
    [InlineData(CutsceneActionTypes.CameraShot, "eye.bone", "eye.target", "eye.targets")]
    [InlineData(CutsceneActionTypes.CameraShot, "focus.bone", "focus.target", "focus.targets")]
    public void TheBoneProperties_NameAJointOfTheirEntity(string actionType, string key, string entityKey, string? targetsKey)
    {
        CutsceneActionProperty property = Property(actionType, key);

        Assert.Equal(CutsceneActionPropertySemantic.Joint, property.Semantic);
        Assert.Equal(entityKey, property.EntityKey);
        Assert.Equal(targetsKey, property.TargetsKey);
        Assert.False(CutsceneReferenceOptions.IsAssetReference(property.Semantic));
        Assert.NotNull(Property(actionType, entityKey));
        if (targetsKey != null)
        {
            Assert.NotNull(Property(actionType, targetsKey));
        }
    }

    [Fact]
    public void OnlyTheBoneProperties_AreJoints()
    {
        IEnumerable<string> actionTypes = typeof(CutsceneActionTypes)
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!);
        foreach (string actionType in actionTypes)
        {
            foreach (CutsceneActionProperty property in CutsceneActionPropertyEditor.GetProperties(actionType))
            {
                bool isBone = property.Key == "bone" || property.Key.EndsWith(".bone", StringComparison.Ordinal);
                bool expected = isBone && actionType is CutsceneActionTypes.PlaySound or CutsceneActionTypes.PlayEffect
                    or CutsceneActionTypes.PlayCameraTrack or CutsceneActionTypes.CameraShot;
                Assert.True(expected == (property.Semantic == CutsceneActionPropertySemantic.Joint), $"{actionType}.{property.Key}");
                Assert.True(property.Semantic == CutsceneActionPropertySemantic.Joint || property.EntityKey == null, $"{actionType}.{property.Key}");
            }
        }
    }

    [Fact]
    public void AJointIsNotAnEntity_ForTheRetarget()
    {
        var action = new PlaySoundCutsceneActionData { EntityName = "Actor", Bone = "Hand" };

        Assert.Equal("entity", CutsceneRetarget.FindEntityProperty(action)?.Key);
    }

    [Fact]
    public void ABoundRole_GivesTheJointsOfTheBoundEntity_NotOfAnEntityOfTheSameName()
    {
        string path = AttachPointJointTests.CreateAttachPointGltfProbe();
        try
        {
            var world = new World();
            // The first entity named "Actor" is the two-joint mesh; the role binds the second one, the rig, of the same name.
            world.Entities.Add(new Entity { Name = "Actor", RootComponent = Actor() });
            var rig = new Entity { Name = "Actor", RootComponent = AttachPointJointTests.CreateRig(path) };
            world.Entities.Add(rig);
            var action = new PlaySoundCutsceneActionData { EntityName = "$hero", Bone = "tip_socket" };

            List<PreviewJoint> joints = Collect(world, Binding(("hero", rig)), action, "bone");

            Assert.Contains(joints, joint => joint.Name == "tip_socket" && !joint.IsSkinBone);
            Assert.DoesNotContain(joints, joint => joint.Name == "Hand");
        }
        finally
        {
            AttachPointJointTests.DeleteProbeDirectory(path);
        }
    }

    [Fact]
    public void ARoleBoundToAChildEntity_GivesNothing_AsTheRuntimeDoesNotFindIt()
    {
        var world = new World();
        var parent = new Entity { Name = "Parent", RootComponent = Actor() };
        var child = new Entity { Name = "Child", RootComponent = Actor() };
        parent.AddChild(child);
        world.Entities.Add(parent);
        var action = new PlaySoundCutsceneActionData { EntityName = "$hero" };

        Assert.Empty(Collect(world, Binding(("hero", child)), action, "bone"));
        Assert.Equal(2, Collect(world, Binding(("hero", parent)), action, "bone").Count);
    }

    [Fact]
    public void AnEntityName_GivesTheJointsOfTheFirstTopLevelEntityOfThatName()
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Actor", RootComponent = Actor() });
        var action = new PlayEffectCutsceneActionData { EntityName = "Actor" };

        List<PreviewJoint> joints = Collect(world, CutscenePreviewBinding.None, action, "bone");

        Assert.Equal(new[] { "Root", "Hand" }, joints.Select(joint => joint.Name).ToArray());
    }

    [Fact]
    public void TheFollowOfACameraTrack_IsItsEntity()
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Target", RootComponent = Actor() });
        var action = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Target" };

        Assert.Equal(2, Collect(world, CutscenePreviewBinding.None, action, "bone").Count);
    }

    [Fact]
    public void AnUnboundRole_AMissingEntity_NoEntity_OrNoWorld_GiveNothing()
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Actor", RootComponent = Actor() });

        Assert.Empty(Collect(world, CutscenePreviewBinding.None, new PlaySoundCutsceneActionData { EntityName = "$hero" }, "bone"));
        Assert.Empty(Collect(world, CutscenePreviewBinding.None, new PlaySoundCutsceneActionData { EntityName = "Ghost" }, "bone"));
        Assert.Empty(Collect(world, CutscenePreviewBinding.None, new PlaySoundCutsceneActionData(), "bone"));
        Assert.Empty(Collect(null, CutscenePreviewBinding.None, new PlaySoundCutsceneActionData { EntityName = "Actor" }, "bone"));
    }

    [Fact]
    public void ACameraShotPoint_GivesTheJointsOfItsTarget_AndNothingUnderTargets()
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Actor", RootComponent = Actor() });
        world.Entities.Add(new Entity { Name = "Other", RootComponent = Actor() });
        var action = new CameraShotCutsceneActionData
        {
            Eye = new CameraShotPointData { Target = "Actor", Bone = "Hand" },
            Focus = new CameraShotPointData { Target = "Actor", Bone = "Hand" },
        };
        action.Focus.Targets.Add("Actor");
        action.Focus.Targets.Add("Other");

        Assert.Equal(2, Collect(world, CutscenePreviewBinding.None, action, "eye.bone").Count);
        Assert.Empty(Collect(world, CutscenePreviewBinding.None, action, "focus.bone"));
    }

    [Fact]
    public void APropertyThatIsNotAJoint_GivesNothing()
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Actor", RootComponent = Actor() });
        var action = new PlaySoundCutsceneActionData { EntityName = "Actor" };

        Assert.Empty(Collect(world, CutscenePreviewBinding.None, action, "entity"));
    }

    private static List<PreviewJoint> Collect(World? world, CutscenePreviewBinding binding, CutsceneActionData action, string key)
    {
        var joints = new List<PreviewJoint>();
        CutsceneJointChoices.Collect(world, binding, action, Property(action.Type, key), joints);
        return joints;
    }

    private static CutsceneActionProperty Property(string actionType, string key)
        => Assert.Single(CutsceneActionPropertyEditor.GetProperties(actionType), property => property.Key == key);

    private static CutscenePreviewBinding Binding(params (string Role, Entity Entity)[] roles)
    {
        var map = new Dictionary<string, Entity>(StringComparer.Ordinal);
        foreach ((string role, Entity entity) in roles)
        {
            map[role] = entity;
        }

        return CutscenePreviewBinding.None with { IsBound = true, Roles = map };
    }

    private static SkinnedMeshComponent Actor() => new() { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() };
}
