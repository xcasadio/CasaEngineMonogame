using System.Reflection;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The mgfxc embedded in <c>CasaEngine.Shaders/mgfxc/</c> (ADR-0522) is the one of the MonoGame the engine runs on: an effect
/// compiled by the editor and the same effect built with the content pipeline must be the same code.
/// </summary>
public sealed class EmbeddedShaderCompilerTests
{
    [Theory]
    [InlineData("mgfxc.dll")]
    [InlineData("MonoGame.Framework.dll")]
    public void TheEmbeddedCompiler_HasTheVersionOfMonoGame(string file)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "mgfxc", file);

        Assert.Equal(typeof(Game).Assembly.GetName().Version, AssemblyName.GetAssemblyName(path).Version);
    }
}
