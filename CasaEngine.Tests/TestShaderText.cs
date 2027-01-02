namespace CasaEngine.Tests;

/// <summary>The text of the engine sources the shader coverage tests look into, with <c>\n</c> line ends.</summary>
internal static class TestShaderText
{
    /// <summary>A file of <c>CasaEngine/Content/Shaders</c>.</summary>
    public static string Read(string shaderFileName) => ReadEngineFile("Content", "Shaders", shaderFileName);

    /// <summary>A file of the <c>CasaEngine</c> project, given by its path segments.</summary>
    public static string ReadEngineFile(params string[] segments)
        => File.ReadAllText(Path.Combine([TestRepository.FindRoot(), "CasaEngine", .. segments])).Replace("\r\n", "\n");
}
