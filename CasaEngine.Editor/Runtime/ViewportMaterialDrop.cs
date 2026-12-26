using System;
using System.Collections.Generic;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime;

/// <summary>What a drop in a viewport does.</summary>
public enum ViewportDropKind
{
    None,

    /// <summary>Models, entities and particles become or join an entity.</summary>
    Place,

    /// <summary>Materials alone: given to the part under the pointer, or refused with a reason.</summary>
    Material,

    /// <summary>A game plays: nothing is dropped.</summary>
    RefusedPlaying,
}

/// <summary>
/// The material dragged over a viewport: the part it aims at, the line that names it or says why it is refused, the box
/// around it, and the drop itself (one history entry, with the selection).
/// </summary>
public sealed class ViewportMaterialDrop
{
    public const string PlayingReason = "Stop the game to drop assets.";
    public const string NoObjectReason = "No object under the pointer.";
    public const string SeveralReason = "Drop one material or texture at a time.";

    private readonly List<BoundingBox> _bounds = new(1);
    private StaticModelPartHit _hit;

    public bool IsAccepted { get; private set; }

    /// <summary>"Object, part" of an accepted target, the reason of a refusal, or empty.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>The box of the part aimed at; empty when there is none.</summary>
    public IReadOnlyList<BoundingBox> Bounds => _bounds;

    public static ViewportDropKind ResolveKind(bool hasPlaceable, int materialCount, bool hasWorldOverride, bool acceptsMaterial,
        bool isPlaying)
    {
        // A preview places nothing; with other files, a material is ignored.
        ViewportDropKind kind = hasPlaceable
            ? hasWorldOverride ? ViewportDropKind.None : ViewportDropKind.Place
            : materialCount > 0 && acceptsMaterial ? ViewportDropKind.Material : ViewportDropKind.None;
        return kind != ViewportDropKind.None && isPlaying ? ViewportDropKind.RefusedPlaying : kind;
    }

    public void Update(World world, in Ray ray, bool includeHiddenEntities, int materialCount)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (materialCount > 1)
        {
            Refuse(SeveralReason);
            return;
        }

        if (StaticModelPartPicker.TryPick(world, in ray, includeHiddenEntities, out StaticModelPartHit hit))
        {
            // The same part as at the last move: its text and box are kept.
            if (IsAccepted && ReferenceEquals(hit.SubMeshComponent, _hit.SubMeshComponent) && hit.SubMeshIndex == _hit.SubMeshIndex)
            {
                return;
            }

            _hit = hit;
            var slot = hit.FindSlot();
            if (slot != null)
            {
                string part = string.IsNullOrWhiteSpace(slot.SlotName) ? hit.SubMeshComponent.Name : slot.SlotName;
                IsAccepted = true;
                Text = $"{hit.Model.Owner?.Name}, {part}";
                _bounds.Clear();
                _bounds.Add(GetPartBounds(hit));
                return;
            }
        }

        Entity other = FindOtherEntity(world, in ray, includeHiddenEntities);
        Refuse(other == null ? NoObjectReason : $"'{other.Name}' does not take a material.");
    }

    public void Refuse(string reason)
    {
        Clear();
        Text = reason;
    }

    public void Clear()
    {
        IsAccepted = false;
        Text = string.Empty;
        _hit = default;
        _bounds.Clear();
    }

    /// <summary>
    /// Gives the material to the aimed part and selects its entity, in one entry of <paramref name="context"/>. False, with
    /// no entry, without a target or when the part has that material already.
    /// </summary>
    public bool Apply(EditorHistoryContext context, Guid materialAssetId, Entity previousSelection, Action<Entity> select)
    {
        ArgumentNullException.ThrowIfNull(select);
        if (!IsAccepted || _hit.FindSlot() is not { } slot)
        {
            return false;
        }

        StaticModelComponent model = _hit.Model;
        return EditorWorldOperations.SetMaterialOverride(context, model, slot, materialAssetId,
            () => select(model.Owner), () => select(previousSelection));
    }

    /// <summary>
    /// As <see cref="Apply"/>, for a texture: the material that shows it is found beside it, or made. The file stays when the
    /// drop is undone, another object may use it. Nothing is made without a target.
    /// </summary>
    /// <exception cref="System.IO.IOException">The material or the catalog cannot be written; nothing changes.</exception>
    /// <exception cref="UnauthorizedAccessException">Likewise.</exception>
    public bool ApplyTexture(EditorHistoryContext context, AssetInfo texture, Entity previousSelection, Action<Entity> select)
        => IsAccepted && Apply(context, TextureMaterialService.GetOrCreate(texture), previousSelection, select);

    // An object without a static model, to name it in the refusal: by its box, as a click selects it.
    private static Entity FindOtherEntity(World world, in Ray ray, bool includeHiddenEntities)
    {
        var selectables = new List<ITransformableObject>();
        var entities = world.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            EditorViewportGizmoController.AddSelectableRoots(entities[i], selectables, includeHiddenEntities);
        }

        Entity nearest = null;
        float distance = float.MaxValue;
        for (int i = 0; i < selectables.Count; i++)
        {
            if (selectables[i] is SceneComponent component && component is not StaticModelComponent
                && ray.Intersects(component.BoundingBox) is { } met && met < distance)
            {
                nearest = component.Owner;
                distance = met;
            }
        }

        return nearest;
    }

    private static BoundingBox GetPartBounds(in StaticModelPartHit hit)
    {
        var mesh = hit.SubMeshComponent.ModelMesh;
        Matrix world = hit.SubMeshComponent.WorldMatrixWithScale;
        if (hit.SubMeshIndex < 0)
        {
            return new BoundingBox(mesh.Min, mesh.Max).Transform(world);
        }

        var subMesh = mesh.SubMeshes[hit.SubMeshIndex];
        var vertices = mesh.GetVertices();
        var indices = mesh.GetIndices();
        int count = mesh.PrimitiveType == Microsoft.Xna.Framework.Graphics.PrimitiveType.TriangleStrip
            ? subMesh.PrimitiveCount + 2
            : subMesh.PrimitiveCount * 3;
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        for (int i = subMesh.IndexStart; i < subMesh.IndexStart + count && i < indices.Count; i++)
        {
            int vertex = (int)indices[i] + subMesh.VertexOffset;
            if ((uint)vertex < (uint)vertices.Count)
            {
                Vector3 position = Vector3.Transform(vertices[vertex].Position, world);
                min = Vector3.Min(min, position);
                max = Vector3.Max(max, position);
            }
        }

        return new BoundingBox(min, max);
    }
}
