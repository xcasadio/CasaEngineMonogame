using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Holds lighting data for a render pass: directional, point and spot lights plus ambient color.
/// Populated and attached to <see cref="RenderContext"/> before rendering.
/// <para/>
/// The public arrays hold the lights of the default lighting layer (ADR-0608). The other lights that were added are kept beside them,
/// and <see cref="ForLayers"/> gives the lights of another mask.
/// </summary>
public class LightingContext
{
    public const int MaxDirectionalLights = 8;
    public const int MaxPointLights = 8;
    public const int MaxSpotLights = 8;

    /// <summary>How many lights of one type are kept for the lighting layers of a view, those of the public arrays included.</summary>
    internal const int MaxCandidateLights = 64;

    private static ulong s_lastSelectionStamp;

    private readonly int[] _directionalLightOrders = new int[MaxDirectionalLights];
    private readonly float[] _pointLightScores = new float[MaxPointLights];
    private readonly float[] _spotLightScores = new float[MaxSpotLights];

    // The lights that were added and are not in the public arrays: on other layers than the default one, or past its cap. They stay
    // empty in a world without layers. The directional ones are in the order they were added, the others by descending score.
    private SideLights<DirectionalLight> _sideDirectionalLights;
    private SideLights<PointLight> _sidePointLights;
    private SideLights<SpotLight> _sideSpotLights;
    private int _directionalLightSequence;
    private bool _hasDroppedLights;
    private bool _hasWarnedOfDroppedLights;

    // The contexts given for the other masks: the first _selectionCount are in use, the others wait for the next masks.
    private List<LightingContext> _selections;
    private int _selectionCount;
    private bool _wasCollected;

    // Only on a context given for a mask: its mask and, for each directional light, its rank among all those of the view.
    private LightingLayers _selectionLayers = LightingLayers.Default;
    private int[] _selectionDirectionalRanks;
    private Vector3 _priorityPosition;

    public DirectionalLight[] DirectionalLights { get; } = new DirectionalLight[MaxDirectionalLights];
    public int ActiveDirectionalLightCount { get; set; }
    public PointLight[] PointLights { get; } = new PointLight[MaxPointLights];
    public int ActivePointLightCount { get; set; }
    public SpotLight[] SpotLights { get; } = new SpotLight[MaxSpotLights];
    public int ActiveSpotLightCount { get; set; }
    public Vector3 AmbientColor { get; set; } = EnvironmentResolver.LegacyAmbientColor;

    internal static int ClampActiveDirectionalLightCount(int activeDirectionalLightCount)
        => Math.Clamp(activeDirectionalLightCount, 0, MaxDirectionalLights);

    internal static int ClampActivePointLightCount(int activePointLightCount)
        => Math.Clamp(activePointLightCount, 0, MaxPointLights);

    internal static int ClampActiveSpotLightCount(int activeSpotLightCount)
        => Math.Clamp(activeSpotLightCount, 0, MaxSpotLights);

    public void ClearLights()
    {
        ActiveDirectionalLightCount = 0;
        ActivePointLightCount = 0;
        ActiveSpotLightCount = 0;

        for (int i = 0; i < MaxDirectionalLights; i++)
        {
            DirectionalLights[i] = default;
            _directionalLightOrders[i] = 0;
        }

        for (int i = 0; i < MaxPointLights; i++)
        {
            PointLights[i] = default;
            _pointLightScores[i] = 0.0f;
        }

        for (int i = 0; i < MaxSpotLights; i++)
        {
            SpotLights[i] = default;
            _spotLightScores[i] = 0.0f;
        }

        _sideDirectionalLights.Count = 0;
        _sidePointLights.Count = 0;
        _sideSpotLights.Count = 0;
        _directionalLightSequence = 0;
        _hasDroppedLights = false;
        _wasCollected = false;
        ReleaseSelections();
    }

    /// <summary>Clears previous lights and sets per-view data used to rank local lights.</summary>
    public void BeginCollection(Vector3 priorityPosition, Vector3 ambientColor)
    {
        ClearLights();
        _priorityPosition = priorityPosition;
        AmbientColor = ambientColor;
        _wasCollected = true;
    }

    /// <summary>Adds a directional light while respecting the shader-supported cap.</summary>
    public void AddDirectionalLight(in DirectionalLight light)
    {
        if (light.Intensity <= 0.0f
            || GetLightColorWeight(light.DiffuseColor, light.SpecularColor) <= 0.0f)
        {
            return;
        }

        ReleaseSelections();
        int order = ++_directionalLightSequence;
        int index = ActiveDirectionalLightCount;
        if (index < MaxDirectionalLights && IsOnDefaultLayer(light.LightingLayers))
        {
            DirectionalLights[index] = light;
            _directionalLightOrders[index] = order;
            ActiveDirectionalLightCount = index + 1;
            return;
        }

        if (light.LightingLayers == LightingLayers.None)
        {
            // It reaches no model, but it may be the light that casts the shadows: the first one that asks for it, whatever its layer.
            if (!light.CastShadows)
            {
                return;
            }
        }

        // A full list keeps the first lights of the world, as the public array does.
        if (_sideDirectionalLights.Count >= MaxCandidateLights - ActiveDirectionalLightCount)
        {
            _hasDroppedLights = true;
            return;
        }

        _sideDirectionalLights.Insert(_sideDirectionalLights.Count, light, order);
    }

    /// <summary>Adds a point light, keeping only the highest-priority candidates when the cap is reached.</summary>
    public void AddPointLight(in PointLight light)
    {
        if (light.Range <= 0.0f || light.Intensity <= 0.0f)
        {
            return;
        }

        float score = ComputeLocalLightScore(light.Position, light.Range, light.DiffuseColor, light.SpecularColor, light.Intensity);
        if (score <= 0.0f)
        {
            return;
        }

        ReleaseSelections();
        if (IsOnDefaultLayer(light.LightingLayers))
        {
            InsertPointLight(light, score);
        }
        else if (light.LightingLayers != LightingLayers.None)
        {
            AddSideLight(ref _sidePointLights, light, score, ActivePointLightCount);
        }
    }

    /// <summary>Adds a spot light, keeping only the highest-priority candidates when the cap is reached.</summary>
    public void AddSpotLight(in SpotLight light)
    {
        if (light.Range <= 0.0f || light.Intensity <= 0.0f || light.OuterConeAngle <= 0.0f)
        {
            return;
        }

        float score = ComputeLocalLightScore(light.Position, light.Range, light.DiffuseColor, light.SpecularColor, light.Intensity);
        if (score <= 0.0f)
        {
            return;
        }

        ReleaseSelections();
        if (IsOnDefaultLayer(light.LightingLayers))
        {
            InsertSpotLight(light, score);
        }
        else if (light.LightingLayers != LightingLayers.None)
        {
            AddSideLight(ref _sideSpotLights, light, score, ActiveSpotLightCount);
        }
    }

    /// <summary>
    /// The lights that reach a model on <paramref name="layers"/> (ADR-0608): up to eight of each type, chosen by the same rules as the
    /// public arrays. The default mask gives this context itself. Another mask is chosen once for each view and gives a context that
    /// stays valid until the lights of this one change; it is not to be modified or kept.
    /// </summary>
    internal LightingContext ForLayers(LightingLayers layers)
    {
        if (layers == LightingLayers.Default)
        {
            return this;
        }

        for (int i = 0; i < _selectionCount; i++)
        {
            if (_selections[i]._selectionLayers == layers)
            {
                return _selections[i];
            }
        }

        // Said only where it matters: a world without layers has always ignored the lights past its cap.
        if (_hasDroppedLights && !_hasWarnedOfDroppedLights)
        {
            _hasWarnedOfDroppedLights = true;
            Logs.WriteWarning($"A view has more than {MaxCandidateLights} lights of one type: the lighting layers ignore those in excess.");
        }

        _selections ??= new List<LightingContext>();
        if (_selectionCount == _selections.Count)
        {
            _selections.Add(new LightingContext { _selectionDirectionalRanks = new int[MaxDirectionalLights] });
        }

        LightingContext selection = _selections[_selectionCount++];
        selection.Select(this, layers);
        return selection;
    }

    /// <summary>
    /// Different each time the lights of a mask are chosen again: a context given for a mask is reused for another one, so the object
    /// alone does not tell which lights it holds.
    /// </summary>
    internal ulong SelectionStamp { get; private set; }

    /// <summary>The contexts kept for the masks other than the default one, in use or not.</summary>
    internal int SelectionPoolSize => _selections?.Count ?? 0;

    /// <summary>
    /// Called when a renderer starts to draw: forgets the choices made for the other masks when the lights were not collected by the
    /// engine, because the code that wrote them may change the public arrays from one frame to the next.
    /// </summary>
    internal void BeginDraws()
    {
        if (!_wasCollected)
        {
            ReleaseSelections();
        }
    }

    /// <summary>
    /// The first directional light that asks to cast shadows, in the order of the world, whatever its layers and even past the eight of
    /// the default layer. <paramref name="rank"/> is its rank among all the directional lights, see <see cref="FindDirectionalLight"/>.
    /// </summary>
    internal bool TryFindShadowCaster(out DirectionalLight light, out int rank)
    {
        var walk = new DirectionalWalk(this);
        for (rank = 0; walk.MoveNext(out light, out _); rank++)
        {
            if (light.CastShadows)
            {
                return true;
            }
        }

        rank = -1;
        return false;
    }

    /// <summary>
    /// The index in <see cref="DirectionalLights"/> of the light of rank <paramref name="rank"/> among all those of the view, or -1 when
    /// it does not reach the mask of this context.
    /// </summary>
    internal int FindDirectionalLight(int rank)
    {
        if (_selectionDirectionalRanks is not null)
        {
            for (int i = 0; i < ActiveDirectionalLightCount; i++)
            {
                if (_selectionDirectionalRanks[i] == rank)
                {
                    return i;
                }
            }

            return -1;
        }

        if (_sideDirectionalLights.Count == 0)
        {
            return rank;
        }

        var walk = new DirectionalWalk(this);
        for (int i = 0; walk.MoveNext(out _, out int index); i++)
        {
            if (i == rank)
            {
                return index;
            }
        }

        return -1;
    }

    public void CopyFrom(LightingContext other)
    {
        ArgumentNullException.ThrowIfNull(other);

        ActiveDirectionalLightCount = ClampActiveDirectionalLightCount(other.ActiveDirectionalLightCount);
        ActivePointLightCount = ClampActivePointLightCount(other.ActivePointLightCount);
        ActiveSpotLightCount = ClampActiveSpotLightCount(other.ActiveSpotLightCount);
        AmbientColor = other.AmbientColor;
        _priorityPosition = other._priorityPosition;

        for (int i = 0; i < MaxDirectionalLights; i++)
        {
            DirectionalLights[i] = other.DirectionalLights[i];
        }

        for (int i = 0; i < MaxPointLights; i++)
        {
            PointLights[i] = other.PointLights[i];
            _pointLightScores[i] = other._pointLightScores[i];
        }

        for (int i = 0; i < MaxSpotLights; i++)
        {
            SpotLights[i] = other.SpotLights[i];
            _spotLightScores[i] = other._spotLightScores[i];
        }

        Array.Copy(other._directionalLightOrders, _directionalLightOrders, MaxDirectionalLights);
        _directionalLightSequence = other._directionalLightSequence;
        _hasDroppedLights = other._hasDroppedLights;
        _sideDirectionalLights.CopyFrom(in other._sideDirectionalLights);
        _sidePointLights.CopyFrom(in other._sidePointLights);
        _sideSpotLights.CopyFrom(in other._sideSpotLights);
        _wasCollected = false;
        ReleaseSelections();
    }

    private static bool IsOnDefaultLayer(LightingLayers layers) => (layers & LightingLayers.Default) != 0;

    private void ReleaseSelections() => _selectionCount = 0;

    private void Select(LightingContext source, LightingLayers layers)
    {
        _selectionLayers = layers;
        SelectionStamp = ++s_lastSelectionStamp;
        AmbientColor = source.AmbientColor;

        int count = 0;
        var walk = new DirectionalWalk(source);
        for (int rank = 0; count < MaxDirectionalLights && walk.MoveNext(out DirectionalLight light, out _); rank++)
        {
            if ((light.LightingLayers & layers) != 0)
            {
                DirectionalLights[count] = light;
                _selectionDirectionalRanks[count++] = rank;
            }
        }

        ActiveDirectionalLightCount = count;

        // Two lists sorted by descending score, read together: the lights of the default layer, then the others.
        count = 0;
        int index = 0, side = 0;
        int active = ClampActivePointLightCount(source.ActivePointLightCount);
        while (count < MaxPointLights && (index < active || side < source._sidePointLights.Count))
        {
            bool takesSide = index >= active
                || side < source._sidePointLights.Count && source._sidePointLights.Keys[side] > source._pointLightScores[index];
            ref readonly PointLight light = ref takesSide ? ref source._sidePointLights.Items[side++] : ref source.PointLights[index++];
            if ((light.LightingLayers & layers) != 0)
            {
                PointLights[count++] = light;
            }
        }

        ActivePointLightCount = count;

        count = 0;
        index = 0;
        side = 0;
        active = ClampActiveSpotLightCount(source.ActiveSpotLightCount);
        while (count < MaxSpotLights && (index < active || side < source._sideSpotLights.Count))
        {
            bool takesSide = index >= active
                || side < source._sideSpotLights.Count && source._sideSpotLights.Keys[side] > source._spotLightScores[index];
            ref readonly SpotLight light = ref takesSide ? ref source._sideSpotLights.Items[side++] : ref source.SpotLights[index++];
            if ((light.LightingLayers & layers) != 0)
            {
                SpotLights[count++] = light;
            }
        }

        ActiveSpotLightCount = count;
    }

    private void AddSideLight<T>(ref SideLights<T> lights, in T light, float score, int activeCount)
        where T : struct
    {
        int index = lights.Count;
        while (index > 0 && score > lights.Keys[index - 1])
        {
            index--;
        }

        if (lights.Count >= MaxCandidateLights - activeCount)
        {
            _hasDroppedLights = true;
            if (index == lights.Count)
            {
                return;
            }

            lights.Count--;
        }

        lights.Insert(index, light, score);
    }

    private void InsertPointLight(in PointLight light, float score)
    {
        int count = ActivePointLightCount;
        if (count >= MaxPointLights)
        {
            if (score <= _pointLightScores[MaxPointLights - 1])
            {
                AddSideLight(ref _sidePointLights, light, score, MaxPointLights);
                return;
            }

            count = MaxPointLights - 1;
            AddSideLight(ref _sidePointLights, PointLights[count], _pointLightScores[count], MaxPointLights);
        }
        else
        {
            ActivePointLightCount = count + 1;
        }

        int insertIndex = count;
        while (insertIndex > 0 && score > _pointLightScores[insertIndex - 1])
        {
            PointLights[insertIndex] = PointLights[insertIndex - 1];
            _pointLightScores[insertIndex] = _pointLightScores[insertIndex - 1];
            insertIndex--;
        }

        PointLights[insertIndex] = light;
        _pointLightScores[insertIndex] = score;
    }

    private void InsertSpotLight(in SpotLight light, float score)
    {
        int count = ActiveSpotLightCount;
        if (count >= MaxSpotLights)
        {
            if (score <= _spotLightScores[MaxSpotLights - 1])
            {
                AddSideLight(ref _sideSpotLights, light, score, MaxSpotLights);
                return;
            }

            count = MaxSpotLights - 1;
            AddSideLight(ref _sideSpotLights, SpotLights[count], _spotLightScores[count], MaxSpotLights);
        }
        else
        {
            ActiveSpotLightCount = count + 1;
        }

        int insertIndex = count;
        while (insertIndex > 0 && score > _spotLightScores[insertIndex - 1])
        {
            SpotLights[insertIndex] = SpotLights[insertIndex - 1];
            _spotLightScores[insertIndex] = _spotLightScores[insertIndex - 1];
            insertIndex--;
        }

        SpotLights[insertIndex] = light;
        _spotLightScores[insertIndex] = score;
    }

    private float ComputeLocalLightScore(Vector3 position, float range, Vector3 diffuseColor, Vector3 specularColor, float intensity)
    {
        float rangeSquared = MathF.Max(range * range, 0.0001f);
        float distanceSquared = Vector3.DistanceSquared(position, _priorityPosition);
        float relativeDistance = distanceSquared / rangeSquared;
        float distanceScore = 1.0f / (1.0f + relativeDistance);
        return MathF.Max(0.0f, intensity) * GetLightColorWeight(diffuseColor, specularColor) * distanceScore;
    }

    private static float GetLightColorWeight(Vector3 diffuseColor, Vector3 specularColor)
    {
        float diffuseWeight = GetLuminance(diffuseColor);
        float specularWeight = GetLuminance(specularColor);
        return MathF.Max(diffuseWeight, specularWeight);
    }

    private static float GetLuminance(Vector3 color)
        => MathF.Max(0.0f, color.X * 0.2126f + color.Y * 0.7152f + color.Z * 0.0722f);

    /// <summary>The lights kept beside a public array, each with the key that orders it. Its arrays grow up to the cap, then stay.</summary>
    private struct SideLights<T>
        where T : struct
    {
        public T[] Items;
        public float[] Keys;
        public int Count;

        public void Insert(int index, in T item, float key)
        {
            EnsureCapacity(Count + 1);
            Array.Copy(Items, index, Items, index + 1, Count - index);
            Array.Copy(Keys, index, Keys, index + 1, Count - index);
            Items[index] = item;
            Keys[index] = key;
            Count++;
        }

        public void CopyFrom(in SideLights<T> other)
        {
            Count = other.Count;
            if (Count > 0)
            {
                EnsureCapacity(Count);
                Array.Copy(other.Items, Items, Count);
                Array.Copy(other.Keys, Keys, Count);
            }
        }

        private void EnsureCapacity(int capacity)
        {
            if (Items is null || Items.Length < capacity)
            {
                int length = Math.Max(8, Math.Max(capacity, (Items?.Length ?? 0) * 2));
                Array.Resize(ref Items, length);
                Array.Resize(ref Keys, length);
            }
        }
    }

    /// <summary>Reads all the directional lights in the order of the world: those of the public array and those kept beside it.</summary>
    private struct DirectionalWalk
    {
        private readonly LightingContext _context;
        private readonly int _active;
        private int _index;
        private int _side;

        public DirectionalWalk(LightingContext context)
        {
            _context = context;
            _active = ClampActiveDirectionalLightCount(context.ActiveDirectionalLightCount);
        }

        /// <summary><paramref name="index"/> is the index of the light in the public array, or -1.</summary>
        public bool MoveNext(out DirectionalLight light, out int index)
        {
            bool hasSide = _side < _context._sideDirectionalLights.Count;
            if (_index < _active
                && (!hasSide || _context._directionalLightOrders[_index] < _context._sideDirectionalLights.Keys[_side]))
            {
                index = _index++;
                light = _context.DirectionalLights[index];
                return true;
            }

            index = -1;
            if (!hasSide)
            {
                light = default;
                return false;
            }

            light = _context._sideDirectionalLights.Items[_side++];
            return true;
        }
    }
}
