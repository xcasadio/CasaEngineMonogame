using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// What <see cref="ScreenEffectComponent.SubmitOverlay"/> queues while the service has a mask (ADR-0343): one entry that
/// carries the mask and its parameters, stretched over the whole view, sorted and placed like the plain veil.
/// </summary>
public class ScreenTransitionMaskSubmissionTests
{
    [Fact]
    public void AMaskedVeil_QueuesOneEntryThatCarriesTheMask_OverTheWholeView()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        var mask = new ScreenTransitionMask(CreateTexture(), new Rectangle(0, 0, 64, 32));
        component.Service.StartFade(10, 20, 30, 0, 10, 20, 30, 200, 1f, SpriteBlendMode.AlphaBlend, mask, 0f, 1f, 0.3f, true);
        component.Service.Update(0.25f);

        var cameraPosition = new Vector3(100f, 50f, 7f);
        component.SubmitOverlay(renderer, cameraPosition, 320, 240);

        var entry = Assert.Single(GetSpriteDatas(renderer).Cast<object>());
        Assert.Same(mask, GetField(entry, "TransitionMask"));
        Assert.Equal(0.25f, (float)GetField(entry, "MaskCoverage"), 5);
        Assert.Equal(0.3f, (float)GetField(entry, "MaskSoftness"));
        Assert.True((bool)GetField(entry, "MaskInvert"));
        Assert.Same(mask.Texture, GetField(entry, "Texture"));
        Assert.Equal(mask.Source, (Rectangle)GetField(entry, "SourceInTexture"));

        // The quad is centred on the camera and stretched over the whole view, like the plain veil.
        var worldMatrix = (Matrix)GetField(entry, "WorldMatrix");
        Assert.Equal(cameraPosition.X, worldMatrix.Translation.X, 3);
        Assert.Equal(cameraPosition.Y, worldMatrix.Translation.Y, 3);
        Assert.Equal(cameraPosition.Z, worldMatrix.Translation.Z, 3);
        Assert.Equal(320f, worldMatrix.M11, 2);
        Assert.Equal(240f, worldMatrix.M22, 2);

        Assert.Equal((int)RenderPass2D.ScreenEffects, ((RenderSortKey2D)GetField(entry, "SortKey")).RenderPass);
        Assert.Equal(SpriteBlendMode.AlphaBlend, (SpriteBlendMode)GetField(entry, "BlendMode"));
        Assert.True((bool)GetField(entry, "IgnoresDepth"));
        Assert.Equal(new Color(10, 20, 30, 50), (Color)GetField(entry, "Color"));
    }

    [Fact]
    public void AMaskWithoutATexture_QueuesNothing()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 1f, SpriteBlendMode.AlphaBlend, new ScreenTransitionMask(null, Rectangle.Empty), 0f, 1f, 0.1f, false);

        component.SubmitOverlay(renderer, Vector3.Zero, 320, 240, CreateTexture());

        Assert.Empty(GetSpriteDatas(renderer));
    }

    [Fact]
    public void AMaskedVeil_DoesNotUseTheOverlayPicture()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        var picture = CreateTexture();
        component.SetOverlayPicture(picture, new Rectangle(0, 0, 8, 8));
        var mask = new ScreenTransitionMask(CreateTexture(), new Rectangle(0, 0, 4, 4));
        component.Service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.AlphaBlend, mask, 0f, 0.5f, 0.1f, false);

        component.SubmitOverlay(renderer, Vector3.Zero, 320, 240);

        var entry = Assert.Single(GetSpriteDatas(renderer).Cast<object>());
        Assert.Same(mask.Texture, GetField(entry, "Texture"));
    }

    [Fact]
    public void APlainVeil_AfterAMaskedOne_CarriesNoMask()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        var mask = new ScreenTransitionMask(CreateTexture(), new Rectangle(0, 0, 4, 4));
        component.Service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.AlphaBlend, mask, 0f, 0.5f, 0.1f, false);
        component.SubmitOverlay(renderer, Vector3.Zero, 320, 240);
        component.Service.SetOverlay(0, 0, 0, 255, SpriteBlendMode.AlphaBlend);

        component.SubmitOverlay(renderer, Vector3.Zero, 320, 240, CreateTexture());

        var entries = GetSpriteDatas(renderer);
        Assert.Equal(2, entries.Count);
        Assert.Null(GetField(entries[1]!, "TransitionMask"));
    }

    [Fact]
    public void DrawScreenTransitionMask_RefusesAMaskWithoutATexture()
    {
        var renderer = CreateSpriteRenderer();
        var sortKey = new RenderSortKey2D((int)RenderPass2D.ScreenEffects, 0, 0, 0, 0, 0, 0);

        Assert.Throws<ArgumentNullException>(() => renderer.DrawScreenTransitionMask(null!, 0f, 0f, false, Vector2.Zero, Vector2.One, Color.Black, 0f, in sortKey, Rectangle.Empty, SpriteBlendMode.AlphaBlend));
        Assert.Throws<ArgumentException>(() => renderer.DrawScreenTransitionMask(new ScreenTransitionMask(null, Rectangle.Empty), 0f, 0f, false, Vector2.Zero, Vector2.One, Color.Black, 0f, in sortKey, Rectangle.Empty, SpriteBlendMode.AlphaBlend));
    }

    [Theory]
    [InlineData(SpriteBlendMode.Opaque, false)]
    [InlineData(SpriteBlendMode.AlphaBlend, false)]
    [InlineData(SpriteBlendMode.Additive, true)]
    [InlineData(SpriteBlendMode.Subtractive, true)]
    public void TheBlendsThatIgnoreAlpha_ScaleTheColour(SpriteBlendMode mode, bool scales)
    {
        Assert.Equal(scales, SpriteRendererComponent.ScalesColorByCover(mode));
    }

    private static Texture2D CreateTexture()
    {
        return (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
    }

    private static SpriteRendererComponent CreateSpriteRenderer() => new(CreateHeadlessGame());

    private static ScreenEffectComponent CreateScreenEffectComponent() => new(CreateHeadlessGame());

    private static CasaEngineGame CreateHeadlessGame()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(componentsField);
        componentsField!.SetValue(game, new GameComponentCollection());
        return game;
    }

    private static System.Collections.IList GetSpriteDatas(SpriteRendererComponent component)
    {
        var field = typeof(SpriteRendererComponent).GetField("_spriteDatas", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return (System.Collections.IList)field!.GetValue(component)!;
    }

    private static object GetField(object instance, string fieldName)
    {
        var field = instance.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return field!.GetValue(instance)!;
    }
}
