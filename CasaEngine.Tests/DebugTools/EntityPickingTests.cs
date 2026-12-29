using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.DebugTools;

/// <summary>Choosing an entity by clicking in the picture.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityPickingTests
{
    private static readonly Ray Forward = new(Vector3.Zero, Vector3.Forward);

    [Fact]
    public void TheNearestOfTwoAlignedEntities_IsChosen()
    {
        var world = new World();
        var far = Box(world, "Far", new Vector3(0f, 0f, -10f));
        var near = Box(world, "Near", new Vector3(0f, 0f, -4f));
        world.EnterPendingEntities();

        Assert.Same(near, EntityPicker.Nearest(world, Forward));
        near.IsVisible = false;
        Assert.Same(far, EntityPicker.Nearest(world, Forward));
    }

    [Fact]
    public void AClickInTheVoid_AndABoxAroundTheCamera_ChooseNothing()
    {
        var world = new World();
        Box(world, "Aside", new Vector3(10f, 0f, -4f));
        Box(world, "Around", Vector3.Zero);
        world.EnterPendingEntities();

        Assert.Null(EntityPicker.Nearest(world, Forward));
    }

    [Fact]
    public void TheRay_StartsAtTheViewpointTheViewIsDrawnFrom()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        var view = rig.Manager.GameViews[0];
        var centre = view.Surface.ViewportRect.Center;
        var own = EntityPicker.RayThrough(view, centre);

        var eye = new Vector3(50f, 0f, 0f);
        view.ViewpointOverride = new ViewpointOverride(Matrix.CreateLookAt(eye, eye + Vector3.Forward, Vector3.Up), eye);
        var free = EntityPicker.RayThrough(view, centre);

        Assert.NotEqual(own.Position, free.Position);
        Assert.InRange(free.Position.X, 49f, 51f);
    }

    [Fact]
    public void AClick_IsReadInTheViewThatHoldsThePoint()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        var camera = rig.Manager.GameViews[0].Camera;
        var left = ViewOfABox(camera, "Left", new Rectangle(0, 0, 400, 400), out var leftBox);
        var right = ViewOfABox(camera, "Right", new Rectangle(400, 0, 400, 400), out var rightBox);
        RenderView[] views = [left, right];

        Assert.Same(leftBox, EntityPicker.At(views, new Point(200, 200)));
        Assert.Same(rightBox, EntityPicker.At(views, new Point(600, 200)));
        Assert.Null(EntityPicker.At(views, new Point(900, 200)));
    }

    [Fact]
    public void ALeftClickOutsideTheMenu_IsNotTheGames_WhileTheEntitiesAreShown()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        rig.Game.DebugTools.IsEnabled = true;
        rig.Game.CreateDebugMenuHost = () => new DebugToolsMenuTests.Host();
        rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        rig.UpdateWorld();
        Input(rig, Keys.F10, pressed: false);
        Input(rig, null, pressed: false);

        Assert.False(Input(rig, null, pressed: true).HasFlag(DebugInputCapture.Mouse));
        Input(rig, null, pressed: false);
        rig.Game.DebugMenuTabs.ShowEntities();
        rig.Game.UpdateDebugMenu(HeadlessGameRig.Time());

        Assert.True(Input(rig, null, pressed: true).HasFlag(DebugInputCapture.Mouse));
        rig.Game.DebugTools.IsEnabled = false;
    }

    private static RenderView ViewOfABox(CameraComponent camera, string name, Rectangle rect, out Entity box)
    {
        var world = new World();
        box = Box(world, name, new Vector3(0f, 0f, -5f));
        world.EnterPendingEntities();
        return new RenderView(world, camera, new Surface(rect))
        {
            ViewpointOverride = new ViewpointOverride(Matrix.CreateLookAt(Vector3.Zero, Vector3.Forward, Vector3.Up), Vector3.Zero),
        };
    }

    private sealed class Surface(Rectangle rect) : IRenderSurface
    {
        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => rect;

        public RenderTarget2D RenderTarget => null;

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }
    }

    private static DebugInputCapture Input(HeadlessGameRig rig, Keys? key, bool pressed)
    {
        var keyboard = key is { } down ? new KeyboardState(down) : new KeyboardState();
        var mouse = new MouseState(700, 500, 0, pressed ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released, ButtonState.Released);
        rig.Game.ReadDebugMenuInput(keyboard, mouse);
        rig.Game.UpdateDebugMenu(HeadlessGameRig.Time());
        return rig.Game.DebugInputCapture;
    }

    private static Entity Box(World world, string name, Vector3 position)
    {
        var entity = new Entity { Name = name, RootComponent = new StaticModelComponent { LocalPosition = position } };
        world.AddEntity(entity);
        return entity;
    }
}
