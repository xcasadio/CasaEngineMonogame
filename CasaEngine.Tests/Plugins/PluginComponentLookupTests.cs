using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>A private dependency of a plugin never changes how components are found, in the game as in the editor (ADR-0406).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginComponentLookupTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADependencyWithTypesThatDoNotLoad_LeavesTheComponentsAsTheyWere(bool isEditor)
    {
        string name = isEditor ? "LookupEditor" : "LookupGame";
        using var project = new PluginTestProject();
        var manager = new PluginManager { IsCollectible = isEditor };
        string elsewhere = Path.Combine(project.Path, "Elsewhere");
        string binaries = Path.Combine(project.Path, "Plugins", name, "Binaries", "Runtime");
        string missing = PluginTestCompiler.Compile(elsewhere, name + "Missing", "public class MissingBase { }");
        string dependency = PluginTestCompiler.Compile(binaries, name + "Library",
            $"public class {name}Broken : MissingBase {{ }} public class {name}Tool {{ public static int Value => 7; }}", missing);
        project.AddPlugin(name, $$"""
            public class {{name}}Component : CasaEngine.Framework.Scene.Entities.Components.SceneComponent
            {
                public int Value => {{name}}Tool.Value;
                public override CasaEngine.Framework.Scene.Entities.Components.EntityComponent Clone() => new {{name}}Component();
            }
            """, null, dependency);
        try
        {
            manager.Load(project.Settings, project.Path);

            Assert.Equal(typeof(LightComponent), ElementFactory.FindTypeBySimpleName(nameof(LightComponent)));
            Assert.NotNull(ElementFactory.FindTypeBySimpleName(name + "Component"));
            Assert.Null(ElementFactory.FindTypeBySimpleName(name + "Tool"));
        }
        finally
        {
            manager.Unload();
        }

        Assert.Null(ElementFactory.FindTypeBySimpleName(name + "Component"));
    }
}
