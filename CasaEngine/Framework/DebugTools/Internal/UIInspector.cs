using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI;
using MGUI.Core.Tooling;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>A desktop of the game: where it is shown in the window, and the size of its own surface.</summary>
internal readonly record struct InspectedDesktop(MGDesktop Desktop, Rectangle ScreenBounds, Point LocalSize);

/// <summary>
/// Reads the interface of a running game: the element under the mouse
/// and the one that has the keyboard focus, in the desktops of the views and of the window. The desktop of the in-game menu is
/// none of them.
/// </summary>
internal sealed class UIInspector : IDisposable
{
    // A readout is read every frame by a panel: the text is made at most four times a second.
    private const double RefreshSeconds = 0.25;
    private const int FrameThickness = 2;

    private readonly CasaEngineGame _game;
    private readonly List<InspectedDesktop> _desktops = new(4);
    private CachedText _element;
    private CachedText _focus;
    private SpriteBatch _spriteBatch;
    private Texture2D _pixel;
    private bool _isFrameKept;
    private bool _hasKeptFrame;
    private Rectangle _keptFrame;
    private Point _keptPointer;
    private double _keptAt;

    public UIInspector(CasaEngineGame game)
    {
        _game = game;
        CollectDesktops = CollectGameDesktops;
        Seconds = () => game.RealTotalTime.TotalSeconds;
    }

    public bool IsOn { get; set; }

    /// <summary>The mouse in window pixels, at the last reading of the devices.</summary>
    public Point Pointer { get; set; }

    /// <summary>Adds the desktops of the game, the one drawn over the others first. A test gives its own.</summary>
    internal Action<List<InspectedDesktop>> CollectDesktops { get; set; }

    internal Func<double> Seconds { get; set; }

    /// <summary>True when the in-game menu covers a point of the window.</summary>
    internal Func<Point, bool> IsCoveredByMenu { get; set; }

    public string ElementText() => _element.Read(Seconds(), this, static inspector => inspector.DescribeElement());

    public string FocusText() => _focus.Read(Seconds(), this, static inspector => inspector.DescribeFocus());

    /// <summary>The topmost element of the game under the mouse, or null.</summary>
    public MGElement FindElement() => Find(out _);

    /// <summary>The area of the element under the mouse, in window pixels.</summary>
    public bool TryGetFrame(out Rectangle frame)
    {
        var element = Find(out var target);
        if (element == null || target.LocalSize.X <= 0 || target.LocalSize.Y <= 0)
        {
            frame = Rectangle.Empty;
            return false;
        }

        var local = element.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, element.LayoutBounds);
        float scaleX = (float)target.ScreenBounds.Width / target.LocalSize.X;
        float scaleY = (float)target.ScreenBounds.Height / target.LocalSize.Y;
        frame = new Rectangle(
            target.ScreenBounds.X + (int)(local.X * scaleX), target.ScreenBounds.Y + (int)(local.Y * scaleY),
            (int)(local.Width * scaleX), (int)(local.Height * scaleY));
        return true;
    }

    /// <summary>
    /// <see cref="TryGetFrame"/>, looked for again only when the mouse moved or a quarter of a second went by: the search
    /// walks the tree of the interface and allocates.
    /// </summary>
    internal bool TryGetKeptFrame(out Rectangle frame)
    {
        double now = Seconds();
        if (!_isFrameKept || Pointer != _keptPointer || now - _keptAt >= RefreshSeconds || now < _keptAt)
        {
            _isFrameKept = true;
            _keptPointer = Pointer;
            _keptAt = now;
            _hasKeptFrame = TryGetFrame(out _keptFrame);
        }

        frame = _keptFrame;
        return _hasKeptFrame;
    }

    /// <summary>Frames the element under the mouse, over the whole window, while the tool is on.</summary>
    public void Draw()
    {
        if (!IsOn || !TryGetKeptFrame(out var frame))
        {
            return;
        }

        var device = _game.GraphicsDevice;
        if (_spriteBatch == null)
        {
            _spriteBatch = new SpriteBatch(device);
            _pixel = new Texture2D(device, 1, 1);
            _pixel.SetData(new[] { Color.White });
        }

        using var guard = new GraphicsStateGuard(device);
        device.Viewport = new Viewport(0, 0, device.PresentationParameters.BackBufferWidth, device.PresentationParameters.BackBufferHeight);
        _spriteBatch.Begin();
        _spriteBatch.Draw(_pixel, new Rectangle(frame.X, frame.Y, frame.Width, FrameThickness), Color.Magenta);
        _spriteBatch.Draw(_pixel, new Rectangle(frame.X, frame.Bottom - FrameThickness, frame.Width, FrameThickness), Color.Magenta);
        _spriteBatch.Draw(_pixel, new Rectangle(frame.X, frame.Y, FrameThickness, frame.Height), Color.Magenta);
        _spriteBatch.Draw(_pixel, new Rectangle(frame.Right - FrameThickness, frame.Y, FrameThickness, frame.Height), Color.Magenta);
        _spriteBatch.End();
    }

    public void Dispose()
    {
        _spriteBatch?.Dispose();
        _pixel?.Dispose();
        _spriteBatch = null;
        _pixel = null;
    }

    private string DescribeElement()
    {
        var element = FindElement();
        if (element == null)
        {
            return "No element under the pointer.";
        }

        // A window with a modal window hands the mouse to it alone.
        var blocked = element.SelfOrParentWindow?.HasModalWindow == true ? "Behind a modal window: it gets no mouse.\n" : string.Empty;
        return Describe(element) + "\n" + blocked
            + UIToolingService.RenderElementDebugView(UIToolingService.CaptureElementDebugView(element));
    }

    private string DescribeFocus()
    {
        CollectAll();
        for (int i = 0; i < _desktops.Count; i++)
        {
            if (_desktops[i].Desktop.FocusedKeyboardHandler is MGElement element)
            {
                return Describe(element);
            }
        }

        return "No element has the focus.";
    }

    private static string Describe(MGElement element)
    {
        var bounds = element.LayoutBounds;
        return $"{element.ElementType} \"{element.Name}\" at {bounds.X}, {bounds.Y}, {bounds.Width} x {bounds.Height}";
    }

    private void CollectAll()
    {
        _desktops.Clear();
        CollectDesktops(_desktops);
    }

    private MGElement Find(out InspectedDesktop found)
    {
        found = default;
        var pointer = Pointer;
        if (IsCoveredByMenu?.Invoke(pointer) == true)
        {
            return null;
        }

        CollectAll();
        for (int i = 0; i < _desktops.Count; i++)
        {
            var target = _desktops[i];
            var bounds = target.ScreenBounds;
            if (!bounds.Contains(pointer))
            {
                continue;
            }

            var local = new Point(
                (pointer.X - bounds.X) * target.LocalSize.X / bounds.Width,
                (pointer.Y - bounds.Y) * target.LocalSize.Y / bounds.Height);
            if (Find(target.Desktop, local) is { } element)
            {
                found = target;
                return element;
            }
        }

        return null;
    }

    // What is drawn at the point, searched from the front: the context menu, the topmost windows, then the others, last first;
    // in a window its modal window, its nested windows, then its content. A window behind a modal one is found, though it gets
    // no mouse: the description says so.
    private static MGElement Find(MGDesktop desktop, Point point)
    {
        if (desktop.ActiveContextMenu is { } menu && Find(menu, point) is { } menuElement)
        {
            return menuElement;
        }

        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = desktop.Windows.Count - 1; i >= 0; i--)
            {
                var window = desktop.Windows[i];
                if (window.IsTopmost == (pass == 0) && Find(window, point) is { } element)
                {
                    return element;
                }
            }
        }

        return null;
    }

    private static MGElement Find(MGWindow window, Point point)
    {
        if (window.Visibility != Visibility.Visible)
        {
            return null;
        }

        if (window.ModalWindow is { } modal && Find(modal, point) is { } modalElement)
        {
            return modalElement;
        }

        var nested = window.NestedWindows;
        for (int i = nested.Count - 1; i >= 0; i--)
        {
            if (Find(nested[i], point) is { } element)
            {
                return element;
            }
        }

        return Owner(UIToolingService.HitTest(window, point));
    }

    // A control is made of parts of its own (the border of a button): the user points at the control.
    private static MGElement Owner(MGElement element)
    {
        while (element is { IsComponent: true } && string.IsNullOrEmpty(element.Name))
        {
            element = element.ComponentParent;
        }

        return element;
    }

    private void CollectGameDesktops(List<InspectedDesktop> desktops)
    {
        // The interface of the window is drawn over the views.
        if (_game.WindowUI is UIRoot windowRoot)
        {
            var area = _game.WindowUIArea;
            desktops.Add(new InspectedDesktop(windowRoot.Desktop, area, area.Size));
        }

        var views = _game.GameManager?.GameViews;
        for (int i = (views?.Count ?? 0) - 1; i >= 0; i--)
        {
            var view = views[i];
            if (!view.Enabled || !view.IsVisible || view.UIView is not UIRoot root)
            {
                continue;
            }

            var bounds = InputRouter.GetScreenBounds(view);
            var end = InputRouter.CreateLocalMouseState(
                new MouseState(bounds.Right, bounds.Bottom, 0, default, default, default, default, default), view, bounds);
            desktops.Add(new InspectedDesktop(root.Desktop, bounds, new Point(end.X, end.Y)));
        }
    }

    /// <summary>A text made again only when it is read a while after it was last made.</summary>
    private struct CachedText
    {
        private string _text;
        private double _madeAt;

        public string Read(double now, UIInspector inspector, Func<UIInspector, string> make)
        {
            if (_text == null || now - _madeAt >= RefreshSeconds || now < _madeAt)
            {
                _text = make(inspector);
                _madeAt = now;
            }

            return _text;
        }
    }
}
