using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The content the in-game menu and the editor show, built from a registry.</summary>
public class DebugToolsPanelTests
{
    private sealed class Model
    {
        public bool Flag;
        public float Speed = 1f;
        public int Choice;
        public Vector3 Point;
        public int Runs;
        public string Locked;
    }

    private sealed class Scene
    {
        private int _time;

        public Scene()
        {
            var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(800, 600);
            Desktop = desktop;
            Runtime = runtime;
            Window = new MGWindow(desktop, 0, 0, 500, 560);
            var m = Model;
            Registry.Register(new DebugToggle("test.flag", "Flag", "First", "A flag.", () => m.Flag, v => m.Flag = v));
            Registry.Register(new DebugNumber("test.speed", "Speed", "First", "A speed.", 0.05f, 1f, "x", () => m.Speed, v => m.Speed = v)
            {
                Unavailable = () => m.Locked,
            });
            Registry.Register(new DebugChoice("test.mode", "Mode", "Second", "A mode.", ["One", "Two"], () => m.Choice, v => m.Choice = v));
            Registry.Register(new DebugVector("test.point", "Camera point", "Second", "A point.", () => m.Point, v => m.Point = v));
            Registry.Register(new DebugReadout("test.text", "Text", "Second", "A text.", () => $"runs {m.Runs}"));
            Registry.Register(new DebugAction("test.run", "Run", "Second", "Runs.", count => m.Runs += count));
            Panel = new DebugToolsPanel(Window, Registry);
            Window.SetContent(Panel.Root);
            desktop.Windows.Add(Window);
            Frame();
        }

        public Model Model { get; } = new();
        public DebugToolRegistry Registry { get; } = new();
        public MGDesktop Desktop { get; }
        public HeadlessUiTestHarness.HeadlessRuntime Runtime { get; }
        public MGWindow Window { get; }
        public DebugToolsPanel Panel { get; }

        public void Frame()
        {
            Panel.Update();
            HeadlessUiTestHarness.AdvanceFrame(Runtime, Desktop, _time += 16);
        }

        public string[] Rows()
            => Panel.Inspector.VisibleNodes.Where(node => node.Kind != InspectorNodeKind.Category)
                .Select(node => node.DisplayName).ToArray();

        public IInspectorProperty<T> Property<T>(string title)
            => (IInspectorProperty<T>)Panel.Inspector.VisibleNodes.Single(node => node.DisplayName == title).Property;

        public T Element<T>() where T : MGElement => Panel.Inspector.TraverseVisualTree<T>().Single();
    }

    [Fact]
    public void TheSixKinds_AreListedUnderTheirCategory()
    {
        var scene = new Scene();

        Assert.Equal(["First", "Second"],
            scene.Panel.Inspector.VisibleNodes.Where(node => node.Kind == InspectorNodeKind.Category).Select(node => node.DisplayName));
        Assert.Equal(["Flag", "Speed", "Mode", "Camera point", "Text", "Run"], scene.Rows());
        Assert.Equal(typeof(bool), scene.Property<bool>("Flag").ValueType);
        Assert.Equal(typeof(float), scene.Property<float>("Speed").ValueType);
        Assert.Equal(typeof(int), scene.Property<int>("Mode").ValueType);
        Assert.Equal(typeof(Vector3), scene.Property<Vector3>("Camera point").ValueType);
        Assert.True(scene.Property<string>("Text").IsReadOnly);
        Assert.NotNull(scene.Panel.Inspector.VisibleNodes.Single(node => node.DisplayName == "Run").CustomElement);
    }

    [Fact]
    public void TheSearch_KeepsTheToolsWhoseIdOrTitleContainsTheText()
    {
        var scene = new Scene();

        scene.Panel.SearchText = "cam";
        scene.Frame();
        Assert.Equal(["Camera point"], scene.Rows());

        scene.Panel.SearchText = "TEST.FL";
        scene.Frame();
        Assert.Equal(["Flag"], scene.Rows());

        scene.Panel.SearchText = string.Empty;
        scene.Frame();
        Assert.Equal(6, scene.Rows().Length);
    }

    [Fact]
    public void AToolAddedOrRemoved_AppearsOrLeaves()
    {
        var scene = new Scene();
        var added = new DebugToggle("game.added", "Added", "Game", "Added by a game.", () => false, _ => { });

        scene.Registry.Register(added);
        scene.Frame();
        Assert.Contains("Added", scene.Rows());

        scene.Registry.Unregister(added);
        scene.Frame();
        Assert.DoesNotContain("Added", scene.Rows());
    }

    [Fact]
    public void AValueChangedElsewhere_IsShown()
    {
        var scene = new Scene();
        var box = scene.Element<MGCheckBox>();
        Assert.False(box.IsChecked);

        scene.Model.Flag = true;
        scene.Frame();

        Assert.True(box.IsChecked);
    }

    [Fact]
    public void ACheckedBox_WritesTheTool()
    {
        var scene = new Scene();

        scene.Element<MGCheckBox>().IsChecked = true;

        Assert.True(scene.Model.Flag);
    }

    [Fact]
    public void ARefusedValue_IsShownInItsRowUntilAnAcceptedOne()
    {
        var scene = new Scene();
        var speed = scene.Property<float>("Speed");

        Assert.False(speed.TrySetValue(5f));
        Assert.Contains("0.05 to 1", speed.ErrorMessage);
        Assert.Equal(1f, scene.Model.Speed);

        Assert.True(speed.TrySetValue(0.5f));
        Assert.True(string.IsNullOrEmpty(speed.ErrorMessage));
    }

    [Fact]
    public void AnUnavailableTool_IsDisabledAndSaysWhy()
    {
        var scene = new Scene();
        var speed = scene.Property<float>("Speed");

        scene.Model.Locked = "No play session is running.";

        Assert.False(speed.IsEnabled);
        Assert.Equal("No play session is running.", speed.ErrorMessage);
    }

    [Fact]
    public void AToolWhoseAvailabilityThrows_IsDisabledAndSaysWhy_AndTheOthersStayUsable()
    {
        var scene = new Scene();
        int asked = 0;
        scene.Registry.Register(new DebugToggle("game.broken", "Broken", "Game", "Throws.", () => false, _ => { })
        {
            Unavailable = () => { asked++; throw new InvalidOperationException("boom"); },
        });
        scene.Registry.Register(new DebugAction("game.broken_run", "Broken run", "Game", "Throws.", _ => { })
        {
            Unavailable = () => throw new InvalidOperationException("boom"),
        });

        scene.Frame();
        scene.Frame();

        var broken = scene.Property<bool>("Broken");
        Assert.False(broken.IsEnabled);
        Assert.Contains("boom", broken.ErrorMessage);
        Assert.True(asked > 0);
        Assert.True(scene.Property<bool>("Flag").TrySetValue(true));
        Assert.True(scene.Model.Flag);
    }

    [Fact]
    public void TheButtonOfAnAction_RunsIt()
    {
        var scene = new Scene();
        var button = (MGButton)scene.Panel.Inspector.VisibleNodes.Single(node => node.DisplayName == "Run").CustomElement;

        button.Command.Invoke(button);

        Assert.Equal(1, scene.Model.Runs);
    }
}
