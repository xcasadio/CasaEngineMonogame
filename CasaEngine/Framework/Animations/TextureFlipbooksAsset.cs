using CasaEngine.Framework.Common;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Animations;

/// <summary>
/// A list of texture flipbooks shared by several skinned meshes (ADR-0611), read from a <c>.textureFlipbooks</c> file that
/// holds the key <c>texture_flipbooks</c> in the format of a component. The editor writes it.
/// </summary>
public sealed class TextureFlipbooksAsset : ObjectBase
{
    private SkinnedMeshTextureFlipbook[] _flipbooks = [];

    /// <summary>The flipbooks in declaration order.</summary>
    public IReadOnlyList<SkinnedMeshTextureFlipbook> Flipbooks => _flipbooks;

    /// <summary>Replaces the list. The components that already took it are not changed.</summary>
    public void SetFlipbooks(IReadOnlyList<SkinnedMeshTextureFlipbook> flipbooks)
    {
        ArgumentNullException.ThrowIfNull(flipbooks);

        var replacement = new SkinnedMeshTextureFlipbook[flipbooks.Count];
        for (int index = 0; index < replacement.Length; index++)
        {
            replacement[index] = flipbooks[index] ?? throw new ArgumentException($"Flipbook {index} is null.", nameof(flipbooks));
        }

        _flipbooks = replacement;
    }

    public override void Load(JObject element)
    {
        base.Load(element);
        SetFlipbooks(SkinnedMeshTextureFlipbookJsonSerializer.LoadAssetList($"Texture flipbooks asset '{Name}'", element));
    }
}
