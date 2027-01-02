using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;

namespace CasaEngine.Framework.Materials.Definitions;

/// <summary>
/// The bounds of a parameter of a project type: a number outside them is brought to the nearest one, and said once per
/// material and parameter.
/// </summary>
internal static class MaterialValueBounds
{
    public const string NotFiniteReason = "it is not a finite number";

    /// <summary>False for NaN and the infinities, alone or in a vector: no effect may be given one.</summary>
    public static bool IsFinite(MaterialValue value)
    {
        if (value.TryGetFloat(out float number))
        {
            return float.IsFinite(number);
        }

        if (value.TryGetVector2(out var two))
        {
            return float.IsFinite(two.X) && float.IsFinite(two.Y);
        }

        if (value.TryGetVector3(out var three))
        {
            return float.IsFinite(three.X) && float.IsFinite(three.Y) && float.IsFinite(three.Z);
        }

        return !value.TryGetVector4(out var four)
            || (float.IsFinite(four.X) && float.IsFinite(four.Y) && float.IsFinite(four.Z) && float.IsFinite(four.W));
    }

    /// <summary>The number to use for <paramref name="read"/>. It allocates only when it writes the warning.</summary>
    /// <param name="fromObject">The number is the one an object gives, not the one of the material.</param>
    public static float Clamp(
        MaterialPropertyDefinition property, float read, Guid materialId, string materialName, bool fromObject)
    {
        float kept = read;
        if (property.MinValue is { } min && kept < min)
        {
            kept = min;
        }

        if (property.MaxValue is { } max && kept > max)
        {
            kept = max;
        }

        if (kept != read && MaterialDefinitionRegistry.ShouldWarnClampedValue(materialId, property.Key, fromObject))
        {
            string file = AssetCatalog.Get(materialId)?.FileName ?? materialName;
            string subject = fromObject ? "the value an object gives to" : "the value of";
            Logs.WriteWarning(string.Create(CultureInfo.InvariantCulture,
                $"Material '{file}' ({materialId}): {subject} '{property.Key}' is outside its bounds: {read} was read, {kept} is used."));
        }

        return kept;
    }
}
