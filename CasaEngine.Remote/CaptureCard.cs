using CasaEngine.Core.Logging;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Remote;

/// <summary>
/// The graphics card a capture was taken with, kept beside it: two cards do not draw the same pixels, so a comparison says
/// when they differ.
/// </summary>
internal static class CaptureCard
{
    private const int MaxLength = 256;

    public static string PathOf(string capture) => capture + ".card";

    /// <summary>Game thread. A card that cannot be written only costs the warning of a later comparison.</summary>
    public static void Write(string capture, GraphicsDevice device)
    {
        try
        {
            File.WriteAllText(PathOf(capture), device.Adapter.Description);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"[Remote] The graphics card of '{capture}' was not noted: {ex.Message}");
        }
    }

    /// <summary>Null when the picture has no card beside it.</summary>
    public static string? Read(string capture)
    {
        var card = new FileInfo(PathOf(capture));
        try
        {
            return card.Exists && card.Length <= MaxLength * 4 ? File.ReadAllText(card.FullName) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
