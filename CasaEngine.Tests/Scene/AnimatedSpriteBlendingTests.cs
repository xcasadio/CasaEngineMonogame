using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>What an animated sprite queues with a blend mode or as a translucent sprite. No GPU: the queue is read back.</summary>
public sealed class AnimatedSpriteBlendingTests
{
    private static readonly string[] OtherFields =
    [
        "WorldMatrix", "QuadMatrix", "InViewSpace", "ScreenTexelFromWorldMatrix", "ColorScale", "Color", "DrawOrder", "SortZ", "HasSortKey",
        "SortKey", "NoCull", "SourceInTexture", "ScissorRectangle", "AlphaMin", "AlphaMax", "DepthOffset",
    ];

    private readonly WorldVideoHarness _harness = new(null);
    private readonly SpriteRendererQueueProbe _probe;
    private AnimatedSpriteRig _rig;

    public AnimatedSpriteBlendingTests()
    {
        _probe = new SpriteRendererQueueProbe(_harness.Renderer);
        Build(SpritePsxSemiTransparency.None);
    }

    //  Two rectangle parts and one of four corners.
    private void Build(SpritePsxSemiTransparency psx)
    {
        Sprite sprite = SpriteRendererQueueProbe.CreateSprite(new Rectangle(8, 4, 20, 10), new Point(5, 3), psxSemiTransparency: psx);
        _rig = new AnimatedSpriteRig(_harness.World, _harness.Renderer);
        _rig.Root.LocalPosition = new Vector3(6f, 2f, -4f);
        _rig.Sprite.OrientationMode = SpriteOrientationMode.FaceCamera;
        _rig.AddPart(sprite, 0);
        _rig.AddPart(sprite, 1, new Vector2(3f, 4f), 0.3f);
        _rig.AddCorners(_rig.AddPart(sprite, 2), new Vector2(-5f, 5f), new Vector2(5f, 6f), new Vector2(-6f, -5f), new Vector2(5f, -5f));
        _rig.Play();
    }

    private static RenderFrame Frame(Vector3? position = null)
    {
        Vector3 camera = position ?? new Vector3(60f, 70f, 160f);
        return new RenderFrame(Matrix.CreateLookAt(camera, Vector3.Zero, Vector3.Up), Matrix.CreatePerspectiveFieldOfView(0.8f, 16f / 9f, 1f, 2000f),
            camera, new Rectangle(0, 0, 1280, 720));
    }

    private SpriteRendererQueueProbe.Entry[] Submit(SpriteBlendMode blendMode, bool translucent, RenderFrame? frame = null)
    {
        int first = _probe.Queue.Count;
        _rig.Sprite.BlendMode = blendMode;
        _rig.Sprite.Translucent = translucent;
        _harness.World.SetCurrentRenderFrame(frame ?? Frame());
        _rig.Sprite.SubmitOriented(Rectangle.Empty);
        _harness.World.SetCurrentRenderFrame(null);
        return Enumerable.Range(first, _probe.Queue.Count - first).Select(index => _probe[index]).ToArray();
    }

    private static SpriteBlendMode[] Modes(IEnumerable<SpriteRendererQueueProbe.Entry> entries)
        => entries.Select(entry => entry.Get<SpriteBlendMode>("BlendMode")).ToArray();

    [Theory]
    [InlineData(SpriteOrientationMode.World, SpriteBlendMode.Additive, true)]
    [InlineData(SpriteOrientationMode.FaceCamera, SpriteBlendMode.AlphaBlend, true)]
    [InlineData(SpriteOrientationMode.FaceCameraUpright, SpriteBlendMode.Subtractive, false)]
    [InlineData(SpriteOrientationMode.FaceCamera, SpriteBlendMode.Opaque, true)]
    public void EveryPart_TakesTheSettings_AndNothingElseChanges(SpriteOrientationMode mode, SpriteBlendMode blendMode, bool translucent)
    {
        _rig.Sprite.OrientationMode = mode;
        _rig.Sprite.DepthOffset = 12f;
        var plain = Submit(SpriteBlendMode.Opaque, false);
        var blended = Submit(blendMode, translucent);

        Assert.Equal(3, plain.Length);
        Assert.Equal(3, blended.Length);
        for (int index = 0; index < 3; index++)
        {
            Assert.Equal(SpriteBlendMode.Opaque, plain[index].Get<SpriteBlendMode>("BlendMode"));
            Assert.False(plain[index].Get<bool>("Translucent"));
            Assert.Equal(blendMode, blended[index].Get<SpriteBlendMode>("BlendMode"));
            Assert.Equal(translucent, blended[index].Get<bool>("Translucent"));
            Assert.Equal(plain[index].Vertices(), blended[index].Vertices());
            Assert.All(OtherFields, field => Assert.Equal(plain[index].Get<object>(field), blended[index].Get<object>(field)));
        }
    }

    [Fact]
    public void OnlyTheEntriesOfTheSprite_AreBlended()
    {
        Submit(SpriteBlendMode.Opaque, false);
        Submit(SpriteBlendMode.Additive, true);
        Submit(SpriteBlendMode.Opaque, false);
        var entries = Enumerable.Range(0, 9).Select(index => _probe[index]).ToArray();

        for (int index = 0; index < 9; index++)
        {
            bool blended = index is >= 3 and < 6;
            Assert.Equal(blended ? SpriteBlendMode.Additive : SpriteBlendMode.Opaque, entries[index].Get<SpriteBlendMode>("BlendMode"));
            Assert.Equal(blended, entries[index].Get<bool>("Translucent"));
        }
    }

    [Fact]
    public void WithASortKey_TheModeApplies_AndTranslucentHasNoEffect()
    {
        SpriteRendererQueueProbe.SetField(_rig.Sprite, "_depthSortable2DComponent", new DepthSortable2DComponent { OrderInLayer = 3 });

        var entries = Submit(SpriteBlendMode.Additive, true);

        Assert.Equal(3, entries.Length);
        Assert.All(entries, entry =>
        {
            Assert.True(entry.Get<bool>("HasSortKey"));
            Assert.False(entry.Get<bool>("Translucent"));
            Assert.Equal(SpriteBlendMode.Additive, entry.Get<SpriteBlendMode>("BlendMode"));
        });
    }

    [Fact]
    public void ABlendMode_ReplacesThePerTexelSemiTransparency_AndOpaqueKeepsIt()
    {
        Build(SpritePsxSemiTransparency.Mode2);
        SpriteRendererQueueProbe.SetField(_rig.Sprite, "_depthSortable2DComponent", new DepthSortable2DComponent());

        SpriteBlendMode[] perTexel =
        [
            SpriteBlendMode.Opaque, SpriteBlendMode.Subtractive, SpriteBlendMode.Opaque, SpriteBlendMode.Subtractive,
            SpriteBlendMode.Opaque, SpriteBlendMode.Subtractive,
        ];
        Assert.Equal(perTexel, Modes(Submit(SpriteBlendMode.Opaque, false)));
        Assert.Equal(perTexel, Modes(Submit(SpriteBlendMode.Opaque, true)));

        var blended = Submit(SpriteBlendMode.Additive, false);
        Assert.Equal([SpriteBlendMode.Additive, SpriteBlendMode.Additive, SpriteBlendMode.Additive], Modes(blended));
        //  Every visible texel, not one of the two alpha windows.
        Build(SpritePsxSemiTransparency.None);
        var plain = Submit(SpriteBlendMode.Opaque, false);
        Assert.All(blended, entry =>
        {
            Assert.Equal(plain[0].Get<float>("AlphaMin"), entry.Get<float>("AlphaMin"));
            Assert.Equal(plain[0].Get<float>("AlphaMax"), entry.Get<float>("AlphaMax"));
        });
    }

    [Fact]
    public void ADirectionalAnimation_KeepsTheSettings_WhateverTheViewShown()
    {
        var back = new Animation2dData { Name = "back" };
        back.Parts.Add(_rig.Data.Parts[0]);
        var set = AnimatedSpriteDirectionalAnimationTests.Set("turn", _rig.Data, back);
        _rig.Sprite.AddDirectionalAnimation(set);
        _rig.Sprite.SetCurrentAnimation(set, true);

        int[] counts = new int[2];
        for (int index = 0; index < 2; index++)
        {
            Vector3 side = index == 0 ? new Vector3(0f, 20f, 160f) : new Vector3(0f, 20f, -160f);
            var entries = Submit(SpriteBlendMode.Additive, true, Frame(side));
            counts[index] = entries.Length;
            Assert.All(entries, entry =>
            {
                Assert.Equal(SpriteBlendMode.Additive, entry.Get<SpriteBlendMode>("BlendMode"));
                Assert.True(entry.Get<bool>("Translucent"));
            });
        }

        //  The two views do not have the same number of parts.
        Assert.Equal([1, 3], counts.Order());
    }

    [Fact]
    public void TheDefaultIsOpaque_AndACloneKeepsTheSettings()
    {
        var sprite = new AnimatedSpriteComponent();
        Assert.Equal(SpriteBlendMode.Opaque, sprite.BlendMode);
        Assert.False(sprite.Translucent);

        var clone = new AnimatedSpriteComponent { BlendMode = SpriteBlendMode.Additive, Translucent = true }.Clone();
        Assert.Equal(SpriteBlendMode.Additive, clone.BlendMode);
        Assert.True(clone.Translucent);
    }

    [Fact]
    public void Submitting_AllocatesNothing()
    {
        _rig.Sprite.BlendMode = SpriteBlendMode.Additive;
        _rig.Sprite.Translucent = true;
        _harness.World.SetCurrentRenderFrame(Frame());
        void Run()
        {
            for (int index = 0; index < 100; index++)
            {
                _rig.Sprite.SubmitOriented(Rectangle.Empty);
            }
        }

        Run();
        _probe.Clear();
        long before = AllocationWindow.Start();
        Run();

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
