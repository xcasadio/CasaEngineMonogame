using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The binding of the colour settings of the display image (ADR-0148) in <see cref="RenderPipeline"/>: the pure rule of the
/// flag that lets the tonemap shader skip the adjustment, and the text of <c>RenderPipeline.cs</c> that poses the four
/// uniforms. The pixels are checked on a real device by <c>ColorAdjustmentPipelineGpuTests</c>.
/// </summary>
public class ColorAdjustmentPipelineTests
{
    private const string PassedValues = "frame.Environment.Brightness, frame.Environment.Contrast, frame.Environment.ColorOffset);";

    [Fact]
    public void IsColorAdjustmentActive_IsFalseAtTheNeutralValues()
    {
        Assert.False(RenderPipeline.IsColorAdjustmentActive(1.0f, 1.0f, Vector3.Zero));
    }

    [Theory]
    [InlineData(0.95f, 1.0f, 0.0f, 0.0f, 0.0f)]
    [InlineData(1.0f, 1.05f, 0.0f, 0.0f, 0.0f)]
    [InlineData(1.0f, 1.0f, 0.027f, 0.0f, 0.0f)]
    [InlineData(1.0f, 1.0f, -0.027f, 0.0f, 0.0f)]
    [InlineData(1.0f, 1.0f, 0.0f, 0.0105f, 0.0f)]
    [InlineData(1.0f, 1.0f, 0.0f, -0.0105f, 0.0f)]
    [InlineData(1.0f, 1.0f, 0.0f, 0.0f, 0.0175f)]
    [InlineData(1.0f, 1.0f, 0.0f, 0.0f, -0.0175f)]
    public void IsColorAdjustmentActive_IsTrueAsSoonAsOneValueDiffers(float brightness, float contrast, float x, float y, float z)
    {
        Assert.True(RenderPipeline.IsColorAdjustmentActive(brightness, contrast, new Vector3(x, y, z)));
    }

    [Fact]
    public void DrawTonemap_PosesTheFourUniforms_AndTheFlagComesFromTheRule()
    {
        string body = ExtractDrawTonemapBody(ReadRenderPipeline());

        Assert.Contains(
            "float exposure,\n        float brightness, float contrast, Vector3 colorOffset)",
            ReadRenderPipeline().Substring(ReadRenderPipeline().IndexOf("private void DrawTonemap(", StringComparison.Ordinal)),
            StringComparison.Ordinal);
        Assert.Contains("SetParameter(ShaderParameterNames.Exposure, exposure);", body, StringComparison.Ordinal);
        Assert.Contains("SetParameter(ShaderParameterNames.ColorOffset, colorOffset);", body, StringComparison.Ordinal);
        Assert.Contains("SetParameter(ShaderParameterNames.Brightness, brightness);", body, StringComparison.Ordinal);
        Assert.Contains("SetParameter(ShaderParameterNames.Contrast, contrast);", body, StringComparison.Ordinal);

        string flagLine = Array.Find(
            body.Split('\n'),
            line => line.Contains("ShaderParameterNames.ColorAdjustmentActive", StringComparison.Ordinal));
        Assert.NotNull(flagLine);
        Assert.Contains("IsColorAdjustmentActive(brightness, contrast, colorOffset)", flagLine, StringComparison.Ordinal);
    }

    [Fact]
    public void TheTwoDrawTonemapCalls_KeepTheirBeginningAndPassTheFrameValuesInOrder()
    {
        string source = ReadRenderPipeline();
        const string beginning = "DrawTonemap(hdrTarget, viewRectangle.Width, viewRectangle.Height, frame.Environment.Tonemapper, frame.Environment.Exposure,";

        Assert.Equal(2, CountOccurrences(source, beginning));
        Assert.Equal(2, CountOccurrences(source, PassedValues));
    }

    private static string ExtractDrawTonemapBody(string source)
    {
        int start = source.IndexOf("private void DrawTonemap(", StringComparison.Ordinal);
        Assert.True(start >= 0, "DrawTonemap is missing");
        int open = source.IndexOf("\n    {", start, StringComparison.Ordinal);
        int close = source.IndexOf("\n    }", open, StringComparison.Ordinal);
        Assert.True(open > start && close > open, "the body of DrawTonemap could not be read");
        return source.Substring(open, close - open);
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static string ReadRenderPipeline()
    {
        return File.ReadAllText(Path.Combine(FindRepositoryRoot(), "CasaEngine", "Framework", "Rendering", "RenderPipeline.cs"))
            .Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.Editor.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Unable to locate the repository root from the test output directory.");
    }
}
