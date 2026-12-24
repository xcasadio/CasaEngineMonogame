using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Assets.Fonts;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Splines;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;
using CasaEngine.Framework.Video;

using Microsoft.Xna.Framework.Graphics;
using Texture = CasaEngine.Framework.Assets.Textures.Texture;
using XnaTextureCube = Microsoft.Xna.Framework.Graphics.TextureCube;

namespace CasaEngine.Framework.Assets;

public static class AssetLoaderRegistry
{
    // Read from the registration itself, so that the list cannot miss a loader.
    private static readonly Lazy<HashSet<Type>> EngineTypes = new(() =>
    {
        var manager = new AssetContentManager();
        RegisterLoaders(manager);
        return new HashSet<Type>(manager.LoaderTypes);
    });

    /// <summary>The asset types <see cref="RegisterLoaders"/> registers: a plugin cannot take them (ADR-0406).</summary>
    internal static IReadOnlySet<Type> EngineAssetTypes => EngineTypes.Value;

    public static void RegisterLoaders(AssetContentManager assetContentManager)
    {
        assetContentManager.RegisterAssetLoader(typeof(Texture2D), new Texture2DLoader());
        assetContentManager.RegisterAssetLoader(typeof(XnaTextureCube), new TextureCubeLoader());
        assetContentManager.RegisterAssetLoader(typeof(Effect), new EffectLoader());
        assetContentManager.RegisterAssetLoader(typeof(IAudioClip), new AudioClipLoader());
        assetContentManager.RegisterAssetLoader(typeof(RiggedModel), new ModelLoader());
        assetContentManager.RegisterAssetLoader(typeof(SkeletonDefinition), new SkeletonDefinitionLoader());
        assetContentManager.RegisterAssetLoader(typeof(AnimationClip), new AnimationClipLoader());
        assetContentManager.RegisterAssetLoader(typeof(RetargetProfile), new RetargetProfileLoader());
        //assetContentManager.RegisterAssetLoader(typeof(Cursor), new CursorLoader());

        assetContentManager.RegisterAssetLoader(typeof(ObjectBase), new AssetLoader<ObjectBase>());
        assetContentManager.RegisterAssetLoader(typeof(Entity), new AssetLoader<Entity>());
        assetContentManager.RegisterAssetLoader(typeof(SkinnedMesh), new AssetLoader<SkinnedMesh>());
        assetContentManager.RegisterAssetLoader(typeof(StaticModel), new AssetLoader<StaticModel>());
        assetContentManager.RegisterAssetLoader(typeof(Animation2dData), new AssetLoader<Animation2dData>());
        assetContentManager.RegisterAssetLoader(typeof(DirectionalAnimation2dData), new DirectionalAnimation2dDataLoader());
        assetContentManager.RegisterAssetLoader(typeof(SpriteData), new AssetLoader<SpriteData>());
        assetContentManager.RegisterAssetLoader(typeof(Texture), new AssetLoader<Texture>());
        assetContentManager.RegisterAssetLoader(typeof(TileMapData), new AssetLoader<TileMapData>());
        assetContentManager.RegisterAssetLoader(typeof(TileSetData), new AssetLoader<TileSetData>());
        assetContentManager.RegisterAssetLoader(typeof(UIScreenAsset), new AssetLoader<UIScreenAsset>());
        assetContentManager.RegisterAssetLoader(typeof(Scene.World.World), new AssetLoader<Scene.World.World>());
        assetContentManager.RegisterAssetLoader(typeof(PlayerStartupSettings), new AssetLoader<PlayerStartupSettings>());
        assetContentManager.RegisterAssetLoader(typeof(GameplayModeAsset), new AssetLoader<GameplayModeAsset>());
        assetContentManager.RegisterAssetLoader(typeof(TypedDataAsset), new TypedDataAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(ButtonsMapping), new AssetLoader<ButtonsMapping>());
        assetContentManager.RegisterAssetLoader(typeof(UserSettingsAsset), new UserSettingsAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(EnvironmentAsset), new EnvironmentAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(MaterialAsset), new MaterialAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(ParticleEffectAsset), new ParticleEffectAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(CutsceneAsset), new CutsceneAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(VisualEffectAsset), new VisualEffectAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(DialogueAsset), new DialogueAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(SoundAsset), new SoundAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(AudioMixerAsset), new AudioMixerAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(BitmapFont), new BitmapFontLoader());
        assetContentManager.RegisterAssetLoader(typeof(MdecVideoAsset), new MdecVideoAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(CameraTrackAsset), new CameraTrackAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(TransformTrackAsset), new TransformTrackAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(SplineAsset), new SplineAssetLoader());
        assetContentManager.RegisterAssetLoader(typeof(CollisionTriangleMesh), new CollisionTriangleMeshLoader());
    }
}