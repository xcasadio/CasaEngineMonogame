using System.Diagnostics;
using System.Globalization;
using System.Text;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Scene.Transform;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Scene;

/// <summary>The <c>.transformtrack</c> asset (ADR-0424): its format, its errors and its sampling.</summary>
public sealed class TransformTrackAssetTests
{
    private const string Name = "tracks/walk.transformtrack";

    private readonly ITestOutputHelper _output;

    public TransformTrackAssetTests(ITestOutputHelper output) => _output = output;

    private static TransformTrackAsset Parse(string channels) => TransformTrackAsset.Parse("{\"version\":1," + channels + "}", Name);

    private static TransformTrackSample At(TransformTrackAsset track, double seconds)
    {
        var cursor = new TransformTrackCursor();
        return track.Sample(seconds, ref cursor);
    }

    /// <summary><paramref name="count"/> keys in each channel, one every 10 ms, at times that differ between the channels.</summary>
    internal static string LongTrack(int count)
    {
        var text = new StringBuilder("{\"version\":1");
        foreach (var (channel, offset) in new[] { ("position", 0d), ("rotation", 0.003d), ("scale", 0.006d) })
        {
            text.Append(",\"").Append(channel).Append("\":{\"keys\":[");
            for (var index = 0; index < count; index++)
            {
                double time = index == 0 ? 0d : index * 0.01d + offset;
                double angle = index * 0.02d;
                text.Append(index == 0 ? "" : ",").Append(string.Create(CultureInfo.InvariantCulture, $"[{time:0.###},"));
                text.Append(channel == "rotation"
                    ? string.Create(CultureInfo.InvariantCulture, $"0,{Math.Sin(angle / 2):0.######},0,{Math.Cos(angle / 2):0.######}]")
                    : string.Create(CultureInfo.InvariantCulture, $"{1 + Math.Sin(angle):0.#####},{2 + Math.Cos(angle):0.#####},{1 + index * 0.001:0.###}]"));
            }

            text.Append("]}");
        }

        return text.Append('}').ToString();
    }

    [Fact]
    public void AMissingChannel_IsDeclaredMissing_AndKeepsItsNeutralValue()
    {
        var track = Parse("\"position\":{\"keys\":[[0,1,2,3],[2,3,2,3]]}");

        Assert.Equal(Name, track.Name);
        Assert.True(track.HasPosition);
        Assert.False(track.HasRotation);
        Assert.False(track.HasScale);
        Assert.Equal(2, track.PositionKeyCount);
        Assert.Equal(2d, track.DurationSeconds);
        var sample = At(track, 1d);
        Assert.Equal(new Vector3(2f, 2f, 3f), sample.Position);
        Assert.Equal(Quaternion.Identity, sample.Rotation);
        Assert.Equal(Vector3.One, sample.Scale);
    }

    [Fact]
    public void AChannelThatEndsBeforeTheOthers_HoldsItsLastValue()
    {
        var track = Parse("\"position\":{\"keys\":[[1,0,0,0],[2,4,0,0]]},\"scale\":{\"keys\":[[0,1,1,1],[5,6,1,1]]}");

        Assert.Equal(5d, track.DurationSeconds);
        Assert.Equal(Vector3.Zero, At(track, 0d).Position);
        Assert.Equal(new Vector3(4f, 0f, 0f), At(track, 4d).Position);
        Assert.Equal(5f, At(track, 4d).Scale.X, 5);
        Assert.Equal(6f, At(track, 50d).Scale.X);
    }

    [Fact]
    public void AStepKey_HoldsItsValueUntilTheNextKey_AndTheJumpIsTold()
    {
        var track = Parse("\"position\":{\"keys\":[[0,0,0,0],[1,0,0,0,\"step\"],[2,10,0,0,\"linear\"],[3,20,0,0]]}");
        var cursor = new TransformTrackCursor();

        Assert.False(track.Sample(0d, ref cursor).HasJumped);
        var held = track.Sample(1.9d, ref cursor);
        Assert.Equal(0f, held.Position.X);
        Assert.False(held.HasJumped);
        var jumped = track.Sample(2d, ref cursor);
        Assert.Equal(10f, jumped.Position.X);
        Assert.True(jumped.HasJumped);
        var moving = track.Sample(2.5d, ref cursor);
        Assert.Equal(15f, moving.Position.X);
        Assert.False(moving.HasJumped);
    }

    [Fact]
    public void AnInstantWithinAMicrosecondOfAKey_TakesTheValueOfTheKey()
    {
        var track = Parse("\"position\":{\"keys\":[[0,0,0,0,\"step\"],[1,7,0,0],[2,9,0,0]]}");

        Assert.Equal(7f, At(track, 1d - 5e-7).Position.X);
        Assert.Equal(7f, At(track, 1d + 5e-7).Position.X);
        Assert.Equal(0f, At(track, 1d - 1e-4).Position.X);
    }

    [Fact]
    public void ARotation_IsNormalised_AndTurnsTheShortWay()
    {
        // The second key is a quarter turn around Y written with the opposite sign and twice the length.
        var half = MathF.Sqrt(0.5f);
        var track = Parse(string.Create(CultureInfo.InvariantCulture, $"\"rotation\":{{\"keys\":[[0,0,0,0,1],[1,0,{-2 * half},0,{-2 * half}]]}}"));

        var expected = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver4);
        var middle = At(track, 0.5d).Rotation;
        Assert.Equal(1f, Quaternion.Dot(expected, middle), 5);
        Assert.Equal(1f, At(track, 1d).Rotation.Length(), 5);
    }

    [Fact]
    public void ACursor_FindsTheSameValuesInAnyOrder()
    {
        var track = TransformTrackAsset.Parse(LongTrack(500), Name);
        var cursor = new TransformTrackCursor();
        foreach (var seconds in new[] { 0d, 0.004d, 0.05d, 4.2d, 4.21d, 0.3d, 0.29d, 6d, 4.999d, 0d, -1d })
        {
            var followed = track.Sample(seconds, ref cursor);
            var fresh = At(track, seconds);
            Assert.Equal(fresh.Position, followed.Position);
            Assert.Equal(fresh.Rotation, followed.Rotation);
            Assert.Equal(fresh.Scale, followed.Scale);
        }
    }

    [Theory]
    [InlineData("{", "the JSON ends too early")]
    [InlineData("{\"version\":1,]", "invalid JSON")]
    [InlineData("[]", "not a JSON object")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[0,0,0,0]]}", "ends too early")]
    [InlineData("{\"position\":{\"keys\":[[0,0,0,0]]}}", "invalid version: missing")]
    [InlineData("{\"version\":2,\"position\":{\"keys\":[[0,0,0,0]]}}", "invalid version: 2 is not 1")]
    [InlineData("{\"version\":1}", "none of the channels")]
    [InlineData("{\"version\":1,\"position\":3}", "invalid position")]
    [InlineData("{\"version\":1,\"scale\":{}}", "invalid scale: keys is missing or empty")]
    [InlineData("{\"version\":1,\"rotation\":{\"keys\":[]}}", "invalid rotation: keys is missing or empty")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[0,0,0,0]]},\"position\":{\"keys\":[[0,0,0,0]]}}", "position is given twice")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[7]}}", "invalid position, key 0: is not a list")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[0,0,0]]}}", "invalid position, key 0: z is missing")]
    [InlineData("{\"version\":1,\"rotation\":{\"keys\":[[0,0,0,0,1],[1,0,0,1]]}}", "invalid rotation, key 1: w is missing")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[0,0,0,0,\"step\",1]]}}", "invalid position, key 0: it has more than")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[0,0,0,0,\"cubic\"]]}}", "invalid position, key 0: cubic is not \"linear\" or \"step\"")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[0,0,\"a\",0]]}}", "invalid position, key 0: y is missing or not a number")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[0,0,NaN,0]]}}", "invalid position, key 0: y is not a finite number")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[0,0,0,1e300]]}}", "invalid position, key 0: z is not a finite number")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[-1,0,0,0]]}}", "invalid position, key 0: the time -1 is negative")]
    [InlineData("{\"version\":1,\"position\":{\"keys\":[[0,0,0,0],[0.5,0,0,0],[0.5,1,0,0]]}}", "invalid position, key 2: the time 0.5 is not greater")]
    [InlineData("{\"version\":1,\"rotation\":{\"keys\":[[0,0,0,0,0]]}}", "invalid rotation, key 0: the quaternion is zero")]
    public void AnInvalidTrack_IsRefused_WithItsNameAndTheReason(string json, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => TransformTrackAsset.Parse(json, Name));

        Assert.Contains(Name, exception.Message, StringComparison.Ordinal);
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownField_IsIgnored()
        => Assert.Equal(1, Parse("\"note\":{\"by\":[1,2]},\"position\":{\"unit\":\"m\",\"keys\":[[0,1,2,3]]}").PositionKeyCount);

    [Fact]
    public void TheLoader_ReadsAFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "casa-transformtrack-" + Guid.NewGuid().ToString("N") + ".transformtrack");
        try
        {
            File.WriteAllText(path, "{\"version\":1,\"position\":{\"keys\":[[0.5,1,2,3]]}}");
            var loader = new TransformTrackAssetLoader();

            Assert.True(loader.IsFileSupported("A.TRANSFORMTRACK"));
            Assert.False(loader.IsFileSupported("a.cameratrack"));
            Assert.Equal(0.5d, Assert.IsType<TransformTrackAsset>(loader.LoadAsset(path, null!)).DurationSeconds);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>The times are written to the output, not checked: the machine that runs the tests is shared.</summary>
    [Fact]
    public void ATrackOfFiveThousandKeysPerChannel_IsSampledWithoutAllocating()
    {
        var json = LongTrack(5000);
        var watch = Stopwatch.StartNew();
        var track = TransformTrackAsset.Parse(json, Name);
        var firstLoad = watch.Elapsed;
        watch.Restart();
        TransformTrackAsset.Parse(json, Name);
        var secondLoad = watch.Elapsed;

        Assert.Equal(5000, track.PositionKeyCount);
        Assert.Equal(5000, track.RotationKeyCount);
        Assert.Equal(5000, track.ScaleKeyCount);
        var cursor = new TransformTrackCursor();
        var sum = track.Sample(1d, ref cursor).Position;
        cursor = default;

        const int samples = 60 * 50;
        watch.Restart();
        var before = AllocationWindow.Start();
        for (var index = 0; index < samples; index++)
        {
            sum += track.Sample(index / 60d, ref cursor).Position;
        }

        for (var index = 0; index < samples; index++)
        {
            sum += track.Sample(index * 7919 % 50, ref cursor).Position;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        var sampling = watch.Elapsed;
        Assert.True(float.IsFinite(sum.X));
        _output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{json.Length / 1024} KiB: first load {firstLoad.TotalMilliseconds:0.0} ms, second {secondLoad.TotalMilliseconds:0.0} ms, sample {sampling.TotalMicroseconds / (2 * samples):0.00} us"));
    }
}
