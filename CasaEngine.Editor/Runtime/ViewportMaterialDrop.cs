using System;
using System.Collections.Generic;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.Rendering.Models;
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
    private Entity _refused;
    private string _refusedName;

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

        bool found = StaticModelPartPicker.TryPick(world, in ray, includeHiddenEntities, out StaticModelPartHit hit);

        // What draws in front of the part, or where no part is, takes the pointer.
        // A part of the background layer is behind everything, however near.
        bool inFront = found && hit.Model.RenderLayer != MeshRenderLayer.Background;
        Entity blocker = StaticModelPartPicker.FindBlocker(world, in ray, includeHiddenEntities,
            inFront ? hit.Distance : float.MaxValue, includeBackground: !inFront);
        if (blocker != null)
        {
            // Its text is kept while the pointer stays on it.
            if (!ReferenceEquals(blocker, _refused) || !ReferenceEquals(blocker.Name, _refusedName))
            {
                Refuse($"'{blocker.Name}' does not take a material.");
                _refused = blocker;
                _refusedName = blocker.Name;
            }

            return;
        }

        if (!found)
        {
            Refuse(NoObjectReason);
            return;
        }

        // The same part as at the last move: its text and box are kept.
        if (ReferenceEquals(hit.SubMeshComponent, _hit.SubMeshComponent) && hit.SubMeshIndex == _hit.SubMeshIndex)
        {
            return;
        }

        var slot = hit.FindSlot();
        if (slot == null)
        {
            Refuse(NoObjectReason);
            _hit = hit;
            return;
        }

        string part = string.IsNullOrWhiteSpace(slot.SlotName) ? hit.SubMeshComponent.Name : slot.SlotName;
        _hit = hit;
        _refused = null;
        IsAccepted = true;
        Text = $"{hit.Model.Owner?.Name}, {part}";
        _bounds.Clear();
        _bounds.Add(GetPartBounds(hit));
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
        _refused = null;
        _refusedName = null;
        _bounds.Clear();
    }

    /// <summary>
    /// Gives the material to the aimed part and selects its entity, in one entry of <paramref name="context"/>. False, with
    /// no entry, without a target or when the part has that material already. Undo calls
    /// <paramref name="restoreSelection"/>.
    /// </summary>
    public bool Apply(EditorHistoryContext context, Guid materialAssetId, Action<Entity> select, Action restoreSelection)
    {
        ArgumentNullException.ThrowIfNull(select);
        if (!IsAccepted || _hit.FindSlot() is not { } slot)
        {
            return false;
        }

        StaticModelComponent model = _hit.Model;
        return EditorWorldOperations.SetMaterialOverride(context, model, slot, materialAssetId,
            () => select(model.Owner), restoreSelection);
    }

    /// <summary>
    /// As <see cref="Apply"/>, for a texture: the material that shows it is found beside it, or made. The file stays when the
    /// drop is undone, another object may use it. Nothing is made without a target.
    /// </summary>
    /// <exception cref="System.IO.IOException">The material or the catalog cannot be written; nothing changes.</exception>
    /// <exception cref="UnauthorizedAccessException">Likewise.</exception>
    public bool ApplyTexture(EditorHistoryContext context, AssetInfo texture, Action<Entity> select, Action restoreSelection,
        Func<Guid, bool> hasUnsavedChanges = null)
        => IsAccepted && Apply(context, TextureMaterialService.GetOrCreate(texture, hasUnsavedChanges), select, restoreSelection);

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
