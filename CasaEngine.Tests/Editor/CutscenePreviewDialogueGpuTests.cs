using System.Reflection;
using CasaEngine.Compiler.Dialogue;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI.Backend;
using FontStashSharp;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The dialogue boxes of the preview in the <see cref="UIRoot"/> of a view of the editor (ADR-0569): the time and the design resolution
/// the preview gives it, what is drawn, and what the end of that interface does to the boxes and to the dialogue they show.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class CutscenePreviewDialogueGpuTests
{
    private const float Step = CutscenePreviewTransport.StepSeconds;

    [GpuFact]
    public void TheBox_IsDrawnInTheViewOfThePreview_AndInNoOther()
        => Run(editor =>
        {
            Color[] empty = editor.Picture(editor.PreviewView);
            Color[] otherEmpty = editor.Picture(editor.OtherView);

            Assert.True(editor.Session.Seek(Cutscene("Hello there."), 0.5), editor.Session.Error);
            editor.Frame();

            Assert.NotNull(editor.Boxes.Find("talk"));
            Assert.Empty(((UIRoot)editor.OtherView.UIView).ScreenStack.Screens);
            Color[] shown = editor.Picture(editor.PreviewView);
            int changed = shown.Where((color, index) => color != empty[index]).Count();
            Assert.InRange(changed, 300, shown.Length - 1);
            Assert.Equal(otherEmpty, editor.Picture(editor.OtherView));
        });

    [GpuFact]
    public void TheInterfaceOfThePreview_KeepsTheResolutionOfTheProject_AndFollowsTheClockOfThePreview()
        => Run(editor =>
        {
            Assert.True(editor.Session.Play(Cutscene(new string('a', 200))), editor.Session.Error);
            for (int frame = 0; frame < 30; frame++)
            {
                editor.Frame();
                Assert.Equal(new Point(320, 180), ((UIRoot)editor.PreviewView.UIView).ScreenStack.DesignResolution);
            }

            // The other views of the editor have no design resolution.
            Assert.Null(((UIRoot)editor.OtherView.UIView).ScreenStack.DesignResolution);

            DialogueScreen box = editor.Boxes.Find("talk");
            int typed = box.VisibleCharacterLimitForTests!.Value;
            Assert.InRange(typed, 9, 11);

            // The interface of the editor goes on with the real time while the preview is paused.
            editor.Session.Pause();
            for (int frame = 0; frame < 30; frame++)
            {
                editor.Frame();
            }

            Assert.Equal(typed, box.VisibleCharacterLimitForTests);
            editor.Session.Resume();
            for (int frame = 0; frame < 30; frame++)
            {
                editor.Frame();
            }

            Assert.InRange(box.VisibleCharacterLimitForTests!.Value, typed + 9, typed + 11);

            // The preview gives the interface back with its world.
            var root = (UIRoot)editor.PreviewView.UIView;
            Assert.NotNull(root.Driver);
            Assert.True(editor.Session.SetNeutralWorld(), editor.Session.Error);
            Assert.Null(root.Driver);
        });

    [GpuFact]
    public void AViewWithNoSizeYet_OpensTheBox_WhichTakesItsPlaceWithTheSize()
        => Run(editor =>
        {
            editor.ResizePreview(1, 1);
            Assert.True(editor.Session.Play(Cutscene("Hello there.", y: 80, height: 90)), editor.Session.Error);
            editor.Frame();
            Assert.NotNull(editor.Boxes.Find("talk"));

            editor.ResizePreview(640, 360);
            editor.Frame();
            editor.Frame();

            Assert.Empty(editor.Session.Error);
            MGWindow window = editor.Boxes.Find("talk").WindowForTests;
            Assert.Equal(new Rectangle(40, 160, 560, 180), new Rectangle(window.Left, window.Top, (int)(window.WindowWidth * window.Scale), (int)(window.WindowHeight * window.Scale)));
        });

    [GpuFact]
    public void TheEndOfTheInterface_ForgetsTheBoxes_AndStopsTheirDialogue()
        => Run(editor =>
        {
            DialogueBoxes boxes = editor.Boxes;
            DialogueScreen first = boxes.Show("first", string.Empty);
            DialogueScreen second = boxes.Show("second", "A line.");
            var runner = new YarnDialogueRunner(first.Presenter);
            using IDisposable binding = DialogueScreenYarnBinding.ContinueWith(first, runner);
            YarnDialogueCompilationResult compiled = new YarnDialogueCompiler().CompileString(
                """
                title: Start
                ---
                First line.
                Second line.
                ===
                """, "boxes.yarn");
            Assert.True(runner.Start(DialogueAsset.FromCompiledProgram("Boxes", "Start", compiled.ProgramBytes, compiled.LineTexts)));
            boxes.Values.Set("clock", 5);
            var root = (UIRoot)editor.PreviewView.UIView;
            Assert.Equal(2, root.ScreenStack.Screens.Count);

            root.Dispose();

            Assert.Empty(root.ScreenStack.Screens);
            Assert.Null(boxes.Find("first"));
            Assert.Null(boxes.Find("second"));
            Assert.False(runner.IsRunning);
            Assert.True(boxes.Values.TryGet("clock", out _));

            // The world lives on: its boxes open again in the next interface of the view.
            editor.PreviewView.UIView = editor.NewRoot(editor.PreviewView);
            Assert.NotSame(second, boxes.Show("second", "Another line."));
            Assert.Single(((UIRoot)editor.PreviewView.UIView).ScreenStack.Screens);
        });

    private static CutsceneAsset Cutscene(string text, int y = 100, int height = 60) => new()
    {
        RootAction = new ShowDialogueCutsceneActionData { Box = "talk", Text = text, CharactersPerSecond = 20f, X = 20, Y = y, Width = 280, Height = height },
    };

    private static void Run(Action<EditorViews> test) => GpuDeviceHost.Instance.Invoke(() =>
    {
        using var editor = new EditorViews();
        test(editor);
    });

    /// <summary>The editor with the view of the preview and another one, both with the interface the editor gives its views.</summary>
    private sealed class EditorViews : IDisposable
    {
        private readonly PreviewCaptureRuntime _runtime = new();
        private readonly FontSystem _fonts = new();
        private readonly List<IUIViewRuntime> _roots = [];
        private TimeSpan _total = TimeSpan.FromSeconds(10);

        public EditorViews()
        {
            var project = new ProjectSettings { VirtualResolution = new VirtualResolutionSettings { Width = 320, Height = 180, ScaleUI = true } };
            var context = new EngineRuntimeContext(project, _runtime.Content.RuntimeContext.ProjectPath, _runtime.Content.RuntimeContext.ResolveAssetInfo)
            {
                WindowInputSource = new StillInput(),
            };
            byte[] font = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "LiberationSans-Regular.ttf"));
            _fonts.AddFont(font);
            typeof(Game).GetField("_services", Fields)!.SetValue(_runtime.Game, GpuDeviceHost.Instance.Game.Services);
            Set("<RuntimeContext>k__BackingField", context);
            Set("<FontSystem>k__BackingField", _fonts);
            Set("<DefaultFontSystemTtfData>k__BackingField", font);
            Set("_worldVirtualResolution", new WorldVirtualResolutionState());

            Session = new CutscenePreviewSession(_runtime.Game) { InterfaceView = () => PreviewView.UIView };

            // Every step of a seek is made in one update, whatever the machine does.
            ((CutscenePreviewTransport)typeof(CutscenePreviewSession).GetField("_transport", Fields)!.GetValue(Session)!).BudgetMilliseconds = 60_000;
            Assert.True(Session.SetNeutralWorld(), Session.Error);
            OtherView = NewView(new World { Name = "Other" });
            PreviewView = NewView(Session.World);
        }

        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

        public CutscenePreviewSession Session { get; }

        public RenderView PreviewView { get; }

        public RenderView OtherView { get; }

        public DialogueBoxes Boxes => Session.World.DialogueBoxes;

        public UIRoot NewRoot(RenderView view)
        {
            var root = new UIRoot(_runtime.Game, view.Surface, _runtime.Game.RuntimeContext) { View = view };
            _roots.Add(root);
            return root;
        }

        /// <summary>One frame of the editor: the interface of its views, on the real time, then the preview.</summary>
        public void Frame()
        {
            _total += TimeSpan.FromSeconds(Step);
            var time = new GameTime(_total, TimeSpan.FromSeconds(Step));
            ((EventHandler<TimeSpan>)typeof(CasaEngineGame).GetField(nameof(CasaEngineGame.PreviewUpdate), Fields)!.GetValue(_runtime.Game)!)(_runtime.Game, _total);
            PreviewView.UIView.Update(time);
            OtherView.UIView.Update(time);
            Session.Tick(time);
        }

        /// <summary>The panel of the preview takes another size.</summary>
        public void ResizePreview(int width, int height)
            => ((Surface)PreviewView.Surface).Target = NewTarget(width, height);

        /// <summary>What the interface of the view draws.</summary>
        public Color[] Picture(RenderView view)
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            RenderTarget2D target = view.Surface.RenderTarget;
            device.SetRenderTarget(target);
            device.Clear(Color.CornflowerBlue);
            view.UIView.Draw();
            device.SetRenderTarget(null);
            var pixels = new Color[target.Width * target.Height];
            target.GetData(pixels);
            return pixels;
        }

        public void Dispose()
        {
            Session.Dispose();
            foreach (IUIViewRuntime root in _roots)
            {
                root.Dispose();
            }

            _fonts.Dispose();
            _runtime.Dispose();
        }

        private RenderView NewView(World world)
        {
            var camera = new PerspectiveCameraComponent { NearPlane = 0.1f, FarPlane = 100f };
            var view = new RenderView(world, camera, new Surface(NewTarget(320, 180)));
            _runtime.Game.GameManager.ViewManager.Add(view);
            view.UIView = NewRoot(view);
            return view;
        }

        private RenderTarget2D NewTarget(int width, int height)
            => _runtime.Renderers.Own(new RenderTarget2D(GpuDeviceHost.Instance.GraphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8));

        private void Set(string field, object value) => typeof(CasaEngineGame).GetField(field, Fields)!.SetValue(_runtime.Game, value);
    }

    private sealed class StillInput : IWindowInputSource
    {
        public WindowInputSnapshot GetSnapshot() => new(new KeyboardState(), new MouseState(-100, -100, 0, default, default, default, default, default));
    }

    private sealed class Surface(RenderTarget2D target) : IRenderSurface
    {
        public RenderTarget2D Target { get; set; } = target;

        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => Target.Bounds;

        public RenderTarget2D RenderTarget => Target;

        public void Apply(GraphicsDevice graphicsDevice) => graphicsDevice.SetRenderTarget(Target);

        public void Restore(GraphicsDevice graphicsDevice) => graphicsDevice.SetRenderTarget(null);
    }
}
