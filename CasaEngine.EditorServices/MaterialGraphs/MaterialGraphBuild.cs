using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Shaders;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>What stops a graph from giving its files.</summary>
/// <param name="NodeId">The node at fault, or null when the fault is not in a node.</param>
public sealed record MaterialGraphError(string NodeId, string Message);

/// <summary>
/// The first half of a save (ADR-0659): the graph is checked, translated and compiled, and nothing of the project is
/// written. It touches no shared state, so it can run outside the game thread on a graph that nothing changes meanwhile.
/// </summary>
public sealed partial class MaterialGraphBuild
{
    /// <summary>Above this many instructions added to the empty template, a graph is warned about.</summary>
    public const int InstructionWarning = 128;

    private static readonly ConcurrentDictionary<MaterialSurfaceMode, int> EmptyTemplateInstructions = new();

    private MaterialGraphBuild(MaterialGraph graph) => Graph = graph;

    public MaterialGraph Graph { get; }

    public bool Succeeded => Errors.Count == 0;

    public List<MaterialGraphError> Errors { get; } = [];

    public List<string> Warnings { get; } = [];

    /// <summary>The ids of the two generated files: the ones of the graph, or new ones on a first generation.</summary>
    public Guid ShaderAssetId { get; private set; }

    public Guid DefinitionAssetId { get; private set; }

    /// <summary>The complete text of the <c>.fx</c> file, header included. Null when the graph has errors.</summary>
    public string Effect { get; private set; }

    /// <summary>The text of the <c>.matdef</c> file.</summary>
    public string Definition { get; private set; }

    /// <summary>The instructions of the pixel program that the graph adds to the empty template. Not a duration.</summary>
    public int AddedInstructions { get; private set; }

    /// <param name="name">The name of the material type.</param>
    /// <param name="workFolder">A folder for the files of the compiler, for instance under the <c>.cache</c> of the project.</param>
    public static MaterialGraphBuild Create(MaterialGraph graph, string name, string workFolder, CancellationToken cancellation = default)
        => Create(graph, name, workFolder, source => Compile(workFolder, source, cancellation));

    internal static MaterialGraphBuild Create(MaterialGraph graph, string name, string workFolder, Func<string, byte[]> compile)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentException.ThrowIfNullOrWhiteSpace(workFolder);

        var build = new MaterialGraphBuild(graph)
        {
            ShaderAssetId = graph.ShaderAssetId != Guid.Empty ? graph.ShaderAssetId : Guid.NewGuid(),
            DefinitionAssetId = graph.DefinitionAssetId != Guid.Empty ? graph.DefinitionAssetId : Guid.NewGuid(),
        };

        if (graph.ReadOnlyReason != null)
        {
            build.Errors.Add(new MaterialGraphError(null, graph.ReadOnlyReason));
            return build;
        }

        var validation = MaterialGraphValidation.Validate(graph);
        build.Warnings.AddRange(validation.Problems.Where(problem => !problem.Blocks).Select(problem => problem.Message));
        if (!validation.CanGenerate)
        {
            build.Errors.AddRange(validation.Problems.Where(problem => problem.Blocks)
                .Select(problem => new MaterialGraphError(problem.NodeId, problem.Message)));
            return build;
        }

        var translation = MaterialGraphTranslator.Translate(graph, name, build.ShaderAssetId);
        var json = new JObject();
        ProjectMaterialDefinitionJsonWriter.Save(translation.Definition, json);
        string definition = MaterialGraphFileHeader.Normalize(json.ToString()) + "\n";
        string effect = MaterialGraphFileHeader.Write(translation.Effect, GraphHash(graph), definition);

        byte[] code;
        try
        {
            code = compile(effect);
        }
        catch (Exception exception) when (exception is InvalidOperationException or TimeoutException)
        {
            build.Errors.AddRange(ReadErrors(exception.Message, translation));
            return build;
        }

        string technique = MaterialSurfaceTemplate.GetTechniqueName(graph.Surface);
        try
        {
            int empty = EmptyTemplateInstructions.GetOrAdd(graph.Surface, mode => CompiledEffectInstructions.CountPixelProgram(
                compile(MaterialSurfaceTemplate.Build(new MaterialSurfaceCode(mode, string.Empty, string.Empty))),
                MaterialSurfaceTemplate.GetTechniqueName(mode)));
            build.AddedInstructions = Math.Max(0, CompiledEffectInstructions.CountPixelProgram(code, technique) - empty);
        }
        catch (Exception exception) when (exception is InvalidOperationException or TimeoutException or ArgumentException)
        {
            build.Warnings.Add($"The instructions of the graph could not be counted: {exception.Message}");
        }

        if (build.AddedInstructions > InstructionWarning)
        {
            build.Warnings.Add(
                $"The graph adds {build.AddedInstructions.ToString(CultureInfo.InvariantCulture)} pixel instructions: above {InstructionWarning} it may be slow.");
        }

        build.Effect = effect;
        build.Definition = definition;
        return build;
    }

    /// <summary>
    /// The errors of a failed compilation of the file this build writes, each on the node that wrote the faulty line, or on
    /// none when the line is of the template.
    /// </summary>
    internal static IEnumerable<MaterialGraphError> ReadErrors(string diagnostics, MaterialGraphTranslation translation)
    {
        var errors = new List<MaterialGraphError>();
        foreach (string line in diagnostics.Split('\n'))
        {
            var match = Diagnostic().Match(line);
            if (!match.Success)
            {
                continue;
            }

            int number = int.Parse(match.Groups["line"].Value, CultureInfo.InvariantCulture);
            string node = translation.NodeAtLine(number - MaterialGraphFileHeader.LineCount);
            string message = match.Groups["message"].Value.Trim();
            errors.Add(new MaterialGraphError(node, node != null ? message : $"Defect of the material template (line {number}): {message}"));
        }

        if (errors.Count == 0)
        {
            errors.Add(new MaterialGraphError(null, diagnostics.Trim()));
        }

        return errors;
    }

    // What the graph computes: neither the places of the boxes, nor the notes, nor the ids of the generated files.
    private static string GraphHash(MaterialGraph graph)
    {
        var root = JObject.Parse(MaterialGraphJsonSerializer.Save(graph));
        root.Remove("comments");
        root.Remove("shader_asset_id");
        root.Remove("definition_asset_id");
        foreach (var node in root["nodes"]!.Children<JObject>())
        {
            node.Remove("position");
        }

        return MaterialGraphFileHeader.Hash(root.ToString(Newtonsoft.Json.Formatting.None));
    }

    private static byte[] Compile(string workFolder, string source, CancellationToken cancellation)
    {
        string folder = Path.Combine(workFolder, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string file = Path.Combine(folder, "MaterialGraph.fx");
            File.WriteAllText(file, source);
            return ShaderCompiler.Compile(file, string.Empty, TargetPlatform.DesktopGL, cancellation: cancellation).ByteCode;
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [GeneratedRegex(@"\((?<line>\d+)(?:,[\d\-,]+)?\)\s*:\s*(?<message>.+)$")]
    private static partial Regex Diagnostic();
}
