using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>What the cutscene editor shows of the explicit form of FadeScreen (ADR-0340); the colour-only form is unchanged.</summary>
public sealed class ExplicitFadeScreenEditingTests
{
    [Fact]
    public void TheSummary_OfTheExplicitForm_ShowsBothColoursAndTheDuration()
    {
        var fade = new FadeScreenCutsceneActionData { From = new Color(0, 0, 0, 0), To = new Color(16, 32, 48, 255), DurationSeconds = 1.5f };

        Assert.Equal("FadeScreen  1.5 s  #00000000 → #102030", CutsceneActionSummary.Describe(fade));
    }

    [Fact]
    public void TheSummary_OfAnExplicitFade_GivesItsScreenLayerOrder_AfterTheDuration_OnlyWhenItHasOne()
    {
        var fade = new FadeScreenCutsceneActionData { From = new Color(0, 0, 0, 0), To = new Color(16, 32, 48, 255), DurationSeconds = 1.5f, SortOrder = -150 };
        var masked = new FadeScreenCutsceneActionData { From = new Color(0, 0, 0, 255), To = new Color(0, 0, 0, 255), DurationSeconds = 1f, Mask = "diagonal", SortOrder = 150 };

        Assert.Equal("FadeScreen  1.5 s  order -150  #00000000 → #102030", CutsceneActionSummary.Describe(fade));
        Assert.Equal("FadeScreen  1 s  order 150  mask diagonal  #000000 → #000000", CutsceneActionSummary.Describe(masked));

        fade.SortOrder = null;
        Assert.Equal("FadeScreen  1.5 s  #00000000 → #102030", CutsceneActionSummary.Describe(fade));
    }

    [Fact]
    public void TheSummary_OfTheColourOnlyForm_IsUnchanged()
    {
        var fade = new FadeScreenCutsceneActionData { R = 16, G = 32, B = 48, DurationSeconds = 1.5f };

        Assert.Equal("FadeScreen  → #102030 over 1.5 s", CutsceneActionSummary.Describe(fade));
    }

    [Fact]
    public void TheReadOnlyDocument_ShowsTheKeysOfTheExplicitForm()
    {
        var asset = new CutsceneAsset
        {
            Name = "Explicit",
            RootAction = new FadeScreenCutsceneActionData
            {
                From = new Color(1, 2, 3, 4),
                To = new Color(5, 6, 7, 8),
                DurationSeconds = 0.5f,
                Layer = ScreenEffectLayer.AboveUI,
                BlendMode = SpriteBlendMode.AlphaBlend,
                WipeEdge = ScreenWipeEdge.Left,
                WipeFrom = 0f,
                WipeTo = 0.25f,
            },
        };

        var document = CutsceneReadOnlyDocumentBuilder.Build(asset);

        Assert.Equal(
            new[]
            {
                "from=1, 2, 3, 4", "to=5, 6, 7, 8", "duration_seconds=0.5", "layer=AboveUI", "blend_mode=AlphaBlend",
                "wipe_edge=Left", "wipe_from=0", "wipe_to=0.25",
            },
            document.RootAction!.Properties.Select(property => $"{property.Name}={property.Value}").ToArray());
    }

    [Fact]
    public void TheDeclaredDuration_OfTheExplicitForm_IsItsDurationInSeconds()
    {
        var fade = new FadeScreenCutsceneActionData { From = Color.Black, To = Color.Black, DurationSeconds = 2f };

        Assert.True(CutsceneActionDuration.TryGetProperty(fade, out var property, out var unit));
        Assert.Equal("duration_seconds", property.Key);
        Assert.Equal(CutsceneDurationUnit.Seconds, unit);
    }
}
