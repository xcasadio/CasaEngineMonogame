using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>The textures the UV scroll demo builds in code, kept apart from what the demo shows.</summary>
public sealed partial class UvScrollDemo
{
    private static Texture2D CreateChecker(GraphicsDevice device, int size, Color a, Color b)
    {
        var data = new Color[size * size];
        int cell = size / 4;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            data[y * size + x] = ((x / cell) + (y / cell)) % 2 == 0 ? a : b;
        }

        return Upload(device, size, size, data);
    }

    // Bands of blue that repeat along v: they read as waves when the texture flows.
    private static Texture2D CreateWaves(GraphicsDevice device, int size)
    {
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float wave = 0.5f + 0.5f * MathF.Sin((y + 3.0f * MathF.Sin(x * MathF.Tau / size)) * MathF.Tau * 2.0f / size);
            data[y * size + x] = Color.Lerp(new Color(20, 70, 130), new Color(110, 190, 230), wave);
        }

        return Upload(device, size, size, data);
    }

    // Chevrons pointing toward +u.
    private static Texture2D CreateArrows(GraphicsDevice device, int size, Color arrow, Color background)
    {
        var data = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int distance = Math.Abs(y - size / 2);
            int phase = (x + distance) % (size / 2);
            data[y * size + x] = phase < size / 6 ? arrow : background;
        }

        return Upload(device, size, size, data);
    }

    // Opaque bars around transparent holes.
    private static Texture2D CreateGrid(GraphicsDevice device, int size)
    {
        var data = new Color[size * size];
        int cell = size / 4;
        int bar = cell / 4;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            bool onBar = x % cell < bar || y % cell < bar;
            data[y * size + x] = onBar ? new Color(200, 200, 210, 255) : new Color(0, 0, 0, 0);
        }

        return Upload(device, size, size, data);
    }

    // Two zones of one page: yellow chevrons on a dark ground on the left half, flat magenta on the right half.
    private static Texture2D CreatePage(GraphicsDevice device, int width, int height)
    {
        var data = new Color[width * height];
        int zoneWidth = width / 2;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (x >= zoneWidth)
            {
                data[y * width + x] = new Color(230, 40, 200);
                continue;
            }

            int distance = Math.Abs(y - height / 2);
            int phase = (x + distance) % (zoneWidth / 2);
            data[y * width + x] = phase < zoneWidth / 6 ? new Color(255, 220, 40) : new Color(50, 40, 20);
        }

        return Upload(device, width, height, data);
    }

    // Frames side by side, each with a bar whose height is its number.
    private static Texture2D CreateStrip(GraphicsDevice device, int frameSize, int frames)
    {
        int width = frameSize * frames;
        var data = new Color[width * frameSize];
        Color[] colours = { new(220, 70, 60), new(70, 180, 80), new(70, 110, 220), new(230, 200, 60) };
        for (int y = 0; y < frameSize; y++)
        for (int x = 0; x < width; x++)
        {
            int frame = x / frameSize;
            int barTop = frameSize - (frame + 1) * frameSize / frames;
            bool inBar = y >= barTop && x % frameSize >= frameSize / 4 && x % frameSize < 3 * frameSize / 4;
            data[y * width + x] = inBar ? Color.White : colours[frame % colours.Length];
        }

        return Upload(device, width, frameSize, data);
    }

    private static Texture2D Upload(GraphicsDevice device, int width, int height, Color[] data)
    {
        var texture = new Texture2D(device, width, height, false, SurfaceFormat.Color);
        texture.SetData(data);
        return texture;
    }
}
