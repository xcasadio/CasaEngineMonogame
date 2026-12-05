using System;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The read-only preview of a glTF file through the runtime path (ADR-0286): the file is read by <see cref="ModelLoader"/>, the
/// loader the asset manager registers for <see cref="RiggedModel"/>, and drawn by a <see cref="SkinnedMeshComponent"/>, as a
/// game draws a <c>.model</c> that names the file. The preview sets no material, so the default rendering of the runtime applies.
/// </summary>
internal static class GltfModelPreview
{
    /// <summary>
    /// Reads <paramref name="fullPath"/> as the runtime does. Returns null when the runtime loader refuses the file; the reason is
    /// in the logs. The caller owns the returned model and disposes it.
    /// </summary>
    public static RiggedModel Load(string fullPath, AssetContentManager assetContentManager)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);
        ArgumentNullException.ThrowIfNull(assetContentManager);

        return new ModelLoader().LoadAsset(fullPath, assetContentManager) as RiggedModel;
    }

    /// <summary>
    /// A component that draws <paramref name="model"/> in its bind pose: no animation is played. The <see cref="SkinnedMesh"/> takes
    /// no handle on the model (<see cref="SkinnedMesh.SetRiggedModel"/>), so the model stays owned by the caller.
    /// </summary>
    public static SkinnedMeshComponent CreateComponent(RiggedModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(model);
        return new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
        };
    }
}
