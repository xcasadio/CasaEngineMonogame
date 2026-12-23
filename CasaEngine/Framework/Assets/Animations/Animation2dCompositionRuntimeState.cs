namespace CasaEngine.Framework.Assets.Animations;

public sealed class Animation2dCompositionRuntimeState
{
    private readonly List<Animation2dPartRuntimeState> _parts = new();
    private readonly List<int> _drawPartIndices = new();
    private readonly Dictionary<string, int> _partIndexById = new(StringComparer.Ordinal);

    //Kept: the tracks may be applied while drawing, and a sort given a comparer makes a delegate at each call.
    private readonly Comparison<int> _drawPartIndexComparison;

    public Animation2dCompositionRuntimeState()
    {
        _drawPartIndexComparison = CompareDrawPartIndices;
    }

    public IReadOnlyList<Animation2dPartRuntimeState> Parts => _parts;

    public IReadOnlyList<int> DrawPartIndices => _drawPartIndices;

    public int PartCount => _parts.Count;

    public void Reset(Animation2dCompositionData composition)
    {
        ArgumentNullException.ThrowIfNull(composition);

        _partIndexById.Clear();

        while (_parts.Count < composition.Parts.Count)
        {
            _parts.Add(new Animation2dPartRuntimeState());
        }

        if (_parts.Count > composition.Parts.Count)
        {
            _parts.RemoveRange(composition.Parts.Count, _parts.Count - composition.Parts.Count);
        }

        _drawPartIndices.Clear();

        for (var partIndex = 0; partIndex < composition.Parts.Count; partIndex++)
        {
            var part = composition.Parts[partIndex];
            _parts[partIndex].Reset(part, partIndex);
            _partIndexById[part.Id] = partIndex;
            _drawPartIndices.Add(partIndex);
        }

        UpdateDrawOrder();
    }

    internal void ApplyDefaults(Animation2dCompositionData composition)
    {
        for (var partIndex = 0; partIndex < composition.Parts.Count; partIndex++)
        {
            _parts[partIndex].Reset(composition.Parts[partIndex], partIndex);
        }
    }

    internal void UpdateDrawOrder()
    {
        _drawPartIndices.Sort(_drawPartIndexComparison);
    }

    public Animation2dPartRuntimeState GetPart(int index)
    {
        return _parts[index];
    }

    public bool TryGetPartIndex(string partId, out int index)
    {
        return _partIndexById.TryGetValue(partId, out index);
    }

    public bool TryGetPart(string partId, out Animation2dPartRuntimeState part)
    {
        if (_partIndexById.TryGetValue(partId, out var index))
        {
            part = _parts[index];
            return true;
        }

        part = null;
        return false;
    }

    private int CompareDrawPartIndices(int x, int y)
    {
        var xPart = _parts[x];
        var yPart = _parts[y];
        var drawOrderComparison = xPart.DrawOrder.CompareTo(yPart.DrawOrder);
        return drawOrderComparison != 0
            ? drawOrderComparison
            : xPart.SourceIndex.CompareTo(yPart.SourceIndex);
    }
}