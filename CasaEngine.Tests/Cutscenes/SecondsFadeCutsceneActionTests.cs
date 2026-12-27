using CasaEngine.EditorServices.Cutscenes;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The explicit form of the FadeScreen action (ADR-0340): explicit colours with alpha, layer and wipe in seconds, started
/// in the update the action is reached and ended by the service's own ramp; and the colour-only form left as it was.
/// </summary>
public sealed class SecondsFadeCutsceneActionTests
{
    private const byte WitnessMarker = 9;

    // ---- JSON ----

    [Fact]
    public void ColourOnlyForm_SavesExactlyTheKeysItAlwaysSaved()
    {
        var node = SaveAction(new FadeScreenCutsceneActionData { R = 1, G = 2, B = 3, DurationSeconds = 0.5f, BlendMode = SpriteBlendMode.AlphaBlend });

        var keys = node.Properties().Select(property => property.Name).ToArray();
        Assert.Equal(new[] { "type", "r", "g", "b", "duration_seconds", "blend_mode" }, keys);
    }

    [Fact]
    public void ColourOnlyForm_LoadsAsBefore_AndIsNotExplicit()
    {
        var fade = Assert.IsType<FadeScreenCutsceneActionData>(LoadAction("{\"type\":\"FadeScreen\",\"r\":10,\"g\":20,\"b\":30,\"duration_seconds\":0.25,\"blend_mode\":\"Opaque\"}"));

        Assert.False(fade.IsExplicit);
        Assert.True(fade.HasColourChannels);
        Assert.Equal((10, 20, 30), (fade.R, fade.G, fade.B));
        Assert.Equal(0.25f, fade.DurationSeconds);
        Assert.Equal(SpriteBlendMode.Opaque, fade.BlendMode);
        Assert.Null(fade.From);
        Assert.Null(fade.Layer);
    }

    [Fact]
    public void ExplicitForm_RoundTrips_AndWritesNoColourChannel()
    {
        var action = Explicit(new Color(1, 2, 3, 4), new Color(5, 6, 7, 200), 1.5f, ScreenEffectLayer.AboveUI);
        action.WipeEdge = ScreenWipeEdge.Top;
        action.WipeFrom = 0f;
        action.WipeTo = 0.75f;

        JObject node = SaveAction(action);
        Assert.Null(node["r"]);
        Assert.Null(node["g"]);
        Assert.Null(node["b"]);

        var loaded = Assert.IsType<FadeScreenCutsceneActionData>(LoadAction(node.ToString()));
        Assert.True(loaded.IsExplicit);
        Assert.False(loaded.HasColourChannels);
        Assert.Equal(new Color(1, 2, 3, 4), loaded.From);
        Assert.Equal(new Color(5, 6, 7, 200), loaded.To);
        Assert.Equal(1.5f, loaded.DurationSeconds);
        Assert.Equal(ScreenEffectLayer.AboveUI, loaded.Layer);
        Assert.Equal(SpriteBlendMode.AlphaBlend, loaded.BlendMode);
        Assert.Equal(ScreenWipeEdge.Top, loaded.WipeEdge);
        Assert.Equal(0f, loaded.WipeFrom);
        Assert.Equal(0.75f, loaded.WipeTo);
        Assert.Empty(loaded.FormatErrors);
        Assert.Empty(ValidateAction(node));
    }

    [Fact]
    public void ExplicitForm_ReadsAnOpaqueColourWithThreeChannels_AndLeavesTheLayerUnset()
    {
        var fade = Assert.IsType<FadeScreenCutsceneActionData>(LoadAction("{\"type\":\"FadeScreen\",\"from\":[10,20,30],\"to\":[0,0,0,0],\"duration_seconds\":1}"));

        Assert.True(fade.IsExplicit);
        Assert.Equal(new Color(10, 20, 30, 255), fade.From);
        Assert.Equal(new Color(0, 0, 0, 0), fade.To);
        Assert.Null(fade.Layer);
    }

    // ---- Validator ----

    [Theory]
    [InlineData("\"to\":[0,0,0,0]", "FadeScreen.from is required.")]
    [InlineData("\"from\":[0,0,0,0]", "FadeScreen.to is required.")]
    [InlineData("\"layer\":\"AboveUI\",\"to\":[0,0,0,0]", "FadeScreen.from is required.")]
    public void Validate_OfAnExplicitFadeWithoutBothColours_IsRefused(string keys, string message)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse("{\"type\":\"FadeScreen\",\"duration_seconds\":1," + keys + "}")));

        Assert.Equal(message, error.Message);
    }

    [Theory]
    [InlineData("\"r\":0")]
    [InlineData("\"g\":0")]
    [InlineData("\"b\":0")]
    public void Validate_OfColourChannelsInTheExplicitForm_IsRefused(string channel)
    {
        var error = Assert.Single(ValidateAction(JObject.Parse("{\"type\":\"FadeScreen\",\"from\":[0,0,0,0],\"to\":[0,0,0,255],\"duration_seconds\":1," + channel + "}")));

        Assert.StartsWith("FadeScreen.r, g and b belong to the colour-only form", error.Message);
    }

    [Theory]
    [InlineData("\"layer\":\"Top\"", "FadeScreen.layer must be")]
    [InlineData("\"from\":[1,2]", "FadeScreen.from must be")]
    [InlineData("\"wipe_edge\":\"Left\",\"wipe_to\":1", "FadeScreen.wipe_from is required with a wipe_edge.")]
    [InlineData("\"wipe_edge\":\"Left\",\"wipe_from\":0", "FadeScreen.wipe_to is required with a wipe_edge.")]
    [InlineData("\"wipe_from\":0", "FadeScreen.wipe_edge is required with wipe_from and wipe_to.")]
    [InlineData("\"wipe_edge\":\"Left\",\"wipe_from\":0,\"wipe_to\":1.5", "FadeScreen.wipe_to must be a number from 0 to 1, but is 1.5.")]
    [InlineData("\"wipe_edge\":\"left\",\"wipe_from\":0,\"wipe_to\":1", "FadeScreen.wipe_edge must be")]
    [InlineData("\"sort_order\":1.5", "FadeScreen.sort_order must be an integer, but is 1.5.")]
    [InlineData("\"sort_order\":\"Veil\"", "FadeScreen.sort_order must be an integer, but is \"Veil\".")]
    [InlineData("\"sort_order\":2147483648", "FadeScreen.sort_order must be an integer, but is 2147483648.")]
    [InlineData("\"sort_order\":-2147483649", "FadeScreen.sort_order must be an integer, but is -2147483649.")]
    public void Validate_OfAMalformedExplicitFade_IsRefused(string keys, string message)
    {
        var node = JObject.Parse("{\"type\":\"FadeScreen\",\"from\":[0,0,0,255],\"to\":[0,0,0,0],\"duration_seconds\":1}");
        foreach (JProperty property in JObject.Parse("{" + keys + "}").Properties())
        {
            node[property.Name] = property.Value;
        }

        var error = Assert.Single(ValidateAction(node));
        Assert.StartsWith(message, error.Message);
    }

    [Fact]
    public void Validate_OfANegativeDuration_IsRefusedInBothForms()
    {
        Assert.Contains(ValidateAction(JObject.Parse("{\"type\":\"FadeScreen\",\"r\":0,\"g\":0,\"b\":0,\"duration_seconds\":-1}")),
            message => message.Message == "FadeScreen.duration_seconds must be greater than or equal to zero.");
        Assert.Contains(ValidateAction(JObject.Parse("{\"type\":\"FadeScreen\",\"from\":[0,0,0],\"to\":[0,0,0],\"duration_seconds\":-1}")),
            message => message.Message == "FadeScreen.duration_seconds must be greater than or equal to zero.");
    }

    // ---- Timing ----

    [Fact]
    public void ExplicitForm_SetsTheLayerAndStartsTheRampInTheUpdateItIsReached()
    {
        var harness = new Harness();
        harness.Play(new SequenceCutsceneActionData
        {
            Actions =
            {
                Explicit(new Color(0, 0, 0, 0), new Color(0, 0, 0, 255), 1f, ScreenEffectLayer.AboveUI),
                Witness(),
            },
        });
        Assert.Equal(ScreenEffectLayer.BelowUI, harness.Service.Layer);

        harness.CoroutineStep(1);

        Assert.Equal(ScreenEffectLayer.AboveUI, harness.Service.Layer);
        Assert.True(harness.Service.IsFading);
        Assert.Equal(0, harness.Service.A);
        Assert.Equal(SpriteBlendMode.AlphaBlend, harness.Service.Blend);

        harness.Service.Update(0.5f);
        Assert.Equal(128, harness.Service.A);
        harness.CoroutineStep(2);
        Assert.Equal(0, harness.Service.R);

        harness.Service.Update(0.5f);
        Assert.Equal(255, harness.Service.A);
        Assert.False(harness.Service.IsFading);

        // The ramp of the service is over: the next action runs at the next coroutine update.
        harness.CoroutineStep(3);
        Assert.Equal(WitnessMarker, harness.Service.R);
        Assert.Equal(CutsceneRuntimeState.Completed, harness.World.CutsceneDirector.GetDebugSnapshot().State);
    }

    [Fact]
    public void ExplicitForm_FollowsTheServiceClock_NotTheCoroutineDelta()
    {
        var harness = new Harness();
        harness.Play(new SequenceCutsceneActionData
        {
            Actions = { Explicit(new Color(0, 0, 0, 0), new Color(0, 0, 0, 255), 1f, ScreenEffectLayer.BelowUI), Witness() },
        });

        // Ten coroutine updates of 0.1 s each, but the service is not advanced: the action does not end on its own count.
        for (int update = 1; update <= 10; update++)
        {
            harness.CoroutineStep(update);
        }

        Assert.True(harness.Service.IsFading);
        Assert.Equal(0, harness.Service.R);
    }

    [Fact]
    public void ExplicitWipe_RampsTheCoverageOverSeconds()
    {
        var harness = new Harness();
        var wipe = Explicit(new Color(0, 0, 0, 255), new Color(0, 0, 0, 255), 2f, ScreenEffectLayer.AboveUI);
        wipe.WipeEdge = ScreenWipeEdge.Right;
        wipe.WipeFrom = 1f;
        wipe.WipeTo = 0f;
        harness.Play(new SequenceCutsceneActionData { Actions = { wipe, Witness() } });

        harness.CoroutineStep(1);
        Assert.Equal(ScreenWipeEdge.Right, harness.Service.WipeEdge);
        Assert.Equal(1f, harness.Service.Coverage);

        harness.Service.Update(0.5f);
        Assert.Equal(0.75f, harness.Service.Coverage, 5);
        harness.Service.Update(1.5f);
        Assert.Equal(0f, harness.Service.Coverage);

        harness.CoroutineStep(2);
        Assert.Equal(WitnessMarker, harness.Service.R);
        Assert.Equal(1f, harness.Service.Coverage);
    }

    [Fact]
    public void ExplicitFormOfZeroSeconds_AppliesTheTargetAndRunsTheNextActionInTheSameUpdate()
    {
        var harness = new Harness();
        harness.Play(new SequenceCutsceneActionData
        {
            Actions = { Explicit(new Color(0, 0, 0, 255), new Color(4, 5, 6, 77), 0f, ScreenEffectLayer.AboveUI), Witness() },
        });

        harness.CoroutineStep(1);

        Assert.Equal(WitnessMarker, harness.Service.R);
        Assert.Equal(ScreenEffectLayer.AboveUI, harness.Service.Layer);
    }

    [Fact]
    public void ExplicitForm_EndsWhenAnotherOverlayReplacesItsRamp()
    {
        var harness = new Harness();
        harness.Play(new SequenceCutsceneActionData
        {
            Actions = { Explicit(new Color(0, 0, 0, 0), new Color(0, 0, 0, 255), 10f, ScreenEffectLayer.BelowUI), Witness() },
        });

        harness.CoroutineStep(1);
        harness.Service.StartFade(0, 0, 0, 255, 255, 255, 10f, SpriteBlendMode.AlphaBlend);
        Assert.True(harness.Service.IsFading);

        harness.CoroutineStep(2);
        Assert.Equal(WitnessMarker, harness.Service.R);
    }

    [Fact]
    public void ExplicitForm_WithoutALayer_DrawsBelowTheInterface()
    {
        var harness = new Harness();
        harness.Service.Layer = ScreenEffectLayer.AboveUI;
        var fade = Explicit(new Color(0, 0, 0, 0), new Color(0, 0, 0, 255), 0f, ScreenEffectLayer.BelowUI);
        fade.Layer = null;
        harness.Play(fade);

        harness.CoroutineStep(1);

        Assert.Equal(ScreenEffectLayer.BelowUI, harness.Service.Layer);
    }

    [Fact]
    public void ColourOnlyForm_StillStartsOneUpdateLater_FromTheCurrentColour_AndKeepsTheLayer()
    {
        var harness = new Harness();
        harness.Service.Layer = ScreenEffectLayer.AboveUI;
        harness.Service.SetOverlay(100, 0, 0, SpriteBlendMode.Additive);
        harness.Play(new FadeScreenCutsceneActionData { R = 0, G = 0, B = 0, DurationSeconds = 1f, BlendMode = SpriteBlendMode.Additive });
        int serialBefore = harness.Service.RampSerial;

        harness.CoroutineStep(1);
        Assert.Equal(serialBefore, harness.Service.RampSerial);

        harness.CoroutineStep(2);
        Assert.True(harness.Service.IsFading);
        Assert.Equal(100, harness.Service.R);
        Assert.Equal(255, harness.Service.A);
        Assert.Equal(ScreenEffectLayer.AboveUI, harness.Service.Layer);
    }

    // ---- sort_order (ADR-0391) ----

    [Fact]
    public void SortOrder_RoundTrips_AndIsWrittenOnlyWhenGiven()
    {
        var ordered = Explicit(new Color(0, 0, 0, 0), new Color(0, 0, 0, 255), 1f, ScreenEffectLayer.BelowUI);
        ordered.SortOrder = 150;
        JObject node = SaveAction(ordered);
        Assert.Equal(150, (int)node["sort_order"]!);
        var loaded = Assert.IsType<FadeScreenCutsceneActionData>(LoadAction(node.ToString()));
        Assert.Equal(150, loaded.SortOrder);
        Assert.Empty(loaded.FormatErrors);

        JObject unordered = SaveAction(Explicit(new Color(0, 0, 0, 0), new Color(0, 0, 0, 255), 1f, ScreenEffectLayer.BelowUI));
        Assert.Null(unordered["sort_order"]);
        Assert.Null(Assert.IsType<FadeScreenCutsceneActionData>(LoadAction(unordered.ToString())).SortOrder);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(200)]
    [InlineData(int.MaxValue)]
    public void SortOrder_AcceptsEveryInt_EqualOrdersIncluded(int order)
    {
        // 100 and 200 are the orders of a BelowUI veil and of the 2D layer: an equal order is not refused, the engine warns
        // when it registers (ADR-0391).
        var node = JObject.Parse("{\"type\":\"FadeScreen\",\"from\":[0,0,0,0],\"to\":[0,0,0,255],\"duration_seconds\":1}");
        node["sort_order"] = order;

        Assert.Empty(ValidateAction(node));
        Assert.Equal(order, Assert.IsType<FadeScreenCutsceneActionData>(LoadAction(node.ToString())).SortOrder);
    }

    [Fact]
    public void SortOrder_PutsTheActionInTheExplicitForm()
    {
        var fade = Assert.IsType<FadeScreenCutsceneActionData>(LoadAction("{\"type\":\"FadeScreen\",\"sort_order\":150,\"duration_seconds\":1}"));
        Assert.True(fade.IsExplicit);

        var malformed = Assert.IsType<FadeScreenCutsceneActionData>(LoadAction("{\"type\":\"FadeScreen\",\"r\":0,\"g\":0,\"b\":0,\"sort_order\":\"x\",\"duration_seconds\":1}"));
        Assert.True(malformed.IsExplicit);

        var messages = ValidateAction(JObject.Parse("{\"type\":\"FadeScreen\",\"r\":0,\"g\":0,\"b\":0,\"sort_order\":150,\"duration_seconds\":1}"));
        Assert.Contains(messages, message => message.Message == "FadeScreen.r, g and b belong to the colour-only form: with from, to, layer, sort_order or a wipe, give the target colour in to.");
    }

    [Fact]
    public void ExplicitForm_SetsItsSortOrder_InTheUpdateItIsReached()
    {
        var harness = new Harness();
        var fade = Explicit(new Color(0, 0, 0, 0), new Color(0, 0, 0, 255), 1f, ScreenEffectLayer.AboveUI);
        fade.SortOrder = 150;
        harness.Play(fade);
        Assert.Null(harness.Service.SortOrder);

        harness.CoroutineStep(1);

        Assert.Equal(150, harness.Service.SortOrder);
        Assert.Equal(ScreenEffectLayer.AboveUI, harness.Service.Layer);
        Assert.True(harness.Service.IsFading);
    }

    [Fact]
    public void ExplicitForm_WithoutSortOrder_ClearsTheOrderOfAnEarlierFade()
    {
        var harness = new Harness();
        harness.Service.SortOrder = 150;
        harness.Play(Explicit(new Color(0, 0, 0, 0), new Color(0, 0, 0, 255), 0f, ScreenEffectLayer.BelowUI));

        harness.CoroutineStep(1);

        Assert.Null(harness.Service.SortOrder);
        Assert.Equal(ScreenEffectLayer.BelowUI, harness.Service.Layer);
    }

    [Fact]
    public void ColourOnlyForm_AfterAnOrderedExplicitFade_KeepsItsOrderAndLayer()
    {
        // D29: the colour-only form sets neither the layer nor the order; it inherits those an explicit fade left.
        var harness = new Harness();
        var ordered = Explicit(new Color(0, 0, 0, 0), new Color(0, 0, 0, 255), 0f, ScreenEffectLayer.AboveUI);
        ordered.SortOrder = 150;
        harness.Play(new SequenceCutsceneActionData
        {
            Actions =
            {
                ordered,
                new FadeScreenCutsceneActionData { R = 0, G = 0, B = 0, DurationSeconds = 1f, BlendMode = SpriteBlendMode.AlphaBlend },
            },
        });

        harness.CoroutineStep(1);
        harness.CoroutineStep(2);
        harness.CoroutineStep(3);

        Assert.True(harness.Service.IsFading);
        Assert.Equal(150, harness.Service.SortOrder);
        Assert.Equal(ScreenEffectLayer.AboveUI, harness.Service.Layer);
    }

    // ---- Helpers ----

    private static FadeScreenCutsceneActionData Explicit(Color from, Color to, float seconds, ScreenEffectLayer layer)
        => new()
        {
            From = from,
            To = to,
            DurationSeconds = seconds,
            Layer = layer,
            BlendMode = SpriteBlendMode.AlphaBlend,
        };

    /// <summary>An instant fade that paints the red channel with a marker: it shows the update it ran in.</summary>
    private static FadeScreenCutsceneActionData Witness()
        => Explicit(new Color((int)WitnessMarker, 0, 0, 0), new Color((int)WitnessMarker, 0, 0, 0), 0f, ScreenEffectLayer.AboveUI);

    private static JObject SaveAction(CutsceneActionData action)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { RootAction = action }, node);
        return (JObject)node["root_action"];
    }

    private static CutsceneActionData LoadAction(string json)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = JObject.Parse(json) };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.RootAction;
    }

    private static IReadOnlyList<CutsceneValidationMessage> ValidateAction(JObject action)
    {
        var node = new JObject { ["version"] = 1, ["root_action"] = action };
        var asset = new CutsceneAsset();
        CutsceneAssetJsonSerializer.Load(asset, node);
        return asset.Validate().Messages;
    }

    private sealed class Harness
    {
        public Harness()
        {
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(componentsField);
            componentsField!.SetValue(game, new GameComponentCollection());

            var component = new ScreenEffectComponent(game);
            SetBackingField(game, nameof(CasaEngineGame.ScreenEffectComponent), component);

            World = new World();
            SetBackingField(World, nameof(World.Game), game);
            Service = component.Service;
        }

        public World World { get; }

        public ScreenEffectService Service { get; }

        public void Play(CutsceneActionData root)
        {
            World.CutsceneDirector.Play(new CutsceneAsset { Name = "Seconds", RootAction = root });
            Assert.True(World.CutsceneDirector.IsPlaying);
        }

        /// <summary>The world's coroutine update of one game update. The caller steps the service itself.</summary>
        public void CoroutineStep(long update)
            => World.CoroutineManager.Update(new CoroutineUpdateContext(0.1f, 0.1f, 1f, update));

        private static void SetBackingField(object instance, string propertyName, object value)
        {
            var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(field);
            field!.SetValue(instance, value);
        }
    }
}
