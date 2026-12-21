using CasaEngine.Framework.Rendering.Shaders;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Writes the texture coordinate transform of a draw (ADR-0324, <c>UvTransform.fxh</c>) on a shader that declares it; a shader that
/// does not ignores it. The material <c>Bind</c> methods write the identity, and every site that draws a <see cref="Draw.RenderItem"/>
/// then writes the transform of the item, so a draw that does not come from an item (the skinned renderer) is never left with
/// the transform of a previous draw of the same effect.
/// </summary>
public static class UvTransformShaderBinder
{
    /// <summary>Writes the identity transform.</summary>
    public static void BindIdentity(ShaderWrapper shader)
    {
        ArgumentNullException.ThrowIfNull(shader);
        shader.SetParameter(ShaderParameterNames.UvTransform, MaterialUvTransform.IdentityScaleOffset);
    }

    /// <summary>Writes <paramref name="transform"/>.</summary>
    public static void Bind(ShaderWrapper shader, in MaterialUvTransform transform)
    {
        ArgumentNullException.ThrowIfNull(shader);
        shader.SetParameter(ShaderParameterNames.UvTransform, transform.ScaleOffset);
    }
}
