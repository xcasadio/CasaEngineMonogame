using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>A project written to a temporary folder.</summary>
internal sealed class PublishProject : IDisposable
{
    private readonly List<string> _catalogue = [];

    public PublishProject(string projectName = "Sample")
    {
        Root = Directory.CreateTempSubdirectory("casaengine-publish-").FullName;
        ProjectFile = Write("Sample.json", new JObject { ["ProjectName"] = projectName }.ToString());
        SaveCatalogue();
    }

    public string Root { get; }

    public string ProjectFile { get; }

    public string Write(string relativePath, string content = "x")
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public void Asset(string relativePath, bool write = true)
    {
        if (write)
        {
            Write(relativePath);
        }

        _catalogue.Add(relativePath.Replace('/', '\\'));
        SaveCatalogue();
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);

    private void SaveCatalogue()
    {
        var entries = new JArray(_catalogue.Select((file, index) => new JObject
        {
            ["id"] = $"00000000-0000-0000-0000-{index + 1:D12}",
            ["file_name"] = file,
        }));
        File.WriteAllText(Path.Combine(Root, "AssetInfos.json"), new JObject { ["asset_infos"] = entries }.ToString());
    }
}
