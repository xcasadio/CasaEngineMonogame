using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Rendering.Models;

using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MGUI.Core.UI;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

internal enum MaterialPreviewShape
{
    Sphere,
    Cube,
    Plane,
}

internal sealed class MaterialPreviewViewport : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    // A cache of its own: it holds the textures of the material and gives back those of the previous compile.
    private readonly MaterialCache _materialCache = new();
    private readonly Dictionary<MaterialPreviewShape, StaticModelMesh> _meshes = new();
    private readonly PreviewWorldDriver _previewWorldDriver;

    private StaticModelSubMeshComponent _previewMeshComponent;
    private MaterialAsset _materialAsset;
    private MaterialBase _runtimeMaterial;
    private MaterialPreviewShape _activeShape = MaterialPreviewShape.Sphere;
    private string _statusMessage = "Preview ready. Neutral 3-point lighting.";
    private bool _disposed;

    public MaterialPreviewViewport(GraphicsDevice graphicsDevice, HostedEditorGameAdapter editorRuntime)
    {
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "MaterialPreviewWorld",
            UpdateMode = PreviewWorldUpdateMode.Continuous,
        });
    }

    public World GetOrCreatePreviewWorld()
    {
        EnsurePreviewSceneCreated();
        return _previewWorldDriver.World;
    }

    public void SetMaterialAsset(MaterialAsset materialAsset)
    {
        _materialAsset = materialAsset;

        EnsurePreviewSceneCreated();

        RefreshMaterial();
    }

    public MaterialPreviewShape Shape
    {
        get => _activeShape;
        set
        {
            _activeShape = value;
            ApplyShapeToPreview();
        }
    }

    /// <summary>Shows a material that no asset holds, as the one of a material graph being edited.</summary>
    public void SetRuntimeMaterial(MaterialBase material)
    {
        _materialAsset = null;
        _runtimeMaterial = material;
        EnsurePreviewSceneCreated();
        ApplyMaterialToMeshes();
    }

    /// <summary>The shape selector shown with a preview.</summary>
    public static MGComboBox<string> CreateShapeSelector(MGWindow window, Func<MaterialPreviewShape> read, Action<MaterialPreviewShape> write)
    {
        var combo = new MGComboBox<string>(window) { MinWidth = 90 };
        combo.SetItemsSource(Enum.GetNames<MaterialPreviewShape>());
        combo.SelectedItem = read().ToString();
        combo.SelectedItemChanged += (_, args) =>
        {
            if (Enum.TryParse<MaterialPreviewShape>(args.NewValue, out var shape))
            {
                write(shape);
            }
        };
        return combo;
    }

    public void RefreshMaterialAsset()
    {
        RefreshMaterial();
    }

    /// <summary>
    /// Advances the time of the preview world by one frame for a material of a project type, whose effect may be animated.
    /// </summary>
    public void Update(GameTime gameTime)
    {
        if (_runtimeMaterial is ParameterMaterial)
        {
            _previewWorldDriver.Tick(gameTime);
        }
    }

    public IReadOnlyList<string> GetAutomationStateSnapshot()
    {
        return new List<string>(4)
        {
            $"Shape: {_activeShape}",
            $"Status: {_statusMessage}",
            $"Preview world: {DescribePreviewWorld()}",
            $"Physics isolated from main world: {DescribePhysicsIsolation()}",
        };
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (var mesh in _meshes.Values)
        {
            mesh.VertexBuffer?.Dispose();
            mesh.IndexBuffer?.Dispose();
        }

        _meshes.Clear();
        _previewWorldDriver.Dispose();
        _materialCache.Clear();

        _previewMeshComponent = null;
        _runtimeMaterial = null;
    }

    private void EnsurePreviewSceneCreated()
    {
        EnsurePreviewWorldCreated();
        ApplyShapeToPreview();
    }

    private void EnsurePreviewWorldCreated()
    {
        if (_previewWorldDriver.World != null)
        {
            return;
        }

        _previewWorldDriver.Rebuild(world =>
        {
            PreviewWorldLightRig.AddDefaultLights(world);

            var previewEntity = new Entity
            {
                Name = "MaterialPreviewEntity",
            };

            _previewMeshComponent = new StaticModelSubMeshComponent();
            previewEntity.RootComponent = _previewMeshComponent;
            world.AddEntity(previewEntity);
        });
    }

    private void ApplyShapeToPreview()
    {
        if (_previewMeshComponent == null)
        {
            return;
        }

        var mesh = GetOrCreateMesh(_activeShape);
        mesh.Material = _runtimeMaterial ?? StaticModelMaterialResolver.CreateMissingMaterial("Preview");

        _previewMeshComponent.ModelMesh = mesh;
        _previewMeshComponent.Position = Vector3.Zero;
        _previewMeshComponent.Scale = Vector3.One;
        _previewMeshComponent.Orientation = GetOrientation(_activeShape);

        // Materialize the queued preview entity and refresh its bounds after shape changes.
        _previewWorldDriver.RefreshNow();
    }

    private Quaternion GetOrientation(MaterialPreviewShape shape)
    {
        return shape switch
        {
            MaterialPreviewShape.Cube => Quaternion.CreateFromYawPitchRoll(-MathHelper.PiOver4, MathHelper.PiOver4 * 0.5f, 0.0f),
            MaterialPreviewShape.Plane => Quaternion.CreateFromYawPitchRoll(0.0f, 0.0f, 0.0f) * Quaternion.CreateFromAxisAngle(Vector3.Right, MathHelper.PiOver2),
            _ => Quaternion.Identity,
        };
    }

    private StaticModelMesh GetOrCreateMesh(MaterialPreviewShape shape)
    {
        if (_meshes.TryGetValue(shape, out var mesh))
        {
            return mesh;
        }

        GeometricPrimitive primitive = shape switch
        {
            // Sized to take about the room of the sphere, so that none leaves a narrow view.
            MaterialPreviewShape.Cube => new BoxPrimitive(1.2f, 1.2f, 1.2f),
            MaterialPreviewShape.Plane => new PlanePrimitive(1.8f, 1.8f),
            _ => new SpherePrimitive(1.8f, 24),
        };

        mesh = new StaticModelMesh
        {
            Name = $"{shape}PreviewMesh",
            SlotName = "Preview",
            MaterialSlotIndex = 0,
        };
        mesh.SetData(primitive.Vertices.ToArray(), primitive.Indices.ToArray());
        mesh.Initialize(_graphicsDevice);
        _meshes.Add(shape, mesh);
        return mesh;
    }

    private void RefreshMaterial()
    {
        if (_materialAsset == null)
        {
            _runtimeMaterial = StaticModelMaterialResolver.CreateMissingMaterial("Preview");
            SetStatusMessage("No material loaded.");
            ApplyMaterialToMeshes();
            return;
        }

        try
        {
            _runtimeMaterial = _materialCache.RecompileRuntimeMaterial(_materialAsset, _editorRuntime.AssetContentManager);
            SetStatusMessage("Preview ready. Neutral 3-point lighting.");
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            _runtimeMaterial = StaticModelMaterialResolver.CreateMissingMaterial("Preview");
            SetStatusMessage($"Preview fallback: {exception.Message}");
        }

        ApplyMaterialToMeshes();
    }

    private void ApplyMaterialToMeshes()
    {
        foreach (var mesh in _meshes.Values)
        {
            mesh.Material = _runtimeMaterial;
        }

        if (_previewMeshComponent?.ModelMesh != null)
        {
            _previewMeshComponent.ModelMesh.Material = _runtimeMaterial;
        }
    }

    private void SetStatusMessage(string message)
    {
        _statusMessage = message;
    }

    private string DescribePreviewWorld()
    {
        return _previewWorldDriver.World?.Name ?? "<none>";
    }

    private string DescribePhysicsIsolation()
    {
        if (_previewWorldDriver.World == null || _editorRuntime.GameManager.CurrentWorld == null)
        {
            return "<n/a>";
        }

        return (!ReferenceEquals(_previewWorldDriver.World.PhysicsWorld, _editorRuntime.GameManager.CurrentWorld.PhysicsWorld)).ToString();
    }
}
