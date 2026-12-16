using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;

namespace CasaEngine.EditorServices.Effects;

public static class ParticlePreviewResources
{
    /// <summary>Lets a new preview try textures that previously fell back in the shared renderer.</summary>
    public static void BeginPreview(CasaEngineGame game)
    {
        game?.GetGameComponent<ParticleRendererComponent>()?.ForgetFailedTextures();
    }
}
