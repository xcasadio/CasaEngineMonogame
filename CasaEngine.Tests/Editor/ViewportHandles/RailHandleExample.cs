#nullable enable
using System.ComponentModel;
using CasaEngine.Core.Serialization;
using CasaEngine.Editor.Extensibility;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Tests.Editor.ViewportHandles.Example;

// The example of docs/architecture/viewport-component-handles.md: RailHandleExampleTests compares the two texts.
// <example>
/// <summary>A rail between two points, in the space of the component. Belongs to the runtime module.</summary>
[DisplayName("Rail")]
public class RailComponent : SceneComponent
{
    private Vector3 _start;
    private Vector3 _end = Vector3.UnitX * 10f;

    public RailComponent()
    {
    }

    protected RailComponent(RailComponent other)
        : base(other)
    {
        _start = other._start;
        _end = other._end;
    }

    [SerializedProperty("start")]
    public Vector3 Start
    {
        get => _start;
        set { _start = value; Revision++; }
    }

    [SerializedProperty("end")]
    public Vector3 End
    {
        get => _end;
        set { _end = value; Revision++; }
    }

    [Browsable(false)]
    public long Revision { get; private set; }

    public override RailComponent Clone() => new(this);
}

/// <summary>The entry point of the editor module: the host removes the provider when the plugin stops.</summary>
public sealed class RailEditorPlugin : IEditorPlugin
{
    public void Activate(IEditorPluginContext context)
        => context.ViewportHandles.Register(typeof(RailComponent), new RailHandleProvider());

    public void Deactivate()
    {
    }
}

public sealed class RailHandleProvider : IViewportHandleProvider
{
    public IViewportHandleTarget? CreateTarget(EntityComponent component)
        => component is RailComponent rail ? new RailHandleTarget(rail) : null;
}

public sealed class RailHandleTarget(RailComponent rail) : IViewportHandleTarget
{
    private const string EndpointKind = "endpoint";

    // The content when the edit opened: every move starts from it, so no error adds up.
    private Vector3 _startAtBegin;
    private Vector3 _endAtBegin;

    public EntityComponent Component => rail;

    public long Version => rail.Revision;

    // The points belong to the component: they are saved with the world.
    public ViewportSharedAsset? SharedAsset => null;

    public IReadOnlyList<ViewportHandleAction> Actions => [];

    public void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles)
    {
        handles.Add(CreateHandle(0));
        handles.Add(CreateHandle(1));
    }

    public void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines)
        => lines.Add(new ViewportHandleLine(ToWorld(rail.Start), ToWorld(rail.End), ViewportHandleLineStyle.Normal));

    public bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle)
    {
        bool exists = id is { Kind: EndpointKind, Index: 0 or 1 };
        handle = exists ? CreateHandle(id.Index) : default;
        return exists;
    }

    public string Describe(ViewportHandleId id) => id.Index == 0 ? "Rail Start" : "Rail End";

    public IViewportHandleState CaptureState() => new RailHandleState(rail, rail.Start, rail.End);

    public void BeginEdit()
    {
        _startAtBegin = rail.Start;
        _endAtBegin = rail.End;
    }

    public bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta)
    {
        if (!TryGetHandle(id, out var handle) || !handle.CanMove)
        {
            return false;
        }

        Vector3 delta = Vector3.TransformNormal(totalWorldDelta, Matrix.Invert(rail.WorldMatrixWithScale));
        if (id.Index == 0)
        {
            rail.Start = _startAtBegin + delta;
        }
        else
        {
            rail.End = _endAtBegin + delta;
        }

        return true;
    }

    // The editor already put the starting content back when the outcome is Cancelled.
    public void EndEdit(ViewportHandleEditOutcome outcome)
    {
    }

    public bool CanExecute(string actionId, ViewportHandleId? selected, out string reason)
    {
        reason = $"A rail has no action '{actionId}'.";
        return false;
    }

    public bool Execute(string actionId, ViewportHandleId? selected, out ViewportHandleId? newSelection)
    {
        newSelection = selected;
        return false;
    }

    public void Dispose()
    {
    }

    // A zero scale has no inverse: the handle is shown and cannot move.
    private ViewportHandle CreateHandle(int index) => new(
        new ViewportHandleId(EndpointKind, index),
        ToWorld(index == 0 ? rail.Start : rail.End),
        ViewportHandleStyle.Primary,
        CanMove: rail.WorldMatrixWithScale.Determinant() != 0f);

    private Vector3 ToWorld(Vector3 local) => Vector3.Transform(local, rail.WorldMatrixWithScale);
}

/// <summary>Refers to the component, never to the target: the history keeps it after the target is gone.</summary>
public sealed class RailHandleState(RailComponent rail, Vector3 start, Vector3 end) : IViewportHandleState
{
    private Vector3 Start { get; } = start;

    private Vector3 End { get; } = end;

    public bool ContentEquals(IViewportHandleState other)
        => other is RailHandleState state && SameBits(Start, state.Start) && SameBits(End, state.End);

    public void Restore()
    {
        rail.Start = Start;
        rail.End = End;
    }

    // Bit for bit: == says that 0 equals -0.
    private static bool SameBits(Vector3 left, Vector3 right)
        => BitConverter.SingleToInt32Bits(left.X) == BitConverter.SingleToInt32Bits(right.X)
           && BitConverter.SingleToInt32Bits(left.Y) == BitConverter.SingleToInt32Bits(right.Y)
           && BitConverter.SingleToInt32Bits(left.Z) == BitConverter.SingleToInt32Bits(right.Z);
}
// </example>
