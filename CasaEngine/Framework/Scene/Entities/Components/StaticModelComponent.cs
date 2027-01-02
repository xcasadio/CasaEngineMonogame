using System.ComponentModel;

using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;

using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Renders a <see cref="StaticModel"/> asset in the world.
/// On <see cref="InitializeWithWorld"/>, the model hierarchy is expanded into
/// child <see cref="StaticModelSubMeshComponent"/> instances (one per
/// <see cref="StaticModelNode"/> referencing a mesh).  Each child is marked
/// <see cref="StaticModelSubMeshComponent.IsGeneratedFromModel"/> so that
/// <see cref="Save"/> skips them — they are always rebuilt from the asset.
/// </summary>
[DisplayName("Static Model")]
public class StaticModelComponent : PrimitiveComponent
{
    private Guid _staticModelAssetId = Guid.Empty;

    // Between InitializeWithWorld and Detach, when a chosen asset can be loaded.
    private bool _isInWorld;

    /// <summary>
    /// Asset ID of the <see cref="StaticModel"/> to render. Set on a component that is in a world, the model is loaded and its
    /// parts are built at once (ADR-0533); outside a world this happens during <see cref="InitializeWithWorld"/>.
    /// </summary>
    public Guid StaticModelAssetId
    {
        get => _staticModelAssetId;
        set => SelectStaticModelAsset(value);
    }

    /// <summary>Runtime reference to the loaded model.</summary>
    public StaticModel StaticModel { get; set; }

    /// <summary>Rendering layer for this component and its generated submeshes.</summary>
    [Category("Rendering"), DisplayName("Render Layer"), DefaultValue(MeshRenderLayer.Default)]
    public MeshRenderLayer RenderLayer { get; set; }

    /// <summary>Background group priority; ignored for the default layer.</summary>
    [Category("Rendering"), DisplayName("Background Priority"), DefaultValue(0)]
    [Description("Background only. Higher priorities draw later.")]
    public int BackgroundPriority { get; set; }

    // ADR-0037: the static model is a shared asset, held through a counted handle for as long as this
    // component references it. Given back in ReleaseStaticModelHandle (InitializeWithWorld's reset and
    // Detach). A StaticModel assigned directly by code, without an asset id, has no handle.
    private AssetHandle<StaticModel> _staticModelHandle;

    public List<MaterialSlotOverride> MaterialOverrides { get; } = new();

    // Set once a model has been chosen in a world (ADR-0533): the overrides as they apply to that model, the slot names and
    // numbers matched to it as a world entry matches them. MaterialOverrides stays as the author left it, so that going back
    // to the previous model finds it whole.
    private List<MaterialSlotOverride> _shownOverrides;

    private IReadOnlyList<MaterialSlotOverride> ShownOverrides => (IReadOnlyList<MaterialSlotOverride>)_shownOverrides ?? MaterialOverrides;

    /// <summary>
    /// When set, every sub-mesh of the model is drawn by the effect draw: no lighting, the vertex colours kept, a blend mode, an
    /// opacity, a colour multiplier and a base tint (ADR-0351 P10). Null (the default) draws the model with its materials.
    /// Runtime only: not serialized, not copied by <see cref="Clone"/>, not shown in the editor grid.
    /// </summary>
    [Browsable(false)]
    public StaticModelEffectDraw EffectDraw { get; set; }
    // ADR-0324: runtime-only offsets set by the game, never serialized nor cloned; shared with the generated sub-meshes.
    private readonly MaterialUvOffsetOverrides _uvOffsetOverrides = new();

    /// <summary>
    /// Sets the texture coordinate offset of the material slot <paramref name="slotIndex"/> of this model (ADR-0324): it replaces
    /// the offset and the scroll of the material of that slot, for this component only, in the colour, depth and shadow passes;
    /// the scale stays the one of the material. Runtime-only: not saved and not copied by <see cref="Clone"/>. Allocation-free
    /// once the slot has been set once.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="slotIndex"/> is negative.</exception>
    /// <exception cref="ArgumentException"><paramref name="offset"/> is not finite.</exception>
    public void SetUvOffset(int slotIndex, Vector2 offset) => _uvOffsetOverrides.Set(slotIndex, offset);

    /// <summary>Gives the slot <paramref name="slotIndex"/> back the offset and scroll of its material; false when it had no offset set.</summary>
    public bool ClearUvOffset(int slotIndex) => _uvOffsetOverrides.Clear(slotIndex);

    /// <summary>The offset set by <see cref="SetUvOffset"/> for <paramref name="slotIndex"/>, when there is one.</summary>
    public bool TryGetUvOffset(int slotIndex, out Vector2 offset) => _uvOffsetOverrides.TryGet(slotIndex, out offset);

    /// <summary>
    /// The name of the morph clip of the model this component plays (ADR-0410), or null; set by a visual effect before the
    /// component enters the world. The time of the clip is the one of <see cref="EffectDraw"/>. Runtime only.
    /// </summary>
    internal string MorphClipName { get; set; }

    /// <summary>True plays the morph clip again when it ends.</summary>
    internal bool MorphLoop { get; set; }

    /// <summary>The morph clip found in the model for <see cref="MorphClipName"/>, null when the model has none of this name.</summary>
    internal StaticMorphClip MorphClip { get; private set; }

    /// <summary>The meshes that have a shape of their own while the clip plays, one per node that has one.</summary>
    internal IReadOnlyList<StaticMorphMeshInstance> MorphInstances => _morphInstances ?? (IReadOnlyList<StaticMorphMeshInstance>)Array.Empty<StaticMorphMeshInstance>();

    private List<StaticMorphMeshInstance> _morphInstances;

    public StaticModelComponent() { }

    public override void Draw(float elapsedTime)
    {
        // A mesh element of an effect drawn at the render time of a clock is shown by the drawn state of its element, not by
        // the visibility of its entity (ADR-0378).
        if (EffectDraw is { IsDrawn: false })
        {
            return;
        }

        base.Draw(elapsedTime);
    }

    internal override void SubmitShadowCasters()
    {
        if (EffectDraw is { IsDrawn: false })
        {
            return;
        }

        base.SubmitShadowCasters();
    }

    public StaticModelComponent(StaticModelComponent other) : base(other)
    {
        StaticModelAssetId = other.StaticModelAssetId;
        RenderLayer = other.RenderLayer;
        BackgroundPriority = other.BackgroundPriority;

        foreach (var materialOverride in other.MaterialOverrides)
        {
            MaterialOverrides.Add(materialOverride.Clone());
        }
    }

    public override StaticModelComponent Clone() => new(this);

    /// <summary>
    /// Gives back the hold on <see cref="StaticModel"/>, if one was taken by <see cref="InitializeWithWorld"/> (ADR-0037),
    /// and forgets that model, so that a re-entry acquires it again. A model set by code is kept.
    /// </summary>
    public override void Detach()
    {
        _isInWorld = false;
        if (_staticModelHandle is { IsDisposed: false } && ReferenceEquals(StaticModel, _staticModelHandle.Asset))
        {
            StaticModel = null;
        }

        ReleaseMorphInstances();
        ReleaseStaticModelHandle();
        base.Detach();
    }

    private void ReleaseMorphInstances()
    {
        if (_morphInstances == null)
        {
            return;
        }

        foreach (StaticMorphMeshInstance instance in _morphInstances)
        {
            instance.Dispose();
        }

        _morphInstances.Clear();
    }

    private void ReleaseStaticModelHandle()
    {
        _staticModelHandle?.Dispose();
        _staticModelHandle = null;
    }

    public IReadOnlyList<StaticModelMaterialSlot> GetMaterialSlots()
    {
        if (StaticModel == null)
        {
            return Array.Empty<StaticModelMaterialSlot>();
        }

        return StaticModelMaterialSlots.Create(StaticModel);
    }

    /// <summary>True when <see cref="ClearMaterialOverride"/> would remove something from <paramref name="slot"/>, settings only included.</summary>
    public bool HasMaterialOverride(StaticModelMaterialSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);

        var shown = ShownOverrides;
        for (int i = 0; i < shown.Count; i++)
        {
            if (IsMatchingSlot(shown[i], slot))
            {
                return true;
            }
        }

        return false;
    }

    public Guid GetMaterialOverrideAssetId(StaticModelMaterialSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);

        return StaticModelMaterialSlots.FindMatchingOverride(ShownOverrides, slot)?.MaterialAssetId ?? Guid.Empty;
    }

    public IReadOnlyList<MaterialSlotOverride> GetOrphanMaterialOverrides()
    {
        if (StaticModel == null)
        {
            return Array.Empty<MaterialSlotOverride>();
        }

        return StaticModelMaterialSlots.FindOrphanOverrides(StaticModel, ShownOverrides);
    }

    public bool ReferencesAnyMaterialAsset(ISet<Guid> materialAssetIds)
    {
        ArgumentNullException.ThrowIfNull(materialAssetIds);

        if (materialAssetIds.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < MaterialOverrides.Count; i++)
        {
            Guid materialAssetId = MaterialOverrides[i].MaterialAssetId;
            if (materialAssetId != Guid.Empty && materialAssetIds.Contains(materialAssetId))
            {
                return true;
            }
        }

        return StaticModel != null && StaticModel.ReferencesAnyMaterialAsset(materialAssetIds);
    }

    public bool RefreshResolvedMaterials(Assets.AssetContentManager assetContentManager, ISet<Guid> affectedMaterialAssetIds = null)
        => RefreshResolvedMaterialsDetailed(assetContentManager, affectedMaterialAssetIds).RefreshedAny;

    internal StaticModelComponentRefreshMetrics RefreshResolvedMaterialsDetailed(Assets.AssetContentManager assetContentManager, ISet<Guid> affectedMaterialAssetIds = null)
    {
        ArgumentNullException.ThrowIfNull(assetContentManager);

        if (StaticModel == null)
        {
            return default;
        }

        if (affectedMaterialAssetIds != null
            && affectedMaterialAssetIds.Count > 0
            && !ReferencesAnyMaterialAsset(affectedMaterialAssetIds))
        {
            return default;
        }

        bool refreshedModelMaterials = StaticModel.RefreshResolvedMaterials(assetContentManager, affectedMaterialAssetIds);
        var refreshedMaterialOverrides = RefreshGeneratedMaterialOverrides(affectedMaterialAssetIds);
        return new StaticModelComponentRefreshMetrics(
            refreshedModelMaterials || refreshedMaterialOverrides.RefreshedAny,
            refreshedMaterialOverrides.RecalculatedOverrideSlotCount,
            refreshedMaterialOverrides.AuthoringMaterialCacheHitCount,
            refreshedMaterialOverrides.AuthoringMaterialCacheMissCount);
    }

    public void SetMaterialOverride(StaticModelMaterialSlot slot, Guid materialAssetId)
    {
        ArgumentNullException.ThrowIfNull(slot);

        if (materialAssetId == Guid.Empty)
        {
            ClearMaterialOverride(slot);
            return;
        }

        AdoptShownOverrides();

        // By name before number: an override stored for another part may carry the number of this one (ADR-0541).
        var existingOverride = StaticModelMaterialSlots.FindMatchingOverride(MaterialOverrides, slot);
        if (existingOverride == null)
        {
            existingOverride = new MaterialSlotOverride();
            MaterialOverrides.Add(existingOverride);
        }

        existingOverride.SlotName = slot.SlotName;
        existingOverride.SlotIndex = slot.SlotIndex;
        existingOverride.MaterialAssetId = materialAssetId;
        RemoveDuplicateOverrides(slot, existingOverride);
        RefreshGeneratedMaterialOverrides();
    }

    public void ClearMaterialOverride(StaticModelMaterialSlot slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        AdoptShownOverrides();

        for (int i = MaterialOverrides.Count - 1; i >= 0; i--)
        {
            if (IsMatchingSlot(MaterialOverrides[i], slot))
            {
                MaterialOverrides.RemoveAt(i);
            }
        }

        RefreshGeneratedMaterialOverrides();
    }

    /// <summary>
    /// Puts <see cref="MaterialOverrides"/> back as <paramref name="overrides"/>, settings of each slot included, and draws them.
    /// The list is copied; what the model shows is matched to it again, so the copy is kept as it is given.
    /// </summary>
    public void RestoreMaterialOverrides(IReadOnlyList<MaterialSlotOverride> overrides)
    {
        ArgumentNullException.ThrowIfNull(overrides);

        // Copied before the list is emptied: it may be the one given.
        var restored = new MaterialSlotOverride[overrides.Count];
        for (int i = 0; i < restored.Length; i++)
        {
            restored[i] = overrides[i].Clone();
        }

        MaterialOverrides.Clear();
        MaterialOverrides.AddRange(restored);

        _shownOverrides = new List<MaterialSlotOverride>();
        UpdateOverridesForModel();
        // Already matched to the model: no copy is kept apart, so that the list follows the next reimports.
        if (HasSameSlots(MaterialOverrides, _shownOverrides))
        {
            _shownOverrides = null;
        }

        RefreshGeneratedMaterialOverrides();
    }

    /// <summary>Takes the current instance of the model again and rebuilds its parts (ADR-0515); the placement and the chosen materials stay.</summary>
    internal void ReloadStaticModel()
    {
        StaticModel = null;
        InitializeWithWorld(Owner.World);
    }

    /// <summary>Forgets the model and its parts, when it could not take a reloaded one (ADR-0515).</summary>
    internal void DropStaticModel()
    {
        ReleaseMorphInstances();
        RemoveGeneratedChildren();
        StaticModel = null;
        ReleaseStaticModelHandle();
    }

    // Remove any previously generated children (e.g. re-initialize, or a model that lost its root node).
    private void RemoveGeneratedChildren()
    {
        var old = Children
            .OfType<StaticModelSubMeshComponent>()
            .Where(c => c.IsGeneratedFromModel)
            .ToList();
        foreach (var c in old)
        {
            RemoveChildComponent(c);
        }
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        _isInWorld = true;

        if (StaticModelAssetId != Guid.Empty)
        {
            if (StaticModel == null)
            {
                _staticModelHandle?.Dispose();
                _staticModelHandle = world.Game.AssetContentManager.Acquire<StaticModel>(StaticModelAssetId);
                StaticModel = _staticModelHandle.Asset;
            }
        }
        else
        {
            ReleaseStaticModelHandle();
        }

        StaticModel?.Initialize(world.Game.AssetContentManager);
        BuildModelParts(world);
    }

    /// <summary>Why the last asset set on a component in a world was not taken (ADR-0533), or null when it was.</summary>
    [Browsable(false)]
    public string AssetRefusal { get; private set; }

    private void SelectStaticModelAsset(Guid staticModelAssetId)
    {
        if (staticModelAssetId == _staticModelAssetId)
        {
            return;
        }

        AssetRefusal = null;

        if (!_isInWorld)
        {
            _staticModelAssetId = staticModelAssetId;
            StaticModel = null;
            return;
        }

        if (staticModelAssetId == Guid.Empty)
        {
            _staticModelAssetId = staticModelAssetId;
            _shownOverrides ??= new List<MaterialSlotOverride>();
            DropStaticModel();
            UpdateOverridesForModel();
            IsBoundingBoxDirty = true;
            return;
        }

        var world = Owner.World;
        var assetContentManager = world.Game.AssetContentManager;
        // Refused before it is loaded: an asset read as another type would stay in the cache under that type.
        var assetInfo = assetContentManager.FindAssetInfo(staticModelAssetId);
        if (assetInfo != null && assetInfo.FileName?.EndsWith(Constants.FileNameExtensions.StaticModel, StringComparison.OrdinalIgnoreCase) != true)
        {
            AssetRefusal = $"'{assetInfo.FileName}' is not a {Constants.FileNameExtensions.StaticModel} asset";
            Logs.WriteError($"[StaticModelComponent] '{Name}': {AssetRefusal}, the current model is kept.");
            return;
        }

        var previousId = _staticModelAssetId;
        var previousModel = StaticModel;
        var previous = _staticModelHandle;
        var previousShownOverrides = _shownOverrides;
        AssetHandle<StaticModel> handle = null;
        try
        {
            handle = assetContentManager.Acquire<StaticModel>(staticModelAssetId);
            handle.Asset.Initialize(assetContentManager);
            _staticModelAssetId = staticModelAssetId;
            _staticModelHandle = handle;
            StaticModel = handle.Asset;
            _shownOverrides = new List<MaterialSlotOverride>();
            BuildModelParts(world);
        }
        catch (Exception exception)
        {
            AssetRefusal = $"the model '{assetInfo?.FileName}' ({staticModelAssetId}) cannot be used: {exception.Message}";
            Logs.WriteError($"[StaticModelComponent] '{Name}': {AssetRefusal}. The current one is kept.");
            _staticModelAssetId = previousId;
            _staticModelHandle = previous;
            StaticModel = previousModel;
            _shownOverrides = previousShownOverrides ?? new List<MaterialSlotOverride>();
            // The parts may be half built: those of the model kept replace them.
            BuildModelParts(world);
            handle?.Dispose();
            return;
        }

        previous?.Dispose();
        IsBoundingBoxDirty = true;
    }

    // Replaces the generated parts by those of the model held now.
    private void BuildModelParts(CasaEngine.Framework.Scene.World.World world)
    {
        UpdateOverridesForModel();
        ReleaseMorphInstances();
        Dictionary<StaticModelNode, StaticMorphChannel> morphChannels = FindMorphChannels();

        RemoveGeneratedChildren();
        if (StaticModel?.RootNode != null)
        {
            // Build the component hierarchy from the model node tree.
            BuildHierarchy(StaticModel.RootNode, this, world, morphChannels);
        }
    }

    // The channel of the morph clip that moves each node, or null when the component plays no clip.
    private Dictionary<StaticModelNode, StaticMorphChannel> FindMorphChannels()
    {
        MorphClip = MorphClipName == null ? null : StaticModel?.MorphClips.Find(clip => string.Equals(clip.Name, MorphClipName, StringComparison.Ordinal));
        if (MorphClip == null)
        {
            return null;
        }

        var nodes = StaticModelNodePaths.Build(StaticModel.RootNode).ToDictionary(static entry => entry.Path, static entry => entry.Node, StringComparer.Ordinal);
        var channels = new Dictionary<StaticModelNode, StaticMorphChannel>(ReferenceEqualityComparer.Instance);
        foreach (StaticMorphChannel channel in MorphClip.Channels)
        {
            foreach (string path in channel.Nodes)
            {
                if (nodes.TryGetValue(path, out StaticModelNode node))
                {
                    channels[node] = channel;
                }
            }
        }

        return channels;
    }

    private void BuildHierarchy(
        StaticModelNode node,
        SceneComponent parent,
        CasaEngine.Framework.Scene.World.World world,
        Dictionary<StaticModelNode, StaticMorphChannel> morphChannels)
    {
        StaticModelMesh modelMesh = null;
        if (node.MeshIndex >= 0 && node.MeshIndex < StaticModel!.Meshes.Count)
        {
            modelMesh = StaticModel.Meshes[node.MeshIndex];
        }

        var sub = new StaticModelSubMeshComponent
        {
            Name = GetGeneratedComponentName(node, modelMesh),
            IsGeneratedFromModel = true,
            UvOffsetOverrides = _uvOffsetOverrides,
        };

        // Apply the node's local transform.
        sub.LocalTransform.Position    = node.Position;
        sub.LocalTransform.Orientation = node.Rotation;
        sub.LocalTransform.Scale       = node.Scale;

        // Wire up the mesh if this node has one.
        if (modelMesh != null)
        {
            sub.ModelMesh = modelMesh;
            var resolvedOverrides = CreateResolvedMaterialOverrides(modelMesh, world.Game.AssetContentManager, out _);
            sub.MaterialOverridesBySlotIndex = resolvedOverrides?.MaterialOverridesBySlotIndex;
            sub.PropertyOverridesBySlotIndex = resolvedOverrides?.PropertyOverridesBySlotIndex;

            // A clip that plays gives a shape to the nodes it moves, and to those that rest on another shape than the base.
            if (morphChannels != null && modelMesh.MorphTargets.Count > 0
                && (morphChannels.TryGetValue(node, out StaticMorphChannel channel) || node.MorphWeights.Targets.Length > 0))
            {
                sub.MorphInstance = new StaticMorphMeshInstance(modelMesh, MorphClip, channel, node.MorphWeights, MorphLoop);
                (_morphInstances ??= new List<StaticMorphMeshInstance>()).Add(sub.MorphInstance);
            }
        }

        // Entered here, once, with the world this call runs for: the model enters from its own InitializeWithWorld, so
        // the owner may not be the one that gives the world (ADR-0250).
        parent.AddChildComponentWithoutEntry(sub);
        sub.Initialize();
        sub.InitializeWithWorld(world);

        // Under a parent that is already active (a live model entered again by a game or the editor) the generated
        // component is active at once, as one added through AddChildComponent is. Otherwise its parent is not active
        // yet (the model is being attached, or the entity is entering): the activation of the parent, or the
        // end-of-entry pass, raises OnEnable, the parent first.
        if (parent.IsActiveInWorld)
        {
            sub.Owner?.ActivateEnteredComponent(sub);
        }

        foreach (var child in node.Children)
        {
            BuildHierarchy(child, sub, world, morphChannels);
        }
    }

    private static string GetGeneratedComponentName(StaticModelNode node, StaticModelMesh modelMesh)
    {
        if (modelMesh == null)
        {
            return node.Name;
        }

        if (string.IsNullOrWhiteSpace(node.Name))
        {
            return modelMesh.Name;
        }

        if (IsSyntheticGeneratedNodeName(node.Name) && !string.IsNullOrWhiteSpace(modelMesh.Name))
        {
            return modelMesh.Name;
        }

        return node.Name;
    }

    private static bool IsSyntheticGeneratedNodeName(string nodeName)
    {
        int index = nodeName.LastIndexOf("_mesh", StringComparison.OrdinalIgnoreCase);
        if (index < 0 || index == nodeName.Length - 1)
        {
            return false;
        }

        for (int i = index + 5; i < nodeName.Length; i++)
        {
            if (!char.IsDigit(nodeName[i]))
            {
                return false;
            }
        }

        return true;
    }

    // Draw and BoundingBox are fully delegated to the child StaticModelSubMeshComponents
    // via the SceneComponent.Draw() / GetBoundingBox() propagation chain.

    public override BoundingBox GetBoundingBox()
    {
        bool hasBounds = false;
        BoundingBox bounds = default;

        foreach (SceneComponent child in Children)
        {
            ExpandBounds(child, ref hasBounds, ref bounds);
        }

        return hasBounds ? bounds : base.GetBoundingBox();
    }

    private static void ExpandBounds(SceneComponent component, ref bool hasBounds, ref BoundingBox bounds)
    {
        BoundingBox componentBounds = component.BoundingBox;
        if (!hasBounds)
        {
            bounds = componentBounds;
            hasBounds = true;
        }
        else
        {
            bounds.ExpandBy(componentBounds);
        }

        foreach (SceneComponent child in component.Children)
        {
            ExpandBounds(child, ref hasBounds, ref bounds);
        }
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        RenderLayer = MeshRenderLayerJson.ReadLayer(element, nameof(StaticModelComponent));
        BackgroundPriority = MeshRenderLayerJson.ReadPriority(element, nameof(StaticModelComponent));
        MaterialOverrides.Clear();
        _shownOverrides = null;

        if (element.ContainsKey("static_model_asset_id"))
        {
            StaticModelAssetId = element["static_model_asset_id"]!.GetGuid();
        }

        if (element["material_slot_overrides"] is JArray overridesArray)
        {
            foreach (var overrideToken in overridesArray)
            {
                if (overrideToken is not JObject overrideObject)
                {
                    continue;
                }

                var materialOverride = new MaterialSlotOverride();
                materialOverride.Load(overrideObject);
                if (materialOverride.HasAnyOverride)
                {
                    MaterialOverrides.Add(materialOverride);
                }
            }
        }
    }

    private void RefreshGeneratedMaterialOverrides()
        => _ = RefreshGeneratedMaterialOverrides(affectedMaterialAssetIds: null);

    private StaticModelOverrideRefreshMetrics RefreshGeneratedMaterialOverrides(ISet<Guid> affectedMaterialAssetIds)
    {
        if (StaticModel == null || Owner?.World == null)
        {
            return default;
        }

        UpdateOverridesForModel();
        var resolvedOverridesByMesh = new Dictionary<StaticModelMesh, (ResolvedStaticModelMaterialOverrides Overrides, MaterialOverrideResolutionMetrics Metrics)>();
        return RefreshGeneratedMaterialOverrides(this, Owner.World.Game.AssetContentManager, affectedMaterialAssetIds, resolvedOverridesByMesh);
    }

    private StaticModelOverrideRefreshMetrics RefreshGeneratedMaterialOverrides(
        SceneComponent parent,
        Assets.AssetContentManager assetContentManager,
        ISet<Guid> affectedMaterialAssetIds,
        Dictionary<StaticModelMesh, (ResolvedStaticModelMaterialOverrides Overrides, MaterialOverrideResolutionMetrics Metrics)> resolvedOverridesByMesh)
    {
        bool refreshedAnyOverrides = false;
        int recalculatedOverrideSlotCount = 0;
        int authoringMaterialCacheHitCount = 0;
        int authoringMaterialCacheMissCount = 0;

        foreach (var child in parent.Children)
        {
            // A model attached under this one keeps its own choices, and its parts are drawn with them.
            if (child is StaticModelComponent)
            {
                continue;
            }

            if (child is StaticModelSubMeshComponent { IsGeneratedFromModel: true } generatedSubMeshComponent)
            {
                if (generatedSubMeshComponent.ModelMesh == null)
                {
                    if (affectedMaterialAssetIds == null || affectedMaterialAssetIds.Count == 0)
                    {
                        generatedSubMeshComponent.MaterialOverridesBySlotIndex = null;
                        generatedSubMeshComponent.PropertyOverridesBySlotIndex = null;
                        refreshedAnyOverrides = true;
                    }
                }
                else if (ShouldRefreshGeneratedMaterialOverrides(generatedSubMeshComponent.ModelMesh, affectedMaterialAssetIds))
                {
                    if (!resolvedOverridesByMesh.TryGetValue(generatedSubMeshComponent.ModelMesh, out var resolvedOverrideResult))
                    {
                        var resolvedOverrides = CreateResolvedMaterialOverrides(generatedSubMeshComponent.ModelMesh, assetContentManager, out var metrics);
                        resolvedOverrideResult = (resolvedOverrides, metrics);
                        resolvedOverridesByMesh.Add(generatedSubMeshComponent.ModelMesh, resolvedOverrideResult);
                        recalculatedOverrideSlotCount += metrics.RecalculatedSlotCount;
                        authoringMaterialCacheHitCount += metrics.AuthoringMaterialCacheHitCount;
                        authoringMaterialCacheMissCount += metrics.AuthoringMaterialCacheMissCount;
                    }

                    generatedSubMeshComponent.MaterialOverridesBySlotIndex = resolvedOverrideResult.Overrides?.MaterialOverridesBySlotIndex;
                    generatedSubMeshComponent.PropertyOverridesBySlotIndex = resolvedOverrideResult.Overrides?.PropertyOverridesBySlotIndex;
                    refreshedAnyOverrides = true;
                }
            }

            var childMetrics = RefreshGeneratedMaterialOverrides(child, assetContentManager, affectedMaterialAssetIds, resolvedOverridesByMesh);
            refreshedAnyOverrides |= childMetrics.RefreshedAny;
            recalculatedOverrideSlotCount += childMetrics.RecalculatedOverrideSlotCount;
            authoringMaterialCacheHitCount += childMetrics.AuthoringMaterialCacheHitCount;
            authoringMaterialCacheMissCount += childMetrics.AuthoringMaterialCacheMissCount;
        }

        return new StaticModelOverrideRefreshMetrics(
            refreshedAnyOverrides,
            recalculatedOverrideSlotCount,
            authoringMaterialCacheHitCount,
            authoringMaterialCacheMissCount);
    }

    private ResolvedStaticModelMaterialOverrides CreateResolvedMaterialOverrides(
        StaticModelMesh modelMesh,
        Assets.AssetContentManager assetContentManager,
        out MaterialOverrideResolutionMetrics metrics)
    {
        if (ShownOverrides.Count == 0)
        {
            metrics = default;
            return null;
        }

        return StaticModelMaterialOverrideResolver.ResolveForMesh(modelMesh, ShownOverrides, assetContentManager, out metrics, this);
    }

    private bool ShouldRefreshGeneratedMaterialOverrides(StaticModelMesh modelMesh, ISet<Guid> affectedMaterialAssetIds)
    {
        ArgumentNullException.ThrowIfNull(modelMesh);

        if (affectedMaterialAssetIds == null || affectedMaterialAssetIds.Count == 0)
        {
            return true;
        }

        if (ShownOverrides.Count == 0)
        {
            return false;
        }

        if (modelMesh.SubMeshes.Count == 0)
        {
            return IsAffectedMaterialOverrideSlot(
                new StaticModelMaterialSlot(modelMesh.MaterialSlotIndex, modelMesh.SlotName, -1, -1, modelMesh, null),
                affectedMaterialAssetIds);
        }

        for (int subMeshIndex = 0; subMeshIndex < modelMesh.SubMeshes.Count; subMeshIndex++)
        {
            var subMesh = modelMesh.SubMeshes[subMeshIndex];
            if (IsAffectedMaterialOverrideSlot(
                new StaticModelMaterialSlot(subMesh.MaterialSlotIndex, subMesh.SlotName, -1, subMeshIndex, modelMesh, subMesh),
                affectedMaterialAssetIds))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsAffectedMaterialOverrideSlot(StaticModelMaterialSlot slot, ISet<Guid> affectedMaterialAssetIds)
    {
        var slotOverride = StaticModelMaterialSlots.FindMatchingOverride(ShownOverrides, slot);
        if (slotOverride == null || !slotOverride.HasAnyOverride)
        {
            return false;
        }

        if (slotOverride.MaterialAssetId != Guid.Empty && affectedMaterialAssetIds.Contains(slotOverride.MaterialAssetId))
        {
            return true;
        }

        if (slotOverride.MaterialInstanceData.IsEmpty)
        {
            return false;
        }

        Guid instanceMaterialAssetId = slotOverride.MaterialAssetId != Guid.Empty
            ? slotOverride.MaterialAssetId
            : slot.DefaultMaterialAssetId;
        return instanceMaterialAssetId != Guid.Empty && affectedMaterialAssetIds.Contains(instanceMaterialAssetId);
    }

    // Matches the overrides to the slots of the model: those of the author, or, once a model has been chosen, a copy of them.
    private void UpdateOverridesForModel()
    {
        if (_shownOverrides == null)
        {
            NormalizeMaterialOverrides(MaterialOverrides);
            return;
        }

        _shownOverrides.Clear();
        for (int i = 0; i < MaterialOverrides.Count; i++)
        {
            _shownOverrides.Add(MaterialOverrides[i].Clone());
        }

        NormalizeMaterialOverrides(_shownOverrides);
    }

    // An edit is made on the slots shown: the author's overrides take their names and numbers first.
    private void AdoptShownOverrides()
    {
        if (_shownOverrides == null)
        {
            return;
        }

        _shownOverrides = null;
        NormalizeMaterialOverrides(MaterialOverrides);
    }

    private static bool HasSameSlots(List<MaterialSlotOverride> first, List<MaterialSlotOverride> second)
    {
        if (first.Count != second.Count)
        {
            return false;
        }

        for (int i = 0; i < first.Count; i++)
        {
            if (first[i].SlotIndex != second[i].SlotIndex
                || !string.Equals(first[i].SlotName, second[i].SlotName, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private void NormalizeMaterialOverrides(List<MaterialSlotOverride> overrides)
    {
        for (int i = overrides.Count - 1; i >= 0; i--)
        {
            if (!overrides[i].HasAnyOverride)
            {
                overrides.RemoveAt(i);
            }
        }

        if (StaticModel == null)
        {
            return;
        }

        var slots = StaticModelMaterialSlots.Create(StaticModel);
        var matched = StaticModelMaterialSlots.Match(slots, overrides);
        for (int i = 0; i < slots.Count; i++)
        {
            if (matched[i] == null)
            {
                continue;
            }

            matched[i].SlotName = slots[i].SlotName;
            matched[i].SlotIndex = slots[i].SlotIndex;
        }
    }

    private void RemoveDuplicateOverrides(StaticModelMaterialSlot slot, MaterialSlotOverride materialOverrideToKeep)
    {
        for (int i = MaterialOverrides.Count - 1; i >= 0; i--)
        {
            var existingOverride = MaterialOverrides[i];
            if (ReferenceEquals(existingOverride, materialOverrideToKeep))
            {
                continue;
            }

            // An override stored for another part, under its name, stays.
            if (StaticModelMaterialSlots.HasNameOf(existingOverride, slot)
                || (string.IsNullOrWhiteSpace(existingOverride.SlotName) && existingOverride.SlotIndex == slot.SlotIndex))
            {
                MaterialOverrides.RemoveAt(i);
            }
        }
    }

    private static bool IsMatchingSlot(MaterialSlotOverride materialOverride, StaticModelMaterialSlot slot)
    {
        if (!string.IsNullOrWhiteSpace(materialOverride.SlotName)
            && string.Equals(materialOverride.SlotName, slot.SlotName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return materialOverride.SlotIndex == slot.SlotIndex;
    }

}

internal readonly record struct StaticModelComponentRefreshMetrics(
    bool RefreshedAny,
    int RecalculatedOverrideSlotCount,
    int AuthoringMaterialCacheHitCount,
    int AuthoringMaterialCacheMissCount);

internal readonly record struct StaticModelOverrideRefreshMetrics(
    bool RefreshedAny,
    int RecalculatedOverrideSlotCount,
    int AuthoringMaterialCacheHitCount,
    int AuthoringMaterialCacheMissCount);
