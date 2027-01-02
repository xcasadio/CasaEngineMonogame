using CasaEngine.Framework.Assets;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using XnaTextureCube = Microsoft.Xna.Framework.Graphics.TextureCube;

namespace CasaEngine.Framework.Rendering.Environment;

/// <summary>What the generators of environment cubemaps share.</summary>
internal static class GeneratedCubemaps
{
    private const int MinSize = 16;

    public static readonly CubeMapFace[] Faces =
    [
        CubeMapFace.PositiveX,
        CubeMapFace.NegativeX,
        CubeMapFace.PositiveY,
        CubeMapFace.NegativeY,
        CubeMapFace.PositiveZ,
        CubeMapFace.NegativeZ,
    ];

    public static int NormalizeSize(int requestedSize, int defaultSize, int maxSize)
        => requestedSize <= 0 ? defaultSize : Math.Clamp(requestedSize, MinSize, maxSize);

    /// <summary>A cubemap whose texels are the colour <paramref name="evaluate"/> gives to their direction.</summary>
    public static XnaTextureCube Build<TSettings>(
        AssetContentManager assetContentManager,
        int size,
        TSettings settings,
        Func<Vector3, TSettings, Vector4> evaluate,
        string name)
    {
        var cubemap = new XnaTextureCube(assetContentManager.GraphicsDevice, size, mipMap: false, SurfaceFormat.Vector4);
        for (int faceIndex = 0; faceIndex < Faces.Length; faceIndex++)
        {
            var facePixels = new Vector4[size * size];
            int pixelIndex = 0;

            for (int y = 0; y < size; y++)
            {
                float faceV = 1.0f - (2.0f * (y + 0.5f) / size);
                for (int x = 0; x < size; x++)
                {
                    float faceU = (2.0f * (x + 0.5f) / size) - 1.0f;
                    Vector3 direction = PanoramaEnvironmentGenerator.GetDirectionForFace(Faces[faceIndex], faceU, faceV);
                    facePixels[pixelIndex++] = evaluate(direction, settings);
                }
            }

            cubemap.SetData(Faces[faceIndex], facePixels);
        }

        cubemap.Name = name;
        return cubemap;
    }
}
