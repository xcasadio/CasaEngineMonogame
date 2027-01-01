using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using Coverage = CasaEngine.Tests.Rendering.ScreenEffects.ScreenEffectComponentBelowUICoverageTests;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// The independent screen veils (ADR-0434 D6): their values, the views and orders they are registered on, and the main overlay
/// they leave unchanged. No device; <see cref="ScreenVeilGpuTests"/> draws them.
/// </summary>
public class ScreenVeilTests
{
    private static readonly Vector3 Grey = new(0.5f, 0.25f, 1f);

    [Fact]
    public void AnAddedVeil_DrawsNothing_UntilItHasAnOpacity_AndLeavesTheMainOverlayAlone()
    {
        var service = new ScreenEffectService();
        int serial = service.RampSerial;
        var veil = service.AddVeil(new World());

        Assert.True(veil.IsHeld);
        Assert.Equal(SpriteBlendMode.AlphaBlend, veil.Blend);
        Assert.Equal(ScreenEffectLayer.BelowUI, veil.Layer);
        Assert.Null(veil.SortOrder);
        Assert.False(veil.TryGetDrawColor(out _));
        Assert.Same(veil, Assert.Single(service.Veils));
        Assert.False(service.Active);
        Assert.Equal(serial, service.RampSerial);
        Assert.Throws<ArgumentNullException>(() => service.AddVeil(null));
    }

    [Theory]
    [InlineData(SpriteBlendMode.AlphaBlend, 128, 64, 255, 102)]
    // The opacity multiplies the colour where the blend ignores the alpha.
    [InlineData(SpriteBlendMode.Additive, 51, 26, 102, 255)]
    [InlineData(SpriteBlendMode.Subtractive, 51, 26, 102, 255)]
    public void TheOpacity_WeighsTheVeil_InEveryBlend(SpriteBlendMode blend, int r, int g, int b, int a)
    {
        var veil = new ScreenEffectService().AddVeil(new World());
        veil.Color = Grey;
        veil.Opacity = 0.4f;
        veil.Blend = blend;

        Assert.True(veil.TryGetDrawColor(out var color));
        Assert.InRange(color.R, r - 1, r + 1);
        Assert.InRange(color.G, g - 1, g + 1);
        Assert.InRange(color.B, b - 1, b + 1);
        Assert.InRange(color.A, a - 1, a);
    }

    [Fact]
    public void ValuesOutOfRange_AreClamped_AndValuesThatAreNotFinite_BecomeZero()
    {
        var veil = new ScreenEffectService().AddVeil(new World());
        veil.Color = new Vector3(2f, -1f, float.NaN);
        veil.Opacity = 3f;
        Assert.Equal(new Vector3(1f, 0f, 0f), veil.Color);
        Assert.Equal(1f, veil.Opacity);

        veil.Opacity = float.PositiveInfinity;
        Assert.Equal(0f, veil.Opacity);
        Assert.False(veil.TryGetDrawColor(out _));
    }

    [Fact]
    public void ARemovedVeil_DrawsNothing_AndIsRemovedOnce()
    {
        var service = new ScreenEffectService();
        var clock = new RenderInterpolationClock(0.1);
        var veil = service.AddVeil(new World(), clock);
        veil.Opacity = 1f;
        Assert.Equal(1, clock.AttachedCount);

        Assert.True(service.RemoveVeil(veil));
        Assert.False(veil.IsHeld);
        Assert.False(veil.TryGetDrawColor(out _));
        Assert.Equal(0, clock.AttachedCount);
        Assert.Empty(service.Veils);
        Assert.False(service.RemoveVeil(veil));
        Assert.False(service.RemoveVeil(null));
        Assert.False(new ScreenEffectService().RemoveVeil(service.AddVeil(new World())));
    }

    [Fact]
    public void AVeilOnARenderClock_IsDrawnByStep()
    {
        var clock = new RenderInterpolationClock(0.1);
        clock.Advance(0.1);
        clock.Commit();
        var veil = new ScreenEffectService().AddVeil(new World(), clock);
        veil.Opacity = 1f;

        // Set but not committed: the drawn step has no veil yet; outside the render scope, the logic has it.
        Assert.Equal(0, DrawnOn(clock, veil));
        Assert.Equal(255, Drawn(veil));

        clock.Advance(0.1);
        clock.Commit();
        clock.Advance(0.05);
        Assert.Equal(0, DrawnOn(clock, veil));
        clock.Advance(0.05);
        Assert.Equal(255, DrawnOn(clock, veil));

        // A change waits for its commit, then for its instant.
        veil.Opacity = 0f;
        Assert.Equal(255, DrawnOn(clock, veil));
        clock.Commit();
        Assert.Equal(255, DrawnOn(clock, veil));
        clock.Advance(0.1);
        Assert.Equal(0, DrawnOn(clock, veil));
    }

    [Fact]
    public void AVeil_IsALayerOfEveryViewOfItsWorld_AndOfNoOther()
    {
        var rig = new Rig();
        var first = rig.AddView(rig.World, new PerspectiveCameraComponent());
        var second = rig.AddView(rig.World, new Camera2dComponent());
        var other = rig.AddView(rig.NewWorld("Other"), new PerspectiveCameraComponent());

        var veil = rig.Service.AddVeil(rig.World);
        rig.Update();
        Assert.Equal([1, 1, 0], LayerCounts(first, second, other));
        Assert.Equal(ScreenLayerOrder.Veil, first.GetScreenLayerOrder(0));

        // The view of another world given to this one, then taken back.
        other.World = rig.World;
        rig.Update();
        Assert.Equal([1, 1, 1], LayerCounts(first, second, other));
        second.World = rig.NewWorld("Third");
        rig.Update();
        Assert.Equal([1, 0, 1], LayerCounts(first, second, other));

        rig.Service.RemoveVeil(veil);
        rig.Update();
        Assert.Equal([0, 0, 0], LayerCounts(first, second, other));
    }

    [Fact]
    public void TheVeilOfASleepingWorld_IsOnNoView_AndComesBackWithItsWorld()
    {
        var rig = new Rig();
        var world = rig.World;
        var view = rig.AddView(world, new PerspectiveCameraComponent());
        var veil = rig.Service.AddVeil(world);
        veil.Opacity = 1f;
        rig.Update();
        Assert.Single(view.ScreenLayers);

        // As the manager does: the view of the sleeping world is removed, the other world gets its own.
        world.Sleep();
        rig.Views.Remove(view);
        var other = rig.AddView(rig.NewWorld("Other"), new PerspectiveCameraComponent());
        rig.Update();
        Assert.Empty(view.ScreenLayers);
        Assert.Empty(other.ScreenLayers);
        Assert.True(veil.IsHeld);

        rig.Views.Remove(other);
        world.Wake();
        var resumed = rig.AddView(world, new PerspectiveCameraComponent());
        rig.Update();
        Assert.Single(resumed.ScreenLayers);
        Assert.Equal(1f, veil.Opacity);
    }

    [Fact]
    public void ClearingAWorld_RemovesItsVeils_AndKeepsThoseOfTheOthers()
    {
        var rig = new Rig();
        rig.SetGameProperty(nameof(ScreenEffectComponent), rig.Component);
        rig.SetGameProperty(nameof(PhysicsSystemComponent), new PhysicsSystemComponent(rig.Harness.Game));
        var veil = rig.Service.AddVeil(rig.World);
        var kept = rig.Service.AddVeil(rig.NewWorld("Other"));
        rig.Service.AddVeil(rig.World);

        rig.World.Clear();

        Assert.Same(kept, Assert.Single(rig.Service.Veils));
        Assert.False(veil.IsHeld);
        Assert.True(kept.IsHeld);
    }

    [Fact]
    public void VeilsOfOneOrder_ShareOneLayer_AndNoOrderIsReportedAsShared()
    {
        var rig = new Rig();
        var view = rig.AddView(rig.World, new PerspectiveCameraComponent());
        rig.Service.AddVeil(rig.World);
        rig.Service.AddVeil(rig.World).SortOrder = ScreenLayerOrder.Veil;
        rig.Service.AddVeil(rig.World).SortOrder = 300;
        rig.Service.AddVeil(rig.World).Layer = ScreenEffectLayer.AboveUI;
        rig.Update();
        Assert.Equal(2, view.ScreenLayers.Count);
        Assert.Single(view.PostUIOverlays);

        // The main overlay takes the order of the veils: it draws them itself, before and after the interface.
        rig.Service.SetOverlay(1, 2, 3, SpriteBlendMode.AlphaBlend);
        rig.Update();
        Assert.Equal(2, view.ScreenLayers.Count);
        Assert.Same(rig.Component, view.ScreenLayers[0]);
        rig.Service.Layer = ScreenEffectLayer.AboveUI;
        rig.Update();
        Assert.Equal(2, view.ScreenLayers.Count);
        Assert.DoesNotContain(rig.Component, view.ScreenLayers);
        Assert.Same(rig.Component, Assert.Single(view.PostUIOverlays));

        rig.Service.Clear();
        rig.Service.Layer = ScreenEffectLayer.BelowUI;
        rig.Update();
        Assert.Equal(2, view.ScreenLayers.Count);
        Assert.NotSame(rig.Component, Assert.Single(view.PostUIOverlays));
        Assert.Equal(0, view.SharedScreenLayerOrderReports);
    }

    [Fact]
    public void ALayerOrOrderThatChanges_MovesTheVeil()
    {
        var rig = new Rig();
        var view = rig.AddView(rig.World, new PerspectiveCameraComponent());
        var veil = rig.Service.AddVeil(rig.World);
        rig.Update();

        veil.SortOrder = 50;
        rig.Update();
        Assert.Equal(50, view.GetScreenLayerOrder(0));
        Assert.Single(view.ScreenLayers);

        // The explicit order wins over the layer, as for the main overlay (ADR-0391).
        veil.Layer = ScreenEffectLayer.AboveUI;
        rig.Update();
        Assert.Single(view.ScreenLayers);
        veil.SortOrder = null;
        rig.Update();
        Assert.Empty(view.ScreenLayers);
        Assert.Single(view.PostUIOverlays);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(ScreenLayerOrder.Veil, false)]
    [InlineData(300, false)]
    // A veil asked under the overlay: the overlay must be a layer too, or it would draw first.
    [InlineData(50, true)]
    public void UnderA2dCamera_TheMainOverlay_KeepsItsQuadInTheScene_UnlessAVeilIsAskedUnderIt(int? sortOrder, bool isLayer)
    {
        var rig = new Rig();
        var camera = new Camera2dComponent();
        var view = rig.AddView(rig.World, camera);
        rig.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        var veil = rig.Service.AddVeil(rig.World);
        veil.Opacity = 1f;
        veil.SortOrder = sortOrder;

        rig.Update();
        rig.Component.Draw(new GameTime());
        rig.Update();
        rig.Component.Draw(new GameTime());

        Assert.Equal(isLayer, view.TryGetScreenLayerOrder(rig.Component, out _));
        Assert.Equal(isLayer ? 0 : 2, rig.Harness.Queue.Count);
    }

    [Fact]
    public void AVeilOfAnotherWorld_DoesNotMoveTheMainOverlay()
    {
        var rig = new Rig();
        var view = rig.AddView(rig.World, new Camera2dComponent());
        rig.Service.SetOverlay(10, 20, 30, 255, SpriteBlendMode.AlphaBlend);
        rig.Service.AddVeil(rig.NewWorld("Other")).SortOrder = 50;

        rig.Update();
        rig.Component.Draw(new GameTime());

        Assert.Empty(view.ScreenLayers);
        Assert.Single(rig.Harness.Queue);
    }

    [Fact]
    public void ADisposedComponent_LeavesNoVeilOnTheViews()
    {
        var rig = new Rig();
        var view = rig.AddView(rig.World, new PerspectiveCameraComponent());
        rig.Service.AddVeil(rig.World);
        rig.Service.AddVeil(rig.World).Layer = ScreenEffectLayer.AboveUI;
        rig.Update();

        rig.Component.Dispose();

        Assert.Empty(view.ScreenLayers);
        Assert.Empty(view.PostUIOverlays);
    }

    [Fact]
    public void Updates_WithVeilsThatChangeAndMove_DoNotAllocate()
    {
        var rig = new Rig();
        var view = rig.AddView(rig.World, new PerspectiveCameraComponent());
        rig.AddView(rig.World, new Camera2dComponent());
        var veil = rig.Service.AddVeil(rig.World);
        rig.Service.AddVeil(rig.World).Layer = ScreenEffectLayer.AboveUI;
        for (int i = 0; i < 4; i++)
        {
            Step(i);
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            Step(i);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(1, view.ScreenLayers.Count);

        void Step(int index)
        {
            veil.Opacity = (index & 1) == 0 ? 1f : 0f;
            veil.SortOrder = (index & 2) == 0 ? null : 300;
            rig.Update();
            _ = veil.TryGetDrawColor(out _);
        }
    }

    private static int[] LayerCounts(params RenderView[] views) => views.Select(view => view.ScreenLayers.Count).ToArray();

    private static int Drawn(ScreenVeil veil) => veil.TryGetDrawColor(out var color) ? color.A : 0;

    private static int DrawnOn(RenderInterpolationClock clock, ScreenVeil veil)
    {
        clock.OpenRenderScope();
        try
        {
            return Drawn(veil);
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    /// <summary>A screen effect component over the worlds and views of a harness; the first view added is the active one.</summary>
    private sealed class Rig
    {
        private readonly GameTime _gameTime = new();

        public Rig()
        {
            Harness = new WorldVideoHarness(null);
            Coverage.SetSpriteRendererComponent(Harness.Game, Harness.Renderer);
            Coverage.SetScreenSize(Harness.Game, 320, 240);
            Component = new ScreenEffectComponent(Harness.Game);
            Coverage.SetPixelTexture(Component, Coverage.CreateTexture());
        }

        public WorldVideoHarness Harness { get; }

        public ScreenEffectComponent Component { get; }

        public ScreenEffectService Service => Component.Service;

        public World World => Harness.World;

        public ViewManager Views => Harness.Game.GameManager.ViewManager;

        public World NewWorld(string name) => Harness.NewWorld(name);

        public RenderView AddView(World world, CameraComponent camera)
        {
            camera.OnScreenResized(320, 240);
            var view = new RenderView(world, camera, new Coverage.StubRenderSurface());
            Views.Add(view);
            return view;
        }

        public void Update() => Component.Update(_gameTime);

        public void SetGameProperty(string name, object value)
            => typeof(CasaEngine.Framework.Application.CasaEngineGame)
                .GetField($"<{name}>k__BackingField", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .SetValue(Harness.Game, value);
    }
}
