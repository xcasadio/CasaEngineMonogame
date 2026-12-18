#nullable enable

using System;
using System.Collections.Generic;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Styling;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Input.Mouse;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

internal sealed class SystemOverviewCanvas : MGElement
{
    internal sealed record Row(Guid Id, string Label);
    internal sealed record Node(Guid Id, string Label, Row[] Rows);

    private const float RootWidth = 210;
    private const float NodeWidth = 328;
    private const float NodeLeft = 32;
    private const float HeaderHeight = 28;
    private const float RowHeight = 23;
    private const float NodeGap = 14;
    private const float FramePadding = 12;

    private readonly EffectDocumentSelection _selection;
    private readonly Action<Point> _releasePreviewInput;
    private readonly struct LabelBounds(Guid id, string label, RectangleF bounds, bool isHeader)
    {
        public readonly Guid Id = id;
        public readonly string Label = label;
        public readonly RectangleF Bounds = bounds;
        public readonly bool IsHeader = isHeader;
    }

    private Node[] _nodes = [];
    private LabelBounds[] _labels = [];
    private ResolvedFont? _font;
    private Vector2 _extent;
    private Vector2 _offset;
    private float _zoom = 1;
    private bool _framePending = true;
    private bool _panning;
    private Vector2 _panStart;

    public SystemOverviewCanvas(MGWindow window, EffectDocumentSelection selection, Action<Point> releasePreviewInput)
        : base(window, MGElementType.Misc)
    {
        _selection = selection;
        _releasePreviewInput = releasePreviewInput;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        ClipToBounds = true;
        IsFocusable = true;
        MouseHandler.LMBPressedInside += OnSelect;
        MouseHandler.MMBPressedInside += OnPanPressed;
        MouseHandler.DragStart += OnDragStart;
        MouseHandler.Dragged += OnDragged;
        MouseHandler.DragEnd += OnDragEnd;
        MouseHandler.Scrolled += OnZoom;
        KeyboardHandler.Pressed += OnKeyPressed;
        OnLayoutUpdated += (_, _) => ApplyPendingFrame();
    }

    internal IReadOnlyList<Node> Nodes => _nodes;

    internal MGElement CreateWorkspace(MGElement previewContent)
    {
        var window = SelfOrParentWindow;
        var overview = new MGDockPanel(window);
        var toolbar = new MGDockPanel(window) { Margin = new Thickness(4) };
        var frame = new MGButton(window, _ => FrameComposition()) { PreferredWidth = 56 };
        frame.SetContent(new MGTextBlock(window, "Frame")
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        toolbar.TryAddChild(frame, Dock.Right);
        toolbar.TryAddChild(new MGTextBlock(window, "[b]System Overview[/b]") { VerticalAlignment = VerticalAlignment.Center }, Dock.Left);
        overview.TryAddChild(toolbar, Dock.Top);
        overview.TryAddChild(new MGTextBlock(window, "Middle drag to pan; wheel to zoom; F to frame.")
        {
            WrapText = true,
            Margin = new Thickness(6, 0, 6, 4),
            Opacity = 0.8f,
        }, Dock.Top);
        overview.TryAddChild(this, Dock.Top);

        var preview = new MGDockPanel(window);
        preview.TryAddChild(new MGTextBlock(window, "[b]Preview[/b]") { Margin = new Thickness(8, 6, 4, 3) }, Dock.Top);
        preview.TryAddChild(previewContent, Dock.Top);

        var splitter = new MGGridSplitter(window);
        var workspace = new MGGrid(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        workspace.AddRow(GridLength.CreateWeightedLength(1));
        workspace.AddColumn(GridLength.CreateWeightedLength(1));
        workspace.AddColumn(GridLength.CreatePixelLength(splitter.Size));
        workspace.AddColumn(GridLength.CreateWeightedLength(1.25));
        workspace.TryAddChild(0, 0, overview);
        workspace.TryAddChild(0, 1, splitter);
        workspace.TryAddChild(0, 2, preview);
        return workspace;
    }

    internal void SetComposition(Guid rootId, string rootLabel, Node[] nodes)
    {
        _nodes = nodes;
        var textEngine = GetTextEngine();
        var font = textEngine.ResolveFont(new FontSpec(SelfOrParentWindow.Desktop.DefaultFontFamily, 13, CustomFontStyles.Normal));
        _font = font;
        var labels = new List<LabelBounds>();
        AddLabel(rootId, rootLabel, 0, 0, RootWidth, HeaderHeight, isHeader: true);

        float y = HeaderHeight + NodeGap;
        for (int i = 0; i < nodes.Length; i++)
        {
            var node = nodes[i];
            AddLabel(node.Id, node.Label, NodeLeft, y, NodeWidth, HeaderHeight, isHeader: true);
            y += HeaderHeight;
            for (int row = 0; row < node.Rows.Length; row++)
            {
                var entry = node.Rows[row];
                AddLabel(entry.Id, entry.Label, NodeLeft, y, NodeWidth, RowHeight, isHeader: false);
                y += RowHeight;
            }

            y += NodeGap;
        }

        _extent = nodes.Length == 0 ? new Vector2(RootWidth, HeaderHeight) : new Vector2(NodeLeft + NodeWidth, y - NodeGap);
        _labels = labels.ToArray();
        ApplyPendingFrame();

        void AddLabel(Guid id, string label, float x, float top, float width, float height, bool isHeader)
        {
            label = label.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            if (font.IsAvailable && textEngine.MeasureText(font, label).X > width - 18)
            {
                const string suffix = "...";
                float available = width - 18 - textEngine.MeasureText(font, suffix).X;
                int length = 0;
                int end = label.Length;
                while (length < end)
                {
                    int mid = (length + end + 1) / 2;
                    if (textEngine.MeasureText(font, label.AsSpan(0, mid)).X <= available)
                    {
                        length = mid;
                    }
                    else
                    {
                        end = mid - 1;
                    }
                }

                if (length > 0 && char.IsHighSurrogate(label[length - 1]))
                {
                    length--;
                }

                label = label[..length] + suffix;
            }

            labels.Add(new LabelBounds(id, label, new RectangleF(x, top, width, height), isHeader));
        }
    }

    internal void FrameComposition()
    {
        _framePending = true;
        ApplyPendingFrame();
    }

    private void ApplyPendingFrame()
    {
        if (!_framePending || LayoutBounds.Width <= 0 || LayoutBounds.Height <= 0 || _labels.Length == 0)
        {
            return;
        }

        var size = new Vector2(LayoutBounds.Width, LayoutBounds.Height);
        var available = Vector2.Max(Vector2.One, size - new Vector2(FramePadding * 2));
        _zoom = Math.Min(1, Math.Min(available.X / _extent.X, available.Y / _extent.Y));
        _offset = (size - _extent * _zoom) / 2;
        _framePending = false;
    }

    internal Guid HitTest(Point layoutPosition)
    {
        if (!ActualLayoutBounds.Contains(layoutPosition))
        {
            return Guid.Empty;
        }

        Vector2 graphPosition = (layoutPosition.ToVector2() - LayoutBounds.Location.ToVector2() - _offset) / _zoom;
        for (int i = 0; i < _labels.Length; i++)
        {
            if (_labels[i].Bounds.Contains(graphPosition))
            {
                return _labels[i].Id;
            }
        }

        return Guid.Empty;
    }

    public override Thickness MeasureSelfOverride(Size availableSize, out Thickness sharedSize)
    {
        sharedSize = new Thickness(0);
        return new Thickness(availableSize.Width, availableSize.Height, 0, 0);
    }

    public override void DrawSelf(ElementDrawArgs args, Rectangle layoutBounds)
    {
        var origin = args.Offset.ToVector2();
        var graphOrigin = layoutBounds.Location.ToVector2() + _offset;
        var border = EditorThemePalette.PreviewSurfaceBorder * args.Opacity;
        args.Context.FillRectangle(origin, new RectangleF(layoutBounds.X, layoutBounds.Y, layoutBounds.Width, layoutBounds.Height),
            EditorThemePalette.PreviewSurfaceBackground * args.Opacity);

        if (_nodes.Length > 0)
        {
            const float headerMiddle = HeaderHeight / 2;
            const float branchX = NodeLeft / 2;
            float lastY = HeaderHeight;
            for (int i = 1; i < _labels.Length; i++)
            {
                if (_labels[i].IsHeader)
                {
                    lastY = _labels[i].Bounds.Top + headerMiddle;
                    args.Context.StrokeLineSegment(origin, ToLayout(new Vector2(branchX, lastY)),
                        ToLayout(new Vector2(NodeLeft, lastY)), border, 1);
                }
            }

            args.Context.StrokeLineSegment(origin, ToLayout(new Vector2(branchX, HeaderHeight)),
                ToLayout(new Vector2(branchX, lastY)), border, 1);
        }

        for (int i = 0; i < _labels.Length; i++)
        {
            ref readonly var label = ref _labels[i];
            Vector2 start = ToLayout(new Vector2(label.Bounds.X, label.Bounds.Y));
            float width = label.Bounds.Width * _zoom;
            float height = label.Bounds.Height * _zoom;
            if (start.X >= layoutBounds.Right || start.X + width <= layoutBounds.Left
                || start.Y >= layoutBounds.Bottom || start.Y + height <= layoutBounds.Top)
            {
                continue;
            }

            Color fill = _selection.IsSelectedOrAncestor(label.Id)
                ? EditorThemePalette.AccentSelection
                : label.IsHeader ? EditorThemePalette.PanelBorder : EditorThemePalette.ToolbarBackground;
            args.Context.FillRectangle(origin, new RectangleF(start.X, start.Y, width, height), fill * args.Opacity);
            args.Context.StrokeLineSegment(origin, start, start + new Vector2(width, 0), border, 1);
            if (_font is { IsAvailable: true } font && _zoom >= 0.3f)
            {
                float scale = font.ExactScale * _zoom;
                var textPosition = origin + start + new Vector2(9 * _zoom, (height - font.LineHeight * _zoom) / 2)
                    + font.DrawOrigin * scale;
                args.DT.DrawTextViaEngine(font, label.Label, textPosition, Color.White * args.Opacity, font.DrawOrigin, scale);
            }
        }

        if (ReferenceEquals(SelfOrParentWindow.Desktop.FocusedKeyboardHandler, this))
        {
            args.Context.StrokeRectangle(origin, new RectangleF(layoutBounds.X, layoutBounds.Y, layoutBounds.Width, layoutBounds.Height),
                EditorThemePalette.InlineRenameBorder * args.Opacity, new Thickness(1));
        }

        Vector2 ToLayout(Vector2 position) => graphOrigin + position * _zoom;
    }

    private Point ToLayout(Point screen) => ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, screen);

    private void FocusFromPointer(Point screen)
    {
        _releasePreviewInput(screen);
        Focus(KeyboardFocusSource.Pointer);
    }

    private void OnSelect(object? sender, BaseMousePressedEventArgs e)
    {
        Point layoutPosition = ToLayout(e.Position);
        if (!ActualLayoutBounds.Contains(layoutPosition))
        {
            return;
        }

        FocusFromPointer(e.Position);
        _selection.Select(HitTest(layoutPosition));
        e.SetHandledBy(this, false);
    }

    private void OnPanPressed(object? sender, BaseMousePressedEventArgs e)
    {
        if (ActualLayoutBounds.Contains(ToLayout(e.Position)))
        {
            FocusFromPointer(e.Position);
            e.SetHandledBy(this, false);
        }
    }

    private void OnDragStart(object? sender, BaseMouseDragStartEventArgs e)
    {
        if (e.IsMMB && ActualLayoutBounds.Contains(ToLayout(e.Position)))
        {
            _panStart = _offset;
            _panning = true;
            e.SetHandledBy(this, false);
        }
    }

    private void OnDragged(object? sender, BaseMouseDraggedEventArgs e)
    {
        if (e.IsMMB && _panning)
        {
            _offset = _panStart + (ToLayout(e.Position) - ToLayout(e.DragStartArgs.Position)).ToVector2();
        }
    }

    private void OnDragEnd(object? sender, BaseMouseDragEndEventArgs e)
    {
        if (e.IsMMB && _panning)
        {
            _panning = false;
        }
    }

    private void OnZoom(object? sender, BaseMouseScrolledEventArgs e)
    {
        Point position = ToLayout(e.Position);
        if (e.ScrollWheelDelta == 0 || !ActualLayoutBounds.Contains(position))
        {
            return;
        }

        FocusFromPointer(e.Position);
        var anchor = (position - LayoutBounds.Location).ToVector2();
        float zoom = Math.Clamp(_zoom * MathF.Pow(1.15f, e.ScrollWheelDelta / 120f), Math.Min(_zoom, 0.18f), 3f);
        _offset = anchor - (anchor - _offset) * (zoom / _zoom);
        _zoom = zoom;
        e.SetHandledBy(this, false);
    }

    private void OnKeyPressed(object? sender, BaseKeyPressedEventArgs e)
    {
        if (!e.IsHandled && e.Key == Keys.F && !KeyboardHandler.Tracker.IsControlDown
            && !KeyboardHandler.Tracker.IsAltDown && !KeyboardHandler.Tracker.IsShiftDown)
        {
            FrameComposition();
            e.SetHandledBy(this, false);
        }
    }
}
