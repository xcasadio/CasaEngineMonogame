using CasaEngine.Framework.DebugTools.Internal;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Remote;

/// <summary>A picture of the back buffer asked for, written at the end of a draw.</summary>
internal sealed class GamePicture
{
    private readonly string? _directory;

    public GamePicture(bool withTools, string directory)
    {
        WithTools = withTools;
        _directory = directory;
    }

    /// <summary>A picture written to a file of its own, which must not exist.</summary>
    public static GamePicture To(string file) => new(withTools: false, directory: null!) { File = file };

    public bool WithTools { get; }

    /// <summary>Named when the picture is written, so that two of the same second get two names.</summary>
    public string File { get; private set; }

    public bool IsDone { get; private set; }

    public string Error { get; private set; }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>
    /// Game thread, while the back buffer holds the frame. The picture is opaque, as the window shows it. A failure is kept in
    /// <see cref="Error"/>, never thrown out of the draw.
    /// </summary>
    public void Take(GraphicsDevice device)
    {
        try
        {
            int width = device.PresentationParameters.BackBufferWidth;
            int height = device.PresentationParameters.BackBufferHeight;
            var pixels = new Color[width * height];
            device.GetBackBufferData(pixels);
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i].A = byte.MaxValue;
            }

            using var texture = new Texture2D(device, width, height);
            texture.SetData(pixels);
            File ??= DebugOutputFolder.NewFile(_directory!, "game", DateTime.Now, ".png") + ".png";
            using var stream = new FileStream(File, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            texture.SaveAsPng(stream, width, height);
            CaptureCard.Write(File, device);
            Width = width;
            Height = height;
        }
        catch (Exception ex)
        {
            CasaEngine.Core.Logging.Logs.WriteWarning($"[Remote] Capture failed: {ex}");
            Error = $"The capture failed: {ex.Message}";
        }

        IsDone = true;
    }
}
