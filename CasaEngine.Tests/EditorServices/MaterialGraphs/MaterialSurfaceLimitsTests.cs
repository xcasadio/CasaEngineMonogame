using System.Diagnostics;
using System.Text;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Shaders;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>The instruction counter, and the measures of the surface template against the limits of the change (ADR-0659).</summary>
public sealed class MaterialSurfaceLimitsTests(ITestOutputHelper output)
{
    [Fact]
    public void TheCounter_CountsTheInstructionsOfMain_AndNothingElse()
    {
        const string program = """
            #ifdef GL_ES
            precision mediump float;
            #endif
            uniform vec4 c;
            void main()
            {
            	float a;

            	a = c.x;
            	if (a < 0.0) {
            		discard;
            	} else {
            		a = a * 2.0;
            	}
            	if (any(lessThan(vec3(a), vec3(0.0)))) discard;
            	gl_FragColor = vec4(a);
            }
            """;

        Assert.Equal(7, CompiledEffectInstructions.CountMain(program));
    }

    [Fact]
    public void TheCounter_ReadsTheProgramOfEachTechnique_TheSameForTwoCompilations()
    {
        byte[] first = Compile(UnlitTextureSource());
        byte[] second = Compile(UnlitTextureSource());

        int textured = CompiledEffectInstructions.CountPixelProgram(first, "Unlit_Textured");
        int colored = CompiledEffectInstructions.CountPixelProgram(first, "Unlit_Colored");

        Assert.Equal(textured, CompiledEffectInstructions.CountPixelProgram(second, "Unlit_Textured"));
        Assert.True(textured > colored && colored > 0, $"textured {textured}, colored {colored}");
        Assert.Throws<ArgumentException>(() => CompiledEffectInstructions.CountPixelProgram(first, "Missing"));
    }

    /// <summary>Run by hand, on a machine at rest: does nothing unless CASAENGINE_MEASURE_SURFACE is set.</summary>
    [Fact]
    public void MeasureTheTemplate_WhenAskedByTheEnvironment()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CASAENGINE_MEASURE_SURFACE")))
        {
            return;
        }

        var report = new StringBuilder();
        int unlit = CompiledEffectInstructions.CountPixelProgram(Compile(UnlitTextureSource()), "Unlit_Textured");
        int equivalent = CompiledEffectInstructions.CountPixelProgram(Compile(MaterialSurfaceTemplate.Build(MaterialSurfaceSamples.Unlit())), "Opaque");
        int heavy = CompiledEffectInstructions.CountPixelProgram(Compile(MaterialSurfaceTemplate.Build(MaterialSurfaceSamples.Heavy())), "Transparent");
        report.AppendLine($"instructions: Unlit_Textured {unlit}, equivalent surface {equivalent}, heavy surface {heavy}");

        string root = Directory.CreateTempSubdirectory("casaengine-surface-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(root, "Heavy.fx"), MaterialSurfaceTemplate.Build(MaterialSurfaceSamples.Heavy()));
            Assert.True(ProjectEffectCache.Compile(root, "Heavy.fx", TargetPlatform.DesktopGL).Succeeded);

            var times = new double[10];
            for (int index = 0; index < times.Length; index++)
            {
                var watch = Stopwatch.StartNew();
                Assert.True(ProjectEffectCache.Compile(root, "Heavy.fx", TargetPlatform.DesktopGL).Succeeded);
                times[index] = watch.Elapsed.TotalSeconds;
            }

            report.AppendLine("seconds: " + string.Join(" ", times.Select(time => time.ToString("0.00"))));
            Array.Sort(times);
            report.AppendLine($"median {(times[4] + times[5]) / 2:0.00} s, maximum {times[^1]:0.00} s");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }

        output.WriteLine(report.ToString());
    }

    private static byte[] Compile(string effect)
    {
        string root = Directory.CreateTempSubdirectory("casaengine-surface-").FullName;
        try
        {
            string file = Path.Combine(root, "Effect.fx");
            File.WriteAllText(file, effect);
            return ShaderCompiler.Compile(file, string.Empty, TargetPlatform.DesktopGL).ByteCode!;
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    // UnlitTexture.fx of the repository with its includes, as one text.
    private static string UnlitTextureSource()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        string shaders = Path.Combine(directory.FullName, "CasaEngine", "Content", "Shaders");
        return string.Join('\n', File.ReadAllLines(Path.Combine(shaders, "UnlitTexture.fx"))
            .Select(line => line.StartsWith("#include \"", StringComparison.Ordinal)
                ? File.ReadAllText(Path.Combine(shaders, line.Split('"')[1]))
                : line));
    }
}
