using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Assets;
using CasaEngine.Shaders;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>What stops a graph from giving its files.</summary>
/// <param name="NodeId">The node at fault, or null when the fault is not in a node.</param>
public sealed record MaterialGraphError(string NodeId, string Message);

/// <summary>
/// The first half of a save (ADR-0659): the graph is checked, translated and compiled, and nothing of the project is
/// written. It works on a copy of the graph, so what is saved is what was compiled even when the graph changes afterwards.
/// </summary>
public sealed partial class MaterialGraphBuild
{
    /// <summary>Above this many instructions added to the empty template, a graph is warned about.</summary>
    public const int InstructionWarning = 128;

    private static readonly ConcurrentDictionary<MaterialSurfaceMode, int> EmptyTemplateInstructions = new();

    private MaterialGraphBuild(MaterialGraph graph)
    {
        Graph = graph;
        Snapshot = graph.Copy();
    }

    /// <summary>The graph that was given: a save gives it the ids of the generated files.</summary>
    public MaterialGraph Graph { get; }

    /// <summary>The graph as it was compiled, which is what a save writes.</summary>
    internal MaterialGraph Snapshot { get; }

    /// <summary>The <c>.materialgraph</c> file, relative to the project.</summary>
    public string GraphFile { get; private set; }

    public bool Succeeded => Errors.Count == 0;

    /// <summary>True when the errors are those of the validation of the graph: nothing was compiled.</summary>
    public bool RefusedByValidation { get; private set; }

    public List<MaterialGraphError> Errors { get; } = [];

    public List<string> Warnings { get; } = [];

    /// <summary>The ids of the two generated files: the ones of the graph, or new ones on a first generation.</summary>
    public Guid ShaderAssetId { get; private set; }

    public Guid DefinitionAssetId { get; private set; }

    /// <summary>The complete text of the <c>.fx</c> file, header included. Null when the graph has errors.</summary>
    public string Effect { get; private set; }

    /// <summary>The text of the <c>.matdef</c> file.</summary>
    public string Definition { get; private set; }

    /// <summary>The material type the graph gives. Null when the graph has errors.</summary>
    public ProjectMaterialDefinition Type { get; private set; }

    /// <summary>The compiled effect. Null when the graph has errors.</summary>
    public byte[] ByteCode { get; private set; }

    /// <summary>The instructions of the pixel program that the graph adds to the empty template. Not a duration.</summary>
    public int AddedInstructions { get; private set; }

    /// <param name="graphFile">
    /// The <c>.materialgraph</c> file, relative to the project. Its name is the name of the material type.
    /// </param>
    /// <param name="workFolder">A folder for the files of the compiler, for instance under the <c>.cache</c> of the project.</param>
    public static MaterialGraphBuild Create(MaterialGraph graph, string graphFile, string workFolder, CancellationToken cancellation = default)
        => Create(graph, graphFile, workFolder, source => Compile(workFolder, source, cancellation));

    /// <summary>
    /// The same as <see cref="Create(MaterialGraph,string,string,CancellationToken)"/>, with the compilation off the calling
    /// thread. The graph and the catalog are read before it returns, so the graph can be edited while it compiles.
    /// </summary>
    public static Task<MaterialGraphBuild> CreateAsync(MaterialGraph graph, string graphFile, string workFolder, CancellationToken cancellation = default)
    {
        var build = Prepare(graph, graphFile, workFolder);
        return Task.Run(() => Run(build, source => Compile(workFolder, source, cancellation)), cancellation);
    }

    internal static MaterialGraphBuild Create(MaterialGraph graph, string graphFile, string workFolder, Func<string, byte[]> compile)
        => Run(Prepare(graph, graphFile, workFolder), compile);

    // The part that reads what others change: the graph and the catalog.
    private static MaterialGraphBuild Prepare(MaterialGraph graph, string graphFile, string workFolder)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentException.ThrowIfNullOrWhiteSpace(graphFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(workFolder);

        return new MaterialGraphBuild(graph)
        {
            GraphFile = graphFile,
            ShaderAssetId = IdOf(graph.ShaderAssetId, Path.ChangeExtension(graphFile, ".fx")),
            DefinitionAssetId = IdOf(graph.DefinitionAssetId, Path.ChangeExtension(graphFile, ".matdef")),
        };
    }

    // The id of a generated file: the one the graph names while the catalog knows it, else the one of the catalogued file
    // beside the graph, so that a file never gets a second entry, else the one of the graph or a new one.
    private static Guid IdOf(Guid named, string besideTheGraph)
    {
        if (named != Guid.Empty && AssetCatalog.Get(named) != null)
        {
            return named;
        }

        var beside = AssetCatalog.FindByFileName(besideTheGraph)
            ?? AssetCatalog.FindByFileName(besideTheGraph.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        return beside?.Id ?? (named != Guid.Empty ? named : Guid.NewGuid());
    }

    private static MaterialGraphBuild Run(MaterialGraphBuild build, Func<string, byte[]> compile)
    {
        var graph = build.Snapshot;
        var name = Path.GetFileNameWithoutExtension(build.GraphFile);
        if (graph.ReadOnlyReason != null)
        {
            build.Errors.Add(new MaterialGraphError(null, graph.ReadOnlyReason));
            return build;
        }

        var validation = MaterialGraphValidation.Validate(graph);
        build.Warnings.AddRange(validation.Problems.Where(problem => !problem.Blocks).Select(problem => problem.Message));
        if (!validation.CanGenerate)
        {
            build.RefusedByValidation = true;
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
        build.Type = translation.Definition;
        build.ByteCode = code;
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
        var root = JsonHelper.ParseObject(MaterialGraphJsonSerializer.Save(graph));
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
