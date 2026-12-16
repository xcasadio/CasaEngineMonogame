using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Textures;
using CasaEngine.Framework.Particles.Authoring;

namespace CasaEngine.EditorServices.Effects;

public static class ParticlePreviewResources
{
    /// <summary>Lets a new preview try textures that previously fell back in the shared renderer.</summary>
    public static void BeginPreview(CasaEngineGame game)
    {
        game?.GetGameComponent<ParticleRendererComponent>()?.ForgetFailedTextures();
    }

    public static List<string> CheckTextures(ParticleEffectAsset effect, AssetContentManager assets)
    {
        var errors = new List<string>();
        foreach (var emitter in effect.Emitters)
        {
            Guid id = emitter.Renderer.TextureAssetId;
            if (id == Guid.Empty)
            {
                continue;
            }

            try
            {
                using var texture = assets.Acquire<Texture>(id);
                texture.Asset.Load(assets);
                if (texture.Asset.Resource is not { IsDisposed: false })
                {
                    errors.Add($"Emitter '{emitter.Name}': texture {id} has no usable image.");
                }
            }
            catch (Exception exception)
            {
                errors.Add($"Emitter '{emitter.Name}': texture {id} cannot be loaded: {exception.Message}");
            }
        }

        return errors;
    }
}
