using System.Runtime.InteropServices;
using CasaEngine.Engine.Plugins;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CasaEngine.Tests.Plugins;

/// <summary>Compiles small plugin modules that reference each other, and writes their manifests.</summary>
internal static class PluginTestCompiler
{
    /// <summary>Compiles <paramref name="source"/> into <c>directory/assemblyName.dll</c> against the engine and <paramref name="references"/>.</summary>
    public static string Compile(string directory, string assemblyName, string source, params string[] references)
    {
        string runtimeDirectory = RuntimeEnvironment.GetRuntimeDirectory();
        var metadata = new List<string>
        {
            typeof(object).Assembly.Location,
            Path.Combine(runtimeDirectory, "System.Runtime.dll"),
            Path.Combine(runtimeDirectory, "System.Collections.dll"),
            Path.Combine(runtimeDirectory, "netstandard.dll"),
            typeof(IPlugin).Assembly.Location,
            typeof(Microsoft.Xna.Framework.Vector3).Assembly.Location,
            typeof(Newtonsoft.Json.Linq.JObject).Assembly.Location,
        };
        metadata.AddRange(references);

        var compilation = CSharpCompilation.Create(
            assemblyName,
            new[] { CSharpSyntaxTree.ParseText(source) },
            metadata.Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        Directory.CreateDirectory(directory);
        string assemblyPath = Path.Combine(directory, assemblyName + ".dll");
        var result = compilation.Emit(assemblyPath);
        if (!result.Success)
        {
            throw new InvalidOperationException("Test plugin compilation failed:" + Environment.NewLine
                + string.Join(Environment.NewLine, result.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)));
        }

        return assemblyPath;
    }
}
