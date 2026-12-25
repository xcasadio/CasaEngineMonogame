using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Shaders;
using Xunit;

namespace CasaEngine.Tests.Rendering;

public sealed class ShaderDependencyIndexTests : IDisposable
{
    private readonly string _contentRootDirectory;

    public ShaderDependencyIndexTests()
    {
        _contentRootDirectory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame_ShaderDeps", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_contentRootDirectory);
    }

    [Fact]
    public void GetAffectedRootShaders_ReturnsAllRootsForNestedSharedInclude()
    {
        WriteRelativeFile("Shaders/LitForward.fx", "#include \"Includes/Common.fxh\"\n");
        WriteRelativeFile("Shaders/SkyCubemap.fx", "#include \"Includes/Common.fxh\"\n");
        WriteRelativeFile("Shaders/ShadowDepth.fx", "#include \"Macros.fxh\"\n");
        WriteRelativeFile("Shaders/Includes/Common.fxh", "#include \"Nested/Lighting.fxh\"\n");
        WriteRelativeFile("Shaders/Includes/Nested/Lighting.fxh", "float4 LightingValue;\n");
        WriteRelativeFile("Shaders/Macros.fxh", "float4 MacroValue;\n");

        var dependencyIndex = new ShaderDependencyIndex(
            _contentRootDirectory,
            new[]
            {
                "Shaders/LitForward.fx",
                "Shaders/SkyCubemap.fx",
                "Shaders/ShadowDepth.fx",
            });

        var affectedRoots = Sort(dependencyIndex.GetAffectedRootShaders("Shaders/Includes/Nested/Lighting.fxh"));

        Assert.Equal(2, affectedRoots.Count);
        Assert.Equal("Shaders/LitForward.fx", affectedRoots[0]);
        Assert.Equal("Shaders/SkyCubemap.fx", affectedRoots[1]);
    }

    [Fact]
    public void GetAffectedRootShaders_KeepsMissingIncludeDependencyForFutureCreates()
    {
        WriteRelativeFile("Shaders/LitForward.fx", "#include \"Includes/Missing.fxh\"\n");

        var dependencyIndex = new ShaderDependencyIndex(
            _contentRootDirectory,
            new[]
            {
                "Shaders/LitForward.fx",
            });

        var affectedRoots = dependencyIndex.GetAffectedRootShaders("Shaders/Includes/Missing.fxh");
        string affectedRoot = Assert.Single(affectedRoots);

        Assert.Equal("Shaders/LitForward.fx", affectedRoot);
    }

    [Fact]
    public void GetDependencies_EndsOnACycleAcrossFolders()
    {
        WriteCycle();

        var dependencies = Sort(new ShaderDependencyIndex(_contentRootDirectory, Array.Empty<string>()).GetDependencies("fx/S.fx"));

        Assert.Equal(new[] { "a/a.fxh", "b/b.fxh" }, dependencies);
    }

    [Fact]
    public void Rebuild_EndsOnACycleAcrossFolders()
    {
        WriteCycle();

        var dependencyIndex = new ShaderDependencyIndex(_contentRootDirectory, new[] { "fx/S.fx" });

        Assert.Equal("fx/S.fx", Assert.Single(dependencyIndex.GetAffectedRootShaders("b/b.fxh")));
        Assert.Equal("fx/S.fx", Assert.Single(dependencyIndex.GetAffectedRootShaders("B/B.fxh")));
    }

    [Fact]
    public void GetDependencies_EndsOnACycleThatLeavesTheRoot()
    {
        string root = Path.Combine(_contentRootDirectory, "root");
        WriteRelativeFile("root/S.fx", "#include \"../out/a.fxh\"\n");
        WriteRelativeFile("out/a.fxh", "#include \"./b.fxh\"\n");
        WriteRelativeFile("out/b.fxh", "#include \"../OUT/a.fxh\"\n");

        var dependencies = Sort(new ShaderDependencyIndex(root, Array.Empty<string>()).GetDependencies("S.fx"));

        Assert.Equal(2, dependencies.Count);
        Assert.Equal("../out/a.fxh", dependencies[0]);
        Assert.Equal("../out/b.fxh", dependencies[1]);
    }

    [Theory]
    [InlineData("#include\"Common.fxh\"")]
    [InlineData("  # include \"Common.fxh\"")]
    [InlineData("/* shared */ #include \"Common.fxh\"")]
    public void GetDependencies_ReadsTheSpellingsOfAnInclude(string line)
    {
        WriteRelativeFile("fx/S.fx", line + "\n");

        var dependencies = new ShaderDependencyIndex(_contentRootDirectory, Array.Empty<string>()).GetDependencies("fx/S.fx");

        Assert.Equal("fx/Common.fxh", Assert.Single(dependencies));
    }

    public void Dispose()
    {
        if (Directory.Exists(_contentRootDirectory))
        {
            Directory.Delete(_contentRootDirectory, true);
        }
    }

    private void WriteRelativeFile(string relativePath, string content)
    {
        string fullPath = Path.Combine(
            _contentRootDirectory,
            relativePath.Replace('/', Path.DirectorySeparatorChar));
        string directory = Path.GetDirectoryName(fullPath) ?? throw new InvalidOperationException("Shader test file path must have a directory.");
        Directory.CreateDirectory(directory);
        File.WriteAllText(fullPath, content);
    }

    // Legal for mgfxc: the guards end the cycle there.
    private void WriteCycle()
    {
        WriteRelativeFile("fx/S.fx", "#include \"../a/a.fxh\"\n");
        WriteRelativeFile("a/a.fxh", "#ifndef A\n#define A\n#include \"../b/b.fxh\"\n#endif\n");
        WriteRelativeFile("b/b.fxh", "#ifndef B\n#define B\n#include \"../a/a.fxh\"\nfloat4 Broken(\n#endif\n");
    }

    private static List<string> Sort(IReadOnlyCollection<string> values)
    {
        var sortedValues = new List<string>(values);
        sortedValues.Sort(StringComparer.OrdinalIgnoreCase);
        return sortedValues;
    }
}