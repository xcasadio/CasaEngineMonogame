using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StbImageSharp;

namespace CasaEngine.Framework.Rendering.Models;

public enum RiggedMaterialAlphaMode
{
    Opaque,
    Mask,
    Blend,
}

/// <summary>
/// How a <see cref="RiggedMaterialAlphaMode.Blend"/> material combines with the target (ADR-0292).
/// The source colour is the shader output premultiplied by its alpha; the alpha of the target is kept
/// by <see cref="Additive"/> and <see cref="Subtractive"/>.
/// </summary>
public enum RiggedMaterialBlendMode
{
    /// <summary>Usual alpha blending of a glTF <c>BLEND</c> material.</summary>
    Alpha,
    /// <summary><c>dst + rgb * a</c>.</summary>
    Additive,
    /// <summary><c>dst - rgb * a</c>, bounded at 0.</summary>
    Subtractive,
}

public enum RiggedTextureMinFilter
{
    Unspecified,
    Nearest,
    Linear,
    NearestMipmapNearest,
    LinearMipmapNearest,
    NearestMipmapLinear,
    LinearMipmapLinear,
}

public enum RiggedTextureMagFilter
{
    Unspecified,
    Nearest,
    Linear,
}

/// <summary>A texture reference and its per-channel glTF sampling parameters.</summary>
public sealed class RiggedMaterialTexture
{
    /// <summary>
    /// The model-owned image, or null when read without a graphics device. Do not dispose it independently;
    /// recovery on the same device preserves its reference, while a different device requires a new reference.
    /// </summary>
    public Texture2D Texture => Image?.Texture;
    internal RiggedMaterialImage Image { get; set; }
    internal Texture2D LegacyTexture => Image?.LegacyTexture;
    public int ImageIndex { get; internal set; }
    public int TextureCoordinate { get; internal set; }
    public TextureAddressMode AddressU { get; internal set; } = TextureAddressMode.Wrap;
    public TextureAddressMode AddressV { get; internal set; } = TextureAddressMode.Wrap;
    public RiggedTextureMinFilter MinFilter { get; internal set; }
    public RiggedTextureMagFilter MagFilter { get; internal set; }
}

internal sealed class RiggedMaterialImage : IDisposable
{
    private readonly byte[] _content;
    private bool _requiresLegacyTexture;
    private TrackedTexture _texture;
    private TrackedTexture _legacyTexture;

    public string ModelPath { get; }
    public int ImageIndex { get; }

    /// <summary>The path of the image file when the source file references an external image; null for an embedded image.</summary>
    public string SourcePath { get; init; }

    /// <summary>A copy of the encoded image bytes as the source file holds them (PNG or JPEG), for the editor import (ADR-0299).</summary>
    internal byte[] CopyContent() => (byte[])_content.Clone();
    public Texture2D Texture => _texture;
    public Texture2D LegacyTexture => _legacyTexture;

    public RiggedMaterialImage(byte[] content, string modelPath, int imageIndex)
    {
        _content = content;
        ModelPath = modelPath;
        ImageIndex = imageIndex;
    }

    public void Load(GraphicsDevice device)
    {
        bool needsTexture = NeedsReload(_texture, device);
        bool needsLegacyTexture = _requiresLegacyTexture && NeedsReload(_legacyTexture, device);
        if (!needsTexture && !needsLegacyTexture)
        {
            return;
        }

        var image = ImageResult.FromMemory(_content, ColorComponents.RedGreenBlueAlpha);
        TrackedTexture replacementTexture = null;
        TrackedTexture replacementLegacyTexture = null;
        try
        {
            if (needsTexture)
            {
                if (CanRestoreInPlace(_texture, device))
                {
                    _texture.Restore(image.Data);
                }
                else
                {
                    replacementTexture = CreateTexture(device, image);
                }
            }

            if (needsLegacyTexture)
            {
                DefaultColorProcessors.ZeroTransparentPixels(image.Data);
                if (CanRestoreInPlace(_legacyTexture, device))
                {
                    _legacyTexture.Restore(image.Data);
                }
                else
                {
                    replacementLegacyTexture = CreateTexture(device, image);
                }
            }
        }
        catch
        {
            replacementTexture?.Dispose();
            replacementLegacyTexture?.Dispose();
            throw;
        }

        if (replacementTexture != null)
        {
            _texture?.Dispose();
            _texture = replacementTexture;
        }

        if (replacementLegacyTexture != null)
        {
            _legacyTexture?.Dispose();
            _legacyTexture = replacementLegacyTexture;
        }
    }

    public void UseLegacyTexture(GraphicsDevice device)
    {
        _requiresLegacyTexture = true;
        if (device != null)
        {
            Load(device);
        }
    }

    public void Dispose()
    {
        _texture?.Dispose();
        _legacyTexture?.Dispose();
        _texture = null;
        _legacyTexture = null;
    }

    private static bool NeedsReload(TrackedTexture texture, GraphicsDevice device)
    {
        return texture == null || texture.IsDisposed || texture.ContentInvalidated
            || !ReferenceEquals(texture.GraphicsDevice, device);
    }

    private static bool CanRestoreInPlace(TrackedTexture texture, GraphicsDevice device)
    {
        return texture != null && !texture.IsDisposed && ReferenceEquals(texture.GraphicsDevice, device);
    }

    private static TrackedTexture CreateTexture(GraphicsDevice device, ImageResult image)
    {
        var texture = new TrackedTexture(device, image.Width, image.Height);
        try
        {
            texture.SetData(image.Data);
            return texture;
        }
        catch
        {
            texture.Dispose();
            throw;
        }
    }

    private sealed class TrackedTexture : Texture2D
    {
        // The DesktopGL shader model used by the engine exposes 16 pixel samplers.
        private const int PixelTextureSlotCount = 16;

        public bool ContentInvalidated { get; private set; }

        public TrackedTexture(GraphicsDevice device, int width, int height)
            : base(device, width, height)
        {
        }

        public void Restore(byte[] pixels)
        {
            SetData(pixels);
            // MonoGame caches texture references even when their native handles have changed.
            for (int slot = 0; slot < PixelTextureSlotCount; slot++)
            {
                if (ReferenceEquals(GraphicsDevice.Textures[slot], this))
                {
                    GraphicsDevice.Textures[slot] = null;
                    GraphicsDevice.Textures[slot] = this;
                }
            }

            ContentInvalidated = false;
        }

        protected override void GraphicsDeviceResetting()
        {
            base.GraphicsDeviceResetting();
            ContentInvalidated = true;
        }
    }
}

/// <summary>
/// Material data imported with a rigged submesh. Colour factors are linear; colour texture RGB is sRGB,
/// while texture alpha, normal, metallic-roughness, occlusion and specular-strength data are linear.
/// </summary>
public sealed class RiggedModelMaterial
{
    public string Name { get; internal set; } = string.Empty;

    /// <summary>The index of the material in the source file; -1 for the default material of a primitive without one.</summary>
    public int SourceIndex { get; internal set; } = -1;

    /// <summary>True when the source material has a metallic-roughness channel; otherwise its factors are the glTF defaults.</summary>
    public bool HasMetallicRoughness { get; internal set; }
    public Vector4 BaseColorFactor { get; internal set; } = Vector4.One;
    public float MetallicFactor { get; internal set; } = 1.0f;
    public float RoughnessFactor { get; internal set; } = 1.0f;
    public float NormalScale { get; internal set; } = 1.0f;
    public float OcclusionStrength { get; internal set; } = 1.0f;
    public Vector3 EmissiveFactor { get; internal set; } = Vector3.Zero;
    public float ClearCoatFactor { get; internal set; }
    public float ClearCoatRoughnessFactor { get; internal set; }
    public bool HasSpecularExtension { get; internal set; }
    public float SpecularFactor { get; internal set; } = 1.0f;
    public Vector3 SpecularColorFactor { get; internal set; } = Vector3.One;
    public RiggedMaterialAlphaMode AlphaMode { get; internal set; }
    public float AlphaCutoff { get; internal set; } = 0.5f;
    /// <summary>Blending of a <see cref="RiggedMaterialAlphaMode.Blend"/> material, read from <c>extras.blend_mode</c>.</summary>
    public RiggedMaterialBlendMode BlendMode { get; internal set; }
    public bool DoubleSided { get; internal set; }

    /// <summary>
    /// True when the source material has the glTF extension <c>KHR_materials_unlit</c>: the submesh is drawn with its base colour
    /// (factor, texture and vertex colour) and no lighting, and the other channels are kept but not read (ADR-0607). A material
    /// given by the component wins over it.
    /// </summary>
    public bool Unlit { get; internal set; }

    /// <summary>
    /// The <c>BaseColor</c> constant of the unlit techniques: <see cref="BaseColorFactor"/> as a display colour, which is what the
    /// skinning effect multiplies. Its alpha is not read there: it goes through <see cref="SkinnedMaterialCoverage"/>.
    /// </summary>
    internal Vector4 UnlitBaseColor => ColorSpace.Encode(BaseColorFactor);

    public RiggedMaterialTexture BaseColorTexture { get; internal set; }
    public RiggedMaterialTexture MetallicRoughnessTexture { get; internal set; }
    public RiggedMaterialTexture NormalTexture { get; internal set; }
    public RiggedMaterialTexture OcclusionTexture { get; internal set; }
    public RiggedMaterialTexture EmissiveTexture { get; internal set; }
    public RiggedMaterialTexture SpecularTexture { get; internal set; }
    public RiggedMaterialTexture SpecularColorTexture { get; internal set; }
}
