using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using static CasaEngine.Tests.Animation.BoneAttachmentTestRig;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0354: a child entity that names a bone attachment of its parent is placed by it instead of the root of the parent; a
/// name that matches nothing fails its entry; without a name nothing changes.
/// </summary>
public class EntityParentAttachmentTests
{
    private const float Tolerance = 1e-4f;

    [Fact]
    public void AChildEntityNamingTheAttachmentOfTheHand_FollowsTheHand()
    {
        var (world, mesh, child) = Scene("Grip");
        child.RootComponent.LocalPosition = new Vector3(0f, 0.5f, 0f);
        world.Update(0f);
        Assert.True(mesh.PlayAnimation(ClipName, false));

        foreach (float step in new[] { 0.25f, 0.25f, 0.5f })
        {
            world.Update(step);

            var hand = HandModelTransform(mesh) * mesh.WorldMatrixWithScale;
            AssertNear(Vector3.Transform(new Vector3(0f, 0.5f, 0f), hand), child.RootComponent.WorldMatrixWithScale.Translation);
            AssertNear(HandWorldPosition(mesh) + new Vector3(0f, 0.5f, 0f), child.RootComponent.Position);
        }
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(0.8f, 1f)]
    [InlineData(-2.2f, 1f)]
    [InlineData(3f, 0.01f)]
    public void AChildEntityUnderAWorldAttachment_KeepsItsOffsetAndRotationInWorldAxes_WhileTheCharacterTurns(float yaw, float meshScale)
    {
        // ADR-0356: the attachment takes its rotation and its scale in world space.
        var (world, mesh, child) = Scene("Grip");
        var attachment = Assert.IsType<BoneAttachmentComponent>(Assert.Single(mesh.Children));
        attachment.AbsoluteRotation = true;
        attachment.AbsoluteScale = true;
        var offset = new Vector3(0.3f, 0.5f, -0.2f);
        var rotation = Quaternion.CreateFromYawPitchRoll(0.4f, 0.1f, -0.3f);
        child.RootComponent.LocalPosition = offset;
        child.RootComponent.LocalOrientation = rotation;
        world.Update(0f);
        mesh.LocalScale = new Vector3(meshScale);
        mesh.PlayAnimation(ClipName, false);

        foreach (float step in new[] { 0.25f, 0.5f })
        {
            mesh.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw * (1f + step));
            world.Update(step);

            var root = child.RootComponent.WorldMatrixWithScale;
            AssertNear(HandWorldPosition(mesh) + offset, root.Translation);
            root.Decompose(out var scale, out var worldRotation, out _);
            AssertNear(Vector3.One, scale);
            Assert.True(MathF.Abs(Quaternion.Dot(rotation, worldRotation)) > 1f - Tolerance, $"expected {rotation}, got {worldRotation}");
        }
    }

    [Fact]
    public void ANameThatMatchesNoAttachment_FailsTheEntry_NamingTheEntityAndTheAttachment()
    {
        // The world logs a failed entry and rolls it back (ADR-0251): the parent and its child do not enter.
        var (world, mesh, _) = Scene("Claw");
        world.Update(0f);
        Assert.DoesNotContain(mesh.Owner, world.Entities);

        var (otherWorld, _, child) = Scene("Claw");
        var exception = Assert.Throws<InvalidOperationException>(() => child.InitializeWithWorld(otherWorld));

        Assert.Contains($"'{child.Name}'", exception.Message);
        Assert.Contains("'Claw'", exception.Message);
    }

    [Fact]
    public void ANameWithoutAParentEntity_FailsTheInitialization()
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var entity = new Entity { Name = "Orphan", RootComponent = new TestSceneComponent(), ParentAttachmentName = "Grip" };

        var exception = Assert.Throws<InvalidOperationException>(() => entity.InitializeWithWorld(world));

        Assert.Contains("'Orphan'", exception.Message);
        Assert.Contains("'Grip'", exception.Message);
    }

    [Fact]
    public void WithoutAName_TheChildIsPlacedByTheRootOfItsParent_AsBefore()
    {
        var (world, mesh, child) = Scene(null);
        child.RootComponent.LocalPosition = new Vector3(0f, 0.5f, 0f);
        world.Update(0f);
        mesh.PlayAnimation(ClipName, false);
        world.Update(1f);

        Assert.Equal(child.RootComponent.LocalTransform.LocalMatrixWithScale * mesh.WorldMatrixWithScale, child.RootComponent.WorldMatrixWithScale);
        Assert.Equal(child.RootComponent.LocalPosition + mesh.Position, child.RootComponent.Position);
    }

    [Fact]
    public void LeavingTheParent_DropsTheAttachment()
    {
        var (world, mesh, child) = Scene("Grip");
        world.Update(0f);
        mesh.PlayAnimation(ClipName, false);
        world.Update(1f);

        mesh.Owner.RemoveChild(child);

        Assert.Equal(child.RootComponent.LocalTransform.LocalMatrixWithScale, child.RootComponent.WorldMatrixWithScale);
    }

    [Fact]
    public void ReadingTheMatricesOfTheChild_AllocatesNothing()
    {
        var (world, mesh, child) = Scene("Grip");
        world.Update(0f);
        mesh.PlayAnimation(ClipName, true);
        world.Update(0.3f);
        var root = child.RootComponent;
        _ = root.WorldMatrixWithScale;

        long before = AllocationWindow.Start();
        for (int index = 0; index < 1000; index++)
        {
            _ = root.WorldMatrixWithScale;
            _ = root.WorldMatrixNoParentScale;
            _ = root.WorldMatrixNoScale;
            _ = root.Position;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void TheEditor_WritesTheKeyOnlyWhenSet_AndTheRuntimeReadsItBack()
    {
        var plain = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { Name = "Plain", RootComponent = new TestSceneComponent() }, plain);
        Assert.False(plain.ContainsKey("parent_attachment"));

        var attached = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { Name = "Sword", RootComponent = new TestSceneComponent(), ParentAttachmentName = "Grip" }, attached);
        Assert.Equal("Grip", attached["parent_attachment"]!.Value<string>());

        attached["root_component"] = "null";
        var loaded = new Entity();
        loaded.Load(attached);
        Assert.Equal("Grip", loaded.ParentAttachmentName);
        Assert.Equal("Grip", loaded.Clone().ParentAttachmentName);
    }

    /// <summary>
    /// A world holding a parent entity whose root is the skinned mesh of the rig with a bone attachment "Grip" on the hand, and a
    /// child entity under it whose root is a plain scene component naming <paramref name="attachmentName"/>.
    /// </summary>
    private static (World World, SkinnedMeshComponent Mesh, Entity Child) Scene(string attachmentName)
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh(), LocalPosition = new Vector3(1f, 0f, -4f) };
        mesh.AddChildComponent(new BoneAttachmentComponent { Name = "Grip", BoneName = HandBone });
        var parent = new Entity { Name = "Actor", RootComponent = mesh };
        var child = new Entity { Name = "Sword", RootComponent = new TestSceneComponent(), ParentAttachmentName = attachmentName };
        parent.AddChild(child);
        world.AddEntity(parent);
        return (world, mesh, child);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"expected {expected}, got {actual}");
    }
}
