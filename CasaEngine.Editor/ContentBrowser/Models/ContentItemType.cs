namespace CasaEngine.Editor.ContentBrowser.Models;

/// <summary>Types of assets recognised by the Content Browser.</summary>
public enum ContentItemType
{
    Unknown,
    Folder,
    Texture,
    Sprite,
    Model,
    Sound,
    Script,
    Scene,
    Shader,
    Font,
    Material,
    Prefab,
    Animation,
    World,
    Particle,
    TileMap,
    AudioMixer,
    /// <summary>A type declared by a plugin of the project; its extension tells which one.</summary>
    PluginAsset,
    /// <summary>A <c>.matdef</c> file: a material type of the project.</summary>
    MaterialDefinition,
}
