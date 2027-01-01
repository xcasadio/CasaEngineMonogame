using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>A project written to a temporary folder.</summary>
internal sealed class PublishProject : IDisposable
{
    private readonly List<string> _catalogue = [];
    private readonly List<string> _links = [];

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

    /// <summary>Makes <paramref name="relativePath"/> a junction to a folder outside the project.</summary>
    public void Link(string relativePath, string target)
    {
        var link = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        using var process = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
            })!;
        process.WaitForExit();
        Xunit.Assert.Equal(0, process.ExitCode);
        _links.Add(link);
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

    public void Dispose()
    {
        // The links first: what they lead to stays.
        _links.ForEach(Directory.Delete);
        Directory.Delete(Root, recursive: true);
    }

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
