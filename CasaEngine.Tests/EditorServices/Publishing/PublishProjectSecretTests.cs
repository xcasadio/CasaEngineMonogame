using CasaEngine.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>project.json is published: a field whose name says it is a key or a password is reported.</summary>
public sealed class PublishProjectSecretTests : IDisposable
{
    private readonly PublishProject _project = new();

    public void Dispose() => _project.Dispose();

    [Theory]
    [InlineData("""{ "ProjectName": "Sample", "ApiKey": "hunter2" }""", "ApiKey")]
    [InlineData("""{ "ProjectName": "Sample", "Online": { "api_key": "hunter2" } }""", "Online.api_key")]
    [InlineData("""{ "ProjectName": "Sample", "Servers": [ { "Password": "hunter2" } ] }""", "Servers[0].Password")]
    [InlineData("""{ "ProjectName": "Sample", "ClientSecret": "hunter2" }""", "ClientSecret")]
    [InlineData("""{ "ProjectName": "Sample", "access-token": "hunter2" }""", "access-token")]
    public void AFieldNamedLikeASecretIsReportedWithoutItsValue(string project, string path)
    {
        File.WriteAllText(_project.ProjectFile, project);

        var field = Assert.Single(PublishPlan.Create(_project.ProjectFile).SecretFields);

        Assert.Equal(path, field);
        Assert.DoesNotContain("hunter2", field, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{ "ProjectName": "Sample", "ApiKey": "" }""")]
    [InlineData("""{ "ProjectName": "Sample", "PasswordMinLength": 8, "SecretLevel": "cave", "KeyboardLayout": "fr" }""")]
    [InlineData("""{ "ProjectName": "Sample", "Password": false }""")]
    public void OtherFieldsAreNotReported(string project)
    {
        File.WriteAllText(_project.ProjectFile, project);

        Assert.Empty(PublishPlan.Create(_project.ProjectFile).SecretFields);
    }
}
