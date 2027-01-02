using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Materials.Runtime;

/// <summary>
/// The runtime material of every type that a project declares in a <c>.matdef</c> file (ADR-0658). It keeps its values in
/// typed arrays, in the order of the parameters of the type, and writes all of them at each draw: materials share their effect.
/// </summary>
public sealed class ParameterMaterial : MaterialBase
{
    private const string VertexColorSuffix = "_VertexColor";
    private static readonly string[] OpaqueTechniques = ["Opaque", "Opaque" + VertexColorSuffix];
    private static readonly string[] AlphaTestTechniques = ["AlphaTest", "AlphaTest" + VertexColorSuffix];
    private static readonly string[] TransparentTechniques = ["Transparent", "Transparent" + VertexColorSuffix];

    private readonly IReadOnlyList<ProjectMaterialParameter> _parameters;
    private readonly Vector4[] _values;
    private readonly Texture2D[] _textures;
    private bool[] _mismatchNoted;

    internal ParameterMaterial(ProjectMaterialDefinition definition)
    {
        _parameters = definition.Parameters;
        _values = new Vector4[_parameters.Count];
        _textures = new Texture2D[_parameters.Count];
    }

    /// <summary>Sets the value of the parameter at <paramref name="index"/> of the type; textures go through <see cref="SetTexture"/>.</summary>
    internal void SetValue(int index, MaterialValue value)
    {
        _values[index] = value.Type switch
        {
            MaterialPropertyType.Float when value.TryGetFloat(out var number) => new Vector4(number, 0f, 0f, 0f),
            MaterialPropertyType.Boolean when value.TryGetBoolean(out var flag) => new Vector4(flag ? 1f : 0f, 0f, 0f, 0f),
            MaterialPropertyType.Color when value.TryGetColor(out var color) => color.ToVector4(),
            MaterialPropertyType.Vector2 when value.TryGetVector2(out var vector2) => new Vector4(vector2, 0f, 0f),
            MaterialPropertyType.Vector3 when value.TryGetVector3(out var vector3) => new Vector4(vector3, 0f),
            MaterialPropertyType.Vector4 when value.TryGetVector4(out var vector4) => vector4,
            _ => throw new ArgumentException($"A value of type '{value.Type}' cannot be set on a material parameter.", nameof(value)),
        };
    }

    internal void SetTexture(int index, Texture2D texture) => _textures[index] = texture;

    public override bool SupportsVariantTechniqueSelection => false;

    public override MaterialShaderCapabilities GetShaderCapabilities()
        => CreateShaderCapabilities(MaterialShaderFamily.Unlit, isTransparent: IsTransparent);

    public override void SelectTechnique(ShaderWrapper shader, in RenderContext context, ShaderFeature features)
    {
        string[] names = Queue switch
        {
            RenderQueue.AlphaTest => AlphaTestTechniques,
            >= RenderQueue.Transparent => TransparentTechniques,
            _ => OpaqueTechniques,
        };

        if ((features & ShaderFeature.VertexColor) != 0 && shader.HasTechnique(names[1]))
        {
            shader.SelectTechnique(names[1]);
        }
        else if (shader.HasTechnique(names[0]))
        {
            shader.SelectTechnique(names[0]);
        }
        else
        {
            // A hand-written effect may name its techniques otherwise: the first one, never the one the last material left.
            shader.Effect.CurrentTechnique = shader.Effect.Techniques[0];
        }
    }

    public override void Bind(ShaderWrapper shader, in RenderContext context, Matrix world)
    {
        shader.SetParameter(ShaderParameterNames.WorldViewProj, world * context.Frame.ViewProjection);
        shader.SetParameter(ShaderParameterNames.World, world);
        shader.SetParameter(ShaderParameterNames.WorldInverseTranspose, Matrix.Transpose(Matrix.Invert(world)));
        DepthWarpShaderBinder.Bind(shader, in context);
        UvTransformShaderBinder.BindIdentity(shader);
        shader.SetParameter(ShaderParameterNames.Alpha, 1.0f);

        for (int i = 0; i < _parameters.Count; i++)
        {
            var declared = _parameters[i];
            var parameter = shader.GetParameter(declared.ShaderParameter);
            if (parameter == null)
            {
                continue;
            }

            if (!Accepts(parameter, declared.Type))
            {
                NoteMismatch(i, declared);
                continue;
            }

            var value = _values[i];
            switch (declared.Type)
            {
                case MaterialPropertyType.Float:
                    parameter.SetValue(value.X);
                    break;
                case MaterialPropertyType.Boolean:
                    parameter.SetValue(value.X != 0f);
                    break;
                case MaterialPropertyType.Vector2:
                    parameter.SetValue(new Vector2(value.X, value.Y));
                    break;
                case MaterialPropertyType.Vector3:
                    parameter.SetValue(new Vector3(value.X, value.Y, value.Z));
                    break;
                case MaterialPropertyType.Texture:
                    parameter.SetValue(_textures[i] ?? EmptyMaterialTextures.Get(context.Device, declared.EmptyTexture));
                    if (context.Stats is not null)
                    {
                        context.Stats.TextureBinds++;
                    }

                    break;
                default:
                    parameter.SetValue(value);
                    break;
            }
        }
    }

    // MonoGame writes a value into the shape the effect declares: another shape would throw at every draw.
    private static bool Accepts(EffectParameter parameter, MaterialPropertyType type)
        => type switch
        {
            MaterialPropertyType.Float => parameter.ParameterClass == EffectParameterClass.Scalar && parameter.ParameterType == EffectParameterType.Single,
            MaterialPropertyType.Boolean => parameter.ParameterClass == EffectParameterClass.Scalar,
            MaterialPropertyType.Vector2 => parameter.ParameterClass == EffectParameterClass.Vector && parameter.ColumnCount == 2,
            MaterialPropertyType.Vector3 => parameter.ParameterClass == EffectParameterClass.Vector && parameter.ColumnCount == 3,
            MaterialPropertyType.Texture => parameter.ParameterClass == EffectParameterClass.Object,
            _ => parameter.ParameterClass == EffectParameterClass.Vector && parameter.ColumnCount == 4,
        };

    private void NoteMismatch(int index, ProjectMaterialParameter declared)
    {
        _mismatchNoted ??= new bool[_parameters.Count];
        if (_mismatchNoted[index])
        {
            return;
        }

        _mismatchNoted[index] = true;
        Logs.WriteWarning(
            $"Material '{Name}': the effect declares '{declared.ShaderParameter}' with another shape than the {declared.Type} of '{declared.Key}'; it is not written.");
    }
}
