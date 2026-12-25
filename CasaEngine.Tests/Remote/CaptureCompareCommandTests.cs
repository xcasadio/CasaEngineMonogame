using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Remote;
using StbImageSharp;
using Xunit;

namespace CasaEngine.Tests.Remote;

/// <summary><c>capture.compare</c>: two local PNG files, their difference picture, and what is refused.</summary>
public sealed class CaptureCompareCommandTests : IDisposable
{
    private const int Width = 20;
    private const int Height = 10;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-compare-" + Guid.NewGuid().ToString("N"));
    private readonly string _output;
    private readonly RemoteCommandRegistry _registry = new();
    private int _differences;

    public CaptureCompareCommandTests()
    {
        Directory.CreateDirectory(_directory);
        _output = Path.Combine(_directory, "output");
        RemoteCompareCommands.Register(_registry, () => Path.Combine(_output, $"difference-{++_differences}.png"));
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    private string Picture(string name, int width = Width, int height = Height, int redFrom = NoRed)
    {
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            int x = i / 4 % width;
            pixels[i] = x >= redFrom ? byte.MaxValue : (byte)0;
            pixels[i + 3] = byte.MaxValue;
        }

        string path = Path.Combine(_directory, name);
        PngWriter.Write(path, pixels, width, height);
        return path;
    }

    private const int NoRed = int.MaxValue;

    private RemoteResponse Run(object parameters)
    {
        var call = new RemoteCall(new RemoteRequest { Id = 1, Method = "capture.compare", Params = RemoteMessageCodec.ToElement(parameters) });
        var dispatcher = new RemoteDispatcher(_registry);
        dispatcher.ExecuteNow(call);
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (!call.IsCompleted && waited.Elapsed < TimeSpan.FromSeconds(30))
        {
            Thread.Sleep(1);
            dispatcher.Pump();
        }

        return call.Completion.Result;
    }

    private JsonElement Succeed(string first, string second)
    {
        var response = Run(new { first, second });
        Assert.Null(response.Error);
        return response.Result!.Value;
    }

    private string Refusal(string first, string second)
    {
        var response = Run(new { first, second });
        Assert.NotNull(response.Error);
        Assert.False(Directory.Exists(_output));
        Assert.Equal(RemoteErrorReasons.InvalidArgument, response.Error!.Data?.Reason);
        return response.Error.Message;
    }

    [Fact]
    public void TwoDifferentPictures_GiveTheShare_TheArea_AndADifferencePicture()
    {
        var result = Succeed(Picture("a.png"), Picture("b.png", redFrom: 15));

        Assert.Equal(50, result.GetProperty("different_pixels").GetInt32());
        Assert.Equal(0.25, result.GetProperty("different_ratio").GetDouble());
        Assert.Equal(255, result.GetProperty("maximum_difference").GetInt32());
        var area = result.GetProperty("area");
        Assert.Equal((15, 0, 5, 10), (area.GetProperty("x").GetInt32(), area.GetProperty("y").GetInt32(),
            area.GetProperty("width").GetInt32(), area.GetProperty("height").GetInt32()));
        Assert.False(result.GetProperty("within_limit").GetBoolean());
        Assert.Equal("difference", result.GetProperty("kind").GetString());
        Assert.False(result.TryGetProperty("warning", out _));
        string file = result.GetProperty("file").GetString()!;
        Assert.Equal(_output, Path.GetDirectoryName(file));
        using var stream = File.OpenRead(file);
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        Assert.Equal((Width, Height), (image.Width, image.Height));
        Assert.Equal([255, 0, 0, 255], image.Data[(15 * 4)..(16 * 4)]);
        Assert.Equal([0, 0, 0, 255], image.Data[..4]);
    }

    [Fact]
    public void APictureAndItself_AreWithinTheLimit_WithoutAnArea()
    {
        string picture = Picture("a.png");

        var result = Succeed(picture, picture);

        Assert.Equal(0, result.GetProperty("different_ratio").GetDouble());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("area").ValueKind);
        Assert.True(result.GetProperty("within_limit").GetBoolean());
    }

    [Fact]
    public void DifferentCards_AreSaid()
    {
        string first = Picture("a.png");
        string second = Picture("b.png");
        File.WriteAllText(CaptureCard.PathOf(first), "Card one");
        File.WriteAllText(CaptureCard.PathOf(second), "Card two");

        string warning = Succeed(first, second).GetProperty("warning").GetString()!;

        Assert.Contains("Card one", warning);
        Assert.Contains("Card two", warning);
    }

    [Fact]
    public void ThePictures_AreComparedAwayFromTheGameThread()
    {
        string picture = Picture("a.png");
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = "capture.compare",
            Params = RemoteMessageCodec.ToElement(new { first = picture, second = picture }),
        });

        var dispatcher = new RemoteDispatcher(_registry);
        dispatcher.ExecuteNow(call);

        Assert.True(call.IsDeferred);
        Assert.False(call.IsCompleted);
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (!call.IsCompleted && waited.Elapsed < TimeSpan.FromSeconds(30))
        {
            Thread.Sleep(1);
            dispatcher.Pump();
        }
    }

    [Fact]
    public void AnUnknownArgument_IsRefused_ByItsName()
    {
        string picture = Picture("a.png");

        var response = Run(new { first = picture, second = picture, tolerence = 3 });

        Assert.Contains("tolerence", response.Error!.Message);
        Assert.Equal(RemoteErrorReasons.InvalidArgument, response.Error.Data?.Reason);
    }

    [Theory]
    [InlineData(@"C:\shots\link\a.png", @"C:\shots\link", @"\\server\share")]
    [InlineData(@"C:\shots\a.png", @"C:\shots\a.png", @"\\server\share\a.png")]
    [InlineData(@"C:\shots\a.png", @"C:\shots\a.png", @"\\.\pipe\a.png")]
    public void ALinkToTheNetwork_IsRefused_WhereverItIsInThePath(string path, string link, string target)
        => Assert.Null(RemoteCompareCommands.LocalTarget(path, asked => asked == link ? target : null));

    [Fact]
    public void LinksToLocalPlaces_AreFollowed_AndALoopIsRefused()
    {
        var links = new Dictionary<string, string> { [@"C:\shots\link"] = @"..\other", [@"C:\other\a.png"] = @"D:\b.png" };

        Assert.Equal(@"D:\b.png", RemoteCompareCommands.LocalTarget(@"C:\shots\link\a.png", links.GetValueOrDefault));
        Assert.Null(RemoteCompareCommands.LocalTarget(@"C:\loop\a.png", asked => asked == @"C:\loop" ? @"C:\loop" : null));
    }

    [Fact]
    public void AJunction_IsRead_WithoutBeingFollowed()
    {
        string real = Path.Combine(_directory, "real");
        string junction = Path.Combine(_directory, "junction");
        Directory.CreateDirectory(real);
        using (var mklink = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junction}\" \"{real}\"")
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!)
        {
            mklink.WaitForExit();
            Assert.Equal(0, mklink.ExitCode);
        }

        try
        {
            Assert.Equal(Path.Combine(real, "a.png"),
                RemoteCompareCommands.LocalTarget(Path.Combine(junction, "a.png"), RemoteCompareCommands.ReadLink));
        }
        finally
        {
            Directory.Delete(junction);
        }
    }

    [Theory]
    [InlineData(@"\\server\share\picture.png")]
    [InlineData("//server/share/picture.png")]
    [InlineData(@"\\?\UNC\server\share\picture.png")]
    public void ANetworkPath_IsRefused(string path)
        => Assert.Contains("network", Refusal(path, Picture("a.png")));

    [Theory]
    [InlineData("picture.png")]
    [InlineData("http://server/picture.png")]
    [InlineData(@"C:\picture.txt")]
    public void AnythingButTheFullPathOfAPng_IsRefused(string path)
        => Assert.Contains(path, Refusal(path, path));

    [Fact]
    public void AnUnreadableFile_AMissingOne_AndDifferentSizes_AreSaid()
    {
        string picture = Picture("a.png");
        string broken = Path.Combine(_directory, "broken.png");
        File.WriteAllText(broken, "not a picture");

        Assert.Contains(broken, Refusal(picture, broken));
        Assert.Contains("missing.png", Refusal(picture, Path.Combine(_directory, "missing.png")));
        Assert.Contains("different sizes", Refusal(picture, Picture("small.png", width: 5)));
    }

    [Fact]
    public void APictureOfTooManyPixels_IsRefused_FromItsHeader()
    {
        // The header of a 10000 by 10000 RGBA picture and an empty data chunk: no pixel at all.
        byte[] header =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, 0x49, 0x48, 0x44, 0x52,
            0, 0, 0x27, 0x10, 0, 0, 0x27, 0x10, 8, 6, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0x49, 0x44, 0x41, 0x54, 0, 0, 0, 0,
        ];
        string huge = Path.Combine(_directory, "huge.png");
        File.WriteAllBytes(huge, header);

        Assert.Contains("10000x10000", Refusal(huge, huge));
    }
}
