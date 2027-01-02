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
    /// <summary>A row of a node: one that can be selected, or the heading of a section or of a group of rows.</summary>
    internal enum RowKind
    {
        Item,
        Section,
        Group,
    }

    internal sealed record Row(Guid Id, string Label)
    {
        public RowKind Kind { get; init; }

        /// <summary>A few words drawn at the right of the row.</summary>
        public string? Summary { get; init; }

        /// <summary>The state of the checkbox of the row, or null for a row without one.</summary>
        public bool? Checked { get; init; }

        /// <summary>A bullet in place of the checkbox: a row that is always there.</summary>
        public bool IsFixed { get; init; }

        public Action? Toggle { get; init; }

        /// <summary>Opens what the Add button of a section offers, at the screen position given.</summary>
        public Action<Point>? Add { get; init; }
    }

    internal sealed record Node(Guid Id, string Label, Row[] Rows);

    private const float RootWidth = 210;
    private const float NodeWidth = 328;
    private const float NodeLeft = 32;
    private const float HeaderHeight = 28;
    private const float RowHeight = 23;
    private const float NodeGap = 14;
    private const float SectionHeight = 26;
    private const float GroupHeight = 19;
    private const float CheckboxSize = 11;
    private const float CheckboxLeft = 10;
    private const float MarkedLabelLeft = 30;
    private const float AddPadding = 8;
    private const string AddText = "+ Add Module";
    private const float FramePadding = 12;

    private readonly EffectDocumentSelection _selection;
    private readonly Action<Point> _releasePreviewInput;
    private readonly struct LabelBounds
    {
        public Guid Id { get; init; }
        public string Label { get; init; }
        public RectangleF Bounds { get; init; }
        public bool IsHeader { get; init; }
        public RowKind Kind { get; init; }
        public float LabelLeft { get; init; }
        public string? Summary { get; init; }
        public float SummaryLeft { get; init; }
        public bool? Checked { get; init; }
        public bool IsFixed { get; init; }
        public Action? Toggle { get; init; }
        public Action<Point>? Add { get; init; }

        public RectangleF CheckboxBounds => new(Bounds.X + CheckboxLeft, Bounds.Y + (Bounds.Height - CheckboxSize) / 2, CheckboxSize, CheckboxSize);

        public float AddWidth { get; init; }
        public RectangleF AddBounds => new(Bounds.Right - AddWidth - 4, Bounds.Y + 3, AddWidth, Bounds.Height - 6);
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
        AddHeader(rootId, rootLabel, 0, 0, RootWidth);

        float y = HeaderHeight + NodeGap;
        for (int i = 0; i < nodes.Length; i++)
        {
            var node = nodes[i];
            AddHeader(node.Id, node.Label, NodeLeft, y, NodeWidth);
            y += HeaderHeight;
            for (int row = 0; row < node.Rows.Length; row++)
            {
                var entry = node.Rows[row];
                float height = entry.Kind == RowKind.Section ? SectionHeight : entry.Kind == RowKind.Group ? GroupHeight : RowHeight;
                AddRow(entry, y, height);
                y += height;
            }

            y += NodeGap;
        }

        _extent = nodes.Length == 0 ? new Vector2(RootWidth, HeaderHeight) : new Vector2(NodeLeft + NodeWidth, y - NodeGap);
        _labels = labels.ToArray();
        ApplyPendingFrame();

        void AddHeader(Guid id, string label, float x, float top, float width)
            => labels.Add(new LabelBounds
            {
                Id = id,
                Label = Fit(label, width - 18),
                Bounds = new RectangleF(x, top, width, HeaderHeight),
                IsHeader = true,
                LabelLeft = 9,
            });

        void AddRow(Row entry, float top, float height)
        {
            float left = entry.Checked != null || entry.IsFixed ? MarkedLabelLeft : 9;
            float addWidth = entry.Add != null && font.IsAvailable ? textEngine.MeasureText(font, AddText).X + 2 * AddPadding : 0;
            float right = entry.Add != null ? addWidth + 12 : 9;
            string? summary = entry.Summary == null ? null : Fit(entry.Summary, NodeWidth / 2);
            float summaryWidth = summary == null || !font.IsAvailable ? 0 : textEngine.MeasureText(font, summary).X;
            labels.Add(new LabelBounds
            {
                Id = entry.Id,
                AddWidth = addWidth,
                Label = Fit(entry.Label, NodeWidth - left - right - (summary == null ? 0 : summaryWidth + 10)),
                Bounds = new RectangleF(NodeLeft, top, NodeWidth, height),
                Kind = entry.Kind,
                LabelLeft = left,
                Summary = summary,
                SummaryLeft = NodeWidth - 9 - summaryWidth,
                Checked = entry.Checked,
                IsFixed = entry.IsFixed,
                Toggle = entry.Toggle,
                Add = entry.Add,
            });
        }

        string Fit(string label, float width)
        {
            label = label.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            if (font.IsAvailable && textEngine.MeasureText(font, label).X > width)
            {
                const string suffix = "...";
                float available = width - textEngine.MeasureText(font, suffix).X;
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

            return label;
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

        int index = IndexAt(ToGraph(layoutPosition));
        return index < 0 ? Guid.Empty : _labels[index].Id;
    }

    /// <summary>Runs the checkbox or the Add button under a position; false when there is neither.</summary>
    internal bool TryRunControl(Point layoutPosition, Point screenPosition)
    {
        if (!ActualLayoutBounds.Contains(layoutPosition))
        {
            return false;
        }

        Vector2 graphPosition = ToGraph(layoutPosition);
        int index = IndexAt(graphPosition);
        if (index < 0)
        {
            return false;
        }

        var label = _labels[index];
        if (label.Toggle != null && label.CheckboxBounds.Contains(graphPosition))
        {
            label.Toggle();
            return true;
        }

        if (label.Add != null && label.AddBounds.Contains(graphPosition))
        {
            label.Add(screenPosition);
            return true;
        }

        return false;
    }

    private Vector2 ToGraph(Point layoutPosition) => (layoutPosition.ToVector2() - LayoutBounds.Location.ToVector2() - _offset) / _zoom;

    private int IndexAt(Vector2 graphPosition)
    {
        for (int i = 0; i < _labels.Length; i++)
        {
            if (_labels[i].Bounds.Contains(graphPosition))
            {
                return i;
            }
        }

        return -1;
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

            bool isSelected = label.Kind == RowKind.Item && _selection.IsSelectedOrAncestor(label.Id);
            Color fill = isSelected
                ? EditorThemePalette.AccentSelection
                : label.IsHeader || label.Kind == RowKind.Section ? EditorThemePalette.PanelBorder : EditorThemePalette.ToolbarBackground;
            args.Context.FillRectangle(origin, new RectangleF(start.X, start.Y, width, height), fill * args.Opacity);
            args.Context.StrokeLineSegment(origin, start, start + new Vector2(width, 0), border, 1);
            if (isSelected && !label.IsHeader && label.Id == _selection.SelectedId)
            {
                args.Context.StrokeRectangle(origin, new RectangleF(start.X, start.Y, width, height),
                    EditorThemePalette.InlineRenameBorder * args.Opacity, new Thickness(1));
            }

            if (label.Checked is { } isChecked)
            {
                var box = label.CheckboxBounds;
                Vector2 corner = ToLayout(new Vector2(box.X, box.Y));
                var bounds = new RectangleF(corner.X, corner.Y, box.Width * _zoom, box.Height * _zoom);
                args.Context.StrokeRectangle(origin, bounds, Color.White * (0.8f * args.Opacity), new Thickness(1));
                if (isChecked)
                {
                    float inset = 3 * _zoom;
                    args.Context.FillRectangle(origin, new RectangleF(bounds.X + inset, bounds.Y + inset, bounds.Width - 2 * inset, bounds.Height - 2 * inset),
                        Color.White * args.Opacity);
                }
            }
            else if (label.IsFixed)
            {
                Vector2 dot = ToLayout(new Vector2(label.Bounds.X + CheckboxLeft + 3, label.Bounds.Y + label.Bounds.Height / 2 - 2));
                args.Context.FillRectangle(origin, new RectangleF(dot.X, dot.Y, 5 * _zoom, 5 * _zoom), Color.White * (0.6f * args.Opacity));
            }

            if (label.Add != null)
            {
                var add = label.AddBounds;
                Vector2 corner = ToLayout(new Vector2(add.X, add.Y));
                args.Context.StrokeRectangle(origin, new RectangleF(corner.X, corner.Y, add.Width * _zoom, add.Height * _zoom),
                    Color.White * (0.5f * args.Opacity), new Thickness(1));
            }

            if (_font is { IsAvailable: true } font && _zoom >= 0.3f)
            {
                float scale = font.ExactScale * _zoom;
                var textOrigin = origin + start + new Vector2(0, (height - font.LineHeight * _zoom) / 2) + font.DrawOrigin * scale;
                float opacity = args.Opacity * (label.Checked == false ? 0.5f : label.Kind == RowKind.Group ? 0.7f : 1f);
                args.DT.DrawTextViaEngine(font, label.Label, textOrigin + new Vector2(label.LabelLeft * _zoom, 0), Color.White * opacity, font.DrawOrigin, scale);
                if (label.Summary != null)
                {
                    args.DT.DrawTextViaEngine(font, label.Summary, textOrigin + new Vector2(label.SummaryLeft * _zoom, 0),
                        Color.White * (0.6f * args.Opacity), font.DrawOrigin, scale);
                }

                if (label.Add != null)
                {
                    args.DT.DrawTextViaEngine(font, AddText, textOrigin + new Vector2((label.AddBounds.X - label.Bounds.X + AddPadding) * _zoom, 0),
                        Color.White * args.Opacity, font.DrawOrigin, scale);
                }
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
        if (!TryRunControl(layoutPosition, e.Position))
        {
            _selection.Select(HitTest(layoutPosition));
        }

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
