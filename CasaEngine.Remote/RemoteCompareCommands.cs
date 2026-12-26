using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using StbImageSharp;

namespace CasaEngine.Remote;

/// <summary><c>capture.compare</c>, served by the editor and by a game: two local PNG files and their difference picture.</summary>
internal static class RemoteCompareCommands
{
    public const string PictureKind = "difference";
    public const long MaxPixels = 64_000_000;
    private const long MaxFileBytes = 256 * 1024 * 1024;
    private const int MaxPathLength = 1024;
    private const int MaxLinks = 32;
    private const double CompareTimeoutSeconds = 60;

    private const string Schema = """
        {"type":"object","properties":{"first":{"type":"string"},"second":{"type":"string"},"tolerance":{"type":"integer","minimum":0,"maximum":255},"max_different_ratio":{"type":"number","minimum":0,"maximum":1}},"required":["first","second"],"additionalProperties":false}
        """;

    /// <param name="newDifferencePath">A path without a file yet, in the capture folder of the host: a client never names it.</param>
    public static void Register(RemoteCommandRegistry registry, Func<string> newDifferencePath)
        => registry.Register(new RemoteCommand(
            "capture.compare",
            "Compares two local PNG files of the same size: share of the pixels that differ by more than tolerance on a channel (8 of 255 by default), largest difference, rectangle around the different pixels, and whether the share is within max_different_ratio (0.001 by default). Writes the difference picture, the first one in grey with the different pixels in red.",
            Schema,
            readOnly: true,
            destructive: false,
            call => Compare(call, newDifferencePath),
            refusesUnknownArguments: true));

    // The pictures are read, compared and written away from the game thread: two large ones take seconds.
    private static void Compare(RemoteCall call, Func<string> newDifferencePath)
    {
        string firstPath = LocalPng(call.GetString("first", MaxPathLength));
        string secondPath = LocalPng(call.GetString("second", MaxPathLength));
        int tolerance = call.GetOptionalInt("tolerance", ImageComparison.DefaultTolerance, 0, 255);
        double maximumRatio = Ratio(call);

        Task<Comparison> comparing = Task.Run(() => Compare(firstPath, secondPath, tolerance, maximumRatio));
        Task? writing = null;
        call.Defer(
            deferred =>
            {
                if (!comparing.IsCompleted || writing is { IsCompleted: false })
                {
                    return false;
                }

                Comparison comparison = comparing.GetAwaiter().GetResult();
                if (writing == null)
                {
                    // The host names the file on the game thread; the empty file keeps the name from the next comparison.
                    string difference = newDifferencePath();
                    Directory.CreateDirectory(Path.GetDirectoryName(difference)!);
                    File.Create(difference).Dispose();
                    comparison.Answer["file"] = difference;
                    writing = Task.Run(() => WriteOver(difference, comparison));
                    return false;
                }

                writing.GetAwaiter().GetResult();
                deferred.Succeed(comparison.Answer);
                return true;
            },
            CompareTimeoutSeconds);
    }

    // PngWriter creates the file it writes: it writes beside the reserved name, then takes its place.
    private static void WriteOver(string path, Comparison comparison)
    {
        string partial = path + ".part";
        PngWriter.Write(partial, comparison.Result.DifferencePixels, comparison.Width, comparison.Height);
        File.Move(partial, path, overwrite: true);
    }

    private static Comparison Compare(string firstPath, string secondPath, int tolerance, double maximumRatio)
    {
        ImageResult first = Load(firstPath);
        ImageResult second = Load(secondPath);

        if (first.Width != second.Width || first.Height != second.Height)
        {
            throw Refused($"The pictures have different sizes: {first.Width}x{first.Height} and {second.Width}x{second.Height}.");
        }

        ImageComparisonResult result = ImageComparison.Compare(
            first.Data, first.Width, first.Height, second.Data, second.Width, second.Height, tolerance, maximumRatio);

        string? firstCard = Card(firstPath);
        string? secondCard = Card(secondPath);
        var answer = new Dictionary<string, object?>
        {
            ["different_pixels"] = result.DifferentPixels,
            ["different_ratio"] = result.DifferentRatio,
            ["maximum_difference"] = result.MaximumDifference,
            ["area"] = result.DifferentPixels == 0
                ? null
                : new { x = result.DifferentArea.X, y = result.DifferentArea.Y, width = result.DifferentArea.Width, height = result.DifferentArea.Height },
            ["within_limit"] = result.IsWithinLimit,
            ["kind"] = PictureKind,
        };
        if (firstCard != null && secondCard != null && firstCard != secondCard)
        {
            answer["warning"] = $"The pictures come from different graphics cards, '{firstCard}' and '{secondCard}': some difference is expected.";
        }

        return new Comparison(result, first.Width, first.Height, answer);
    }

    private static string? Card(string picturePath)
        => LocalTarget(CaptureCard.PathOf(picturePath), ReadLink) == null ? null : CaptureCard.Read(picturePath);

    private sealed record Comparison(ImageComparisonResult Result, int Width, int Height, Dictionary<string, object?> Answer);

    private static double Ratio(RemoteCall call)
    {
        if (!call.HasArgument("max_different_ratio"))
        {
            return ImageComparison.DefaultMaximumDifferentRatio;
        }

        JsonElement value = call.GetArgument("max_different_ratio");
        return value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double ratio) && ratio is >= 0 and <= 1
            ? ratio
            : throw new RemoteArgumentException("Argument 'max_different_ratio' must be a number from 0 to 1.");
    }

    // Before any access to the file: opening a network path sends the credentials of the user to its server.
    private static string LocalPng(string path)
    {
        if (!Path.IsPathFullyQualified(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            throw Refused($"'{path}' is not the full path of a PNG file.");
        }

        string full = Path.GetFullPath(path);
        string real;
        try
        {
            real = LocalTarget(full, ReadLink)
                ?? throw Refused($"'{path}' is a network or device path: only local files are compared.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw Refused($"'{path}' cannot be read: {ex.Message}");
        }

        return File.Exists(real) ? full : throw Refused($"'{path}' does not exist.");
    }

    internal static string? ReadLink(string path) => new FileInfo(path).LinkTarget;

    /// <summary>
    /// Where <paramref name="fullPath"/> leads once every link in it, folders included, is followed by reading it; null when
    /// that is the network or a device, or when the links loop. Nothing behind a link is opened before its target is checked.
    /// </summary>
    internal static string? LocalTarget(string fullPath, Func<string, string?> readLink)
    {
        for (int links = 0; links <= MaxLinks; links++)
        {
            if (IsRemote(fullPath))
            {
                return null;
            }

            string root = Path.GetPathRoot(fullPath)!;
            string[] parts = fullPath[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
            string prefix = root;
            string? next = null;
            for (int i = 0; i < parts.Length && next == null; i++)
            {
                prefix = Path.Combine(prefix, parts[i]);
                if (readLink(prefix) is { } target)
                {
                    next = Path.GetFullPath(target, Path.GetDirectoryName(prefix)!);
                    for (int rest = i + 1; rest < parts.Length; rest++)
                    {
                        next = Path.Combine(next, parts[rest]);
                    }
                }
            }

            if (next == null)
            {
                return fullPath;
            }

            fullPath = next;
        }

        return null;
    }

    // A folder mounted on a volume names it "\\?\Volume{...}": that one is local.
    private static bool IsRemote(string fullPath)
        => !fullPath.StartsWith(@"\\?\Volume{", StringComparison.OrdinalIgnoreCase)
           && (fullPath.StartsWith(@"\\", StringComparison.Ordinal)
               || new DriveInfo(Path.GetPathRoot(fullPath)!).DriveType == DriveType.Network);

    private static ImageResult Load(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaxFileBytes)
            {
                throw Refused($"'{path}' is too large: {stream.Length} bytes.");
            }

            // The size from the header, before anything is allocated for the pixels.
            ImageInfo info = ImageInfo.FromStream(stream)
                ?? throw Refused($"'{path}' is not a picture that can be read.");
            if ((long)info.Width * info.Height > MaxPixels)
            {
                throw Refused($"'{path}' is too large: {info.Width}x{info.Height}, more than {MaxPixels / 1_000_000} megapixels.");
            }

            stream.Position = 0;
            return ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        }
        catch (RemoteRefusedException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw Refused($"'{path}' cannot be read: {ex.Message}");
        }
    }

    private static RemoteRefusedException Refused(string message) => new(RemoteErrorReasons.InvalidArgument, message);
}
