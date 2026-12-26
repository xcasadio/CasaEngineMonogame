using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary><c>ui.inspect</c>, <c>ui.element</c> and <c>ui.focus</c>, on desktops without a window.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class UIInspectionToolsTests
{
    private sealed class Scene
    {
        private readonly List<InspectedDesktop> _desktops = [];
        private readonly List<(HeadlessUiTestHarness.HeadlessRuntime Runtime, MGDesktop Desktop)> _runtimes = [];
        private int _milliseconds;

        public Scene()
        {
            Rig = new HeadlessGameRig(null);
            Game.DebugTools.IsEnabled = true;
            Inspector = Game.UIInspector!;
            Inspector.CollectDesktops = desktops => desktops.AddRange(_desktops);
            Inspector.Seconds = () => Now;
        }

        public HeadlessGameRig Rig { get; }
        public CasaEngineGame Game => Rig.Game;
        public UIInspector Inspector { get; }
        public double Now { get; set; }

        /// <summary>A desktop of 400 x 300 shown at <paramref name="bounds"/> of the window; the last one added is under the others.</summary>
        public MGDesktop AddDesktop(Rectangle bounds)
        {
            var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(400, 300);
            _desktops.Add(new InspectedDesktop(desktop, bounds, new Point(400, 300)));
            _runtimes.Add((runtime, desktop));
            return desktop;
        }

        public void Layout()
        {
            // Two frames: the first one lays the windows out, the second one reads the areas that answer the mouse.
            for (int frame = 0; frame < 2; frame++)
            {
                foreach (var (runtime, desktop) in _runtimes)
                {
                    HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, _milliseconds += 16);
                }
            }
        }

        public string PointAt(int x, int y)
        {
            Inspector.Pointer = new Point(x, y);
            Now += 1.0;
            return Read("ui.element");
        }

        public string Read(string id)
        {
            Assert.True(Game.DebugTools.TryFind(id, out var tool));
            return Game.DebugTools.Read(tool).AsText();
        }
    }

    private static MGWindow Window(MGDesktop desktop, string name, int left = 0, int top = 0, int width = 200, int height = 150)
    {
        var window = new MGWindow(desktop, left, top, width, height) { Name = name };
        desktop.Windows.Add(window);
        return window;
    }

    private static MGButton Button(MGWindow window, string name)
    {
        var button = new MGButton(window) { Name = name };
        window.SetContent(button);
        return button;
    }

    [Fact]
    public void TheElementUnderTheMouse_IsDescribedWithTheOriginOfItsValues()
    {
        var scene = new Scene();
        var desktop = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        Button(Window(desktop, "Window"), "Play");
        scene.Layout();

        string text = scene.PointAt(100, 100);

        Assert.Contains("Button \"Play\"", text, StringComparison.Ordinal);
        Assert.Contains("Background", text, StringComparison.Ordinal);
        Assert.Equal("No element under the pointer.", scene.PointAt(390, 290));
    }

    [Fact]
    public void TheWindowOnTop_WinsOverTheOneUnderIt_AndTheDesktopDrawnOverWinsOverTheOthers()
    {
        var scene = new Scene();
        var over = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        var under = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        Button(Window(under, "Under"), "View");
        Button(Window(over, "First", width: 100), "Back");
        Button(Window(over, "Second", width: 50), "Front");
        scene.Layout();

        Assert.Contains("\"Front\"", scene.PointAt(20, 100), StringComparison.Ordinal);
        Assert.Contains("\"Back\"", scene.PointAt(80, 100), StringComparison.Ordinal);
        Assert.Contains("\"View\"", scene.PointAt(150, 100), StringComparison.Ordinal);
    }

    [Fact]
    public void AViewShownSmaller_IsPointedAtItsPlaceInTheWindow()
    {
        var scene = new Scene();
        var desktop = scene.AddDesktop(new Rectangle(400, 0, 200, 150));
        Button(Window(desktop, "Window", width: 400, height: 300), "Play");
        scene.Layout();
        scene.Inspector.Pointer = new Point(500, 75);

        Assert.True(scene.Inspector.TryGetFrame(out var frame));
        Assert.True(frame.Contains(500, 75));
        Assert.True(new Rectangle(400, 0, 200, 150).Contains(frame));
    }

    [Fact]
    public void AnElementBehindAModalWindow_IsSaidToGetNoMouse()
    {
        var scene = new Scene();
        var desktop = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        var window = Window(desktop, "Window", width: 300, height: 200);
        Button(window, "Behind");
        var modal = new MGWindow(desktop, 20, 20, 100, 80) { Name = "Modal" };
        Button(modal, "Confirm");
        window.PushModalWindow(modal);
        scene.Layout();

        Assert.Contains("Behind a modal window: it gets no mouse.", scene.PointAt(250, 150), StringComparison.Ordinal);
        Assert.DoesNotContain("Behind a modal", scene.PointAt(60, 60), StringComparison.Ordinal);
    }

    [Fact]
    public void AStillPointer_FramesTheElementWithoutAllocating()
    {
        var scene = new Scene();
        var desktop = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        Button(Window(desktop, "Window"), "Play");
        scene.Layout();
        scene.Inspector.Pointer = new Point(100, 100);
        Assert.True(scene.Inspector.TryGetKeptFrame(out var kept));

        var before = AllocationWindow.Start();
        for (var i = 0; i < 100; i++)
        {
            scene.Inspector.TryGetKeptFrame(out _);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        scene.Inspector.Pointer = new Point(390, 290);
        Assert.False(scene.Inspector.TryGetKeptFrame(out _));
        Assert.NotEqual(Rectangle.Empty, kept);
    }

    [Fact]
    public void AModalWindow_IsInspected()
    {
        var scene = new Scene();
        var desktop = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        var window = Window(desktop, "Window", width: 300, height: 200);
        Button(window, "Behind");
        var modal = new MGWindow(desktop, 20, 20, 100, 80) { Name = "Modal" };
        Button(modal, "Confirm");
        window.PushModalWindow(modal);
        scene.Layout();

        Assert.Contains("\"Confirm\"", scene.PointAt(60, 60), StringComparison.Ordinal);
    }

    [Fact]
    public void ARemovedElement_LeavesTheReadout()
    {
        var scene = new Scene();
        var desktop = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        var window = Window(desktop, "Window");
        Button(window, "Play");
        scene.Layout();
        Assert.Contains("\"Play\"", scene.PointAt(100, 100), StringComparison.Ordinal);

        desktop.Windows.Remove(window);

        Assert.Equal("No element under the pointer.", scene.PointAt(100, 100));
    }

    [Fact]
    public void TheReadoutIsMadeAtMostFourTimesASecond()
    {
        var scene = new Scene();
        var desktop = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        Button(Window(desktop, "Window"), "Play");
        scene.Layout();
        int readings = 0;
        var collect = scene.Inspector.CollectDesktops;
        scene.Inspector.CollectDesktops = desktops =>
        {
            readings++;
            collect(desktops);
        };

        scene.Read("ui.element");
        scene.Now = 0.2;
        scene.Read("ui.element");
        scene.Now = 0.3;
        scene.Read("ui.element");

        Assert.Equal(2, readings);
    }

    [Fact]
    public void TheFocus_IsTheElementThatHasTheKeyboard()
    {
        var scene = new Scene();
        var desktop = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        var window = Window(desktop, "Window");
        var box = new MGTextBox(window) { Name = "Nickname" };
        window.SetContent(box);
        scene.Layout();
        Assert.Equal("No element has the focus.", scene.Read("ui.focus"));

        Assert.True(desktop.MoveFocusNext());
        scene.Layout();
        scene.Now += 1.0;

        Assert.Contains("\"Nickname\"", scene.Read("ui.focus"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheMenuOfTheTools_IsNotInspected()
    {
        var scene = new Scene();
        var desktop = scene.AddDesktop(new Rectangle(0, 0, 400, 300));
        Button(Window(desktop, "Window"), "Play");
        scene.Layout();
        scene.Inspector.IsCoveredByMenu = point => point.X < 120;

        Assert.Equal("No element under the pointer.", scene.PointAt(100, 100));
        Assert.Contains("\"Play\"", scene.PointAt(150, 100), StringComparison.Ordinal);
    }

    [Fact]
    public void Inspecting_LeavesTheKeyboardAndTheMouseToTheGame()
    {
        var scene = new Scene();
        Assert.True(scene.Game.DebugTools.TryFind("ui.inspect", out var tool));

        scene.Game.DebugTools.TrySet(tool, DebugToolValue.Toggle(true));
        scene.Game.ReadDebugMenuInput(new KeyboardState(Keys.Space), default);
        scene.Game.UpdateDebugInputCapture();

        Assert.True(scene.Inspector.IsOn);
        Assert.Equal(DebugInputCapture.None, scene.Game.DebugInputCapture);
    }
}
