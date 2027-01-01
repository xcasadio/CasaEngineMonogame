using CasaEngine.EditorServices;
using CasaEngine.Framework.Particles.Authoring;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Particles;

/// <summary>Every <c>.particle</c> of <c>Projects/</c> is written back as the serializer of the base commit wrote it (ADR-0384).</summary>
public sealed class ParticleProjectFilesFormatTests(ITestOutputHelper output)
{
    /// <summary>
    /// The SHA-256 of the UTF-8 text that the serializer of the base commit (<c>a065f1ec1</c>) writes for each <c>.particle</c> of
    /// <c>Projects/</c>, indented, measured on 2026-12-22 with the particle serializer and definitions of that commit. The files
    /// are written by hand, so this text is not the file itself: what must not move is the text the serializer writes for them.
    /// </summary>
    private static readonly Dictionary<string, string> BaseWrites = new(StringComparer.Ordinal)
    {
        ["SampleProject/Particles/DustTrail_Minimal.particle"] = "00A1C701875BAAEBE30B42921619AFBA2414869D086E24482DF89BB48122192E",
        ["SampleProject/Particles/FireLoop_Minimal.particle"] = "CC3DAF043775D7E639536DBD6C330DFDC828FA98DEAE66748CC6890629A0C812",
        ["SampleProject/Particles/SmokePuff_Minimal.particle"] = "D34788C74318342CD07AD2EE6C3E2F916361DFE0112E05DAFEE3D0650DB5055F",
        ["SampleProject/Particles/SparkBurst_Additive.particle"] = "61D87406E8B7394C9F0A17CCC05778495C15C4F2E0F0D98D8D8E1BD168F41598",
        ["SkinnedAnimationSample/Particles/BillboardPivotBottom.particle"] = "17309A571D0D9954D713C576A5C3088849425C32013A8B3BD8A8748FFB2125EB",
        ["SkinnedAnimationSample/Particles/BillboardPivotCentered.particle"] = "F036A0B1E8AC132B13FE396D5E17FC6AE1AD92271AD7D354ED77A8E41D1C1B2F",
        ["SkinnedAnimationSample/Particles/CasingContacts.particle"] = "75348A1A2B8D096A0FBD6F3ADF300D90519DCF7F792AED23401B7EDD92B4A6B2",
        ["SkinnedAnimationSample/Particles/DirectionStrip1.particle"] = "40D8C4249243E6B150B4586065AC57C638B76688D4E6321900D8F95DEF9F7A3A",
        ["SkinnedAnimationSample/Particles/DirectionStrip2.particle"] = "3A4F1EC421A9D08591ACB09AE6AE6C7A57FD6D732FB3A3DC2A84E17720762806",
        ["SkinnedAnimationSample/Particles/LegacyStar.particle"] = "DF987CB11877580FD4F2BFF421BF9174C3923FDE25E655A9BFEC55631689C187",
        ["SkinnedAnimationSample/Particles/PreviewSparks.particle"] = "2979F2CE7D858F3829C0317329A9F6EB4EDF5BAB1E1ABED855863828D9E23227",
        ["SkinnedAnimationSample/Particles/ProjectedDust.particle"] = "AF2978105686777C9C9D2E6FF50916B47776EB016749AAD08CD2B2E2F1A890C4",
        ["SkinnedAnimationSample/Particles/SpawnFrameSpark.particle"] = "4D5065B47F5856A4C3554785A1B844B46FF2668D5830A8780A0C8C3B262AB509",
        ["SkinnedAnimationSample/Particles/WeakBounceAutomatic.particle"] = "49EB9A36C2AA2C9B0512E59895F0B805AB89223AF9660BC32E48D8FCB3ACB5A5",
        ["SkinnedAnimationSample/Particles/WeakBounceExplicit.particle"] = "11DF0E3BDF81CAC8015F4CD7BD1A468410008FCE733C20EE67A62DACB4F4FCA8",
        ["SpriteCutsceneSample/Particles/Sparks.particle"] = "C0D73CA37BC8E701215D8652BB92A87DF40E917111645A106485A5E52C40106C",
    };

    /// <summary>
    /// The samples created after the base commit, written by the serializer: they are read and written back with the bytes of their
    /// file, at the version of their file.
    /// </summary>
    private static readonly string[] WrittenSamples =
    [
        "SkinnedAnimationSample/Particles/MeshMotionRows.particle",
        "SkinnedAnimationSample/Particles/AnchorAxesHdrSparks.particle",
        "SkinnedAnimationSample/Particles/AnchorPathComet.particle",
        "SkinnedAnimationSample/Particles/CameraFrameSparks.particle",
        "SampleProject/Particles/DarkSmoke_Subtractive.particle",
        "SampleProject/Particles/Inhale_Attraction.particle",
        "SampleProject/Particles/Whirl_Vortex.particle",
        "SampleProject/Particles/Ring_Orbit.particle",
        "SampleProject/Particles/Converge_Radial.particle",
        "SampleProject/Particles/Spiral_OrbitRadial.particle",
        "SampleProject/Particles/Debris_Tumble.particle",
        "SampleProject/Particles/Darts_Velocity.particle",
        "SampleProject/Particles/Halos_CameraPlane.particle",
        "SampleProject/Particles/Rain_Stretched.particle",
        "SampleProject/Particles/Lines_StretchedGradient.particle",
        "SampleProject/Particles/Comets_Trail.particle",
        "SampleProject/Particles/OrbitRibbon_AxisTrail.particle",
        "SampleProject/Particles/Wind_Directional.particle",
        "SampleProject/Particles/FastArc_Smoothed.particle",
    ];

    [Fact]
    public void ProjectParticles_AreWrittenBackWithTheBytesOfTheBaseCommit()
    {
        string root = FindRepositoryRoot();
        string[] files = Directory.GetFiles(Path.Combine(root, "Projects"), "*.particle", SearchOption.AllDirectories);
        Array.Sort(files, (left, right) => string.CompareOrdinal(RelativeName(root, left), RelativeName(root, right)));

        // Every print is written out before any check, so that a change shows the whole list.
        var mismatches = new List<string>();
        foreach (string file in files)
        {
            string name = RelativeName(root, file);
            JObject source = JObject.Parse(File.ReadAllText(file));
            var asset = new ParticleEffectAsset();
            asset.Load(source);
            Assert.True(asset.Validate().Count == 0, $"{name}: {string.Join("; ", asset.Validate())}");

            Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out JObject saved));
            string written = saved.ToString(Formatting.Indented);
            string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(written)));
            output.WriteLine($"[\"{name}\"] = \"{hash}\",");
            if (Array.IndexOf(WrittenSamples, name) >= 0)
            {
                Assert.Equal(File.ReadAllText(file).ReplaceLineEndings("\n"), written.ReplaceLineEndings("\n"));
            }
            else if (!BaseWrites.TryGetValue(name, out string? expected) || expected != hash)
            {
                mismatches.Add(name);
            }

            var reloaded = new ParticleEffectAsset();
            reloaded.Load(JObject.Parse(written));
            Assert.True(EditorAssetJsonSerializer.TrySerialize(reloaded, out JObject again));
            Assert.Equal(written, again.ToString(Formatting.Indented));
        }

        Assert.Empty(mismatches);
        Assert.Equal(BaseWrites.Count + WrittenSamples.Length, files.Length);
    }

    // The path under Projects/, with forward slashes: two samples can have the same file name.
    private static string RelativeName(string root, string file)
        => Path.GetRelativePath(Path.Combine(root, "Projects"), file).Replace('\\', '/');

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
