#nullable enable
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>
/// A shared asset made of points, with the notifications of a real one: an open edit gives one <see cref="CommittedCount"/> at
/// its end, a restore outside an edit gives one at once.
/// </summary>
internal sealed class FakeHandleAsset
{
    public Guid Id { get; init; } = Guid.NewGuid();

    public string Name { get; init; } = "fake";

    public List<Vector3> Points { get; } = new();

    public long Revision { get; private set; }

    public bool IsEditing { get; private set; }

    public int CommittedCount { get; private set; }

    public int CancelledCount { get; private set; }

    /// <summary>The number of holds taken and not released yet.</summary>
    public int HoldCount { get; private set; }

    /// <summary>Raised while the asset notifies a committed change, before the caller goes on.</summary>
    public Action? Committed { get; set; }

    public void Touch() => Revision++;

    public void Begin() => IsEditing = true;

    public void End(ViewportHandleEditOutcome outcome)
    {
        IsEditing = false;
        Touch();
        if (outcome == ViewportHandleEditOutcome.Cancelled)
        {
            CancelledCount++;
            return;
        }

        CommittedCount++;
        Committed?.Invoke();
    }

    public void Replace(IReadOnlyList<Vector3> points)
    {
        Points.Clear();
        Points.AddRange(points);
        if (IsEditing)
        {
            Touch();
        }
        else
        {
            End(ViewportHandleEditOutcome.Committed);
        }
    }

    public IDisposable Acquire()
    {
        HoldCount++;
        return new Hold(this);
    }

    private sealed class Hold(FakeHandleAsset asset) : IDisposable
    {
        private bool _released;

        public void Dispose()
        {
            if (!_released)
            {
                _released = true;
                asset.HoldCount--;
            }
        }
    }
}

internal class FakeHandleComponent : SceneComponent
{
    public FakeHandleAsset? Asset { get; set; }

    public override FakeHandleComponent Clone() => new() { Asset = Asset };
}

internal sealed class DerivedFakeHandleComponent : FakeHandleComponent
{
}

/// <summary>A provider without any engine asset, for the tests of the viewport handles.</summary>
internal sealed class FakeHandleProvider : IViewportHandleProvider
{
    public List<FakeHandleTarget> Targets { get; } = new();

    /// <summary>False: the data belongs to the component, there is no shared asset to save.</summary>
    public bool SharesAsset { get; set; } = true;

    public IViewportHandleTarget? CreateTarget(EntityComponent component)
    {
        if (component is not FakeHandleComponent { Asset: { } asset } fake)
        {
            return null;
        }

        var target = new FakeHandleTarget(fake, asset, SharesAsset);
        Targets.Add(target);
        return target;
    }
}

internal sealed class FakeHandleTarget(FakeHandleComponent component, FakeHandleAsset asset, bool sharesAsset) : IViewportHandleTarget
{
    public const string PointKind = "point";
    public const string InsertAfter = "insert_after";
    public const string Delete = "delete";

    private static readonly ViewportHandleAction[] AllActions = [new(InsertAfter, "Insert"), new(Delete, "Delete")];

    private Vector3[] _startPoints = [];

    public EntityComponent Component => component;

    public long Version => asset.Revision;

    public int BeginCount { get; private set; }

    public int MoveCount { get; private set; }

    public int EndCount { get; private set; }

    public int CollectCount { get; private set; }

    public bool IsDisposed { get; private set; }

    public bool ThrowOnMove { get; set; }

    public bool ThrowOnCollect { get; set; }

    public bool CanMove { get; set; } = true;

    public ViewportSharedAsset? SharedAsset { get; } = sharesAsset ? new ViewportSharedAsset(asset.Id, asset.Name, asset, asset.Acquire) : null;

    public IReadOnlyList<ViewportHandleAction> Actions => AllActions;

    public static ViewportHandleId Point(int index) => new(PointKind, index);

    public void CollectHandles(ViewportHandleId? selected, List<ViewportHandle> handles)
    {
        CollectCount++;
        if (ThrowOnCollect)
        {
            throw new InvalidOperationException("collect failed");
        }

        for (int index = 0; index < asset.Points.Count; index++)
        {
            handles.Add(CreateHandle(index));
        }
    }

    public void CollectLines(ViewportHandleId? selected, List<ViewportHandleLine> lines)
    {
        for (int index = 1; index < asset.Points.Count; index++)
        {
            lines.Add(new ViewportHandleLine(asset.Points[index - 1], asset.Points[index], ViewportHandleLineStyle.Normal));
        }
    }

    public bool TryGetHandle(ViewportHandleId id, out ViewportHandle handle)
    {
        if (id.Kind != PointKind || id.Index < 0 || id.Index >= asset.Points.Count)
        {
            handle = default;
            return false;
        }

        handle = CreateHandle(id.Index);
        return true;
    }

    public string Describe(ViewportHandleId id) => $"Point {id.Index}";

    public IViewportHandleState CaptureState() => new FakeHandleState(asset, asset.Points.ToArray());

    public void BeginEdit()
    {
        BeginCount++;
        _startPoints = asset.Points.ToArray();
        asset.Begin();
    }

    public bool MoveHandle(ViewportHandleId id, Vector3 totalWorldDelta)
    {
        MoveCount++;
        if (ThrowOnMove)
        {
            throw new InvalidOperationException("move failed");
        }

        if (!CanMove || !TryGetHandle(id, out _))
        {
            return false;
        }

        asset.Points[id.Index] = _startPoints[id.Index] + totalWorldDelta;
        asset.Touch();
        return true;
    }

    public void EndEdit(ViewportHandleEditOutcome outcome)
    {
        EndCount++;
        asset.End(outcome);
    }

    public bool CanExecute(string actionId, ViewportHandleId? selected, out string reason)
    {
        if (actionId is not (InsertAfter or Delete))
        {
            reason = $"unknown action '{actionId}'";
            return false;
        }

        if (selected is not { } id || !TryGetHandle(id, out _))
        {
            reason = "no point is selected";
            return false;
        }

        if (actionId == Delete && asset.Points.Count <= 2)
        {
            reason = "two points are needed";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    public bool Execute(string actionId, ViewportHandleId? selected, out ViewportHandleId? newSelection)
    {
        newSelection = selected;
        if (!CanExecute(actionId, selected, out _))
        {
            return false;
        }

        int index = selected!.Value.Index;
        if (actionId == InsertAfter)
        {
            asset.Points.Insert(index + 1, asset.Points[index] + Vector3.UnitX);
            newSelection = Point(index + 1);
        }
        else
        {
            asset.Points.RemoveAt(index);
            newSelection = null;
        }

        asset.Touch();
        return true;
    }

    public void Dispose() => IsDisposed = true;

    private ViewportHandle CreateHandle(int index)
        => new(Point(index), asset.Points[index], ViewportHandleStyle.Primary, CanMove);
}

internal sealed class FakeHandleState(FakeHandleAsset asset, Vector3[] points) : IViewportHandleState
{
    public bool ContentEquals(IViewportHandleState other)
        => other is FakeHandleState state
           && ReferenceEquals(state.Asset, asset)
           && state.Points.Length == points.Length
           && state.Points.Zip(points).All(pair => SameBits(pair.First, pair.Second));

    public void Restore() => asset.Replace(points);

    public FakeHandleAsset Asset => asset;

    public Vector3[] Points => points;

    public static bool SameBits(Vector3 left, Vector3 right)
        => BitConverter.SingleToInt32Bits(left.X) == BitConverter.SingleToInt32Bits(right.X)
           && BitConverter.SingleToInt32Bits(left.Y) == BitConverter.SingleToInt32Bits(right.Y)
           && BitConverter.SingleToInt32Bits(left.Z) == BitConverter.SingleToInt32Bits(right.Z);
}
