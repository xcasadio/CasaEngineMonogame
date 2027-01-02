using System.Text;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>What a surface puts into the template.</summary>
/// <param name="Mode">How the surface covers what is behind it.</param>
/// <param name="Parameters">HLSL declarations of the parameters and textures the body reads.</param>
/// <param name="Body">HLSL statements of <c>EvaluateSurface</c>: they read <c>input</c> and write <c>output</c>.</param>
/// <param name="UsesVertexColor">The body reads <c>input.VertexColor</c>: a second technique reads the colours of the mesh.</param>
/// <param name="UsesEmissive">The body writes <c>output.Emissive</c>.</param>
public sealed record MaterialSurfaceCode(
    MaterialSurfaceMode Mode,
    string Parameters,
    string Body,
    bool UsesVertexColor = false,
    bool UsesEmissive = false);

/// <summary>
/// Builds a complete effect from the unlit template for static models (ADR-0659). The shared includes of the engine are copied
/// in, so the effect stands alone: the project effect cache records one source, and a later engine does not break it. The same
/// code gives the same bytes, with <c>\n</c> line ends.
/// </summary>
public static class MaterialSurfaceTemplate
{
    /// <summary>The version written in generated effects: raise it when a change of the template should regenerate them.</summary>
    public const int Version = 1;

    private const string ResourcePrefix = "CasaEngine.MaterialGraphs.";
    private const string TemplateName = "UnlitStaticMesh.fxtemplate";

    public static string GetTechniqueName(MaterialSurfaceMode mode) => mode switch
    {
        MaterialSurfaceMode.Opaque => "Opaque",
        MaterialSurfaceMode.Masked => "AlphaTest",
        _ => "Transparent",
    };

    public static string Build(MaterialSurfaceCode surface)
    {
        ArgumentNullException.ThrowIfNull(surface);

        string technique = GetTechniqueName(surface.Mode);
        var techniques = new StringBuilder();
        techniques.Append("TECHNIQUE(").Append(technique).Append(", VS_Surface, PS_Surface)\n");
        if (surface.UsesVertexColor)
        {
            techniques.Append("TECHNIQUE(").Append(technique).Append("_VertexColor, VS_SurfaceVertexColor, PS_Surface)\n");
        }

        var effect = new StringBuilder();
        AppendDefine(effect, "SURFACE_MASKED", surface.Mode == MaterialSurfaceMode.Masked);
        AppendDefine(effect, "SURFACE_ADDITIVE", surface.Mode == MaterialSurfaceMode.Additive);
        AppendDefine(effect, "SURFACE_EMISSIVE", surface.UsesEmissive);
        AppendDefine(effect, "SURFACE_VERTEX_COLOR", surface.UsesVertexColor);

        foreach (string line in ReadResource(TemplateName).Split('\n'))
        {
            if (line.StartsWith("#include \"", StringComparison.Ordinal))
            {
                effect.Append(ReadResource(line.Split('"')[1]).TrimEnd('\n')).Append('\n');
            }
            else if (line == "//@@PARAMETERS")
            {
                AppendBlock(effect, surface.Parameters);
            }
            else if (line == "//@@SURFACE")
            {
                AppendBlock(effect, surface.Body);
            }
            else if (line == "//@@TECHNIQUES")
            {
                effect.Append(techniques);
            }
            else
            {
                effect.Append(line).Append('\n');
            }
        }

        return effect.ToString().TrimEnd('\n') + "\n";
    }

    private static void AppendDefine(StringBuilder effect, string name, bool value)
        => effect.Append("#define ").Append(name).Append(value ? " 1\n" : " 0\n");

    private static void AppendBlock(StringBuilder effect, string block)
    {
        if (!string.IsNullOrEmpty(block))
        {
            effect.Append(Normalize(block).TrimEnd('\n')).Append('\n');
        }
    }

    private static string Normalize(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    private static string ReadResource(string name)
    {
        using Stream stream = typeof(MaterialSurfaceTemplate).Assembly.GetManifestResourceStream(ResourcePrefix + name)
            ?? throw new InvalidOperationException($"The material template resource '{name}' is missing.");
        using var reader = new StreamReader(stream);
        return Normalize(reader.ReadToEnd());
    }
}
