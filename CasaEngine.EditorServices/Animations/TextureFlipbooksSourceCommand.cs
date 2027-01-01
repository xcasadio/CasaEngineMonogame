#nullable enable
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices.Animations;

/// <summary>
/// One history entry: a skinned mesh component cites a <c>.textureFlipbooks</c> asset, or none (ADR-0611). A list written in
/// the component is dropped by the choice and given back by the undo.
/// </summary>
public sealed class TextureFlipbooksSourceCommand : IRefusableEditorCommand
{
    private readonly SkinnedMeshComponent _component;
    private readonly Guid _assetId;
    private readonly Guid _previousAssetId;
    private readonly SkinnedMeshTextureFlipbook[] _previousList;

    public TextureFlipbooksSourceCommand(SkinnedMeshComponent component, Guid assetId, string description)
    {
        ArgumentNullException.ThrowIfNull(component);
        _component = component;
        _assetId = assetId;
        _previousAssetId = component.TextureFlipbooksAssetId;
        _previousList = _previousAssetId == Guid.Empty ? component.TextureFlipbooks.ToArray() : [];
        Description = description;
    }

    public string Description { get; }

    public string? PermanentRefusal { get; private set; }

    public void Execute() => TryRedo(out _);

    public void Undo() => TryUndo(out _);

    public bool TryRedo(out string? refusal) => TrySetAsset(_assetId, out refusal);

    public bool TryUndo(out string? refusal)
    {
        if (_previousList.Length == 0)
        {
            return TrySetAsset(_previousAssetId, out refusal);
        }

        PermanentRefusal = null;
        var meshes = _component.SkinnedMesh?.RiggedModel?.Meshes;
        if (meshes != null)
        {
            foreach (SkinnedMeshTextureFlipbook flipbook in _previousList)
            {
                if (!meshes.Any(mesh => string.Equals(mesh.TextureName, flipbook.TextureName, StringComparison.Ordinal)))
                {
                    refusal = PermanentRefusal =
                        $"The list of texture flipbooks cannot come back: the model has no texture '{flipbook.TextureName}'.";
                    return false;
                }
            }
        }

        if (!TrySetAsset(Guid.Empty, out refusal))
        {
            return false;
        }

        _component.SetTextureFlipbooks(_previousList);
        return true;
    }

    private bool TrySetAsset(Guid assetId, out string? refusal)
    {
        try
        {
            _component.TextureFlipbooksAssetId = assetId;
        }
        catch (InvalidOperationException exception)
        {
            // The file may be repaired or come back: not a permanent refusal.
            refusal = exception.Message;
            return false;
        }

        PermanentRefusal = null;
        refusal = null;
        return true;
    }
}
