#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.ViewportHandles.Splines;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Splines;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of a <see cref="SplineComponent"/> (ADR-0395): the curve, the handle selected in the viewport, the channels,
/// the ranges and the markers. Each validated field is one history entry, made by the same session as a drag in the viewport.
/// The curve belongs to a shared asset, saved with the project: outside a world it is read-only.
/// </summary>
public sealed partial class SplineComponentEditor : TransformComponentEditor
{
    internal const string SplineCategory = "Spline";

    private readonly SplineHandleTarget _target;
    private ViewportHandleEditSession? _session;
    private string _actionError = string.Empty;

    // What the rows were built for. The rows name points, channels, ranges and markers by index.
    private Spline? _builtSpline;
    private ViewportHandleId? _builtHandle;
    private readonly List<string> _builtNames = [];
    private SplineInterpolation _builtInterpolation;
    private bool _builtClosed;
    private bool _builtEditable;
    private int _builtPointCount;
    private int _builtChannelCount;
    private int _builtRangeCount;

    public SplineComponentEditor(MGWindow window, SplineComponent component)
        : base(window, component)
    {
        _target = new SplineHandleTarget(component);
    }

    private SplineComponent SplineComponent => (SplineComponent)Component;

    private ViewportHandleId? SelectedHandle => ViewportHandleSelection.Current.GetHandle(Component);

    /// <summary>True when the rows no longer match the curve or the selected handle. Read every frame, allocates nothing.</summary>
    public override bool NeedsRebuild
    {
        get
        {
            Spline? spline = SplineComponent.Spline;
            if (!ReferenceEquals(spline, _builtSpline) || SelectedHandle != _builtHandle || CanEdit(out _) != _builtEditable)
            {
                return true;
            }

            return spline != null
                && (spline.PointCount != _builtPointCount || spline.Closed != _builtClosed || spline.Interpolation != _builtInterpolation
                    || spline.ChannelCount != _builtChannelCount || spline.RangeCount != _builtRangeCount
                    || spline.ChannelCount + spline.RangeCount + spline.MarkerCount != _builtNames.Count
                    || !HasBuiltNames(spline));
        }
    }

    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        NoteBuiltShape();
        AddGenericSection(builder, SplineComponent, SplineCategory, TransformExcludedPropertyNames);
        InspectorNodeBuilder category = builder.Category(SplineCategory);
        if (SplineComponent.Spline is not { } spline)
        {
            AddMessage(category, "The component has no spline: no handle is shown in the viewport.");
            return;
        }

        if (!CanEdit(out string reason))
        {
            AddMessage(category, reason);
        }

        AddSplineRows(category, spline);
        AddChannelSection(builder, spline);
        AddRangeSection(builder, spline);
        AddMarkerSection(builder, spline);
    }

    /// <summary>The number of components of the world that place this curve, this one included.</summary>
    internal int CountUses()
    {
        if (SplineComponent.Spline is not { } spline || Component.Owner?.World is not { } world)
        {
            return 0;
        }

        var seen = new HashSet<Entity>();
        var components = new List<EntityComponent>();
        int count = 0;
        foreach (Entity entity in world.Entities)
        {
            count += CountUses(entity, spline, components, seen);
        }

        return count;
    }

    /// <summary>Runs an action of the viewport on the selected handle. When it is refused, the reason is shown in the panel.</summary>
    internal bool RunAction(string actionId)
    {
        bool isDone = CanEdit(out string reason) && GetSession().ExecuteAction(_target, actionId, SelectedHandle, out reason);
        _actionError = isDone ? string.Empty : reason;
        return isDone;
    }

    private void AddSplineRows(InspectorNodeBuilder category, Spline spline)
    {
        int uses = CountUses();
        category.Property(
            "Uses",
            new InspectorProperty<string>(() => uses == 1 ? "1 component of this world" : $"{uses} components of this world"),
            "Used By",
            "A change of the spline shows in every component that uses it, in the other worlds too.");
        category.Property("Interpolation", CreateSplineProperty("Interpolation", curve => curve.Interpolation, SetInterpolation));
        category.Property("Points", new InspectorProperty<int>(() => SplineComponent.Spline?.PointCount ?? 0).WithErrorMessage(() => _actionError));
        category.Property("Closed", new InspectorProperty<bool>(() => SplineComponent.Spline?.Closed ?? false));

        string selected = _builtHandle is { } id ? _target.Describe(id) : "None";
        category.Property("Selected", new InspectorProperty<string>(() => selected), "Selected Handle");
        if (_builtHandle is { Kind: SplineHandleTarget.PointKind or SplineHandleTarget.TangentInKind or SplineHandleTarget.TangentOutKind } point)
        {
            AddPointRows(category, spline, point.Index);
        }

        if (Window != null && _builtEditable)
        {
            var buttons = new MGWrapPanel(Window, Orientation.Horizontal);
            foreach (ViewportHandleAction action in _target.Actions)
            {
                string actionId = action.Id;
                buttons.TryAddChild(CreateButton(action.Label, () => RunAction(actionId)));
            }

            category.CustomRow("Actions", buttons, spansRow: true);
        }
    }

    private void AddPointRows(InspectorNodeBuilder category, Spline spline, int index)
    {
        if ((uint)index >= (uint)spline.PointCount)
        {
            return;
        }

        category.Property("Position", CreateSplineProperty(
            $"Point {index} Position",
            curve => curve.GetPoint(index).Position,
            (curve, value) => curve.SetPointPosition(index, value)), "Point Position", "In the space of the component.");
        if (spline.Interpolation != SplineInterpolation.Bezier)
        {
            return;
        }

        // One side only: this is how two opposed tangents are separated.
        category.Property("TangentIn", CreateSplineProperty(
            $"Point {index} Tangent In",
            curve => curve.GetPoint(index).TangentIn,
            (curve, value) => curve.SetPoint(index, curve.GetPoint(index) with { TangentIn = value })), "Tangent In", "Offset from the point.");
        category.Property("TangentOut", CreateSplineProperty(
            $"Point {index} Tangent Out",
            curve => curve.GetPoint(index).TangentOut,
            (curve, value) => curve.SetPoint(index, curve.GetPoint(index) with { TangentOut = value })), "Tangent Out", "Offset from the point.");
    }

    // A Catmull-Rom curve without tangents would become straight lines: it receives the tangents that keep its shape, in the same
    // entry. A linear one keeps its shape with zero tangents.
    private static void SetInterpolation(Spline spline, SplineInterpolation interpolation)
    {
        if (interpolation == SplineInterpolation.Bezier && spline.Interpolation == SplineInterpolation.CatmullRom && !HasTangents(spline))
        {
            spline.ComputeSmoothTangents();
        }

        spline.Interpolation = interpolation;
    }

    private static bool HasTangents(Spline spline)
    {
        for (int index = 0; index < spline.PointCount; index++)
        {
            SplinePoint point = spline.GetPoint(index);
            if (point.TangentIn != Vector3.Zero || point.TangentOut != Vector3.Zero)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A value of the curve. A value the curve refuses leaves it as it was, and the row shows the error. Read-only when the curve
    /// cannot be edited here.
    /// </summary>
    private InspectorProperty<T> CreateSplineProperty<T>(string subject, Func<Spline, T> read, Action<Spline, T> write)
    {
        // The rows are replaced at the next update after an insertion or a deletion: until then, they show and write nothing.
        T Get() => SplineComponent.Spline is { } spline && !NeedsRebuild ? read(spline) : default!;
        if (!_builtEditable)
        {
            return new InspectorProperty<T>(Get);
        }

        string error = string.Empty;
        return new InspectorProperty<T>(Get, value =>
        {
            // A text typed and not validated is committed when the rows are replaced: it must not reach another point.
            if (NeedsRebuild)
            {
                return false;
            }

            if (EqualityComparer<T>.Default.Equals(Get(), value))
            {
                error = string.Empty;
                return true;
            }

            TryEdit(subject, spline => write(spline, value), out error);
            return error.Length == 0;
        }).WithErrorMessage(() => error);
    }

    /// <summary>Changes the curve as one history entry. Returns true when it changed; <paramref name="error"/> tells why it was refused.</summary>
    private bool TryEdit(string subject, Action<Spline> change, out string error)
    {
        if (!CanEdit(out error))
        {
            return false;
        }

        Spline spline = SplineComponent.Spline;
        return GetSession().ApplyChange(_target, BuildComponentCommandDescription(subject), () => change(spline), out error);
    }

    /// <summary>Runs the change of a button as one history entry. When it is refused, the reason is shown in the panel.</summary>
    private bool RunEdit(string subject, Action<Spline> change)
    {
        bool isDone = TryEdit(subject, change, out string error);
        _actionError = error;
        return isDone;
    }

    private bool CanEdit(out string reason)
    {
        if (HistoryContext is { IsEmpty: false, Kind: not EditorHistoryContextKind.World })
        {
            reason = "Edit this spline from a world: this document does not save it.";
            return false;
        }

        return _target.CanEdit(out reason);
    }

    // Created on the first edit: the history context is given after the constructor.
    private ViewportHandleEditSession GetSession()
        => _session ??= new ViewportHandleEditSession(
            EditorHistoryService.Current, HistoryContext, PendingSharedAssetEdits.Current, ViewportHandleSelection.Current);

    private void NoteBuiltShape()
    {
        Spline? spline = SplineComponent.Spline;
        _builtSpline = spline;
        _builtHandle = SelectedHandle;
        _builtEditable = CanEdit(out _);
        _builtNames.Clear();
        if (spline == null)
        {
            return;
        }

        _builtInterpolation = spline.Interpolation;
        _builtClosed = spline.Closed;
        _builtPointCount = spline.PointCount;
        _builtChannelCount = spline.ChannelCount;
        _builtRangeCount = spline.RangeCount;
        for (int index = 0; index < spline.ChannelCount + spline.RangeCount + spline.MarkerCount; index++)
        {
            _builtNames.Add(GetName(spline, index));
        }
    }

    private bool HasBuiltNames(Spline spline)
    {
        for (int index = 0; index < _builtNames.Count; index++)
        {
            if (!string.Equals(_builtNames[index], GetName(spline, index), StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    // The names of the channels, then of the ranges, then of the markers.
    private static string GetName(Spline spline, int index)
    {
        if (index < spline.ChannelCount)
        {
            return spline.GetChannel(index).Name;
        }

        index -= spline.ChannelCount;
        return index < spline.RangeCount ? spline.GetRange(index).Name : spline.GetMarker(index - spline.RangeCount).Name;
    }

    private static int CountUses(Entity entity, Spline spline, List<EntityComponent> components, HashSet<Entity> seen)
    {
        if (!seen.Add(entity))
        {
            return 0;
        }

        // Emptied for each entity: the collector searches the list for every component it adds.
        components.Clear();
        EditorHandleOverlayCollector.AddComponents(entity, components);
        int count = 0;
        foreach (EntityComponent component in components)
        {
            if (component is SplineComponent splineComponent && ReferenceEquals(splineComponent.Spline, spline))
            {
                count++;
            }
        }

        foreach (Entity child in entity.Children)
        {
            count += CountUses(child, spline, components, seen);
        }

        return count;
    }

    // Without a window (the tests), there is no element to show.
    private void AddMessage(InspectorNodeBuilder category, string text)
    {
        if (Window != null)
        {
            category.CustomRow("Message", CreateMessage(text), spansRow: true);
        }
        else
        {
            category.Header("Message", text);
        }
    }

    private void AddButtonRow(InspectorNodeBuilder parent, string name, string label, Action onClick)
    {
        if (Window != null && _builtEditable)
        {
            parent.CustomRow(name, CreateButton(label, onClick), spansRow: true);
        }
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(Window, _ => onClick());
        button.SetContent(new MGTextBlock(Window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }
}
