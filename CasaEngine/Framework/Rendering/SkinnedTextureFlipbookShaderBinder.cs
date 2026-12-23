using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>Gives the skinned renderer the texture flipbook region of a mesh (ADR-0396), in texels.</summary>
internal interface ISkinnedMeshTextureRegionSource
{
    /// <summary>
    /// False when no flipbook applies to <paramref name="mesh"/>; otherwise the source rectangle and the top-left texel of the
    /// current frame rectangle, which has the size of the source. Allocates nothing.
    /// </summary>
    bool TryGetTextureFlipbookRegion(RiggedModel.RiggedModelMesh mesh, out Rectangle source, out Point frameOrigin);
}

/// <summary>
/// Writes the two texture flipbook constants of <c>skinEffect.fx</c> (ADR-0396) for one mesh draw: the region of
/// <paramref name="regions"/> converted to texture coordinates with the size of the mesh texture, or a region off (size 0)
/// when there is none. Every skinned draw site calls it, so a mesh never inherits the region of the previous one.
/// </summary>
internal static class SkinnedTextureFlipbookShaderBinder
{
    public static void Bind(ShaderWrapper shader, ISkinnedMeshTextureRegionSource regions, RiggedModel.RiggedModelMesh mesh)
    {
        var texture = mesh.Texture;
        if (regions != null && texture != null && texture.Width > 0 && texture.Height > 0
            && regions.TryGetTextureFlipbookRegion(mesh, out var source, out var frameOrigin))
        {
            float width = texture.Width;
            float height = texture.Height;
            shader.SetParameter(ShaderParameterNames.SkinnedFlipbookSource,
                new Vector4(source.X / width, source.Y / height, source.Width / width, source.Height / height));
            shader.SetParameter(ShaderParameterNames.SkinnedFlipbookFrame,
                new Vector4((frameOrigin.X - source.X) / width, (frameOrigin.Y - source.Y) / height, 0.5f / width, 0.5f / height));
            return;
        }

        Clear(shader);
    }

    /// <summary>Turns the region off.</summary>
    public static void Clear(ShaderWrapper shader)
    {
        shader.SetParameter(ShaderParameterNames.SkinnedFlipbookSource, Vector4.Zero);
        shader.SetParameter(ShaderParameterNames.SkinnedFlipbookFrame, Vector4.Zero);
    }
}
