using System.ComponentModel;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Models;

using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Lightweight component that renders a single <see cref="StaticModelMesh"/> sub-mesh.
/// Instances are created dynamically by the parent <see cref="StaticModelComponent"/>
/// during <c>InitializeWithWorld</c> — one per <see cref="StaticModelNode"/> that
/// references a mesh.
///
/// <para>
/// This component is <b>runtime-only</b>: its mesh data is not serialized because it
/// always comes from the parent's <see cref="Framework.Graphics.StaticModel"/> asset.
/// Only user overrides (visibility, material) are persisted.
/// </para>
/// </summary>
[DisplayName("Sub Mesh")]
public class StaticModelSubMeshComponent : PrimitiveComponent
{
    private StaticMeshRendererComponent _meshRendererComponent;

    /// <summary>
    /// The sub-mesh to render. Assigned at runtime by the parent
    /// <see cref="StaticModelComponent"/>; never serialized.
    /// </summary>
    public StaticModelMesh ModelMesh { get; set; }

    /// <summary>
    /// Optional per-instance shader parameter overrides applied after the mesh
    /// material's <c>Bind()</c> call. Use this to tint an individual entity
    /// differently without duplicating the entire <see cref="MaterialBase"/> asset.
    /// </summary>
    public MaterialPropertyBlock PropertyOverrides { get; set; }

    /// <summary>
    /// Runtime-only per-slot material overrides inherited from the parent
    /// <see cref="StaticModelComponent"/> instance.
    /// </summary>
    public IReadOnlyDictionary<int, MaterialBase> MaterialOverridesBySlotIndex { get; set; }

    /// <summary>
    /// Runtime-only per-slot shader parameter overrides inherited from the parent
    /// <see cref="StaticModelComponent"/> instance.
    /// </summary>
    public IReadOnlyDictionary<int, MaterialPropertyBlock> PropertyOverridesBySlotIndex { get; set; }

    /// <summary>
    /// Runtime-only texture coordinate offsets set by the game per material slot (ADR-0324), shared with the parent
    /// <see cref="StaticModelComponent"/> (<see cref="StaticModelComponent.SetUvOffset"/>).
    /// </summary>
    public MaterialUvOffsetOverrides UvOffsetOverrides { get; set; }

    /// <summary>
    /// The shape a visual effect gives the mesh (ADR-0410), drawn instead of <see cref="ModelMesh"/>; null when it plays none.
    /// Owned by the parent <see cref="StaticModelComponent"/>.
    /// </summary>
    internal StaticMorphMeshInstance MorphInstance { get; set; }

    /// <summary>
    /// <c>true</c> when this component was auto-generated from a <see cref="StaticModelComponent"/>.
    /// The parent's <c>Save()</c> uses this flag to skip serializing generated children.
    /// </summary>
    public bool IsGeneratedFromModel { get; set; }

    public StaticModelSubMeshComponent() { }

    public StaticModelSubMeshComponent(StaticModelSubMeshComponent other) : base(other)
    {
        ModelMesh = other.ModelMesh;
        IsGeneratedFromModel = other.IsGeneratedFromModel;
        PropertyOverrides = other.PropertyOverrides;
        MaterialOverridesBySlotIndex = other.MaterialOverridesBySlotIndex;
        PropertyOverridesBySlotIndex = other.PropertyOverridesBySlotIndex;
        UvOffsetOverrides = other.UvOffsetOverrides;
    }

    public override StaticModelSubMeshComponent Clone() => new(this);

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        _meshRendererComponent = world.Game.GetGameComponent<StaticMeshRendererComponent>()!;
    }

    public override void Draw(float elapsedTime)
    {
        base.Draw(elapsedTime);

        if (ModelMesh?.VertexBuffer == null || _meshRendererComponent == null)
        {
            return;
        }

        var owningModel = IsGeneratedFromModel ? FindOwningModel() : null;
        var world = GetDrawnWorld(owningModel);
        var invTranspose = Matrix.Transpose(Matrix.Invert(world));
        var flagSource = owningModel ?? (PrimitiveComponent)this;
        _meshRendererComponent.AddMesh(
            GetDrawnMesh(owningModel),
            world,
            invTranspose,
            materialOverridesBySlotIndex: MaterialOverridesBySlotIndex,
            propertyOverrides: PropertyOverrides,
            propertyOverridesBySlotIndex: PropertyOverridesBySlotIndex,
            castShadows: flagSource.CastShadows,
            receiveShadows: flagSource.ReceiveShadows,
            effectDraw: owningModel?.EffectDraw,
            renderLayer: owningModel?.RenderLayer ?? MeshRenderLayer.Default,
            backgroundPriority: owningModel?.BackgroundPriority ?? 0,
            uvTime: Owner?.World?.ScaledTime ?? 0.0,
            uvOffsetOverrides: UvOffsetOverrides,
            cameraOcclusion: GetCameraOcclusion(),
            cameraOccluder: Owner?.CameraOccluder,
            groupTint: Owner?.World?.RuntimeSystems.RenderGroups.GetDrawnTint(Owner) ?? default,
            lighting: flagSource.Lighting);
    }

    internal override void SubmitShadowCasters()
    {
        base.SubmitShadowCasters();

        if (ModelMesh?.VertexBuffer == null || _meshRendererComponent == null)
        {
            return;
        }

        var owningModel = IsGeneratedFromModel ? FindOwningModel() : null;
        var shadowFlagSource = owningModel ?? (PrimitiveComponent)this;
        if (!shadowFlagSource.CastShadows || owningModel?.RenderLayer == MeshRenderLayer.Background)
        {
            return;
        }

        _meshRendererComponent.AddShadowCaster(
            GetDrawnMesh(owningModel),
            GetDrawnWorld(owningModel),
            MaterialOverridesBySlotIndex,
            owningModel?.EffectDraw,
            Owner?.World?.ScaledTime ?? 0.0,
            UvOffsetOverrides);
    }

    public override BoundingBox GetBoundingBox()
    {
        if (ModelMesh == null)
        {
            return base.GetBoundingBox();
        }

        StaticModelComponent owningModel = IsGeneratedFromModel ? FindOwningModel() : null;
        BoundingBox bounds = GetOwnBoundingBox(owningModel);
        if (owningModel?.EffectDraw?.ViewPlacement != null)
        {
            // Every orientation a view can give the mesh about the origin of its model.
            Vector3 origin = owningModel.WorldMatrixWithScale.Translation;
            var radius = new Vector3(Vector3.Max(bounds.Max - origin, origin - bounds.Min).Length());
            return new BoundingBox(origin - radius, origin + radius);
        }

        return bounds;
    }

    /// <summary>The matrix the mesh is drawn with in the current view: its own, unless an effect places its model per view (ADR-0412).</summary>
    internal Matrix GetDrawnWorld(StaticModelComponent owningModel)
        => owningModel?.EffectDraw?.ViewPlacement is { } placement && Owner?.World?.CurrentRenderFrame is { } frame
            ? placement.Apply(WorldMatrixWithScale, owningModel.WorldMatrixWithScale.Translation, in frame)
            : WorldMatrixWithScale;

    // The mesh drawn now: the shape of the morph clip at its time, or the mesh of the model.
    private StaticModelMesh GetDrawnMesh(StaticModelComponent owningModel)
    {
        if (MorphInstance == null)
        {
            return ModelMesh;
        }

        MorphInstance.Show(owningModel?.EffectDraw?.DrawnMorphTime ?? 0.0);
        return MorphInstance.Mesh;
    }

    private BoundingBox GetOwnBoundingBox(StaticModelComponent owningModel)
    {
        // Every shape of the clip, so that the element stays drawn when its base shape is out of the view.
        if (MorphInstance != null)
        {
            return MorphInstance.Bounds.Transform(WorldMatrixWithScale);
        }

        // An effect moves its model at every step: the box of the mesh is turned with it, a little larger than the vertices, not read again.
        if (owningModel?.EffectDraw != null)
        {
            return new BoundingBox(ModelMesh.Min, ModelMesh.Max).Transform(WorldMatrixWithScale);
        }

        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        var world = WorldMatrixWithScale;

        var vertices = ModelMesh.GetVertices();
        for (int i = 0; i < vertices.Count; i++)
        {
            var p = Vector3.Transform(vertices[i].Position, world);
            min = Vector3.Min(min, p);
            max = Vector3.Max(max, p);
        }

        return new BoundingBox(min, max);
    }

    // Sub-mesh components generated from a model asset do not serialize mesh data —
    // the geometry is always reconstructed from the parent StaticModelComponent asset.
    // Only base SceneComponent data (coordinates) is loaded/saved, and only for
    // non-generated instances (e.g. manually added sub-meshes, future use).

    public override void Load(JObject element)
    {
        base.Load(element);
    }

    // The model this sub-mesh was generated from: it owns the shadow flags and the effect draw of all its sub-meshes.
    private StaticModelComponent FindOwningModel()
    {
        var current = Parent;
        while (current != null)
        {
            if (current is StaticModelComponent staticModelComponent)
            {
                return staticModelComponent;
            }

            current = current.Parent;
        }

        return null;
    }

}
