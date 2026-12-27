using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

public sealed partial class ShadowCasterSubmissionTests
{
    // The frame of a free camera that turned around: it looks behind, the frozen volume still looks ahead.
    private static RenderFrame TurnedAway(in RenderFrame frozen, in RenderFrame frame)
    {
        var turned = Matrix.CreateLookAt(Vector3.Zero, Vector3.UnitZ, Vector3.Up);
        return frame with
        {
            View = turned,
            ViewProjection = turned * frame.Projection,
            CullingViewProjection = frozen.ViewProjection,
        };
    }

    [Fact]
    public void AFrozenVisibleSet_NeverDrawsWhatWasOutOfView_AndKeepsWhatWasInIt()
    {
        var harness = new Harness();
        AddBox(harness, Behind);
        RenderFrame ahead = CreateFrame(Shadows(), Sun(castShadows: false));
        RenderFrame turned = TurnedAway(in ahead, in ahead);

        harness.Video.World.Draw(in turned);
        Assert.Empty(harness.DrawnMeshes);

        AddBox(harness, Ahead);
        harness.Video.World.Draw(in turned);
        Assert.Single(harness.DrawnMeshes);
    }

    // The shadows keep their rule: what the frozen volume leaves out can still cast into the picture.
    [Fact]
    public void AnEntityOutOfTheFrozenVolume_StillCastsItsShadow()
    {
        var harness = new Harness();
        AddBox(harness, Behind);
        RenderFrame ahead = CreateFrame(Shadows(), Sun());
        RenderFrame turned = TurnedAway(in ahead, in ahead);

        harness.Video.World.Draw(in turned);

        Assert.Empty(harness.DrawnMeshes);
        Assert.Equal(1, harness.Static.PendingShadowCasterCount);
    }

    // Two views share the state: only the one the free camera draws is frozen, at the volume of its first frame.
    [Fact]
    public void OnlyTheViewOfTheFreeCamera_IsFrozen_AtItsFirstVolume()
    {
        var harness = new Harness();
        var camera = new CasaEngine.Framework.Scene.Entities.Components.PerspectiveCameraComponent();
        var surface = new BackBufferSurface(new Rectangle(0, 0, 64, 64));
        var free = new RenderView(harness.Video.World, camera, surface)
        {
            ViewpointOverride = new ViewpointOverride(Matrix.Identity, Vector3.Zero),
        };
        var other = new RenderView(harness.Video.World, camera, surface);
        var state = new RenderDebugState { FreezeVisible = true };
        RenderFrame first = CreateFrame(Shadows(), Sun());
        RenderFrame second = first with { ViewProjection = Matrix.CreateRotationY(1f) * first.ViewProjection };

        Assert.Null(state.Freeze(other, in first).CullingViewProjection);
        Assert.Equal(first.ViewProjection, state.Freeze(free, in first).CullingViewProjection);
        Assert.Equal(first.ViewProjection, state.Freeze(free, in second).CullingViewProjection);
        Assert.Null(state.Freeze(other, in second).CullingViewProjection);

        state.Clear();
        Assert.Null(state.Freeze(free, in second).CullingViewProjection);
    }
}
