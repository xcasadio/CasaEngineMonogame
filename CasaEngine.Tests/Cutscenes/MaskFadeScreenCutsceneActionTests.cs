using CasaEngine.EditorServices.Cutscenes;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using Texture = CasaEngine.Framework.Assets.Textures.Texture;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The mask keys of the FadeScreen action (ADR-0343): JSON, validation, the ramp started through the texture asset of the
/// mask, the hold on that texture, and the failures when it cannot be read. No GPU: the image is a texture object that was
/// never created on a device. The catalogue is global state, so this class runs in <see cref="ProjectEnvironmentCollection"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class MaskFadeScreenCutsceneActionTests : IDisposable
{
    private static readonly Guid MaskId = Guid.Parse("c3000000-0000-4000-8000-000000000001");
    private static readonly Guid ImageId = Guid.Parse("c3000000-0000-4000-8000-000000000002");
    private static readonly Guid CutsceneId = Guid.Parse("c3000000-0000-4000-8000-000000000003");
    private static readonly Guid BrokenMaskId = Guid.Parse("c3000000-0000-4000-8000-000000000004");

    private const string MaskName = "unit-mask";
    private const string BrokenMaskName = "unit-broken-mask";
    private const string CutsceneName = "unit-cutscene";

    public MaskFadeScreenCutsceneActionTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(MaskId) { Name = MaskName, FileName = "unit-mask.texture", AssetType = "texture" });
        AssetCatalog.AddInternal(new AssetInfo(BrokenMaskId) { Name = BrokenMaskName, FileName = "unit-broken.texture", AssetType = "texture" });
        AssetCatalog.AddInternal(new AssetInfo(ImageId) { Name = "unit-image", FileName = "unit-image.png", AssetType = "png" });
        AssetCatalog.AddInternal(new AssetInfo(CutsceneId) { Name = CutsceneName, FileName = "unit.cutscene", AssetType = "cutscene" });
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
    }

    // ---- JSON ----

    [Fact]
    public void TheMaskKeys_RoundTrip_AndMakeTheFormExplicit()
    {
        var action = Masked(0f, 1f);
        action.MaskSoftness = 0.25f;
        action.MaskInvert = true;

        JObject node = SaveAction(action);
        Assert.Equal(MaskName, (string)node["mask"]!);
        Assert.Null(node["r"]);

        var loaded = Assert.IsType<FadeScreenCutsceneActionData>(LoadAction(node.ToString()));
        Assert.True(loaded.IsExplicit);
        Assert.Equal(MaskName, loaded.Mask);
        Assert.Equal(0f, loaded.MaskFrom);
        Assert.Equal(1f, loaded.MaskTo);
        Assert.Equal(0.25f, loaded.MaskSoftness);
        Assert.True(loaded.MaskInvert);
        Assert.Empty(loaded.FormatErrors);
        Assert.Empty(ValidateAction(node));
    }

    [Fact]
    public void WithoutSoftnessAndInvert_NoKeyIsWritten()
    {
        JObject node = SaveAction(Masked(1f, 0f));

        Assert.Null(node["mask_softness"]);
        Assert.Null(node["mask_invert"]);
        Assert.Null(node["wipe_edge"]);
    }

    [Fact]
    public void AMaskKeyAlone_MakesTheFormExplicit()
    {
        var fade = Assert.IsType<FadeScreenCutsceneActionData>(LoadAction("{\"type\":\"FadeScreen\",\"mask\":\"m\"}"));

        Assert.True(fade.IsExplicit);
    }

    // ---- Validation ----

    [Theory]
    [InlineData("\"mask\":\"m\",\"mask_to\":1", "FadeScreen.mask_from is required with a mask.")]
    [InlineData("\"mask\":\"m\",\"mask_from\":0", "FadeScreen.mask_to is required with a mask.")]
    [InlineData("\"mask\":\"m\",\"mask_from\":-0.5,\"mask_to\":1", "FadeScreen.mask_from must be a number from 0 to 1, but is -0.5.")]
    [InlineData("\"mask\":\"m\",\"mask_from\":0,\"mask_to\":1.5", "FadeScreen.mask_to must be a number from 0 to 1, but is 1.5.")]
    [InlineData("\"mask\":\"m\",\"mask_from\":0,\"mask_to\":1,\"mask_softness\":2", "FadeScreen.mask_softness must be a number from 0 to 1, but is 2.")]
    [InlineData("\"mask_from\":0,\"mask_to\":1", "FadeScreen.mask is required with mask_from, mask_to, mask_softness and mask_invert.")]
    [InlineData("\"mask_invert\":true", "FadeScreen.mask is required with mask_from, mask_to, mask_softness and mask_invert.")]
    [InlineData("\"mask\":\"m\",\"mask_from\":0,\"mask_to\":1,\"wipe_edge\":\"Left\",\"wipe_from\":0,\"wipe_to\":1", "FadeScreen.mask and wipe_edge cannot be used together: a fade is either a wipe or a transition through a mask.")]
    public void AMalformedMask_IsRefused(string keys, string message)
    {
        var node = JObject.Parse("{\"type\":\"FadeScreen\",\"from\":[0,0,0,255],\"to\":[0,0,0,0],\"duration_seconds\":1,\"blend_mode\":\"AlphaBlend\"," + keys + "}");

        var messages = ValidateAction(node);

        Assert.Contains(messages, entry => entry.Message == message);
    }

    [Theory]
    [InlineData("\"mask\":\"\"")]
    [InlineData("\"mask\":3")]
    [InlineData("\"mask_invert\":\"yes\"")]
    [InlineData("\"mask_softness\":\"soft\"")]
    public void AMaskKeyOfTheWrongKind_IsAFormatError(string keys)
    {
        var node = JObject.Parse("{\"type\":\"FadeScreen\",\"from\":[0,0,0,255],\"to\":[0,0,0,0],\"duration_seconds\":1," + keys + "}");
        var fade = Assert.IsType<FadeScreenCutsceneActionData>(LoadAction(node.ToString()));

        Assert.NotEmpty(fade.FormatErrors);
        Assert.True(fade.IsExplicit);
        Assert.NotEmpty(ValidateAction(node));
    }

    // ---- Play ----

    [Fact]
    public void ThePlay_StartsTheRampThroughTheTextureOfTheMask_InTheUpdateItIsReached()
    {
        var rig = new Rig();
        var action = Masked(0.25f, 0.75f);
        action.MaskInvert = true;
        rig.Play(action);

        rig.CoroutineStep(1);

        var mask = rig.Service.Mask;
        Assert.NotNull(mask);
        Assert.Same(rig.Image, mask!.Texture);
        Assert.Equal(new Rectangle(0, 0, 32, 16), mask.Source);
        Assert.Equal(0.25f, rig.Service.Coverage);
        Assert.Equal(FadeScreenCutsceneActionData.DefaultMaskSoftness, rig.Service.MaskSoftness);
        Assert.True(rig.Service.MaskInvert);
        Assert.Equal(ScreenEffectLayer.AboveUI, rig.Service.Layer);
        Assert.True(rig.Service.IsFading);
        Assert.Equal(1, rig.MaskHoldCount);

        rig.Service.Update(0.5f);
        Assert.Equal(0.5f, rig.Service.Coverage, 5);
        rig.CoroutineStep(2);
        Assert.Equal(CutsceneRuntimeState.Playing, rig.State);

        rig.Service.Update(0.5f);
        rig.CoroutineStep(3);
        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
        Assert.Equal(0.75f, rig.Service.Coverage);
        Assert.Same(mask, rig.Service.Mask);

        // The hold on the texture is given back when the action ends; the service keeps its reference.
        Assert.Equal(0, rig.MaskHoldCount);
    }

    [Fact]
    public void AStoppedPlay_GivesTheTextureBack()
    {
        var rig = new Rig();
        rig.Play(Masked(0f, 1f));
        rig.CoroutineStep(1);
        Assert.Equal(1, rig.MaskHoldCount);

        rig.World.CutsceneDirector.Stop();
        rig.CoroutineStep(2);

        Assert.Equal(0, rig.MaskHoldCount);
    }

    [Fact]
    public void AnInstantMaskFade_EndsAtOnce_AndGivesTheTextureBack()
    {
        var rig = new Rig();
        var action = Masked(0f, 0.5f);
        action.DurationSeconds = 0f;
        rig.Play(action);

        rig.CoroutineStep(1);

        Assert.Equal(CutsceneRuntimeState.Completed, rig.State);
        Assert.Equal(0.5f, rig.Service.Coverage);
        Assert.NotNull(rig.Service.Mask);
        Assert.Equal(0, rig.MaskHoldCount);
    }

    [Fact]
    public void OnAGameDrivenClock_TheMaskIsPosedStepByStep_AndItsTextureGivenBack()
    {
        var rig = new Rig();
        CutsceneDirector director = rig.World.RuntimeSystems.CreateCutsceneDirector(4);
        director.Play(new CutsceneAsset { Name = "Stepped", RootAction = Masked(0f, 1f) });

        for (int step = 1; step <= 3; step++)
        {
            director.Step();
            Assert.Same(rig.Image, rig.Service.Mask!.Texture);
            Assert.Equal(step / 4f, rig.Service.Coverage);
            Assert.Equal(1, rig.MaskHoldCount);
        }

        // The arrival at a full coverage no longer needs the mask; the action ends on the next step.
        director.Step();
        Assert.Null(rig.Service.Mask);
        Assert.Equal(1f, rig.Service.Coverage);
        director.Step();
        Assert.False(director.IsPlaying);
        Assert.Equal(0, rig.MaskHoldCount);
    }

    [Fact]
    public void OnAGameDrivenClock_AStopPosesTheTargetOfTheMask_AndTheTextureIsGivenBackAtTheNextStep()
    {
        var rig = new Rig();
        CutsceneDirector director = rig.World.RuntimeSystems.CreateCutsceneDirector(4);
        director.Play(new CutsceneAsset { Name = "Stopped", RootAction = Masked(0f, 0.5f) });
        director.Step();

        director.Stop();
        Assert.Equal(0.5f, rig.Service.Coverage);
        Assert.Same(rig.Image, rig.Service.Mask!.Texture);
        director.Step();
        Assert.Equal(0, rig.MaskHoldCount);
    }

    [Fact]
    public void OnAGameDrivenClock_AnUnknownMaskFailsThePlay()
    {
        var rig = new Rig();
        CutsceneDirector director = rig.World.RuntimeSystems.CreateCutsceneDirector(4);
        var action = Masked(0f, 1f);
        action.Mask = "nowhere";
        director.Play(new CutsceneAsset { Name = "Unknown", RootAction = action });

        director.Step();

        Assert.Equal(CutsceneRuntimeState.Failed, director.GetDebugSnapshot().State);
        Assert.False(rig.Service.Active);
    }

    [Fact]
    public void AnUnknownMask_FailsThePlay_WithTheReason()
    {
        var rig = new Rig();
        var action = Masked(0f, 1f);
        action.Mask = "nowhere";
        rig.Play(action);

        rig.CoroutineStep(1);

        rig.AssertFailedWith("FadeScreen: mask 'nowhere' cannot be used. No texture asset 'nowhere' is registered in this project.");
        Assert.Null(rig.Service.Mask);
    }

    [Fact]
    public void AMaskThatIsAnotherKindOfAsset_FailsThePlay()
    {
        var rig = new Rig();
        var action = Masked(0f, 1f);
        action.Mask = CutsceneName;
        rig.Play(action);

        rig.CoroutineStep(1);

        rig.AssertFailedWith($"FadeScreen: mask '{CutsceneName}' cannot be used. No texture asset '{CutsceneName}' is registered in this project.");
    }

    [Fact]
    public void AMaskTextureThatCannotBeRead_FailsThePlay_AndHoldsNothing()
    {
        var rig = new Rig();
        var action = Masked(0f, 1f);
        action.Mask = BrokenMaskName;
        rig.Play(action);

        rig.CoroutineStep(1);

        rig.AssertFailedWith($"FadeScreen: mask '{BrokenMaskName}' cannot be used. The texture file is damaged.");
        Assert.Equal(0, rig.HoldCount(BrokenMaskId));
    }

    [Fact]
    public void AMaskGivenByItsId_IsFound()
    {
        var rig = new Rig();
        var action = Masked(0f, 1f);
        action.Mask = MaskId.ToString();
        rig.Play(action);

        rig.CoroutineStep(1);

        Assert.NotNull(rig.Service.Mask);
    }

    [Fact]
    public void WithoutARunningGame_AMaskFailsThePlay()
    {
        var service = new ScreenEffectService();
        var world = new World();
        world.CutsceneDirector.EffectHost = new Host(service);
        world.CutsceneDirector.Play(new CutsceneAsset { Name = "NoGame", RootAction = Masked(0f, 1f) });

        world.CoroutineManager.Update(new CoroutineUpdateContext(0.1f, 0.1f, 1f, 1));

        var snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.StartsWith($"FadeScreen: mask '{MaskName}' needs a running game", snapshot.ActiveActionStopReason);
    }

    [Theory]
    [InlineData(150)]
    [InlineData(null)]
    public void ThePlay_SetsTheSortOrderOfTheAction_NullWhenItHasNone(int? order)
    {
        var rig = new Rig();
        rig.Service.SortOrder = 42;
        var action = Masked(0f, 1f);
        action.SortOrder = order;
        rig.Play(action);

        rig.CoroutineStep(1);

        Assert.Equal(order, rig.Service.SortOrder);
        Assert.Equal(ScreenEffectLayer.AboveUI, rig.Service.Layer);
        Assert.True(rig.Service.IsFading);
    }

    // ---- Helpers ----

    private static FadeScreenCutsceneActionData Masked(float from, float to)
        => new()
        {
            From = new Color(0, 0, 0, 255),
            To = new Color(0, 0, 0, 255),
            DurationSeconds = 1f,
            Layer = ScreenEffectLayer.AboveUI,
            BlendMode = SpriteBlendMode.AlphaBlend,
            Mask = MaskName,
            MaskFrom = from,
            MaskTo = to,
        };

    private static JObject SaveAction(CutsceneActionData action)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = action }, node);
        return (JObject)node["root_action"]!;
    }

    private static CutsceneActionData LoadAction(string json)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.RootAction!;
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }

    private sealed class Host : ICutsceneEffectHost
    {
        public Host(ScreenEffectService screenEffects) => ScreenEffects = screenEffects;

        public CasaEngine.Framework.Audio.AudioService? Audio => null;

        public ScreenEffectService ScreenEffects { get; }

        public bool AllowGameRequest(CutsceneActionData action) => true;
    }

    private sealed class TextureLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            if (fileName.Contains("unit-broken", StringComparison.Ordinal))
            {
                throw new InvalidDataException("The texture file is damaged.");
            }

            return new Texture(ImageId, null);
        }

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class ImageLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => Rig.CreateImage();

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class Rig
    {
        private readonly AssetContentManager _manager;

        public Rig()
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(componentsField);
            componentsField!.SetValue(game, new GameComponentCollection());

            _manager = new AssetContentManager();
            _manager.RegisterAssetLoader(typeof(Texture), new TextureLoader());
            _manager.RegisterAssetLoader(typeof(Texture2D), new ImageLoader());
            SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), _manager);

            var component = new ScreenEffectComponent(game);
            SetBackingField(game, nameof(CasaEngineGame.ScreenEffectComponent), component);
            Service = component.Service;

            World = new World();
            SetBackingField(World, nameof(World.Game), game);
        }

        public World World { get; }

        public ScreenEffectService Service { get; }

        public CutsceneRuntimeState State => World.CutsceneDirector.GetDebugSnapshot().State;

        /// <summary>The image the texture of the mask loads, the same instance for every hold of the image.</summary>
        public Texture2D Image => _manager.Acquire<Texture2D>(ImageId).Asset;

        public int MaskHoldCount => HoldCount(MaskId);

        public int HoldCount(Guid id)
        {
            var leases = (System.Collections.IDictionary)typeof(AssetContentManager).GetField("_leases", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_manager)!;
            if (!leases.Contains(id))
            {
                return 0;
            }

            var lease = leases[id]!;
            return (int)lease.GetType().GetField("HandleCount", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(lease)!;
        }

        public static Texture2D CreateImage()
        {
            var image = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
            typeof(Texture2D).GetField("width", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(image, 32);
            typeof(Texture2D).GetField("height", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(image, 16);
            return image;
        }

        public void Play(CutsceneActionData root)
        {
            World.CutsceneDirector.Play(new CutsceneAsset { Name = "Mask", RootAction = root });
            Assert.True(World.CutsceneDirector.IsPlaying);
        }

        public void CoroutineStep(long update)
            => World.CoroutineManager.Update(new CoroutineUpdateContext(0.1f, 0.1f, 1f, update));

        public void AssertFailedWith(string message)
        {
            var snapshot = World.CutsceneDirector.GetDebugSnapshot();
            Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
            Assert.Equal(message, snapshot.ActiveActionStopReason);
        }

        private static void SetBackingField(object instance, string propertyName, object value)
        {
            var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            field!.SetValue(instance, value);
        }
    }
}
