using System.Globalization;
using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Splines;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Splines;

/// <summary>Writing of the <c>.spline</c> format: every float comes back with its bits (ADR-0391).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class SplineAssetRoundTripTests
{
    // The usual way of the engine reads this value back as 0x15AE43FE.
    private const int HardBits = 0x15AE43FD;

    private static string Write(SplineAsset asset)
    {
        Assert.True(EditorAssetWriterService.TrySerializeAsset(asset, out var root));
        return root.ToString();
    }

    private static SplineAsset CreateFullAsset()
    {
        var asset = SplineAsset.Parse(SplineAssetLoadTests.Example, "patrol.spline");
        var spline = asset.Spline;
        spline.Interpolation = SplineInterpolation.Bezier;
        spline.SetPoint(0, new SplinePoint(
            new Vector3(BitConverter.Int32BitsToSingle(HardBits), -0f, float.Epsilon),
            new Vector3(-0f, 0f, 0f),
            new Vector3(float.MaxValue, float.MinValue, -float.Epsilon)));
        spline.AddChannel("roll", -0f, SplineChannelInterpolation.CatmullRom);
        spline.AddChannel("surface", 0.1f, SplineChannelInterpolation.Step);
        spline.SetChannelValue(1, 2, 1e-40f);
        spline.AddRange(new SplineRange("covered", new SplineLocation(2, 1f / 3f), new SplineLocation(0, MathF.BitDecrement(1f))));
        spline.AddMarker(new SplineMarker("width", new Vector3(0.1f, 0.2f, 0.3f), -0f));
        return asset;
    }

    [Fact]
    public void AFullSpline_ComesBackBitForBit()
    {
        var asset = CreateFullAsset();

        var read = SplineAsset.Parse(Write(asset), "patrol.spline");

        Assert.True(read.Spline.ContentEquals(asset.Spline));
        Assert.Equal(asset.Id, read.Id);
        Assert.Equal(asset.Name, read.Name);
    }

    [Fact]
    public void AnyFiniteFloat_ComesBackBitForBit()
    {
        var bits = new List<int>
        {
            HardBits,
            BitConverter.SingleToInt32Bits(-0f),
            BitConverter.SingleToInt32Bits(0f),
            BitConverter.SingleToInt32Bits(float.Epsilon),
            BitConverter.SingleToInt32Bits(float.MaxValue),
            BitConverter.SingleToInt32Bits(float.MinValue),
        };
        var random = new Random(20261223);
        while (bits.Count < 100_008)
        {
            int candidate = unchecked((int)random.NextInt64(1L << 32));
            if (float.IsFinite(BitConverter.Int32BitsToSingle(candidate)))
            {
                bits.Add(candidate);
            }
        }

        var asset = new SplineAsset();
        for (int i = 0; i < bits.Count; i += 4)
        {
            asset.Spline.AddMarker(new SplineMarker(
                "m",
                new Vector3(
                    BitConverter.Int32BitsToSingle(bits[i]), BitConverter.Int32BitsToSingle(bits[i + 1]),
                    BitConverter.Int32BitsToSingle(bits[i + 2])),
                BitConverter.Int32BitsToSingle(bits[i + 3])));
        }

        var read = SplineAsset.Parse(Write(asset), "a.spline").Spline;

        int differences = 0;
        for (int i = 0; i < bits.Count; i += 4)
        {
            var marker = read.GetMarker(i / 4);
            differences += BitConverter.SingleToInt32Bits(marker.Position.X) == bits[i] ? 0 : 1;
            differences += BitConverter.SingleToInt32Bits(marker.Position.Y) == bits[i + 1] ? 0 : 1;
            differences += BitConverter.SingleToInt32Bits(marker.Position.Z) == bits[i + 2] ? 0 : 1;
            differences += BitConverter.SingleToInt32Bits(marker.Value) == bits[i + 3] ? 0 : 1;
        }

        Assert.Equal(0, differences);
    }

    // Shows that the test above can fail: the common writer loses a bit of this value.
    [Fact]
    public void TheCommonWriter_LosesABitOfTheHardValue()
    {
        var node = new JObject();
        new Vector3(BitConverter.Int32BitsToSingle(HardBits), 0f, 0f).Save(node);

        float read = JObject.Parse(node.ToString()).GetVector3().X;

        Assert.Equal(0x15AE43FE, BitConverter.SingleToInt32Bits(read));
    }

    [Fact]
    public void ANumber_IsWrittenShortWhenThatIsExact()
    {
        Assert.Equal("0.1", EditorSplineAssetJsonWriter.Number(0.1f).ToString(Newtonsoft.Json.Formatting.None));
        Assert.Equal("-0.0", EditorSplineAssetJsonWriter.Number(-0f).ToString(Newtonsoft.Json.Formatting.None));
        Assert.Equal("7.038530691851209E-26",
            EditorSplineAssetJsonWriter.Number(BitConverter.Int32BitsToSingle(HardBits)).ToString(Newtonsoft.Json.Formatting.None));
    }

    [Fact]
    public void WritingAgain_GivesTheSameText()
    {
        string text = Write(CreateFullAsset());

        Assert.Equal(text, Write(SplineAsset.Parse(text, "patrol.spline")));
    }

    [Fact]
    public void TheCulture_ChangesNothing()
    {
        var culture = CultureInfo.CurrentCulture;
        string text = Write(CreateFullAsset());
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");

            Assert.Equal(text, Write(CreateFullAsset()));
            Assert.True(SplineAsset.Parse(text, "patrol.spline").Spline.ContentEquals(CreateFullAsset().Spline));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void EmptyListsAndZeroTangents_AreLeftOut()
    {
        var asset = new SplineAsset { Name = "line" };
        asset.Spline.AddPoint(new SplinePoint(Vector3.One));

        var root = JObject.Parse(Write(asset));

        Assert.Equal(["id", "name", "interpolation", "closed", "points"], root.Properties().Select(property => property.Name));
        Assert.Equal(["position"], ((JObject)root["points"][0]).Properties().Select(property => property.Name));
    }

    [Fact]
    public void TheWriterService_SavesTheFileAndReportsIt()
    {
        string folder = Directory.CreateTempSubdirectory("casaengine-spline-save-").FullName;
        string previousProjectPath = EngineEnvironment.ProjectPath;
        var asset = CreateFullAsset();
        var saved = new List<EditorAssetSavedEventArgs>();
        void OnSaved(object sender, EditorAssetSavedEventArgs args) => saved.Add(args);
        EditorAssetWriterService.AssetSaved += OnSaved;
        try
        {
            EngineEnvironment.ProjectPath = folder;

            EditorAssetWriterService.SaveAsset("patrol.spline", asset);

            var args = Assert.Single(saved);
            Assert.Equal(asset.Id, args.AssetId);
            Assert.Equal("patrol.spline", args.RelativePath);
            Assert.True(SplineAsset.LoadFromFile(Path.Combine(folder, "patrol.spline")).Spline.ContentEquals(asset.Spline));
        }
        finally
        {
            EditorAssetWriterService.AssetSaved -= OnSaved;
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void AnAssetWithoutAName_IsNotSavedOverAGoodFile(string name)
    {
        string folder = Directory.CreateTempSubdirectory("casaengine-spline-save-").FullName;
        string previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = folder;
            string file = Path.Combine(folder, "patrol.spline");
            File.WriteAllText(file, SplineAssetLoadTests.Example);
            var asset = CreateFullAsset();
            asset.Name = name;

            Assert.Throws<InvalidOperationException>(() => EditorAssetWriterService.SaveAsset("patrol.spline", asset));

            Assert.Equal(SplineAssetLoadTests.Example, File.ReadAllText(file));
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(folder, recursive: true);
        }
    }
}
