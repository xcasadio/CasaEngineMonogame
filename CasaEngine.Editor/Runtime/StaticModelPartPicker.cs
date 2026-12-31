using System;
using System.Collections.Generic;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime;

/// <summary>A part of a static model met by a ray: one sub mesh of one mesh, under one component.</summary>
public readonly record struct StaticModelPartHit(
    StaticModelComponent Model,
    StaticModelSubMeshComponent SubMeshComponent,
    int SubMeshIndex,
    float Distance)
{
    /// <summary>The material slot of the part, the one a material override is set on; null when the model lists none for it.
    /// It builds the slot list: ask for it when the target changes, not at every frame.</summary>
    public StaticModelMaterialSlot FindSlot()
    {
        var slots = Model.GetMaterialSlots();
        for (int i = 0; i < slots.Count; i++)
        {
            if (ReferenceEquals(slots[i].Mesh, SubMeshComponent.ModelMesh) && slots[i].SubMeshIndex == SubMeshIndex)
            {
                return slots[i];
            }
        }

        return null;
    }
}

/// <summary>
/// Finds the static model part under a ray, against the triangles of the meshes in their rest shape (a morph clip is not
/// followed). A face the renderer culls is not met: the rasterizer state of the material the part is drawn with decides, a
/// mirroring scale reversing the faces. A pick allocates nothing.
/// </summary>
public static class StaticModelPartPicker
{
    /// <summary>
    /// The nearest part of the world met by <paramref name="ray"/>. With <paramref name="includeHiddenEntities"/> false, a
    /// hidden entity and everything under it are left out, as a viewport that does not show them leaves them unselectable.
    /// </summary>
    public static bool TryPick(World world, in Ray ray, bool includeHiddenEntities, out StaticModelPartHit hit)
    {
        ArgumentNullException.ThrowIfNull(world);

        hit = new StaticModelPartHit(null, null, -1, float.MaxValue);
        long layer = long.MinValue;
        var entities = world.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            PickEntity(entities[i], in ray, includeHiddenEntities, ref hit, ref layer);
        }

        return hit.Model != null;
    }

    /// <summary>
    /// The entity of the nearest component that draws something else than a static model and whose box
    /// <paramref name="ray"/> meets before <paramref name="maxDistance"/> (<see cref="EditorDrawnBounds"/>); else null. With
    /// <paramref name="includeBackground"/> false, a skinned mesh of the background layer is left out: it is behind.
    /// </summary>
    public static Entity FindBlocker(
        World world, in Ray ray, bool includeHiddenEntities, float maxDistance, bool includeBackground = true)
    {
        ArgumentNullException.ThrowIfNull(world);

        Entity blocker = null;
        var entities = world.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            FindBlocker(entities[i], in ray, includeHiddenEntities, includeBackground, ref maxDistance, ref blocker);
        }

        return blocker;
    }

    private static void FindBlocker(
        Entity entity, in Ray ray, bool includeHiddenEntities, bool includeBackground, ref float nearest, ref Entity blocker)
    {
        if (!includeHiddenEntities && !entity.IsVisible)
        {
            return;
        }

        if (entity.RootComponent != null)
        {
            FindBlocker(entity.RootComponent, false, in ray, includeBackground, ref nearest, ref blocker);
        }

        if (entity.Children is IReadOnlyList<Entity> children)
        {
            for (int i = 0; i < children.Count; i++)
            {
                FindBlocker(children[i], in ray, includeHiddenEntities, includeBackground, ref nearest, ref blocker);
            }
        }
    }

    private static void FindBlocker(
        SceneComponent component, bool underModel, in Ray ray, bool includeBackground, ref float nearest, ref Entity blocker)
    {
        underModel |= component is StaticModelComponent;

        // The meshes of a model are met by their triangles.
        if (!(underModel && component is StaticModelSubMeshComponent)
            && (includeBackground || component is not SkinnedMeshComponent { RenderLayer: MeshRenderLayer.Background })
            && EditorDrawnBounds.Intersect(component, in ray) is { } distance && distance < nearest)
        {
            nearest = distance;
            blocker = component.Owner;
        }

        var children = component.Children;
        for (int i = 0; i < children.Count; i++)
        {
            FindBlocker(children[i], underModel, in ray, includeBackground, ref nearest, ref blocker);
        }
    }

    private static void PickEntity(
        Entity entity, in Ray ray, bool includeHiddenEntities, ref StaticModelPartHit hit, ref long layer)
    {
        if (!includeHiddenEntities && !entity.IsVisible)
        {
            return;
        }

        if (entity.RootComponent != null)
        {
            PickComponent(entity.RootComponent, null, in ray, ref hit, ref layer);
        }

        // The list behind the enumerable, walked by index: enumerating it would allocate.
        if (entity.Children is IReadOnlyList<Entity> children)
        {
            for (int i = 0; i < children.Count; i++)
            {
                PickEntity(children[i], in ray, includeHiddenEntities, ref hit, ref layer);
            }
        }
    }

    // The layer of a part: a background part gives way to any other, and among them the higher priority is drawn later.
    private static long LayerOf(StaticModelComponent model)
        => model.RenderLayer == MeshRenderLayer.Background ? model.BackgroundPriority : long.MaxValue;

    private static void PickComponent(
        SceneComponent component, StaticModelComponent owningModel, in Ray ray, ref StaticModelPartHit hit, ref long layer)
    {
        if (component is StaticModelComponent model)
        {
            owningModel = model;
        }
        else if (owningModel != null && component is StaticModelSubMeshComponent { ModelMesh: { } mesh } subMeshComponent)
        {
            long partLayer = LayerOf(owningModel);
            if (partLayer == layer)
            {
                PickMesh(owningModel, subMeshComponent, mesh, in ray, ref hit);
            }
            else if (partLayer > layer)
            {
                // Whatever its distance, a part met in this layer is in front of what was found behind it.
                var front = new StaticModelPartHit(null, null, -1, float.MaxValue);
                PickMesh(owningModel, subMeshComponent, mesh, in ray, ref front);
                if (front.Model != null)
                {
                    hit = front;
                    layer = partLayer;
                }
            }
        }

        var children = component.Children;
        for (int i = 0; i < children.Count; i++)
        {
            PickComponent(children[i], owningModel, in ray, ref hit, ref layer);
        }
    }

    /// <summary>
    /// The distance at which <paramref name="ray"/> meets a triangle of one part of a model, else
    /// <paramref name="nearest"/> when it meets none closer.
    /// </summary>
    internal static float IntersectPart(StaticModelComponent model, StaticModelSubMeshComponent part, in Ray ray, float nearest)
    {
        if (part.ModelMesh is not { } mesh)
        {
            return nearest;
        }

        var hit = new StaticModelPartHit(null, null, -1, nearest);
        PickMesh(model, part, mesh, in ray, ref hit);
        return hit.Distance;
    }

    private static void PickMesh(StaticModelComponent model, StaticModelSubMeshComponent component, StaticModelMesh mesh,
        in Ray ray, ref StaticModelPartHit hit)
    {
        // The ray goes to the space of the mesh, its direction not normalised: a distance along it stays a distance along
        // the ray of the world, so meshes of any scale compare. A flattened mesh has no inverse: its vertices go to the world
        // instead.
        Matrix world = component.WorldMatrixWithScale;
        float determinant = world.Determinant();
        // Under a flattened parent a turned mesh is singular up to rounding: its determinant is compared with the volume its
        // axes would span at right angles.
        float volume = new Vector3(world.M11, world.M12, world.M13).Length()
            * new Vector3(world.M21, world.M22, world.M23).Length()
            * new Vector3(world.M31, world.M32, world.M33).Length();
        bool flattened = MathF.Abs(determinant) <= 1e-5f * volume;
        var local = ray;
        if (!flattened)
        {
            Matrix inverseWorld = Matrix.Invert(world);
            local = new Ray(Vector3.Transform(ray.Position, inverseWorld), Vector3.TransformNormal(ray.Direction, inverseWorld));

            float? box = local.Intersects(new BoundingBox(mesh.Min, mesh.Max));
            if (box == null || box.Value >= hit.Distance)
            {
                return;
            }
        }

        var vertices = mesh.GetVertices();
        var indices = mesh.GetIndices();
        bool isStrip = mesh.PrimitiveType == PrimitiveType.TriangleStrip;
        if (!isStrip && mesh.PrimitiveType != PrimitiveType.TriangleList)
        {
            return;
        }

        // A mirroring scale reverses the faces on screen. The vertices of a flattened mesh are already mirrored.
        float mirrored = !flattened && determinant < 0f ? -1f : 1f;
        Matrix? toWorld = flattened ? world : null;

        var subMeshes = mesh.SubMeshes;
        if (subMeshes.Count == 0)
        {
            int count = isStrip ? indices.Count - 2 : indices.Count / 3;
            float facing = GetKeptFacing(component, mesh.MaterialSlotIndex, mesh.Material) * mirrored;
            float distance = PickRange(vertices, indices, 0, count, 0, isStrip, facing, toWorld, in local, hit.Distance);
            if (distance < hit.Distance)
            {
                hit = new StaticModelPartHit(model, component, -1, distance);
            }

            return;
        }

        for (int i = 0; i < subMeshes.Count; i++)
        {
            SubMesh subMesh = subMeshes[i];
            float facing = GetKeptFacing(component, subMesh.MaterialSlotIndex, subMesh.Material ?? mesh.Material) * mirrored;
            float distance = PickRange(vertices, indices, subMesh.IndexStart, subMesh.PrimitiveCount, subMesh.VertexOffset,
                isStrip, facing, toWorld, in local, hit.Distance);
            if (distance < hit.Distance)
            {
                hit = new StaticModelPartHit(model, component, i, distance);
            }
        }
    }

    // The sign of the determinant of the faces drawn with the material of the part, as the renderer chooses it; 0 for both.
    private static float GetKeptFacing(StaticModelSubMeshComponent component, int slot, MaterialBase material)
    {
        if (slot >= 0 && component.MaterialOverridesBySlotIndex is { } overrides
            && overrides.TryGetValue(slot, out MaterialBase overridden) && overridden != null)
        {
            material = overridden;
        }

        return (material?.RasterizerState?.CullMode ?? CullMode.CullCounterClockwiseFace) switch
        {
            CullMode.CullCounterClockwiseFace => -1f,
            CullMode.CullClockwiseFace => 1f,
            _ => 0f,
        };
    }

    // The distance of the nearest triangle of the range closer than <paramref name="nearest"/>, else nearest.
    private static float PickRange(IReadOnlyList<VertexPositionNormalTexture> vertices, IReadOnlyList<uint> indices,
        int indexStart, int primitiveCount, int vertexOffset, bool isStrip, float facing, Matrix? toWorld, in Ray ray,
        float nearest)
    {
        int step = isStrip ? 1 : 3;
        for (int primitive = 0; primitive < primitiveCount; primitive++)
        {
            int first = indexStart + primitive * step;
            if (first < 0 || first + 2 >= indices.Count)
            {
                break;
            }

            int a = (int)indices[first] + vertexOffset;
            int b = (int)indices[first + 1] + vertexOffset;
            int c = (int)indices[first + 2] + vertexOffset;
            if ((uint)a >= (uint)vertices.Count || (uint)b >= (uint)vertices.Count || (uint)c >= (uint)vertices.Count)
            {
                continue;
            }

            // Every other triangle of a strip is wound the other way round.
            float kept = isStrip && (primitive & 1) != 0 ? -facing : facing;
            var cornerA = vertices[a].Position;
            var cornerB = vertices[b].Position;
            var cornerC = vertices[c].Position;
            if (toWorld is { } world)
            {
                cornerA = Vector3.Transform(cornerA, world);
                cornerB = Vector3.Transform(cornerB, world);
                cornerC = Vector3.Transform(cornerC, world);
            }

            float distance = Intersect(in ray, cornerA, cornerB, cornerC, kept);
            if (distance < nearest)
            {
                nearest = distance;
            }
        }

        return nearest;
    }

    // Möller–Trumbore; float.MaxValue when the ray misses the triangle or meets the face that is culled. The determinant is
    // negative for a face seen clockwise, positive for one seen counter clockwise.
    private static float Intersect(in Ray ray, Vector3 a, Vector3 b, Vector3 c, float facing)
    {
        Vector3 edge1 = b - a;
        Vector3 edge2 = c - a;
        Vector3 p = Vector3.Cross(ray.Direction, edge2);
        float determinant = Vector3.Dot(edge1, p);
        if (determinant == 0f || determinant * facing < 0f)
        {
            return float.MaxValue;
        }

        float inverse = 1f / determinant;
        Vector3 toOrigin = ray.Position - a;
        float u = Vector3.Dot(toOrigin, p) * inverse;
        if (u < 0f || u > 1f)
        {
            return float.MaxValue;
        }

        Vector3 q = Vector3.Cross(toOrigin, edge1);
        float v = Vector3.Dot(ray.Direction, q) * inverse;
        if (v < 0f || u + v > 1f)
        {
            return float.MaxValue;
        }

        float distance = Vector3.Dot(edge2, q) * inverse;
        return distance >= 0f ? distance : float.MaxValue;
    }
}
