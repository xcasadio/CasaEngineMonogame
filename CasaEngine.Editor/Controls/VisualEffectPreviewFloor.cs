#nullable enable

using System;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The floor the preview of a visual effect shows in the render group the effect tints (ADR-0436 D8), or as what its images show
/// (ADR-0568): a checkerboard under the origin, so that the effect is seen on a texture. It belongs to the preview, never to the effect.
/// </summary>
internal sealed class VisualEffectPreviewFloor : IDisposable
{
    private const float SizeMeters = 8f;
    private const int Checks = 8;

    private readonly StaticModelMesh _mesh;
    private readonly Texture2D _texture;
    private readonly RenderGroupComponent _marker = new();

    public VisualEffectPreviewFloor(GraphicsDevice device)
    {
        var plane = new PlanePrimitive(SizeMeters, SizeMeters);
        var texels = new Color[Checks * Checks];
        for (int index = 0; index < texels.Length; index++)
        {
            texels[index] = ((index % Checks) + (index / Checks)) % 2 == 0 ? new Color(196, 196, 196) : new Color(128, 128, 128);
        }

        _texture = new Texture2D(device, Checks, Checks);
        _texture.SetData(texels);
        _mesh = new StaticModelMesh { Name = "GroupFloor", SlotName = "Floor", MaterialSlotIndex = 0 };
        _mesh.SetData(plane.Vertices.ToArray(), plane.Indices.ToArray());
        _mesh.Initialize(device);
        _mesh.Material = new LitDiffuseMaterial { BasColor = _texture, SamplerState = SamplerState.PointClamp };
    }

    /// <summary>The floor in the preview world, or null when it is not shown.</summary>
    public Entity? Entity { get; private set; }

    /// <summary>Puts the floor in <paramref name="world"/>, in the render group <paramref name="group"/>.</summary>
    public void Show(World world, string group)
    {
        _marker.Group = group;
        if (Entity != null)
        {
            return;
        }

        Entity = Create(_marker);
        world.AddEntity(Entity);
    }

    /// <summary>Another floor like this one, for a world that only checks an effect; that world owns it.</summary>
    public Entity AddCopy(World world)
    {
        Entity copy = Create(new RenderGroupComponent { Group = _marker.Group });
        world.AddEntity(copy);
        return copy;
    }

    private Entity Create(RenderGroupComponent marker)
    {
        var entity = new Entity { Name = "Group floor", RootComponent = new StaticModelSubMeshComponent { ModelMesh = _mesh } };
        entity.AddComponent(marker);
        return entity;
    }

    public void Remove()
    {
        Entity?.World?.RemoveEntity(Entity);
        Entity = null;
    }

    public void Dispose()
    {
        Remove();
        _mesh.VertexBuffer?.Dispose();
        _mesh.IndexBuffer?.Dispose();
        _texture.Dispose();
    }
}
