using CasaEngine.Editor.PlayMode;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>What the editor does to its view for each world of a play session, and what it gives back at the end.</summary>
public class EditorGameHostTests
{
    private static readonly Color EditorColor = Color.DimGray;

    private sealed class Session
    {
        public Session(GameStartMode mode, bool hasView = true, IPostUIOverlay? editorOverlay = null)
        {
            Rig = new HeadlessGameRig(mode == GameStartMode.FullGame ? GameplayExecutionPolicies.EditorFullGame : GameplayExecutionPolicies.EditorSimulation);
            Rig.Set(typeof(CasaEngineGame), "<UIViewRuntimeFactory>k__BackingField", Interfaces);
            View = HeadlessGameRig.NewView("World Viewport");
            View.Pipeline = EditorPipeline;
            View.ClearColor = EditorColor;
            Rig.Manager.ViewManager.Add(View);
            if (editorOverlay != null)
            {
                View.RegisterPostUIOverlay(editorOverlay);
            }

            Host = new EditorGameHost(Rig.Game, hasView ? View : null, mode, Rig.Window, () => IsActive, () => Bounds, world =>
            {
                Shown.Add(world);
                View.World = world;
            });
            Rig.Game.BeginGameSession(Host);
        }

        public HeadlessGameRig Rig { get; }
        public GameSessionEndTests.RuntimeFactory Interfaces { get; } = new();
        public OverlayViewPipeline EditorPipeline { get; } = new();
        public RenderView View { get; }
        public EditorGameHost Host { get; }
        public List<World> Shown { get; } = [];
        public bool IsActive { get; set; } = true;
        public Rectangle Bounds { get; set; } = new(100, 50, 640, 360);

        public World Load(string name, params string[] cameras)
        {
            var world = HeadlessGameRig.NewWorld(name, cameras);
            Rig.Manager.SetWorldToLoad(world);
            Rig.UpdateWorld();
            return world;
        }
    }

    [Fact]
    public void InTheFullGame_TheViewLooksAsWithTheLauncher()
    {
        var session = new Session(GameStartMode.FullGame);

        session.Load("First", "Camera");

        Assert.Null(session.View.Pipeline);
        Assert.Equal(Color.CornflowerBlue, session.View.ClearColor);
    }

    [Fact]
    public void InTheOpenWorld_TheViewKeepsTheLookOfTheEditor()
    {
        var session = new Session(GameStartMode.OpenWorld);

        session.Load("First", "Camera");

        Assert.Same(session.EditorPipeline, session.View.Pipeline);
        Assert.Equal(EditorColor, session.View.ClearColor);
    }

    [Theory]
    [InlineData(GameStartMode.FullGame)]
    [InlineData(GameStartMode.OpenWorld)]
    public void EachWorld_StartsAgainFromTheDefaultLook_ANewInterfaceAndItsOwnCamera(GameStartMode mode)
    {
        var session = new Session(mode);
        session.Load("First", "A", "B");
        Assert.Equal("A", session.View.Camera.Name);
        var firstInterface = Assert.IsType<FirstScreenTests.StubUIViewRuntime>(session.View.UIView);
        bool isClosed = false;
        firstInterface.Disposed = () => isClosed = true;
        var (pipeline, color) = (session.View.Pipeline, session.View.ClearColor);
        ChangeTheLook(session.View);

        var second = session.Load("Second", "C");

        Assert.True(isClosed);
        Assert.NotSame(firstInterface, session.View.UIView);
        Assert.Same(second, session.View.World);
        Assert.Equal("C", session.View.Camera.Name);
        Assert.Equal((pipeline, color), (session.View.Pipeline, session.View.ClearColor));
        AssertDefaultLook(session.View);
        Assert.Equal(["First", "Second"], session.Shown.Select(world => world.Name));
    }

    [Fact]
    public void AWorldWithoutCamera_GetsADefaultOne()
    {
        var session = new Session(GameStartMode.FullGame);

        var world = session.Load("First");

        Assert.NotNull(session.View.Camera);
        Assert.Same(world, session.View.World);
    }

    [Fact]
    public void TheCameras_HaveTheSizeOfTheView_AndNotOfTheScreenOfTheGame()
    {
        var session = new Session(GameStartMode.FullGame);
        session.Rig.Set(typeof(CasaEngineGame), "_screenSizeWidth", 1920);
        session.Rig.Set(typeof(CasaEngineGame), "_screenSizeHeight", 1080);

        var world = session.Load("First", "A", "B");

        Assert.All(world.Entities, entity =>
        {
            var viewport = entity.GetComponent<CameraComponent>().Viewport;
            Assert.Equal((640f, 360f), ((float)viewport.Width, (float)viewport.Height));
        });
    }

    [Theory]
    [InlineData(GameStartMode.FullGame)]
    [InlineData(GameStartMode.OpenWorld)]
    public void TheEndOfTheSession_GivesTheViewBack(GameStartMode mode)
    {
        var session = new Session(mode);
        session.Load("First", "Camera");
        ChangeTheLook(session.View);

        session.Rig.Game.EndGameSession();
        Assert.Null(session.View.UIView);
        session.Host.ReleaseView();

        Assert.NotNull(session.View.UIView);
        Assert.Same(session.EditorPipeline, session.View.Pipeline);
        Assert.Equal(EditorColor, session.View.ClearColor);
        AssertDefaultLook(session.View);
    }

    [Fact]
    public void TheWindowTheFocusAndTheRectangle_AreReadWhenTheyAreAsked()
    {
        var session = new Session(GameStartMode.FullGame);

        Assert.Same(session.Rig.Window, session.Host.Window);
        Assert.True(session.Host.IsActive);
        Assert.Equal(new Rectangle(100, 50, 640, 360), session.Rig.Game.GameScreenBounds);

        session.IsActive = false;
        session.Bounds = new Rectangle(10, 20, 300, 200);

        Assert.False(session.Host.IsActive);
        Assert.Equal(new Rectangle(10, 20, 300, 200), session.Rig.Game.GameScreenBounds);
    }

    [Fact]
    public void AnExitAskedByTheGame_IsNoted_AndNothingStops()
    {
        var session = new Session(GameStartMode.FullGame);
        var world = session.Load("First", "Camera");
        Assert.False(session.Host.IsExitRequested);

        session.Rig.Game.RequestExit();

        Assert.True(session.Host.IsExitRequested);
        Assert.Same(session.Host, session.Rig.Game.Host);
        Assert.Same(world, session.Rig.Manager.CurrentWorld);
        Assert.NotEmpty(world.Entities);
    }

    [Fact]
    public void WithoutAView_TheGameStillLoadsItsWorlds()
    {
        var session = new Session(GameStartMode.OpenWorld, hasView: false);

        var world = session.Load("First", "Camera");
        session.Host.ReleaseView();

        Assert.Same(world, session.Rig.Manager.CurrentWorld);
        Assert.Empty(session.Shown);
    }

    [Fact]
    public void TheOverlaysOfTheGame_LeaveWithEachWorldAndWithTheSession_AndTheOnesOfTheEditorStay()
    {
        var editorOverlay = new Overlay();
        var session = new Session(GameStartMode.FullGame, editorOverlay: editorOverlay);
        session.Load("First", "Camera");
        session.View.RegisterPostUIOverlay(new Overlay());
        session.View.RegisterPostUIOverlay(new Overlay());

        session.Load("Second", "Camera");
        Assert.Same(editorOverlay, Assert.Single(session.View.PostUIOverlays));
        session.View.UnregisterPostUIOverlay(editorOverlay);
        session.View.RegisterPostUIOverlay(new Overlay());

        session.Rig.Game.EndGameSession();
        session.Host.ReleaseView();
        Assert.Same(editorOverlay, Assert.Single(session.View.PostUIOverlays));
    }

    [Fact]
    public void TheScreenEffectAboveTheInterface_StaysRegisteredAcrossWorlds()
    {
        var session = new Session(GameStartMode.FullGame);
        session.Rig.AddServices(new CasaEngine.Tests.Audio.FakeAudioBackend());
        session.Load("First", "Camera");
        session.View.RegisterPostUIOverlay(session.Rig.Game.ScreenEffectComponent);

        session.Load("Second", "Camera");

        Assert.Same(session.Rig.Game.ScreenEffectComponent, Assert.Single(session.View.PostUIOverlays));
    }

    private sealed class Overlay : IPostUIOverlay
    {
        public void Draw(Microsoft.Xna.Framework.Graphics.GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
        {
        }
    }

    private static void ChangeTheLook(RenderView view)
    {
        view.Pipeline = new DefaultViewPipeline();
        view.ClearColor = Color.Red;
        view.ClearColorBuffer = false;
        view.EnvironmentOverride = new WorldEnvironmentSettings();
        view.ShowDebugOverlay = true;
        view.ResolutionScale = 0.5f;
        view.UISafeAreaInset = 0.2f;
        view.UpdateMode = ViewUpdateMode.OnDemand;
        view.Enabled = false;
    }

    private static void AssertDefaultLook(RenderView view)
    {
        Assert.True(view.ClearColorBuffer);
        Assert.Null(view.EnvironmentOverride);
        Assert.False(view.ShowDebugOverlay);
        Assert.Equal(1f, view.ResolutionScale);
        Assert.Equal(0.05f, view.UISafeAreaInset);
        Assert.Equal(ViewUpdateMode.RealTime, view.UpdateMode);
        Assert.True(view.Enabled);
    }
}
