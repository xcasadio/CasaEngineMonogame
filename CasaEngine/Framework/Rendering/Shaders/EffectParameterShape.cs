using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Shaders;

/// <summary>
/// Which values MonoGame can write into an effect parameter. It throws on the others, and an effect written by hand can
/// declare any type under a name the engine or a material writes.
/// </summary>
internal static class EffectParameterShape
{
    public static bool TakesFloat(EffectParameter parameter)
        => parameter.ParameterType == EffectParameterType.Single && parameter.Elements.Count == 0;

    public static bool TakesBoolean(EffectParameter parameter)
        => parameter.ParameterClass == EffectParameterClass.Scalar && parameter.ParameterType == EffectParameterType.Bool
           && parameter.Elements.Count == 0;

    /// <summary>A vector of at least <paramref name="columns"/> floats: a shorter one would overflow.</summary>
    public static bool TakesVector(EffectParameter parameter, int columns)
        => parameter.ParameterClass == EffectParameterClass.Vector && parameter.ColumnCount >= columns && TakesFloat(parameter);

    public static bool TakesMatrix(EffectParameter parameter)
        => parameter.ParameterClass == EffectParameterClass.Matrix && TakesFloat(parameter);

    public static bool TakesTexture(EffectParameter parameter)
        => parameter.ParameterClass == EffectParameterClass.Object && parameter.ParameterType != EffectParameterType.String
           && parameter.Elements.Count == 0;

    public static bool TakesArray(EffectParameter parameter) => parameter.Elements.Count > 0;
}
