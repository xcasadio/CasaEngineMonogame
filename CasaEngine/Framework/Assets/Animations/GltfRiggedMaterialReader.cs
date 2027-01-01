using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SharpGLTF.Schema2;
using System.Text.Json.Nodes;
using GltfMaterial = SharpGLTF.Schema2.Material;
using GltfModelRoot = SharpGLTF.Schema2.ModelRoot;

namespace CasaEngine.Framework.Assets.Animations;

internal sealed class GltfRiggedMaterialReader
{
    private const string BlendModeKey = "blend_mode";

    private readonly string _modelPath;
    private readonly GraphicsDevice _device;
    private readonly RiggedModel _model;
    private readonly bool _requiresClearCoat;
    private readonly Dictionary<GltfMaterial, RiggedModelMaterial> _materials = new();
    private readonly Dictionary<int, RiggedMaterialImage> _images = new();
    private readonly RiggedModelMaterial _defaultMaterial = new();

    public GltfRiggedMaterialReader(string modelPath, GraphicsDevice device, RiggedModel model, GltfModelRoot root)
    {
        _modelPath = modelPath;
        _device = device;
        _model = model;
        _requiresClearCoat = root.ExtensionsRequired.Contains("KHR_materials_clearcoat");
    }

    public static bool ValidateExtensions(GltfModelRoot root, string modelPath)
    {
        foreach (string extension in root.ExtensionsRequired)
        {
            if (!IsSupportedExtension(extension))
            {
                Logs.WriteError($"Rigged model '{modelPath}': required glTF extension '{extension}' is not supported.");
                return false;
            }
        }

        foreach (string extension in root.ExtensionsUsed)
        {
            if (!IsSupportedExtension(extension))
            {
                Logs.WriteWarning($"Rigged model '{modelPath}': optional glTF extension '{extension}' is not supported by this reader.");
            }
        }

        return true;
    }

    /// <summary>True when <paramref name="source"/> was read successfully by this reader.</summary>
    public bool IsRead(GltfMaterial source) => source != null && _materials.ContainsKey(source);

    public bool TryRead(GltfMaterial source, out RiggedModelMaterial material)
    {
        if (source == null)
        {
            material = _defaultMaterial;
            return true;
        }

        if (_materials.TryGetValue(source, out material))
        {
            return true;
        }

        material = new RiggedModelMaterial
        {
            Name = source.Name ?? string.Empty,
            SourceIndex = source.LogicalIndex,
            DoubleSided = source.DoubleSided,
            Unlit = source.Unlit,
        };

        switch (source.Alpha)
        {
            case AlphaMode.OPAQUE:
                material.AlphaMode = RiggedMaterialAlphaMode.Opaque;
                break;
            case AlphaMode.MASK:
                material.AlphaMode = RiggedMaterialAlphaMode.Mask;
                break;
            case AlphaMode.BLEND:
                material.AlphaMode = RiggedMaterialAlphaMode.Blend;
                break;
            default:
                Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(source)}': unsupported alpha mode '{source.Alpha}'.");
                return false;
        }

        if (!TryReadBlendMode(source, material.AlphaMode, out var blendMode))
        {
            return false;
        }

        material.BlendMode = blendMode;

        bool valid = true;
        material.AlphaCutoff = Bound(source.AlphaCutoff, 0.0f, float.MaxValue, source, "alphaCutoff", ref valid);

        var baseColor = source.FindChannel("BaseColor");
        if (baseColor != null)
        {
            var value = baseColor.Value.Color;
            material.BaseColorFactor = new Vector4(
                Bound(value.X, 0.0f, 1.0f, source, "baseColorFactor.r", ref valid),
                Bound(value.Y, 0.0f, 1.0f, source, "baseColorFactor.g", ref valid),
                Bound(value.Z, 0.0f, 1.0f, source, "baseColorFactor.b", ref valid),
                Bound(value.W, 0.0f, 1.0f, source, "baseColorFactor.a", ref valid));
        }

        var metallicRoughness = source.FindChannel("MetallicRoughness");
        material.HasMetallicRoughness = metallicRoughness != null;
        if (metallicRoughness != null)
        {
            material.MetallicFactor = Bound(metallicRoughness.Value.GetFactor("MetallicFactor"), 0.0f, 1.0f, source, "metallicFactor", ref valid);
            material.RoughnessFactor = Bound(metallicRoughness.Value.GetFactor("RoughnessFactor"), 0.0f, 1.0f, source, "roughnessFactor", ref valid);
        }
        else if (source.Unlit)
        {
            material.MetallicFactor = 0.0f;
        }

        var normal = source.FindChannel("Normal");
        if (normal != null)
        {
            material.NormalScale = Bound(normal.Value.GetFactor("NormalScale"), -float.MaxValue, float.MaxValue, source, "normalTexture.scale", ref valid);
        }

        var occlusion = source.FindChannel("Occlusion");
        if (occlusion != null)
        {
            material.OcclusionStrength = Bound(occlusion.Value.GetFactor("OcclusionStrength"), 0.0f, 1.0f, source, "occlusionTexture.strength", ref valid);
        }

        var emissive = source.FindChannel("Emissive");
        if (emissive != null)
        {
            var value = emissive.Value.Color;
            material.EmissiveFactor = new Vector3(
                Bound(value.X, 0.0f, 1.0f, source, "emissiveFactor.r", ref valid),
                Bound(value.Y, 0.0f, 1.0f, source, "emissiveFactor.g", ref valid),
                Bound(value.Z, 0.0f, 1.0f, source, "emissiveFactor.b", ref valid));
        }

        var specular = source.FindChannel("SpecularFactor");
        var specularColor = source.FindChannel("SpecularColor");
        material.HasSpecularExtension = specular != null || specularColor != null;
        if (specular != null)
        {
            material.SpecularFactor = Bound(specular.Value.GetFactor("SpecularFactor"), 0.0f, 1.0f, source, "specularFactor", ref valid);
        }
        if (specularColor != null)
        {
            var value = specularColor.Value.Color;
            material.SpecularColorFactor = new Vector3(
                Bound(value.X, 0.0f, float.MaxValue, source, "specularColorFactor.r", ref valid),
                Bound(value.Y, 0.0f, float.MaxValue, source, "specularColorFactor.g", ref valid),
                Bound(value.Z, 0.0f, float.MaxValue, source, "specularColorFactor.b", ref valid));
        }

        var clearCoat = source.FindChannel("ClearCoat");
        if (clearCoat != null)
        {
            material.ClearCoatFactor = Bound(clearCoat.Value.GetFactor("ClearCoatFactor"), 0.0f, 1.0f, source, "clearcoatFactor", ref valid);
            var roughness = source.FindChannel("ClearCoatRoughness");
            if (roughness != null)
            {
                material.ClearCoatRoughnessFactor = Bound(roughness.Value.GetFactor("RoughnessFactor"), 0.0f, 1.0f, source, "clearcoatRoughnessFactor", ref valid);
            }
        }

        if (!valid || !ValidateClearCoatTextures(source))
        {
            return false;
        }

        if (!TryReadTexture(source, "BaseColor", out var baseTexture)
            || !TryReadTexture(source, "MetallicRoughness", out var metallicRoughnessTexture)
            || !TryReadTexture(source, "Normal", out var normalTexture)
            || !TryReadTexture(source, "Occlusion", out var occlusionTexture)
            || !TryReadTexture(source, "Emissive", out var emissiveTexture)
            || !TryReadTexture(source, "SpecularFactor", out var specularTexture)
            || !TryReadTexture(source, "SpecularColor", out var specularColorTexture))
        {
            return false;
        }

        material.BaseColorTexture = baseTexture;
        material.MetallicRoughnessTexture = metallicRoughnessTexture;
        material.NormalTexture = normalTexture;
        material.OcclusionTexture = occlusionTexture;
        material.EmissiveTexture = emissiveTexture;
        material.SpecularTexture = specularTexture;
        material.SpecularColorTexture = specularColorTexture;
        _materials.Add(source, material);
        return true;
    }

    private bool TryReadBlendMode(GltfMaterial source, RiggedMaterialAlphaMode alphaMode, out RiggedMaterialBlendMode blendMode)
    {
        blendMode = RiggedMaterialBlendMode.Alpha;
        if (source.Extras is not JsonObject extras || !extras.TryGetPropertyValue(BlendModeKey, out JsonNode node))
        {
            return true;
        }

        string value = node is JsonValue jsonValue && jsonValue.TryGetValue(out string text) ? text : null;
        switch (value)
        {
            case "alpha":
                blendMode = RiggedMaterialBlendMode.Alpha;
                break;
            case "additive":
                blendMode = RiggedMaterialBlendMode.Additive;
                break;
            case "subtractive":
                blendMode = RiggedMaterialBlendMode.Subtractive;
                break;
            default:
                Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(source)}': extras.{BlendModeKey} '{node?.ToJsonString()}' is not \"alpha\", \"additive\" or \"subtractive\".");
                return false;
        }

        if (alphaMode != RiggedMaterialAlphaMode.Blend)
        {
            Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(source)}': extras.{BlendModeKey} requires alphaMode BLEND, but the alpha mode is {alphaMode}.");
            return false;
        }

        return true;
    }

    private static bool IsSupportedExtension(string extension)
    {
        return extension is "KHR_materials_specular" or "KHR_materials_clearcoat" or "KHR_materials_unlit"
            or "KHR_mesh_quantization";
    }

    private float Bound(float value, float minimum, float maximum, GltfMaterial material, string field, ref bool valid)
    {
        if (!float.IsFinite(value))
        {
            Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(material)}': {field} is not finite.");
            valid = false;
            return 0.0f;
        }

        float bounded = Math.Clamp(value, minimum, maximum);
        if (bounded != value)
        {
            Logs.WriteWarning($"Rigged model '{_modelPath}', material '{Describe(material)}': {field} {value} is outside [{minimum}, {maximum}] and was bounded to {bounded}.");
        }

        return bounded;
    }

    private bool ValidateClearCoatTextures(GltfMaterial material)
    {
        string[] channels = ["ClearCoat", "ClearCoatRoughness", "ClearCoatNormal"];
        foreach (string channelName in channels)
        {
            if (!TryResolveChannel(material, channelName, out _, out var texture))
            {
                return false;
            }

            if (texture == null)
            {
                continue;
            }

            string message = $"Rigged model '{_modelPath}', material '{Describe(material)}', channel '{channelName}': clear-coat textures are not supported.";
            if (_requiresClearCoat)
            {
                Logs.WriteError(message);
                return false;
            }

            Logs.WriteWarning(message);
        }

        return true;
    }

    private bool TryReadTexture(GltfMaterial material, string channelName, out RiggedMaterialTexture result)
    {
        result = null;
        if (!TryResolveChannel(material, channelName, out var channel, out var source))
        {
            return false;
        }

        if (source == null)
        {
            return true;
        }

        Image image;
        TextureSampler sampler;
        try
        {
            image = source.PrimaryImage;
            if (image?.Content.IsExtendedFormat == true)
            {
                image = source.FallbackImage;
            }
            sampler = source.Sampler;
        }
        catch (ArgumentOutOfRangeException exception)
        {
            Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(material)}', channel '{channelName}': invalid image or sampler reference: {exception.Message}");
            return false;
        }

        if (image == null || image.LogicalIndex < 0 || image.Content.IsEmpty)
        {
            Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(material)}', channel '{channelName}': supported texture image is missing or empty.");
            return false;
        }

        if (!image.Content.IsPng && !image.Content.IsJpg)
        {
            Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(material)}', channel '{channelName}': image {image.LogicalIndex} is not PNG or JPEG.");
            return false;
        }

        int coordinate = channel.Value.TextureCoordinate;
        if (coordinate < 0)
        {
            Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(material)}', channel '{channelName}': invalid TEXCOORD index {coordinate}.");
            return false;
        }

        if (channel.Value.TextureTransform != null)
        {
            Logs.WriteWarning($"Rigged model '{_modelPath}', material '{Describe(material)}', channel '{channelName}': KHR_texture_transform is not supported.");
        }

        TextureAddressMode? addressU = ReadAddress(sampler?.WrapS ?? TextureWrapMode.REPEAT);
        TextureAddressMode? addressV = ReadAddress(sampler?.WrapT ?? TextureWrapMode.REPEAT);
        RiggedTextureMinFilter? minFilter = ReadMinFilter(sampler?.MinFilter ?? TextureMipMapFilter.DEFAULT);
        RiggedTextureMagFilter? magFilter = ReadMagFilter(sampler?.MagFilter ?? TextureInterpolationFilter.DEFAULT);
        if (addressU == null || addressV == null || minFilter == null || magFilter == null)
        {
            Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(material)}', channel '{channelName}': invalid texture sampler.");
            return false;
        }

        bool newImage = !_images.TryGetValue(image.LogicalIndex, out var ownedImage);
        if (newImage)
        {
            string sourcePath = image.Content.SourcePath;
            ownedImage = new RiggedMaterialImage(image.Content.Content.ToArray(), _modelPath, image.LogicalIndex)
            {
                SourcePath = string.IsNullOrWhiteSpace(sourcePath) ? null : sourcePath,
            };
            _images.Add(image.LogicalIndex, ownedImage);
            _model.OwnMaterialImage(ownedImage);
        }

        try
        {
            if (channelName == "BaseColor")
            {
                ownedImage.UseLegacyTexture(_device);
            }
            else if (newImage && _device != null)
            {
                ownedImage.Load(_device);
            }
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(material)}', channel '{channelName}': failed to load image {image.LogicalIndex}: {exception.Message}");
            return false;
        }

        result = new RiggedMaterialTexture
        {
            Image = ownedImage,
            ImageIndex = image.LogicalIndex,
            TextureCoordinate = coordinate,
            AddressU = addressU.Value,
            AddressV = addressV.Value,
            MinFilter = minFilter.Value,
            MagFilter = magFilter.Value,
        };
        return true;
    }

    private bool TryResolveChannel(GltfMaterial material, string channelName, out MaterialChannel? channel, out SharpGLTF.Schema2.Texture texture)
    {
        channel = material.FindChannel(channelName);
        try
        {
            texture = channel?.Texture;
            return true;
        }
        catch (ArgumentOutOfRangeException exception)
        {
            Logs.WriteError($"Rigged model '{_modelPath}', material '{Describe(material)}', channel '{channelName}': invalid texture reference: {exception.Message}");
            texture = null;
            return false;
        }
    }

    private static TextureAddressMode? ReadAddress(TextureWrapMode mode) => mode switch
    {
        TextureWrapMode.REPEAT => TextureAddressMode.Wrap,
        TextureWrapMode.CLAMP_TO_EDGE => TextureAddressMode.Clamp,
        TextureWrapMode.MIRRORED_REPEAT => TextureAddressMode.Mirror,
        _ => null,
    };

    private static RiggedTextureMinFilter? ReadMinFilter(TextureMipMapFilter filter) => filter switch
    {
        TextureMipMapFilter.DEFAULT => RiggedTextureMinFilter.Unspecified,
        TextureMipMapFilter.NEAREST => RiggedTextureMinFilter.Nearest,
        TextureMipMapFilter.LINEAR => RiggedTextureMinFilter.Linear,
        TextureMipMapFilter.NEAREST_MIPMAP_NEAREST => RiggedTextureMinFilter.NearestMipmapNearest,
        TextureMipMapFilter.LINEAR_MIPMAP_NEAREST => RiggedTextureMinFilter.LinearMipmapNearest,
        TextureMipMapFilter.NEAREST_MIPMAP_LINEAR => RiggedTextureMinFilter.NearestMipmapLinear,
        TextureMipMapFilter.LINEAR_MIPMAP_LINEAR => RiggedTextureMinFilter.LinearMipmapLinear,
        _ => null,
    };

    private static RiggedTextureMagFilter? ReadMagFilter(TextureInterpolationFilter filter) => filter switch
    {
        TextureInterpolationFilter.DEFAULT => RiggedTextureMagFilter.Unspecified,
        TextureInterpolationFilter.NEAREST => RiggedTextureMagFilter.Nearest,
        TextureInterpolationFilter.LINEAR => RiggedTextureMagFilter.Linear,
        _ => null,
    };

    private static string Describe(GltfMaterial material)
    {
        return string.IsNullOrWhiteSpace(material.Name) ? $"#{material.LogicalIndex}" : material.Name;
    }
}
