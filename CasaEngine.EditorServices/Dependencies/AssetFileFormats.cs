using CasaEngine.Framework.Configuration;

namespace CasaEngine.EditorServices.Dependencies;

/// <summary>How the index reads a file of a project, by extension (ADR-0603).</summary>
internal enum AssetFileFormat
{
    /// <summary>Not declared: read as text unless its first bytes hold a zero.</summary>
    Unknown,

    Text,

    /// <summary>Cites no other file.</summary>
    Binary,

    /// <summary>A binary glTF: only its JSON part cites files.</summary>
    Glb,
}

/// <summary>
/// The declared formats. Every extension a published game takes must be declared here; a test fails otherwise, so a new
/// binary format that cites assets cannot be forgotten.
/// </summary>
internal static class AssetFileFormats
{
    private static readonly HashSet<string> Texts = new(StringComparer.OrdinalIgnoreCase)
    {
        Constants.FileNameExtensions.Entity, Constants.FileNameExtensions.World, Constants.FileNameExtensions.PlayerStartupSettings,
        Constants.FileNameExtensions.GameplayMode, Constants.FileNameExtensions.ButtonsMapping,
        Constants.FileNameExtensions.Texture, Constants.FileNameExtensions.Sprite, Constants.FileNameExtensions.Animation2d,
        Constants.FileNameExtensions.TileMap, Constants.FileNameExtensions.TileSet, Constants.FileNameExtensions.UIScreen,
        Constants.FileNameExtensions.Model, Constants.FileNameExtensions.StaticModel, Constants.FileNameExtensions.Skeleton,
        Constants.FileNameExtensions.SkeletonAnimation, Constants.FileNameExtensions.RetargetProfile,
        Constants.FileNameExtensions.Material, Constants.FileNameExtensions.MaterialDefinition,
        Constants.FileNameExtensions.MaterialGraph, Constants.FileNameExtensions.Environment, Constants.FileNameExtensions.Shader,
        Constants.FileNameExtensions.Particle, Constants.FileNameExtensions.VisualEffect, Constants.FileNameExtensions.Cutscene,
        Constants.FileNameExtensions.Dialogue, Constants.FileNameExtensions.Sound, Constants.FileNameExtensions.AudioMixer,
        Constants.FileNameExtensions.CameraTrack, Constants.FileNameExtensions.Spline, Constants.FileNameExtensions.Plugin,
        Constants.FileNameExtensions.TextureFlipbooks,
        ".gltf", ".fnt", ".xaml", ".fx", ".fxh", ".json", ".cs",
    };

    private static readonly HashSet<string> Binaries = new(StringComparer.OrdinalIgnoreCase)
    {
        Constants.FileNameExtensions.MdecVideo, Constants.FileNameExtensions.CollisionMesh,
        ".png", ".gif", ".jpg", ".jpeg", ".bmp", ".tga", ".dds", ".hdr", ".wav", ".ogg", ".cur", ".bin", ".ttf", ".otf",
        ".mgfxc", ".cfx", ".dll", ".exe", ".pdb",
    };

    public static AssetFileFormat Of(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        if (string.Equals(extension, ".glb", StringComparison.OrdinalIgnoreCase))
        {
            return AssetFileFormat.Glb;
        }

        return Texts.Contains(extension) ? AssetFileFormat.Text
            : Binaries.Contains(extension) ? AssetFileFormat.Binary
            : AssetFileFormat.Unknown;
    }
}
