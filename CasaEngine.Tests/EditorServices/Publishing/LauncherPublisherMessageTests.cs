using CasaEngine.EditorServices.Publishing;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Publishing;

/// <summary>A failed publication of the launcher gives what the error output says before the rest.</summary>
public sealed class LauncherPublisherMessageTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("casa-publish-message-").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    // A host that finds no SDK lists the installed ones on the output and gives the reason on the error output. The two
    // are read apart, so the list may arrive first: it must not push the reason out of the reported lines.
    [Theory]
    [InlineData("installed SDK", "A compatible SDK was not found.")]
    [InlineData("error in list", "error NETSDK1045: the SDK does not support the target.")]
    public void ALongOutputBeforeTheErrorOutput_StillReportsTheErrorOutputFirst(string listed, string reason)
    {
        string compiler = Path.Combine(_directory, "compiler.cmd");
        File.WriteAllText(compiler, "@echo off\r\n"
            + $"for /L %%i in (1,1,30) do echo {listed} %%i\r\n"
            + "ping -n 2 127.0.0.1 >nul\r\n"
            + $"echo {reason} 1>&2\r\n"
            + "exit /b 1\r\n");

        var exception = Assert.Throws<PublishException>(
            () => LauncherPublisher.Run([], _directory, CancellationToken.None, compiler));

        Assert.StartsWith($"The launcher does not publish:{Environment.NewLine}{reason}", exception.Message);
        Assert.Contains($"{listed} 19", exception.Message);
        Assert.DoesNotContain($"{listed} 20", exception.Message);
    }
}
