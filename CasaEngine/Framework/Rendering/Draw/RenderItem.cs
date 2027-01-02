using CasaEngine.Framework.Rendering.Models;

using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Draw;

/// <summary>
/// A single renderable unit: one (mesh, submesh-range, material, world-transform) tuple.
/// Built during <c>Flush()</c> and sorted before issuing draw calls.
/// </summary>
public struct RenderItem
{
    /// <summary>Source mesh containing the GPU vertex/index buffers.</summary>
    public StaticModelMesh Mesh;

    /// <summary>
    /// Optional sub-mesh that defines an index range within <see cref="Mesh"/>.
    /// When null, the entire mesh is drawn.
    /// </summary>
    public SubMesh SubMesh;

    /// <summary>Material to bind for this draw call.</summary>
    public MaterialBase Material;

    /// <summary>
    /// Optional compiled material descriptor associated with <see cref="Material"/>.
    /// When present, shader id, feature flags, queue and render states should flow from this
    /// stable compiled snapshot instead of being recomputed ad hoc in the draw path.
    /// </summary>
    public CompiledMaterial CompiledMaterial;

    /// <summary>
    /// Component-level shadow casting flag propagated by the scene component authoring data.
    /// The effective value also depends on the bound material.
    /// </summary>
    public bool ComponentCastShadows;

    /// <summary>
    /// Component-level shadow receiving flag propagated by the scene component authoring data.
    /// The effective value also depends on the bound material.
    /// </summary>
    public bool ComponentReceiveShadows;

    /// <summary>
    /// Effective runtime shader id resolved from the material. This can be a real shader asset id
    /// or a stable built-in id produced by <see cref="Shaders.EffectiveShaderResolver"/>.
    /// </summary>
    private Guid _effectiveShaderId;

    public Guid EffectiveShaderId
    {
        readonly get => CompiledMaterial?.EffectiveShader.ShaderId ?? _effectiveShaderId;
        set => _effectiveShaderId = value;
    }

    /// <summary>World transform matrix.</summary>
    public Matrix World;

    /// <summary>Pre-computed WorldInverseTranspose (avoids per-draw Invert+Transpose).</summary>
    public Matrix WorldInverseTranspose;

    /// <summary>64-bit sort key (queue + shader + material + mesh + distance).</summary>
    public ulong SortKey;

    /// <summary>
    /// Rank of this item in the frame's submission order (its index in the list it was added to). The draw order compares
    /// it after <see cref="SortKey"/>, which makes the order total: items of equal key keep their submission order.
    /// </summary>
    internal int SubmissionIndex;

    internal long SubmissionOrder;
    internal int BackgroundPriority;

    /// <summary>Distance from camera (used for back-to-front sorting of transparent items).</summary>
    public float DistanceToCamera;

    /// <summary>
    /// Active shader features for this draw call (Phase 7).
    /// Used to select the correct shader variant via <see cref="ShaderVariantLibrary"/>.
    /// The producer sets the value it resolved against the drawn mesh (see
    /// <see cref="RenderFeatureResolver.AdjustToMesh(ShaderFeature, in RenderFeatureInput)"/>);
    /// it is not read back from <see cref="CompiledMaterial"/>.
    /// </summary>
    private ShaderFeature _features;

    public ShaderFeature Features
    {
        readonly get => _features;
        set => _features = value;
    }

    public readonly bool EffectiveCastShadows
        => ComponentCastShadows && (CompiledMaterial?.CastShadows ?? Material?.CastShadows ?? true);

    public readonly bool EffectiveReceiveShadows
        => ComponentReceiveShadows && (CompiledMaterial?.ReceiveShadows ?? Material?.ReceiveShadows ?? true);

    public readonly RenderQueue Queue
        => CompiledMaterial?.Queue ?? Material?.Queue ?? RenderQueue.Opaque;

    /// <summary>
    /// Optional per-instance parameter overrides (Phase 6).
    /// Applied after <see cref="MaterialBase.Bind"/> so instance values win over material defaults.
    /// </summary>
    public MaterialPropertyBlock PropertyOverrides;

    /// <summary>
    /// Texture coordinate transform of this draw (ADR-0324), computed by the producer from the material, the time of the world
    /// that submitted the mesh and the offset set by the game. The default value is the identity.
    /// </summary>
    public MaterialUvTransform UvTransform;

    /// <summary>The scaled time of the world that submits the item, for a material whose effect reads <c>MaterialTime</c> (ADR-0659).</summary>
    public float MaterialTime;

    /// <summary>
    /// The tint of the render group of the submitting entity (ADR-0436). The default value tints nothing, and is the only
    /// value the renderer gives to a draw that nothing tints.
    /// </summary>
    internal RenderGroupTint GroupTint;

    /// <summary>The light the submitting component receives (ADR-0608). The default value is the one of a component that sets nothing.</summary>
    internal ModelLighting Lighting;

    /// <summary>
    /// How much the camera occluder of the submitting entity takes this draw away in the current view (ADR-0394): 0, the default,
    /// draws it; 1 leaves the colour and depth passes, while the shadow pass keeps it.
    /// </summary>
    internal float CameraOcclusion;

    /// <summary>True when <see cref="CameraOcclusion"/> takes the draw out of the colour and depth passes.</summary>
    internal readonly bool IsCameraOccluded => CameraOcclusion >= 1f;

    /// <summary>The camera occluder that gave <see cref="CameraOcclusion"/>, named by the note of a material without the dither; null when none.</summary>
    internal CasaEngine.Framework.Scene.Entities.Components.CameraOccluderComponent CameraOccluder;
}
