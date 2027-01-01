using CasaEngine.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

public sealed partial class GamePublisherTests
{
    // Such a folder is still not replaced, but the author must not be told that the tool did not make it.
    [Fact]
    public void APublicationInAnotherMarkerFormatIsNamedAsSuchAndNothingIsErased()
    {
        const string marker = """{ "Name": "Sample", "FormatVersion": 2, "Files": [ "Sample.exe" ] }""";
        var output = Directory.CreateDirectory(Path.Combine(_folder, "old")).FullName;
        File.WriteAllText(Path.Combine(output, "publication.json"), marker);
        File.WriteAllText(Path.Combine(output, "Sample.exe"), "old");

        var error = Assert.Throws<PublishException>(
            () => Publisher().Publish(new GamePublishRequest(_project.ProjectFile, output, Engine)));

        Assert.Contains("version 2", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("is not a publication", error.Message, StringComparison.Ordinal);
        Assert.Equal("old", File.ReadAllText(Path.Combine(output, "Sample.exe")));
    }
}
