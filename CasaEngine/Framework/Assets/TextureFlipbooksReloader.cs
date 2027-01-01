using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Assets;

/// <summary>
/// ADR-0649: replaces the cached instance of a <c>.textureFlipbooks</c> asset and gives it to the skinned mesh components of
/// the worlds that show it. An editor operation, between two frames: not for a hot path.
/// </summary>
internal static class TextureFlipbooksReloader
{
    /// <summary>
    /// Every later acquisition of <paramref name="assetId"/> returns <paramref name="replacement"/>, worlds opened
    /// afterwards included. The components of <paramref name="worlds"/> that cite it take its list at once.
    /// </summary>
    public static void Reload(AssetContentManager assets, Guid assetId, TextureFlipbooksAsset replacement, IReadOnlyList<World> worlds)
    {
        ArgumentNullException.ThrowIfNull(assets);
        ArgumentNullException.ThrowIfNull(replacement);
        ArgumentNullException.ThrowIfNull(worlds);

        assets.Replace(assetId, replacement);

        var entities = new Stack<Entity>();
        foreach (World world in worlds)
        {
            foreach (Entity root in world.Entities)
            {
                entities.Push(root);
            }
        }

        var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);

        void Visit(EntityComponent component)
        {
            if (component == null || !visited.Add(component))
            {
                return;
            }

            if (component is SkinnedMeshComponent mesh && mesh.TextureFlipbooksAssetId == assetId)
            {
                mesh.RefreshTextureFlipbooksAsset();
            }

            if (component is SceneComponent scene)
            {
                for (int index = 0; index < scene.Children.Count; index++)
                {
                    Visit(scene.Children[index]);
                }
            }
        }

        while (entities.Count > 0)
        {
            Entity entity = entities.Pop();
            if (!visited.Add(entity))
            {
                continue;
            }

            Visit(entity.RootComponent);
            for (int index = 0; index < entity.ComponentList.Count; index++)
            {
                Visit(entity.ComponentList[index]);
            }

            foreach (Entity child in entity.Children)
            {
                entities.Push(child);
            }
        }
    }
}
