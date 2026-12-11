using System;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Helpers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The preview world of one model on neutral preview lighting, for the standard viewport (ADR-0300). Reusable by any document that
/// shows a model: <see cref="ShowModel"/> displays a <see cref="StaticModel"/> (an in-memory one is enough),
/// <see cref="ShowSkinnedModel"/> a <see cref="RiggedModel"/> through the runtime component (ADR-0290), <see cref="Clear"/> empties
/// the world and <see cref="Dispose"/> releases the preview world. The document reads <see cref="GetOrCreatePreviewWorld"/>,
/// <see cref="ModelEntity"/> and <see cref="EnvironmentOverride"/> and shows them in a <see cref="WorldViewportPanel"/>.
/// </summary>
/// <remarks>
/// The viewport does not own the model: the caller releases the model's own resources. The model is scaled and centred so
/// its bounding box fits a fixed size; the lights of the preview rig are therefore always sized for the model whatever its units.
/// </remarks>
internal sealed class ModelPreviewViewport : IDisposable
{
    /// <summary>Largest side of the framed bounding box, in preview-world units (the light rig is sized for about 2).</summary>
    private const float FramedExtent = 2.0f;

    private readonly WorldEnvironmentSettings _environmentOverride = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor);
    private readonly PreviewWorldDriver _previewWorldDriver;

    private Entity _modelEntity;
    private PrimitiveComponent _modelComponent;
    private string _modelName;
    private bool _disposed;

    /// <summary>Creates the viewport; the preview world is created on first use.</summary>
    public ModelPreviewViewport(HostedEditorGameAdapter editorRuntime)
    {
        ArgumentNullException.ThrowIfNull(editorRuntime);

        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "ModelPreviewWorld",
        });
    }

    /// <summary>The static model currently shown, or null.</summary>
    public StaticModel Model { get; private set; }

    /// <summary>The rigged model currently shown, or null.</summary>
    public RiggedModel SkinnedModel { get; private set; }

    /// <summary>The entity that holds the model shown, or null; a standard viewport frames it.</summary>
    public Entity ModelEntity => _modelEntity;

    /// <summary>The neutral lighting environment of the preview, for a standard viewport that shows the preview world.</summary>
    public WorldEnvironmentSettings EnvironmentOverride => _environmentOverride;

    /// <summary>Returns the preview world (with its light rig), creating it on first call. Creates no view.</summary>
    public World GetOrCreatePreviewWorld()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsurePreviewWorldCreated();
        return _previewWorldDriver.World!;
    }

    /// <summary>
    /// Shows <paramref name="model"/>: replaces the previous one, scales and centres it to the framed extent and invalidates
    /// the view. A model without any mesh leaves the view empty. The model is initialised by the world with the editor's asset
    /// content manager; it is not disposed by this viewport.
    /// </summary>
    public void ShowModel(StaticModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        ObjectDisposedException.ThrowIf(_disposed, this);

        EnsurePreviewWorldCreated();
        RemoveModelEntity();
        Model = model;
        AssignNeutralMaterials(model);

        AddModelEntity(new StaticModelComponent
        {
            StaticModel = model,
        }, model.Name);
    }

    /// <summary>
    /// Shows <paramref name="model"/> as a game draws it (ADR-0290): a <see cref="SkinnedMeshComponent"/> built by
    /// <see cref="GltfModelPreview.CreateComponent"/>, in its bind pose, with no material set by the preview. Replaces the previous
    /// model, scales and centres it to the framed extent and invalidates the view. The model is not disposed by this viewport.
    /// </summary>
    public void ShowSkinnedModel(RiggedModel model, string name)
    {
        ArgumentNullException.ThrowIfNull(model);
        ObjectDisposedException.ThrowIf(_disposed, this);

        EnsurePreviewWorldCreated();
        RemoveModelEntity();
        SkinnedModel = model;
        AddModelEntity(GltfModelPreview.CreateComponent(model), name);
    }

    private void AddModelEntity(PrimitiveComponent component, string name)
    {
        _modelComponent = component;
        _modelName = name;
        _modelEntity = new Entity
        {
            Name = "ModelPreviewEntity",
            RootComponent = _modelComponent,
        };
        _previewWorldDriver.World!.AddEntity(_modelEntity);

        // First refresh materialises the entity and builds the sub-mesh components, which gives the bounds.
        _previewWorldDriver.RefreshNow();
        FrameModel();
        _previewWorldDriver.RefreshNow();
    }

    /// <summary>Removes the shown model; the view renders the empty preview world.</summary>
    public void Clear()
    {
        RemoveModelEntity();
        Model = null;
        SkinnedModel = null;
    }

    /// <summary>Releases the preview world.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _previewWorldDriver.Dispose();

        _modelEntity = null;
        _modelComponent = null;
        Model = null;
        SkinnedModel = null;
    }

    /// <summary>
    /// Gives a neutral gray material to every mesh that names no material asset and holds no runtime material (a model read
    /// straight from a glTF file): without it the world would resolve such a mesh to the magenta missing-material fallback.
    /// A mesh that does name a material asset is left alone, so a model of the project shows its own materials.
    /// </summary>
    private static void AssignNeutralMaterials(StaticModel model)
    {
        LitDiffuseMaterial neutral = null;
        foreach (StaticModelMesh mesh in model.Meshes)
        {
            if (mesh.MaterialAssetId != Guid.Empty || mesh.Material != null)
            {
                continue;
            }

            neutral ??= new LitDiffuseMaterial
            {
                Name = "Preview Neutral",
                DiffuseColor = new Color(205, 205, 212),
                EmissiveColor = Vector3.Zero,
                SpecularColor = new Vector3(0.35f),
                SpecularPower = 24.0f,
            };
            mesh.Material = neutral;
        }
    }

    private void RemoveModelEntity()
    {
        if (_modelEntity == null)
        {
            return;
        }

        _previewWorldDriver.World?.RemoveEntity(_modelEntity);
        _previewWorldDriver.RefreshNow();
        _modelEntity = null;
        _modelComponent = null;
        _modelName = null;
    }

    private void FrameModel()
    {
        BoundingBox bounds = _modelComponent.GetBoundingBox();
        Vector3 size = bounds.Max - bounds.Min;
        float largestSide = Math.Max(size.X, Math.Max(size.Y, size.Z));
        if (!float.IsFinite(largestSide) || largestSide <= 1e-6f)
        {
            Logs.WriteWarning($"Model preview: '{_modelName}' has no usable bounding box, it is shown as is.");
            return;
        }

        // The root component sits at the origin with an identity transform, so its bounds are in the same space as its
        // position: scaling by s moves the centre to centre * s, which the position then cancels.
        float scale = FramedExtent / largestSide;
        Vector3 center = (bounds.Min + bounds.Max) * 0.5f;
        _modelComponent.Scale = new Vector3(scale);
        _modelComponent.Position = -center * scale;
    }

    private void EnsurePreviewWorldCreated()
    {
        if (_previewWorldDriver.World != null)
        {
            return;
        }

        _previewWorldDriver.Rebuild(world => PreviewWorldLightRig.AddDefaultLights(world));
    }
}
