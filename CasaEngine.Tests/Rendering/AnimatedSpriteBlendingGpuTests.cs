using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The colour an animated sprite gives on a real device when it blends with what is behind it.</summary>
[Trait("Category", "Graphics")]
public sealed class AnimatedSpriteBlendingGpuTests
{
    private const int TargetSize = 64;

    private static readonly Color Back = new(40, 60, 200);
    private static readonly Color First = new(160, 20, 30);
    private static readonly Color Second = new(20, 120, 10);
    private static readonly Rectangle Viewport = new(0, 0, TargetSize, TargetSize);

    public static TheoryData<SpriteOrientationMode, bool, SpriteBlendMode> Cases
    {
        get
        {
            var data = new TheoryData<SpriteOrientationMode, bool, SpriteBlendMode>();
            foreach (var mode in new[] { SpriteOrientationMode.Planar, SpriteOrientationMode.World, SpriteOrientationMode.FaceCamera })
            {
                foreach (bool corners in new[] { false, true })
                {
                    data.Add(mode, corners, SpriteBlendMode.AlphaBlend);
                    data.Add(mode, corners, SpriteBlendMode.Additive);
                    data.Add(mode, corners, SpriteBlendMode.Subtractive);
                }
            }

            return data;
        }
    }

    [GpuTheory]
    [MemberData(nameof(Cases))]
    public void ATranslucentSprite_BlendsWithWhatIsBehind_AndIsHiddenByWhatIsInFront(SpriteOrientationMode mode, bool corners, SpriteBlendMode blendMode)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new SpriteOrientationGpuTests.Scene();
            SpriteRendererQueueProbe.SetField(scene.Harness.Renderer, "_psxQuadEffect",
                GpuDeviceHost.Instance.Game.Content.Load<Effect>(SpriteRendererComponent.PsxQuadContentName));
            AddPart(scene, First, 0, corners);
            scene.Rig.Play();
            scene.Rig.Sprite.OrientationMode = mode;
            scene.Rig.Sprite.Color = new Color(255, 255, 255, 128);
            Sprite back = scene.CreateSprite(8, Back);

            //  An opaque sprite covers what is behind it.
            AssertColor(First.ToVector3(), Render(scene, back, -20f));

            scene.Rig.Sprite.BlendMode = blendMode;
            scene.Rig.Sprite.Translucent = true;
            AssertColor(Blend(blendMode, First, Back.ToVector3()), Render(scene, back, -20f));
            AssertColor(Back.ToVector3(), Render(scene, back, 20f));
        });
    }

    /// <summary>The part an opaque sprite shows in front is the one a translucent sprite blends last.</summary>
    [GpuTheory]
    [InlineData(SpriteOrientationMode.Planar, false)]
    [InlineData(SpriteOrientationMode.Planar, true)]
    [InlineData(SpriteOrientationMode.World, false)]
    [InlineData(SpriteOrientationMode.World, true)]
    [InlineData(SpriteOrientationMode.FaceCamera, false)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, true)]
    public void ThePartInFront_StaysInFront(SpriteOrientationMode mode, bool swapped)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new SpriteOrientationGpuTests.Scene();
            AddPart(scene, First, swapped ? 1 : 0, corners: false);
            AddPart(scene, Second, swapped ? 0 : 1, corners: false);
            scene.Rig.Play();
            scene.Rig.Sprite.OrientationMode = mode;
            scene.Rig.Sprite.Color = new Color(255, 255, 255, 128);

            Color opaque = Centre(scene.Render(Frame()));
            Assert.True(opaque == First || opaque == Second, opaque.ToString());
            Color front = opaque == First ? First : Second;
            Color behind = opaque == First ? Second : First;

            scene.Rig.Sprite.BlendMode = SpriteBlendMode.AlphaBlend;
            scene.Rig.Sprite.Translucent = true;
            Vector3 expected = Blend(SpriteBlendMode.AlphaBlend, front, Blend(SpriteBlendMode.AlphaBlend, behind, Vector3.Zero));
            AssertColor(expected, scene.Render(Frame()));
        });
    }

    private static void AddPart(SpriteOrientationGpuTests.Scene scene, Color color, int drawOrder, bool corners)
    {
        scene.Rig.Sprite.LocalScale = new Vector3(20f, 20f, 1f);
        var part = scene.Rig.AddPart(scene.CreateSprite(8, color), drawOrder);
        if (corners)
        {
            scene.Rig.AddCorners(part, new Vector2(-4f, 4f), new Vector2(4f, 4f), new Vector2(-4f, -4f), new Vector2(4f, -4f));
        }
    }

    private static Color[] Render(SpriteOrientationGpuTests.Scene scene, Sprite other, float z)
    {
        Matrix quad = Matrix.CreateScale(20f, 20f, 1f) * Matrix.CreateTranslation(0f, 0f, z);
        return scene.Render(Frame(), () => scene.Harness.Renderer.DrawSprite(other, in quad, Color.White, SpriteBlendMode.Opaque, 0, Viewport, drawDebug: false));
    }

    private static RenderFrame Frame()
    {
        var camera = new Vector3(0f, 0f, 200f);
        return new RenderFrame(Matrix.CreateLookAt(camera, Vector3.Zero, Vector3.Up), Matrix.CreateOrthographic(100f, 100f, 1f, 2000f), camera, Viewport);
    }

    private static Vector3 Blend(SpriteBlendMode mode, Color source, Vector3 destination)
    {
        const float alpha = 128f / 255f;
        Vector3 color = source.ToVector3();
        return mode switch
        {
            SpriteBlendMode.AlphaBlend => color * alpha + destination * (1f - alpha),
            SpriteBlendMode.Additive => Vector3.Min(destination + color, Vector3.One),
            _ => Vector3.Max(destination - color, Vector3.Zero),
        };
    }

    private static Color Centre(Color[] pixels) => pixels[TargetSize / 2 * TargetSize + TargetSize / 2];

    private static void AssertColor(Vector3 expected, Color[] pixels)
    {
        Vector3 difference = Centre(pixels).ToVector3() - expected;
        float worst = MathF.Max(MathF.Abs(difference.X), MathF.Max(MathF.Abs(difference.Y), MathF.Abs(difference.Z)));
        Assert.True(worst <= 2.5f / 255f, $"expected {expected * 255f}, got {Centre(pixels)}");
    }
}
