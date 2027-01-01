using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using static CasaEngine.Tests.Scene.PictureFollowTestRig;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The follow of an entity by the shift of the picture (ADR-0609 D1 to D4): target, bounds, windows, data.
/// Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PictureFollowCameraComponentTests : IDisposable
{
    private const float Frame = 1f / 60f;

    private readonly RecordingLogger _log = new();

    public PictureFollowCameraComponentTests() => Logs.AddLogger(_log);

    public void Dispose() => Logs.RemoveLogger(_log);

    [Fact]
    public void TheTarget_StaysInTheMiddle_AndTheCameraStaysStill()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.3f, -0.2f);
        Vector3 position = rig.Camera.LocalPosition;
        Quaternion orientation = rig.Camera.LocalOrientation;

        for (int index = 0; index < 5; index++)
        {
            hero.RootComponent.LocalPosition = At(index * 0.7f, index * -0.4f) + new Vector3(0f, 0f, index);
            rig.World.Update(Frame);
            AssertNear(Vector2.Zero, rig.Place(hero));
        }

        Assert.Equal(position, rig.Camera.LocalPosition);
        Assert.Equal(orientation, rig.Camera.LocalOrientation);
        Assert.Equal(Vector2.Zero, rig.Camera.PictureOffset);
        Assert.Equal(rig.Camera.ShownPictureOffset, rig.Follow.CurrentOffset);
    }

    [Fact]
    public void AMoveOfTheTargetAfterTheUpdate_IsSeenAtOnce()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        rig.World.Update(Frame);

        hero.RootComponent.LocalPosition = At(1f, 0.5f);

        AssertNear(Vector2.Zero, rig.Place(hero));
    }

    [Fact]
    public void ThePictureOffset_IsThePlaceOfTheTarget()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.8f, 0.3f);
        rig.Camera.PictureOffset = new Vector2(0.125f, 0.25f);

        // A fraction of the width is that many heights times the shape of the window.
        AssertNear(new Vector2(0.125f * 160f / 90f, 0.25f), rig.Place(hero));
    }

    [Fact]
    public void ThePictureScale_KeepsTheTargetAndTheBounds()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.8f, 0.3f);
        rig.Camera.PictureScale = new Vector2(2f, 0.5f);
        AssertNear(Vector2.Zero, rig.Place(hero));

        rig.Follow.HasBounds = true;
        rig.Follow.BoundsMin = new Vector2(-2f, -2f);
        rig.Follow.BoundsMax = new Vector2(2f, 2f);
        hero.RootComponent.LocalPosition = At(5f, 5f);

        // Half a window is half of 16/9 over 2, and half a height over 0.5.
        AssertNear(new Vector2(2f - 160f / 90f / 4f, 1f), rig.Centre);
    }

    [Fact]
    public void ATiltedAndMovedCamera_FollowsToo()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.1f, 0.2f);
        rig.Camera.LocalPosition = new Vector3(3f, 8f, 12f);
        rig.Camera.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.3f, -0.5f, 0.2f);

        AssertNear(Vector2.Zero, rig.Place(hero));
    }

    [Fact]
    public void AShake_DoesNotMoveTheFollowedPoint()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 0.4f);
        Vector2 still = rig.Camera.ShownPictureOffset;

        rig.Camera.AddOffset(new CameraOffsetLayer { Offset = new CameraShakeOffset(new Vector3(1f, 2f, 0f), new Vector3(0f, 0f, 5f)) });

        Assert.Equal(still, rig.Camera.ShownPictureOffset);
    }

    [Fact]
    public void TheTargetOffset_IsInTheAxesOfTheWorld()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.4f);
        rig.Follow.TargetOffset = new Vector3(0f, 1f, 0f);

        AssertNear(Vector2.Zero, rig.Place(hero.RootComponent.Position + Vector3.Up));
        Vector2 before = rig.Camera.ShownPictureOffset;

        hero.RootComponent.LocalOrientation = Quaternion.CreateFromYawPitchRoll(1f, 2f, 3f);
        Assert.Equal(before, rig.Camera.ShownPictureOffset);
    }

    [Theory]
    [InlineData(120, 90)]
    [InlineData(160, 90)]
    [InlineData(1920, 1080)]
    [InlineData(210, 90)]
    public void TheWindow_StopsOnEachBound(int width, int height)
    {
        using var rig = new PictureFollowTestRig(width: width, height: height);
        Entity hero = rig.AddEntity("hero", 0f);
        rig.Follow.HasBounds = true;
        rig.Follow.BoundsMin = new Vector2(-1.5f, -0.9f);
        rig.Follow.BoundsMax = new Vector2(1.75f, 0.8f);
        float half = (float)width / height * 0.5f;

        foreach ((float x, float y) in new[] { (-9f, 0f), (9f, 0f), (0f, -9f), (0f, 9f), (-9f, -9f), (9f, 9f) })
        {
            hero.RootComponent.LocalPosition = At(x, y);
            var expected = new Vector2(x < 0f ? -1.5f + half : x > 0f ? 1.75f - half : 0f, y < 0f ? -0.4f : y > 0f ? 0.3f : 0f);
            AssertNear(expected, rig.Centre);
        }

        // Away from the bounds, the target is in the middle.
        hero.RootComponent.LocalPosition = At(0.2f, 0.1f);
        AssertNear(Vector2.Zero, rig.Place(hero));
    }

    [Fact]
    public void AWindowWiderThanTheBackdrop_IsCentredOnIt_AndStillFollowsInHeight()
    {
        using var rig = new PictureFollowTestRig(width: 210, height: 90);
        rig.AddEntity("hero", 3f, 0.2f);
        rig.Follow.HasBounds = true;
        rig.Follow.BoundsMin = new Vector2(-1f, -2f);
        rig.Follow.BoundsMax = new Vector2(0.5f, 2f);

        AssertNear(new Vector2(-0.25f, 0.2f), rig.Centre);
    }

    [Fact]
    public void AWindowThatChangesShape_KeepsTheBounds_EvenOnTheLastPoint()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 9f);
        rig.Follow.HasBounds = true;
        rig.Follow.BoundsMin = new Vector2(-2f, -0.5f);
        rig.World.Update(Frame);
        hero.Destroy();
        rig.World.Update(Frame);
        AssertNear(2f - 160f / 90f / 2f, rig.Centre.X);

        rig.Camera.OnScreenResized(120, 90);

        AssertNear(2f - 120f / 90f / 2f, rig.Centre.X);
    }

    [Fact]
    public void AMissingTarget_IsReportedOnce_AndLeavesThePictureWhereItsAuthorPutIt()
    {
        using var rig = new PictureFollowTestRig(targetName: "nobody");
        rig.AddEntity("hero", 1f);
        rig.Camera.PictureOffset = new Vector2(0.1f, 0.2f);
        rig.Follow.HasBounds = true;

        for (int index = 0; index < 3; index++)
        {
            rig.World.Update(Frame);
            Assert.Equal(new Vector2(0.1f, 0.2f), rig.Camera.ShownPictureOffset);
        }

        Assert.Single(_log.Warnings, message => message.Contains("nobody") && message.Contains("Camera"));
        Assert.Null(rig.Follow.Target);
    }

    [Fact]
    public void ADestroyedTarget_LeavesThePictureOnTheLastPoint_HoweverManyReads()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.5f, 0.25f);
        rig.World.Update(Frame);
        hero.Destroy();

        AssertNear(new Vector2(0.5f, 0.25f), rig.Centre);
        for (int index = 0; index < 10; index++)
        {
            _ = rig.Camera.ProjectionMatrix;
        }

        rig.World.Update(Frame);
        rig.World.Update(Frame);
        AssertNear(new Vector2(0.5f, 0.25f), rig.Centre);
    }

    [Fact]
    public void TheLastPoint_DoesNotDependOnTheReads()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.5f);
        rig.World.Update(Frame);

        // Read at another place, which no update sees.
        hero.RootComponent.LocalPosition = At(1f);
        AssertNear(1f, rig.Centre.X);
        hero.Destroy();

        AssertNear(0.5f, rig.Centre.X);
    }

    [Fact]
    public void AnotherEntityOfTheSameName_IsFollowedFromTheNextUpdate()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.5f);
        rig.World.Update(Frame);
        hero.Destroy();
        rig.World.Update(Frame);

        Entity second = rig.AddEntity("hero", -0.5f);
        AssertNear(0.5f, rig.Centre.X);
        rig.World.Update(Frame);

        Assert.Same(second, rig.Follow.Target);
        AssertNear(-0.5f, rig.Centre.X);
    }

    [Fact]
    public void ARenamedTarget_IsNotFollowedAnyMore()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.5f);
        rig.World.Update(Frame);

        hero.Name = "other";
        hero.RootComponent.LocalPosition = At(1f);
        rig.World.Update(Frame);

        Assert.Null(rig.Follow.Target);
        AssertNear(0.5f, rig.Centre.X);
    }

    [Fact]
    public void AWorldThatIsNotUpdated_FindsTheTargetWhenThePictureIsRead()
    {
        using var rig = new PictureFollowTestRig();
        AssertNear(0f, rig.Centre.X);

        // Listed after the camera, then another name typed, then an entity renamed.
        Entity hero = rig.AddEntity("hero", 0.5f);
        Entity other = rig.AddEntity("other", -0.25f);
        AssertNear(0.5f, rig.Centre.X);

        rig.Follow.TargetEntityName = "other";
        AssertNear(-0.25f, rig.Centre.X);

        rig.Follow.TargetEntityName = "someone";
        AssertNear(0f, rig.Centre.X);
        hero.Name = "someone";
        AssertNear(0.5f, rig.Centre.X);
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public void ATargetGivenByCode_GoesBeforeTheName_WhichTakesOverWhenItIsDestroyed()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0.5f);
        Entity friend = rig.AddEntity("friend", -0.5f);
        rig.World.Update(Frame);

        rig.Follow.Target = friend;
        AssertNear(-0.5f, rig.Centre.X);
        Assert.Same(friend, rig.Follow.Target);

        friend.Destroy();
        rig.World.Update(Frame);
        AssertNear(0.5f, rig.Centre.X);

        rig.Follow.Target = null;
        Assert.Same(hero, rig.Follow.Target);
    }

    [Fact]
    public void ATargetGivenByCodeWithoutAName_LeavesThePictureInPlaceWhenItIsDestroyed()
    {
        using var rig = new PictureFollowTestRig(targetName: string.Empty);
        Entity friend = rig.AddEntity("friend", -0.5f);
        rig.Follow.Target = friend;
        rig.World.Update(Frame);

        friend.Destroy();
        rig.World.Update(Frame);

        AssertNear(-0.5f, rig.Centre.X);
        Assert.Empty(_log.Warnings);
    }

    [Fact]
    public void AHiddenTarget_IsStillFollowed()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        hero.IsVisible = false;
        hero.RootComponent.LocalPosition = At(0.75f);
        rig.World.Update(Frame);

        AssertNear(0.75f, rig.Centre.X);
    }

    [Fact]
    public void ATargetBehindTheCamera_IsFollowedOnceItPassesInFront_ThenKeptWhenItGoesBack()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        hero.RootComponent.LocalPosition = new Vector3(5f, 0f, 3f);
        rig.World.Update(Frame);
        Assert.Equal(Vector2.Zero, rig.Camera.ShownPictureOffset);

        hero.RootComponent.LocalPosition = At(0.5f);
        rig.World.Update(Frame);
        AssertNear(0.5f, rig.Centre.X);

        hero.RootComponent.LocalPosition = new Vector3(5f, 0f, 0f);
        rig.World.Update(Frame);
        AssertNear(0.5f, rig.Centre.X);
    }

    [Fact]
    public void WithLogicSlowerThanTheScreen_TheTargetStaysOnItsPixel_AndATeleportIsACut()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        var clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(1d / 30d);
        hero.RootComponent.AttachRenderInterpolation(clock);
        var offsets = new HashSet<float>();

        for (int frame = 0; frame < 40; frame++)
        {
            rig.World.Update(1f / 120f);
            if (frame % 4 == 0)
            {
                hero.RootComponent.LocalPosition = At(frame * 0.02f);
                clock.Commit();
            }

            AssertNear(Vector2.Zero, Drawn(clock, () => rig.Place(hero)));
            offsets.Add(Drawn(clock, () => rig.Camera.ShownPictureOffset.X));
        }

        // The picture moves at every drawn frame, not at the steps only.
        Assert.True(offsets.Count > 30, $"{offsets.Count} different pictures");

        hero.RootComponent.LocalPosition = At(-3f);
        hero.RootComponent.ResetInterpolation();
        AssertNear(-3f, Drawn(clock, () => rig.Centre.X), 1e-3f);
    }

    [Fact]
    public void TheSettings_RoundTrip_AndTheSaveWritesNothingComputed()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 1f);
        rig.Camera.PictureOffset = new Vector2(0f, 0.25f);
        rig.Follow.TargetOffset = new Vector3(0f, 1f, 0f);
        rig.Follow.HasBounds = true;
        rig.Follow.BoundsMin = new Vector2(-1.25f, -0.9f);
        rig.Follow.BoundsMax = new Vector2(1.25f, 0.8f);
        rig.World.Update(Frame);
        Assert.NotEqual(rig.Camera.PictureOffset, rig.Camera.ShownPictureOffset);

        JObject node = Save(rig.CameraEntity);
        JObject followNode = FollowNode(node);

        Assert.Equal(
            ["id", "name", "type", "target_entity_name", "target_offset", "has_bounds", "bounds_min", "bounds_max"],
            followNode.Properties().Select(property => property.Name));
        Assert.Equal(0f, (float)node.SelectToken("$..picture_offset.x")!);
        Assert.Equal(0.25f, (float)node.SelectToken("$..picture_offset.y")!);

        PictureFollowCameraComponent loaded = Load(node);
        Assert.Equal("hero", loaded.TargetEntityName);
        Assert.Equal(new Vector3(0f, 1f, 0f), loaded.TargetOffset);
        Assert.True(loaded.HasBounds);
        Assert.Equal(new Vector2(-1.25f, -0.9f), loaded.BoundsMin);
        Assert.Equal(new Vector2(1.25f, 0.8f), loaded.BoundsMax);
    }

    [Fact]
    public void TheBoundsSwitchedOnAlone_AreValidOnceReloaded()
    {
        using var rig = new PictureFollowTestRig();
        rig.Follow.HasBounds = true;

        PictureFollowCameraComponent loaded = Load(Save(rig.CameraEntity));

        Assert.True(loaded.HasBounds);
        Assert.Equal(new Vector2(-2f, -0.5f), loaded.BoundsMin);
        Assert.Equal(new Vector2(2f, 0.5f), loaded.BoundsMax);
    }

    [Fact]
    public void AMaximumUnderItsMinimum_Loads_CentresItsAxis_AndIsReported()
    {
        using var rig = new PictureFollowTestRig();
        rig.Follow.HasBounds = true;
        rig.Follow.BoundsMin = new Vector2(1f, -2f);
        rig.Follow.BoundsMax = new Vector2(0.5f, 2f);
        JObject node = Save(rig.CameraEntity);
        rig.World.RemoveEntityImmediate(rig.CameraEntity);

        var entity = new Entity();
        entity.Load(node);
        rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
        rig.AddEntity("hero", -3f, 0.25f);
        var camera = (PerspectiveCameraComponent)entity.RootComponent;
        camera.OnScreenResized(160, 90);

        Assert.Equal(-0.75f / (160f / 90f), camera.ShownPictureOffset.X, 4);
        Assert.Equal(-0.25f, camera.ShownPictureOffset.Y, 4);
        string warning = Assert.Single(_log.Warnings);
        Assert.Contains("'Camera'", warning);
        Assert.Contains("bounds_max", warning);
    }

    [Theory]
    [InlineData("target_offset")]
    [InlineData("bounds_min")]
    [InlineData("bounds_max")]
    public void AValueThatIsNotFinite_IsRefused(string key)
    {
        using var rig = new PictureFollowTestRig();
        JObject node = Save(rig.CameraEntity);
        FollowNode(node)[key]!["y"] = float.NaN;

        Exception exception = Record.Exception(() => Load(node));

        Assert.Contains(key, Assert.IsType<InvalidDataException>(exception).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Follow.TargetOffset = new Vector3(0f, float.PositiveInfinity, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Follow.BoundsMin = new Vector2(float.NaN, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Follow.BoundsMax = new Vector2(0f, float.NaN));
    }

    [Fact]
    public void AClone_KeepsTheSettings_NotTheEntity()
    {
        using var rig = new PictureFollowTestRig();
        rig.Follow.Target = rig.AddEntity("friend", 1f);
        rig.Follow.TargetOffset = Vector3.Up;
        rig.Follow.HasBounds = true;
        rig.Follow.BoundsMin = new Vector2(-3f, -4f);
        rig.Follow.BoundsMax = new Vector2(3f, 4f);

        PictureFollowCameraComponent clone = rig.Follow.Clone();

        Assert.Equal("hero", clone.TargetEntityName);
        Assert.Equal(Vector3.Up, clone.TargetOffset);
        Assert.True(clone.HasBounds);
        Assert.Equal(new Vector2(-3f, -4f), clone.BoundsMin);
        Assert.Equal(new Vector2(3f, 4f), clone.BoundsMax);
        Assert.Null(clone.Target);
    }

    [Fact]
    public void AnUpdateAndItsReads_AllocateNothing()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        rig.Follow.HasBounds = true;
        rig.World.Update(Frame);

        // The first move of an entity queues it for the spatial index of its world, whose list grows once.
        hero.RootComponent.LocalPosition = At(-1f);
        _ = rig.Camera.ProjectionMatrix;

        long before = AllocationWindow.Start();
        for (int index = 0; index < 200; index++)
        {
            hero.RootComponent.LocalPosition = At(index * 0.01f);
            rig.Follow.Update(Frame);
            _ = rig.Camera.ProjectionMatrix;
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static JObject Save(Entity entity)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        return node;
    }

    private static JObject FollowNode(JObject entity)
        => (JObject)entity["components"]!.Single(component => (string)component["type"] == nameof(PictureFollowCameraComponent));

    private static PictureFollowCameraComponent Load(JObject node)
    {
        var entity = new Entity();
        entity.Load(node);
        return entity.Components.OfType<PictureFollowCameraComponent>().Single();
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Warnings { get; } = [];

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
