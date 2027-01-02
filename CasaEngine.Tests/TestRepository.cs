namespace CasaEngine.Tests;

/// <summary>The repository the tests run from.</summary>
internal static class TestRepository
{
    private static readonly string[] Solutions = ["CasaEngine.MonoGame.sln", "CasaEngine.Editor.MonoGame.sln"];

    /// <summary>The first folder above the test output that holds a solution file of the engine.</summary>
    public static string FindRoot()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (Solutions.Any(solution => File.Exists(Path.Combine(folder.FullName, solution))))
            {
                return folder.FullName;
            }
        }

        throw new DirectoryNotFoundException(
            $"The CasaEngine repository root (the folder with {string.Join(" or ", Solutions)}) was not found above {AppContext.BaseDirectory}.");
    }
}
