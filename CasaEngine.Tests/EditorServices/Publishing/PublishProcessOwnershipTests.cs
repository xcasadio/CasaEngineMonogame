using System.Diagnostics;
using CasaEngine.EditorServices.Scripting;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>
/// Only what a publication starts stops with the editor. An ordinary build may start the shared compiler of the machine,
/// which the builds of others use: it must outlive the editor.
/// </summary>
public sealed class PublishProcessOwnershipTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("casaengine-ownership-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyABuildOfAPublicationStopsWithTheEditor(bool ofAPublication)
    {
        // Stands for the compiler: it lives long enough to be looked at, and builds nothing.
        var compiler = Path.Combine(_folder, "compiler.cmd");
        File.WriteAllText(compiler, "@ping -n 2 127.0.0.1 >nul\r\n");
        var project = Path.Combine(_folder, "Game.csproj");
        File.WriteAllText(project, "<Project />");
        bool? adopted = null;

        EditorScriptBuildService.BuildWithCompiler(
            compiler, project, Path.Combine(_folder, "out"), timeoutMilliseconds: 30000,
            ownedByPublication: ofAPublication, started: process => adopted = ChildProcess.IsAdopted(process));

        Assert.Equal(ofAPublication, adopted);
    }
}
