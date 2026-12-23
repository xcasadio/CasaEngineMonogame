using CasaEngine.EditorServices;
using CasaEngine.Framework.Splines;
using CasaEngine.Tests.UI;
using Xunit;

namespace CasaEngine.Tests.Splines;

/// <summary>The <c>.spline</c> file of the spline demo: valid, and as the engine writes it.</summary>
public class SplineDemoDataTests
{
    private static string DemoFile
        => Path.Combine(DemoScreenXamlTests.RepositoryRoot(), "CasaEngine.Demos", "Content", "Splines", "demo.spline");

    [Fact]
    public void TheDemoFile_HoldsWhatTheDemoShows()
    {
        var spline = SplineAsset.LoadFromFile(DemoFile).Spline;

        Assert.True(spline.Closed);
        Assert.Equal(SplineInterpolation.CatmullRom, spline.Interpolation);
        Assert.True(spline.PointCount > 4);
        Assert.True(spline.FindChannel("size") >= 0);
        Assert.Equal("covered", spline.GetRange(0).Name);
        Assert.Equal(2, spline.MarkerCount);
    }

    [Fact]
    public void TheDemoFile_IsWrittenAgainAsItIs()
    {
        Assert.True(EditorAssetWriterService.TrySerializeAsset(SplineAsset.LoadFromFile(DemoFile), out var root));

        Assert.Equal(File.ReadAllText(DemoFile).ReplaceLineEndings().TrimEnd(), root.ToString().ReplaceLineEndings());
    }
}
