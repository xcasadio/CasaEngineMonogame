using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>What the cutscene editor shows and edits of a transition through a mask (ADR-0343).</summary>
public sealed class MaskFadeScreenEditingTests
{
    private static FadeScreenCutsceneActionData MaskFade() => new()
    {
        From = new Color(0, 0, 0, 255),
        To = new Color(0, 0, 0, 255),
        DurationSeconds = 1f,
        Mask = "diagonal",
        MaskFrom = 1f,
        MaskTo = 0f,
    };

    [Fact]
    public void TheSummary_NamesTheMask()
    {
        Assert.Equal("FadeScreen  #000000 → #000000 over 1 s  mask diagonal", CutsceneActionSummary.Describe(MaskFade()));
    }

    [Fact]
    public void TheReadOnlyDocument_ShowsTheMaskKeys_WithTheDefaultSoftnessAndInversion()
    {
        var asset = new CutsceneAsset { Name = "Mask", RootAction = MaskFade() };

        var document = CutsceneReadOnlyDocumentBuilder.Build(asset);

        Assert.Equal(
            new[]
            {
                "from=0, 0, 0, 255", "to=0, 0, 0, 255", "duration_seconds=1", "layer=", "blend_mode=Opaque",
                "mask=diagonal", "mask_from=1", "mask_to=0", "mask_softness=0.1", "mask_invert=false",
            },
            document.RootAction!.Properties.Select(property => $"{property.Name}={property.Value}").ToArray());
    }

    [Fact]
    public void TheMaskProperty_DesignatesATexture()
    {
        var mask = CutsceneActionPropertyEditor.FindProperty(MaskFade(), "mask")!;

        Assert.Equal(CutsceneActionPropertySemantic.Texture, mask.Semantic);
        Assert.Equal("texture", CutsceneReferenceOptions.GetAssetType(mask.Semantic));
    }

    [Fact]
    public void EditingAMaskKey_KeepsTheExplicitForm()
    {
        var fade = new FadeScreenCutsceneActionData { R = 1, G = 2, B = 3, DurationSeconds = 1f, HasColourChannels = true };

        CutsceneActionPropertyEditor.FindProperty(fade, "mask_invert")!.SetValue(fade, true);

        Assert.False(fade.HasColourChannels);
        Assert.True(fade.MaskInvert);
    }

    [Fact]
    public void ClearingTheMask_LeavesNoMask_AndClearingTheInversionLeavesItUnset()
    {
        var fade = MaskFade();
        fade.MaskInvert = true;

        CutsceneActionPropertyEditor.FindProperty(fade, "mask")!.SetValue(fade, string.Empty);
        CutsceneActionPropertyEditor.FindProperty(fade, "mask_invert")!.SetValue(fade, null);

        Assert.Null(fade.Mask);
        Assert.Null(fade.MaskInvert);
    }
}
