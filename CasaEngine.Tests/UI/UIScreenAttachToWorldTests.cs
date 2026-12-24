using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.Video;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.UI;

/// <summary>
/// Elements of a screen attached to the world (ADR-0399), through the steps <see cref="UIRoot"/> runs before it draws, on a
/// headless desktop and in a real world. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class UIScreenAttachToWorldTests : IDisposable
{
    private const int Width = 1024;
    private const int Height = 768;

    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0]));
    private readonly string _root = Directory.CreateTempSubdirectory("attach-to-world-").FullName;
    private readonly RecordingLogger _logger = new();
    private readonly MGDesktop _desktop = HeadlessUiTestHarness.NewDesktop(Width, Height).Desktop;
    private readonly ScreenStack _stack = new(null);
    private long _frame;

    public UIScreenAttachToWorldTests() => Logs.AddLogger(_logger);

    private World World => _rig.World;

    public void Dispose()
    {
        _rig.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void AFixedPoint_KeepsTheElementOnItsProjection_WhenTheCameraMoves()
    {
        var screen = Push(NewScreen());

        var attachment = screen.AttachToWorld("badge", UIWorldAnchor.AtPoint(new Vector3(100, 50, 0)));
        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);

        Draw(cameraX: 0);
        AssertPivotAt(screen, 512 + 100, 384 - 50);

        Draw(cameraX: 30);
        AssertPivotAt(screen, 512 + 70, 384 - 50);
        Assert.True(attachment.IsAttached);
    }

    [Fact]
    public void AnEntity_AndABone_AreFollowed()
    {
        var entity = AddEntity(new Vector3(20, 0, 0), new SkinnedMeshComponent { SkinnedMesh = UIWorldAnchorReaderTests.NewMesh() });
        var onRoot = Push(NewScreen());
        var onBone = Push(NewScreen());
        onRoot.AttachToWorld("badge", UIWorldAnchor.Follow(entity, new Vector3(0, 40, 0)));
        onBone.AttachToWorld("badge", UIWorldAnchor.FollowBone(entity, "Head"));

        Draw();
        AssertPivotAt(onRoot, 532, 344);
        AssertPivotAt(onBone, 532, 379);

        entity.RootComponent!.LocalPosition = new Vector3(120, 10, 0);
        Draw();
        AssertPivotAt(onRoot, 632, 334);
        AssertPivotAt(onBone, 632, 369);
    }

    /// <summary>
    /// A tenth of a second between two logic steps, drawn at a quarter of it: the entity is at 2.5 of 10 and the camera at 1 of
    /// 4. The camera looks down -Z from 10 with a field of view of 90 degrees and the aspect of its 64 x 64 screen, so half the
    /// picture is 10 units wide.
    /// </summary>
    [Fact]
    public void BetweenTwoLogicSteps_TheElementIsPlacedWithTheInterpolatedCameraAndEntity()
    {
        var entity = AddEntity(Vector3.Zero);
        var camera = new PerspectiveCameraComponent { FieldOfView = MathHelper.PiOver2 };
        AddEntity(new Vector3(0, 0, 10), camera);
        var clock = World.RuntimeSystems.CreateRenderInterpolationClock(0.1);
        clock.AdvancesWithWorld = false;
        entity.RootComponent!.AttachRenderInterpolation(clock);
        camera.AttachRenderInterpolation(clock);
        clock.Commit();
        UpdateWorld();
        clock.Advance(0.1);
        entity.RootComponent.LocalPosition = new Vector3(10, 0, 0);
        camera.LocalPosition = new Vector3(4, 0, 10);
        clock.Commit();
        UpdateWorld();
        clock.Advance(0.025);
        var screen = Push(NewScreen());
        screen.AttachToWorld("badge", UIWorldAnchor.Follow(entity));

        clock.OpenRenderScope();
        try
        {
            var frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, Width, Height));
            UIRoot.PrepareDraw(_desktop, _stack, in frame);
        }
        finally
        {
            clock.CloseRenderScope();
        }

        AssertPivotAt(screen, 512 + (2.5f - 1f) / 10f * 512f, 384);
    }

    [Fact]
    public void AScreenFrozenUnderAModalOne_IsStillPlaced()
    {
        var frozen = Push(NewScreen());
        frozen.AttachToWorld("badge", UIWorldAnchor.AtPoint(Vector3.Zero));
        Push(NewScreen(isModal: true));

        Frame();
        Draw(cameraX: 0);
        Frame();
        Draw(cameraX: 12);

        Assert.Equal(0, frozen.Updates);
        AssertPivotAt(frozen, 500, 384);
    }

    [Fact]
    public void TwoViews_EachPlaceTheirElement_WithTheirOwnCameraAndBounds()
    {
        var entity = AddEntity(new Vector3(10, 0, 0));
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(512, Height);
        var stack = new ScreenStack(null);
        var left = Push(NewScreen());
        var right = Push(NewScreen(), desktop, stack);
        left.AttachToWorld("badge", UIWorldAnchor.Follow(entity));
        right.AttachToWorld("badge", UIWorldAnchor.Follow(entity));

        Draw(cameraX: 0);
        var frame = Frame(cameraX: 5, width: 512);
        UIRoot.PrepareDraw(desktop, stack, in frame);

        AssertPivotAt(left, 522, 384);
        AssertPivotAt(right, 256 + 5, 384);
    }

    [Fact]
    public void WithoutACamera_TheElementStaysHidden_AndIsReportedOncePerScreen()
    {
        var first = Push(NewScreen());
        var second = Push(NewScreen());
        first.AttachToWorld("badge", UIWorldAnchor.AtPoint(Vector3.Zero));

        _stack.HideWorldAttachments();
        _stack.HideWorldAttachments();
        Assert.Single(_logger.Warnings, warning => warning.Contains("without a camera"));

        second.AttachToWorld("badge", UIWorldAnchor.AtPoint(Vector3.Zero));
        _stack.HideWorldAttachments();

        Assert.Equal(Visibility.Hidden, first.Badge.Visibility);
        Assert.Equal(2, _logger.Warnings.Count(warning => warning.Contains("without a camera")));

        // The attachment holds: a view with a camera shows it.
        Draw();
        AssertPivotAt(first, 512, 384);
    }

    /// <summary>A window at (100, 60), drawn at 3 surface pixels per design pixel, and an offset of 4 design pixels up.</summary>
    [Fact]
    public void AScaledWindow_ScalesTheOffset_NotThePoint()
    {
        var screen = Push(NewScreen("""[{ "element": "badge", "offset": [0, -4] }]"""));
        screen.BuiltWindow.TopLeft = new Point(100, 60);
        screen.BuiltWindow.Scale = 3f;
        screen.AttachToWorld("badge", UIWorldAnchor.AtPoint(Vector3.Zero));

        Draw();

        AssertPivotAt(screen, 512, 384 - 12);
    }

    [Fact]
    public void AnotherResolution_IsFollowedOnTheNextDraw()
    {
        var screen = Push(NewScreen());
        screen.AttachToWorld("badge", UIWorldAnchor.AtPoint(new Vector3(100, 0, 0)));
        Draw();
        var (_, runtime) = HeadlessUiTestHarness.NewDesktop(2048, 1536);

        // The point is 0.5977 of the way across the view, whatever the size of the surface.
        var frame = Frame(cameraX: 0);
        UIRoot.LayOutBeforeDraw(_desktop);
        _stack.PlaceWorldAttachments(frame.ViewProjection, runtime.Surface.GetBounds());

        AssertPivotAt(screen, 1224, 768);
    }

    [Fact]
    public void APointBehindTheCamera_HidesTheElement_WhateverTheBounds_UntilItComesBack()
    {
        var screen = Push(NewScreen("""[{ "element": "badge", "bounds": { "mode": "clamp" } }]"""));
        var entity = AddEntity(new Vector3(0, 0, 2000));
        screen.AttachToWorld("badge", UIWorldAnchor.Follow(entity));

        Draw();
        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);

        entity.RootComponent!.LocalPosition = new Vector3(-5000, 0, 0);
        Draw();
        AssertPivotAt(screen, 0, 384);
    }

    [Fact]
    public void AnUndeclaredElement_IsRefused_NamingTheElementAndTheScreen()
    {
        var screen = Push(NewScreen());

        string message = Assert.Throws<InvalidOperationException>(() => screen.AttachToWorld("other", UIWorldAnchor.AtPoint(Vector3.Zero))).Message;

        Assert.Contains("'other'", message);
        Assert.Contains(EnvelopePath, message);
    }

    [Fact]
    public void AttachingBeforeTheWindowIsLoaded_IsRefused()
        => Assert.Throws<InvalidOperationException>(() => NewScreen().AttachToWorld("badge", UIWorldAnchor.AtPoint(Vector3.Zero)));

    [Fact]
    public void AMissingBone_IsRefused_AndTheFormerAttachmentGoesOn()
    {
        var entity = AddEntity(Vector3.Zero, new SkinnedMeshComponent { SkinnedMesh = UIWorldAnchorReaderTests.NewMesh() });
        var screen = Push(NewScreen());
        var former = screen.AttachToWorld("badge", UIWorldAnchor.Follow(entity));

        string message = Assert.Throws<InvalidOperationException>(() => screen.AttachToWorld("badge", UIWorldAnchor.FollowBone(entity, "Tail"))).Message;

        Assert.Contains("'Tail'", message);
        Assert.Contains("'Target'", message);
        Draw();
        Assert.True(former.IsAttached);
        AssertPivotAt(screen, 512, 384);
    }

    [Fact]
    public void ABoneMissingFromASkeletonLoadedLater_EndsTheAttachment_WithOneWarning()
    {
        var mesh = new SkinnedMeshComponent();
        var screen = Push(NewScreen());
        var attachment = screen.AttachToWorld("badge", UIWorldAnchor.FollowBone(AddEntity(Vector3.Zero, mesh), "Tail"));
        Draw();
        Assert.True(attachment.IsAttached);
        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);

        mesh.SkinnedMesh = UIWorldAnchorReaderTests.NewMesh();
        Draw();
        Draw();

        Assert.False(attachment.IsAttached);
        string warning = Assert.Single(_logger.Warnings, text => text.Contains("'Tail'"));
        Assert.Contains("'Target'", warning);
        Assert.Contains("'badge'", warning);
    }

    [Fact]
    public void DetachingAReplacedAttachment_LeavesTheNewOne()
    {
        var screen = Push(NewScreen());
        var former = screen.AttachToWorld("badge", UIWorldAnchor.AtPoint(Vector3.Zero));
        var current = screen.AttachToWorld("badge", UIWorldAnchor.AtPoint(new Vector3(10, 0, 0)));

        former.Detach();
        Draw();
        Assert.False(former.IsAttached);
        AssertPivotAt(screen, 522, 384);

        current.Detach();
        Assert.False(current.IsAttached);
        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);
        Draw();
        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);

        default(UIWorldAttachment).Detach();
    }

    [Theory]
    [InlineData("hide")]
    [InlineData("keep")]
    public void ADestroyedEntity_HidesTheElement_OrLeavesItOnItsLastPoint_WhichStillFollowsTheCamera(string mode)
    {
        var entity = AddEntity(new Vector3(100, 0, 0));
        var screen = Push(NewScreen($$"""[{ "element": "badge", "when_target_lost": "{{mode}}" }]"""));
        var attachment = screen.AttachToWorld("badge", UIWorldAnchor.Follow(entity, new Vector3(0, 10, 0)));
        Draw();

        World.RemoveEntity(entity);
        UpdateWorld();
        Draw(cameraX: 40);

        Assert.Equal(mode == "keep", attachment.IsAttached);
        if (mode == "keep")
        {
            AssertPivotAt(screen, 572, 374);
            attachment.Detach();
        }

        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);
    }

    [Fact]
    public void KeepWithoutAPointReadYet_EndsTheAttachment()
    {
        var entity = AddEntity(Vector3.Zero);
        var screen = Push(NewScreen("""[{ "element": "badge", "when_target_lost": "keep" }]"""));
        var attachment = screen.AttachToWorld("badge", UIWorldAnchor.Follow(entity));

        World.RemoveEntity(entity);
        Draw();

        Assert.False(attachment.IsAttached);
        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);
    }

    /// <summary>The place is taken from the bounds of the element: a text set since the last frame is laid out first.</summary>
    [Fact]
    public void ATextThatChangesWidth_IsLaidOutBeforeTheElementIsPlaced()
    {
        var screen = Push(NewScreen());
        screen.AttachToWorld("badge", UIWorldAnchor.AtPoint(Vector3.Zero));
        Draw();

        ((MGTextBlock)screen.Badge).Text = "a much longer number 123456789";
        Draw();
        _desktop.ValidateLayout();

        AssertPivotAt(screen, 512, 384);
    }

    [Fact]
    public void ALostEntityWhosePointIsKept_IsLetGoOf()
    {
        var screen = Push(NewScreen("""[{ "element": "badge", "when_target_lost": "keep" }]"""));
        var (attachment, entity) = FollowAnEntityThatLeaves(screen);

        Assert.True(attachment.IsAttached);
        Assert.Equal(Visibility.Visible, screen.Badge.Visibility);
        Assert.True(IsCollected(entity));
    }

    [Fact]
    public void ANewAttachment_ForgetsThePointKeptForTheFormerOne()
    {
        var screen = Push(NewScreen("""[{ "element": "badge", "when_target_lost": "keep" }]"""));
        screen.AttachToWorld("badge", UIWorldAnchor.AtPoint(new Vector3(100, 0, 0)));
        Draw();
        var entity = AddEntity(Vector3.Zero);
        var attachment = screen.AttachToWorld("badge", UIWorldAnchor.Follow(entity));

        // Gone before its point was ever read.
        World.RemoveEntity(entity);
        Draw();

        Assert.False(attachment.IsAttached);
        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);
    }

    [Theory]
    [InlineData("pop")]
    [InlineData("remove")]
    [InlineData("clear")]
    [InlineData("dispose")]
    public void AScreenTakenAway_LetsGoOfTheEntity_EvenWhenItsHideDoesNotCallTheBase(string how)
    {
        var screen = NewScreen();
        Push(screen);
        var (attachment, entity) = AttachToATemporaryEntity(screen);
        Draw();
        Assert.Equal(Visibility.Visible, screen.Badge.Visibility);

        switch (how)
        {
            case "pop":
                _stack.Pop();
                break;
            case "remove":
                _stack.Remove(screen);
                break;
            case "clear":
                _stack.Clear();
                break;
            default:
                screen.Dispose();
                break;
        }

        Assert.False(attachment.IsAttached);
        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);
        Assert.True(IsCollected(entity));

        if (how == "dispose")
        {
            return;
        }

        // Back on the stack: hidden until it is attached again.
        Assert.Equal(1, screen.Hides);
        _stack.PushBuilt(screen);
        Draw();
        Assert.Equal(Visibility.Hidden, screen.Badge.Visibility);

        screen.AttachToWorld("badge", UIWorldAnchor.AtPoint(Vector3.Zero));
        Draw();
        AssertPivotAt(screen, 512, 384);
    }

    [Fact]
    public void ThirtyTwoAttachments_AllocateNothing_AndLayOutNothing_WithAMovingCamera()
    {
        const int count = 32;
        string content = string.Concat(Enumerable.Range(0, count).Select(i => $"""<TextBlock Name="badge{i}" Text="{i}" Visibility="Hidden" />"""));
        string entries = "[" + string.Join(",", Enumerable.Range(0, count).Select(i => $$"""{ "element": "badge{{i}}", "bounds": { "mode": "{{(i % 2 == 0 ? "clamp" : "hide")}}", "left": 8 } }""")) + "]";
        var screen = Push(NewScreen(entries, $"<StackPanel>{content}</StackPanel>"));
        var entities = new Entity[count];
        for (int i = 0; i < count; i++)
        {
            entities[i] = AddEntity(new Vector3(i * 40 - 600, i, 0), i % 4 == 0 ? new SkinnedMeshComponent { SkinnedMesh = UIWorldAnchorReaderTests.NewMesh() } : null);
        }

        Attach(screen, entities);
        Draw();
        Draw(cameraX: 300);
        int layouts = 0;
        screen.BuiltWindow.OnLayoutUpdated += (_, _) => layouts++;

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 60; frame++)
        {
            Draw(cameraX: frame * 20);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Equal(0, layouts);
        Assert.Contains(Enumerable.Range(0, count), i => screen.Element($"badge{i}").Visibility == Visibility.Visible);
        Assert.Contains(Enumerable.Range(0, count), i => screen.Element($"badge{i}").Visibility == Visibility.Hidden);
    }

    private static void Attach(TestScreen screen, Entity[] entities)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            var entity = entities[i];
            screen.AttachToWorld($"badge{i}", i % 4 == 0 ? UIWorldAnchor.FollowBone(entity, "Head") : UIWorldAnchor.Follow(entity));
        }
    }

    // Apart and not inlined, so that no local of the test keeps the entity alive. It never joins a world, which would hold it.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private (UIWorldAttachment Attachment, WeakReference Entity) AttachToATemporaryEntity(TestScreen screen)
    {
        var first = screen.AttachToWorld("badge", UIWorldAnchor.AtPoint(Vector3.Zero));
        Draw();
        Assert.True(first.IsAttached);

        var entity = NewEntity(Vector3.Zero);
        var attachment = screen.AttachToWorld("second", UIWorldAnchor.Follow(entity));
        return (attachment, new WeakReference(entity));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private (UIWorldAttachment Attachment, WeakReference Entity) FollowAnEntityThatLeaves(TestScreen screen)
    {
        var entity = AddEntity(Vector3.Zero);
        var attachment = screen.AttachToWorld("badge", UIWorldAnchor.Follow(entity));
        Draw();
        World.RemoveEntity(entity);
        UpdateWorld();
        Draw();
        return (attachment, new WeakReference(entity));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool IsCollected(WeakReference reference)
    {
        for (int i = 0; i < 5 && reference.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        return !reference.IsAlive;
    }

    /// <summary>One world unit is one pixel, and (cameraX, 0) is at the centre of the view.</summary>
    private static RenderFrame Frame(float cameraX, int width = Width)
        => new(Matrix.CreateLookAt(new Vector3(cameraX, 0, 1000), new Vector3(cameraX, 0, 0), Vector3.Up),
            Matrix.CreateOrthographic(width, Height, 1f, 1500f), new Vector3(cameraX, 0, 1000), new Rectangle(0, 0, width, Height));

    private void Draw(float cameraX = 0)
    {
        var frame = Frame(cameraX);
        UIRoot.PrepareDraw(_desktop, _stack, in frame);
    }

    private void Frame() => _stack.Update(new GameTime());

    /// <summary>
    /// The pivot (the centre) of the badge as MGUI draws it, in surface pixels, is within half a pixel of the point expected; and
    /// the hit test of MGUI, which inverts what the draw applies, finds the centre of the layout there.
    /// </summary>
    private static void AssertPivotAt(TestScreen screen, float x, float y)
    {
        var element = screen.Badge;
        Assert.Equal(Visibility.Visible, element.Visibility);
        var bounds = element.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.UnscaledScreen, element.LayoutBounds);
        var pivot = new Vector2(bounds.X + bounds.Width * 0.5f, bounds.Y + bounds.Height * 0.5f);
        var drawnUnscaled = pivot + element.RenderTransform.Translation;
        Assert.True(Vector2.Distance(pivot, element.ToLocalUnscaledPoint(drawnUnscaled)) < 0.01f);

        var drawn = Vector2.Transform(drawnUnscaled, screen.BuiltWindow.UnscaledScreenSpaceToScaledScreenSpace);
        Assert.True(MathF.Abs(drawn.X - x) <= 0.501f && MathF.Abs(drawn.Y - y) <= 0.501f, $"Expected ({x}, {y}), drawn at {drawn}.");
    }

    private void UpdateWorld() => World.Update(FrameTime.FromElapsedTime(1f / 60f, ++_frame));

    private static Entity NewEntity(Vector3 position, SceneComponent? root = null)
    {
        root ??= new PointComponent();
        root.LocalPosition = position;
        return new Entity { Name = "Target", RootComponent = root };
    }

    private Entity AddEntity(Vector3 position, SceneComponent? root = null)
    {
        var entity = NewEntity(position, root);
        World.AddEntity(entity);
        UpdateWorld();
        return entity;
    }

    private string EnvelopePath => Path.Combine(_root, "hud.uiscreen");

    private TestScreen NewScreen(string? entries = null, string? content = null, bool isModal = false)
    {
        string file = $"hud{Guid.NewGuid():N}.xaml";
        content ??= """
            <StackPanel>
              <TextBlock Text="Above" />
              <TextBlock Name="badge" Text="1234" Visibility="Hidden" HorizontalAlignment="Left" />
              <TextBlock Name="second" Text="12" Visibility="Hidden" />
            </StackPanel>
            """;
        File.WriteAllText(Path.Combine(_root, file), $"""
            <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="{Width}" Height="{Height}" Padding="7">
            {content}
            </Window>
            """);

        var asset = new UIScreenAsset();
        asset.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "hud",
            ["source_xaml_file"] = file,
            ["world_attachments"] = JToken.Parse(entries ?? """[{ "element": "badge" }, { "element": "second" }]"""),
        });

        return new TestScreen(asset, EnvelopePath, isModal);
    }

    private TestScreen Push(TestScreen screen) => Push(screen, _desktop, _stack);

    private static TestScreen Push(TestScreen screen, MGDesktop desktop, ScreenStack stack)
    {
        desktop.Windows.Add(screen.BuildWindow(desktop));
        stack.PushBuilt(screen);
        return screen;
    }

    private sealed class TestScreen(UIScreenAsset asset, string path, bool isModal) : XamlUIScreenBase(asset, path)
    {
        public override UILayer Layer => UILayer.HUD;

        public override bool IsModal => isModal;

        public MGWindow BuiltWindow => Window;

        public MGElement Badge => Element("badge");

        public int Updates { get; private set; }

        public int Hides { get; private set; }

        public MGElement Element(string name) => FindControl<MGElement>(name);

        public override void Update(GameTime gameTime) => Updates++;

        // Does not call the base, on purpose.
        public override void Hide() => Hides++;

        // The stack of the tests has no UIRoot to take the windows from.
        public override IEnumerable<MGWindow> GetWindows() => [];

        protected override void OnWindowLoaded(MGWindow window)
        {
        }
    }

    private sealed class PointComponent : SceneComponent
    {
        public override EntityComponent Clone() => new PointComponent();
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
