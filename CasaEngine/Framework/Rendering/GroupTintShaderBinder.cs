using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Writes the tint of a render group (ADR-0436, <c>GroupTint.fxh</c>) around one draw. A draw without tint writes nothing: the
/// constant of an effect is 0 outside a tinted draw, because <see cref="End"/> sets it back right after, so a tint never leaks
/// into the next draw of the same effect, whoever makes it.
/// </summary>
internal static class GroupTintShaderBinder
{
    /// <summary>
    /// Writes the tint of a draw; returns true when it wrote it, and the caller then calls <see cref="End"/> after the draw. Call
    /// it before the passes are applied. A shader without the constant draws untinted, with one note that names the material.
    /// </summary>
    public static bool Begin(ShaderWrapper shader, in RenderGroupTint tint, MaterialBase material)
    {
        if (tint.IsNone)
        {
            return false;
        }

        if (!shader.HasParameter(ShaderParameterNames.GroupTint))
        {
            material.NoteMissingGroupTint();
            return false;
        }

        shader.SetParameter(ShaderParameterNames.GroupTint, new Vector4(tint.Color, tint.Amount));
        return true;
    }

    /// <summary>Sets the tint back to 0 after a draw that <see cref="Begin"/> wrote.</summary>
    public static void End(ShaderWrapper shader)
    {
        shader.SetParameter(ShaderParameterNames.GroupTint, Vector4.Zero);
    }
}
