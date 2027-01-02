using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Textures;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;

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
            CheckTexture(emitter.FindModule<DrawModule>().TextureAssetId, "texture", emitter);
            CheckTexture(emitter.FindModule<RibbonModule>()?.TextureAssetId ?? Guid.Empty, "trail texture", emitter);
        }

        return errors;

        void CheckTexture(Guid id, string label, ParticleEmitterDefinition emitter)
        {
            if (id == Guid.Empty)
            {
                return;
            }

            try
            {
                using var texture = assets.Acquire<Texture>(id);
                texture.Asset.Load(assets);
                if (texture.Asset.Resource is not { IsDisposed: false })
                {
                    errors.Add($"Emitter '{emitter.Name}': {label} {id} has no usable image.");
                }
            }
            catch (Exception exception)
            {
                errors.Add($"Emitter '{emitter.Name}': {label} {id} cannot be loaded: {exception.Message}");
            }
        }
    }

    public static List<string> Check(ParticleEffectAsset effect, AssetContentManager assets)
    {
        var errors = CheckTextures(effect, assets);
        foreach (var emitter in effect.Emitters)
        {
            if (emitter.FindModule<DrawModule>().RenderMode != ParticleRenderMode.Mesh)
            {
                continue;
            }

            try
            {
                using var model = new ParticleMeshResources(emitter, assets);
            }
            catch (InvalidOperationException exception)
            {
                errors.Add(exception.Message);
            }
        }
        return errors;
    }
}
