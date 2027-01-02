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
/// Covers <see cref="ScreenEffectComponent.SubmitOverlay"/>: the placement formula (camera-cancel,
/// full-viewport scale, Y flip), the render pass/sort key, the blend mode and the colour it submits
/// to a real (headless-constructed) <see cref="SpriteRendererComponent"/> - the only proof, short of
/// running the game, that the whole slice's drawing is wired correctly (plan §4, item 4/8's "blocage
/// de relecture"). Uses the same headless-construction technique as
/// <c>SpriteRendererComponentBlendModeTests</c>: the component's queuing methods never touch
/// <see cref="GraphicsDevice"/>, only <c>Flush</c>/<c>Draw</c> does.
/// </summary>
public class ScreenEffectComponentSubmissionTests
{
    private static readonly Rectangle SourceRectangle = new(0, 0, 16, 16);

    [Fact]
    public void SubmitOverlay_WhenServiceIsActive_QueuesOneSpriteWithTheCameraCancelledPosition()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.SetOverlay(10, 20, 30, SpriteBlendMode.Additive);

        var cameraPosition = new Vector3(100f, 50f, 0f);
        var texture = CreateTexture();

        component.SubmitOverlay(renderer, cameraPosition, viewportWidth: 320, viewportHeight: 240, overlayTexture: texture);

        var spriteDatas = TestReflection.GetField<System.Collections.IList>(typeof(SpriteRendererComponent), renderer, "_spriteDatas");
        Assert.Single(spriteDatas);

        var entry = spriteDatas[0]!;

        // Mirrors BackdropRenderer.Draw's tint block exactly: worldPosition = (cameraPosition.X -
        // halfWidth, cameraPosition.Y + halfHeight), origin (0,0). DrawSprite then re-adds half the
        // (1x1) source size scaled by (viewportWidth, viewportHeight) to centre the quad on that
        // position - which, for a full-viewport quad with origin (0,0), lands the quad's centre
        // exactly on cameraPosition: the two half-viewport terms cancel out algebraically. A quad
        // that forgot the camera-cancel term entirely (used raw `position` with no
        // `- cameraPosition`) would NOT reduce to cameraPosition here, so this pins the mandatory
        // mutation (b) from the plan.
        var worldMatrix = (Matrix)TestReflection.GetField(entry, "WorldMatrix");
        Assert.Equal(cameraPosition.X, worldMatrix.Translation.X, 3);
        Assert.Equal(cameraPosition.Y, worldMatrix.Translation.Y, 3);

        // Scale: the quad is stretched to the full viewport (scale.X * sourceInTexture.Width with a
        // 1x1 source == the raw scale vector). Rotation is 0 here, so the transform's diagonal reads
        // back the scale directly, with no need for a full decompose.
        Assert.Equal(320f, worldMatrix.M11, 2);
        Assert.Equal(240f, worldMatrix.M22, 2);

        var sortKey = (RenderSortKey2D)TestReflection.GetField(entry, "SortKey");
        Assert.Equal((int)RenderPass2D.ScreenEffects, sortKey.RenderPass);

        var blendMode = (SpriteBlendMode)TestReflection.GetField(entry, "BlendMode");
        Assert.Equal(SpriteBlendMode.Additive, blendMode);

        var color = (Color)TestReflection.GetField(entry, "Color");
        Assert.Equal(new Color(10, 20, 30), color);

        // ADR-0034: the full-screen veil must cover every pixel regardless of what a world
        // sprite already wrote to the depth buffer there, so the submission must carry IgnoresDepth.
        var ignoresDepth = (bool)TestReflection.GetField(entry, "IgnoresDepth");
        Assert.True(ignoresDepth);
    }

    [Fact]
    public void SubmitOverlay_WithANonZeroCameraDepth_SubmitsTheOverlayAtThatDepth()
    {
        // Proves the fade tracks the camera's own depth (docs/engine/screen-effects.md,
        // docs/engine/scrolling-layers.md §4): with a non-zero cameraPosition.Z, the overlay must be
        // submitted at that same Z, exactly like ScrollingLayerComponent.Submit's tint quad
        // (cameraTarget.Z) - not pinned at a literal 0f, which would depth-reject the fade behind a
        // receded background layer whenever the camera itself sits at a non-zero depth.
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.SetOverlay(1, 2, 3, SpriteBlendMode.Additive);

        var cameraPosition = new Vector3(100f, 50f, 42f);
        component.SubmitOverlay(renderer, cameraPosition, viewportWidth: 320, viewportHeight: 240, overlayTexture: CreateTexture());

        var entry = TestReflection.GetField<System.Collections.IList>(typeof(SpriteRendererComponent), renderer, "_spriteDatas")[0]!;
        var worldMatrix = (Matrix)TestReflection.GetField(entry, "WorldMatrix");
        Assert.Equal(cameraPosition.Z, worldMatrix.Translation.Z, 3);
    }

    [Fact]
    public void SubmitOverlay_WhenServiceIsInactive_QueuesNothing()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        // Service starts inactive (Clear is the default state).

        component.SubmitOverlay(renderer, Vector3.Zero, 320, 240, CreateTexture());

        Assert.Empty(TestReflection.GetField<System.Collections.IList>(typeof(SpriteRendererComponent), renderer, "_spriteDatas"));
    }

    [Fact]
    public void SubmitOverlay_WithNoOverlayTextureAndNoGraphicsDevice_QueuesNothingAndDoesNotThrow()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.SetOverlay(1, 2, 3, SpriteBlendMode.Subtractive);

        // No explicit texture, and the component's own game has no GraphicsDevice: the lazy pixel
        // cannot be created, so this must bypass cleanly rather than throw.
        var exception = Record.Exception(() => component.SubmitOverlay(renderer, Vector3.Zero, 320, 240));

        Assert.Null(exception);
        Assert.Empty(TestReflection.GetField<System.Collections.IList>(typeof(SpriteRendererComponent), renderer, "_spriteDatas"));
    }

    [Fact]
    public void SubmitOverlay_WithZeroViewport_QueuesNothing()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.SetOverlay(1, 2, 3, SpriteBlendMode.Additive);

        component.SubmitOverlay(renderer, Vector3.Zero, 0, 240, CreateTexture());

        Assert.Empty(TestReflection.GetField<System.Collections.IList>(typeof(SpriteRendererComponent), renderer, "_spriteDatas"));
    }

    [Theory]
    [InlineData(ScreenWipeEdge.Left, 20f, 50f, 160f, 240f)]
    [InlineData(ScreenWipeEdge.Right, 180f, 50f, 160f, 240f)]
    [InlineData(ScreenWipeEdge.Top, 100f, 110f, 320f, 120f)]
    [InlineData(ScreenWipeEdge.Bottom, 100f, -10f, 320f, 120f)]
    public void SubmitOverlay_WithHalfACoverage_QueuesTheHalfOnTheWipeEdge(ScreenWipeEdge edge, float centreX, float centreY, float width, float height)
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.AlphaBlend, edge, 0.5f, 0.5f);

        component.SubmitOverlay(renderer, new Vector3(100f, 50f, 0f), 320, 240, CreateTexture());

        var entry = Assert.Single(TestReflection.GetField<System.Collections.IList>(typeof(SpriteRendererComponent), renderer, "_spriteDatas").Cast<object>());
        var worldMatrix = (Matrix)TestReflection.GetField(entry, "WorldMatrix");
        Assert.Equal(centreX, worldMatrix.Translation.X, 3);
        Assert.Equal(centreY, worldMatrix.Translation.Y, 3);
        Assert.Equal(width, worldMatrix.M11, 2);
        Assert.Equal(height, worldMatrix.M22, 2);
    }

    [Fact]
    public void SubmitOverlay_WithAZeroCoverage_QueuesNothing()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.StartFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.AlphaBlend, ScreenWipeEdge.Left, 1f, 0f);

        component.SubmitOverlay(renderer, Vector3.Zero, 320, 240, CreateTexture());

        Assert.Empty(TestReflection.GetField<System.Collections.IList>(typeof(SpriteRendererComponent), renderer, "_spriteDatas"));
    }

    [Fact]
    public void SubmitOverlay_WithAPicture_StretchesItsSourceOverTheCoveredArea()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        component.Service.StartFade(255, 255, 255, 255, 255, 255, 255, 255, 0f, SpriteBlendMode.Subtractive, ScreenWipeEdge.Top, 0.5f, 0.5f);
        var picture = CreateTexture();
        component.SetOverlayPicture(picture, new Rectangle(8, 4, 64, 32));

        component.SubmitOverlay(renderer, new Vector3(100f, 50f, 0f), 320, 240, CreateTexture());

        var entry = Assert.Single(TestReflection.GetField<System.Collections.IList>(typeof(SpriteRendererComponent), renderer, "_spriteDatas").Cast<object>());
        Assert.Same(picture, TestReflection.GetField(entry, "Texture"));
        var worldMatrix = (Matrix)TestReflection.GetField(entry, "WorldMatrix");
        Assert.Equal(100f, worldMatrix.Translation.X, 3);
        Assert.Equal(110f, worldMatrix.Translation.Y, 3);
        Assert.Equal(320f, worldMatrix.M11, 2);
        Assert.Equal(120f, worldMatrix.M22, 2);
        Assert.Equal(new Color(255, 255, 255, 255), (Color)TestReflection.GetField(entry, "Color"));
        Assert.Equal(SpriteBlendMode.Subtractive, (SpriteBlendMode)TestReflection.GetField(entry, "BlendMode"));
    }

    [Fact]
    public void OverlayPicture_IsKeptByTheServiceAndRemovedByClearOverlayPicture()
    {
        var renderer = CreateSpriteRenderer();
        var component = CreateScreenEffectComponent();
        var picture = CreateTexture();
        component.SetOverlayPicture(picture, new Rectangle(0, 0, 4, 4));
        component.Service.Clear();
        component.Service.SetOverlay(1, 2, 3, SpriteBlendMode.Additive);

        Assert.Same(picture, component.OverlayPicture);

        component.ClearOverlayPicture();
        var pixel = CreateTexture();
        component.SubmitOverlay(renderer, Vector3.Zero, 320, 240, pixel);

        Assert.Null(component.OverlayPicture);
        var entry = Assert.Single(TestReflection.GetField<System.Collections.IList>(typeof(SpriteRendererComponent), renderer, "_spriteDatas").Cast<object>());
        Assert.Same(pixel, TestReflection.GetField(entry, "Texture"));
        Assert.Equal(320f, ((Matrix)TestReflection.GetField(entry, "WorldMatrix")).M11, 2);
    }

    [Fact]
    public void SetOverlayPicture_RefusesANullPictureAndAnEmptySource()
    {
        var component = CreateScreenEffectComponent();

        Assert.Throws<ArgumentNullException>(() => component.SetOverlayPicture(null!, new Rectangle(0, 0, 1, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => component.SetOverlayPicture(CreateTexture(), new Rectangle(0, 0, 0, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => component.SetOverlayPicture(CreateTexture(), new Rectangle(0, 0, 1, -1)));
        Assert.Null(component.OverlayPicture);
    }

    private static SpriteRendererComponent CreateSpriteRenderer()
    {
        var game = CreateHeadlessGame();
        return new SpriteRendererComponent(game);
    }

    private static ScreenEffectComponent CreateScreenEffectComponent()
    {
        var game = CreateHeadlessGame();
        return new ScreenEffectComponent(game);
    }

    private static CasaEngineGame CreateHeadlessGame()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(componentsField);
        componentsField!.SetValue(game, new GameComponentCollection());
        return game;
    }

    private static Texture2D CreateTexture()
    {
        return (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
    }
}
