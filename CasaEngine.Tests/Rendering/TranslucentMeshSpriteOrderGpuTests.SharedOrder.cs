using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Tests.Rendering.Captures;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

// The one order of the translucent sprites and the translucent meshes (ADR-0571).
public sealed partial class TranslucentMeshSpriteOrderGpuTests
{
    [GpuTheory]
    [MemberData(nameof(Meshes))]
    public void ASpriteBetweenTwoMeshes_AndAMeshBetweenTwoSprites_AreDrawnFromTheFarthest(Mesh kind)
    {
        Run(rig =>
        {
            rig.Mesh(kind, InFront);
            rig.Mesh(kind, Behind);
            rig.Sprite(rig.Solid(GlassColor), blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            AssertNear(Over(kind, Glass(Over(kind, Background))), rig.Center(rig.Render()), "mesh, sprite, mesh");

            rig.Sprite(rig.Solid(GlassColor), z: InFront, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            rig.Sprite(rig.Solid(GlassColor), z: Behind, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            rig.Mesh(kind, 0f);
            AssertNear(Glass(Over(kind, Glass(Background))), rig.Center(rig.Render()), "sprite, mesh, sprite");
        });
    }

    [GpuFact]
    public void ADrawOrder_ComesBeforeTheDistance()
    {
        Run(rig =>
        {
            rig.Sprite(rig.Solid(GlassColor), blendMode: SpriteBlendMode.AlphaBlend, translucent: true, drawOrder: 1);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(Glass(Over(Mesh.StaticAlpha, Background)), rig.Center(rig.Render()), "draw order 1, mesh in front");

            rig.Sprite(rig.Solid(GlassColor), blendMode: SpriteBlendMode.AlphaBlend, translucent: true, drawOrder: -1);
            rig.Mesh(Mesh.StaticAlpha, Behind);
            AssertNear(Over(Mesh.StaticAlpha, Glass(Background)), rig.Center(rig.Render()), "draw order -1, mesh behind");
        });
    }

    [GpuFact]
    public void ASortKey_ComesBeforeTheDistance()
    {
        Run(rig =>
        {
            rig.Component(rig.Solid(GlassColor), 0f, SpriteBlendMode.AlphaBlend, translucent: true, keyed: true);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(Glass(Over(Mesh.StaticAlpha, Background)), rig.Center(rig.Render()), "default sorting layer, mesh in front");

            rig.Sprite(rig.Solid(GlassColor), blendMode: SpriteBlendMode.AlphaBlend, translucent: true, key: Key(RenderPass2D.Background));
            rig.Mesh(Mesh.StaticAlpha, Behind);
            AssertNear(Over(Mesh.StaticAlpha, Glass(Background)), rig.Center(rig.Render()), "smaller key, mesh behind");

            rig.Sprite(rig.Solid(GlassColor), blendMode: SpriteBlendMode.AlphaBlend, translucent: true, key: RenderSortKey2D.Default);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            AssertNear(Over(Mesh.StaticAlpha, Glass(Background)), rig.Center(rig.Render()), "key of the meshes: the distance decides");
        });
    }

    [GpuFact]
    public void AMeshOfTheOverlayQueue_IsDrawnAfterEverySprite()
    {
        Run(rig =>
        {
            rig.OverlayMesh(0f);
            rig.Mesh(Mesh.StaticAlpha, Behind);
            rig.Sprite(rig.Solid(GlassColor), z: InFront, blendMode: SpriteBlendMode.AlphaBlend, translucent: true, drawOrder: 5);
            AssertNear(Over(Mesh.StaticAlpha, Glass(Over(Mesh.StaticAlpha, Background))), rig.Center(rig.Render()), "overlay last");
        });
    }

    [GpuFact]
    public void AFilmBeforeATranslucentSprite_KeepsTheMeshesBeforeBoth()
    {
        Run(rig =>
        {
            // The film stands on the left half of the view only.
            rig.WithoutDepth(rig.Solid(FilmColor), 6f, key: null, x: -6f);
            rig.Sprite(rig.Solid(GlassColor), blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            Color[] pixels = rig.Render();
            AssertNear(Glass(Over(Mesh.StaticAlpha, Background)), CaptureTestScene.At(pixels, 2f, 0f), "beside the film: the limit");
        });
    }

    [GpuFact]
    public void HidingTheTransparentMeshes_KeepsTheTranslucentSprites()
    {
        Run(rig =>
        {
            rig.Sprite(rig.Solid(GlassColor), blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            rig.Mesh(Mesh.StaticAlpha, InFront);
            Color[] pixels = rig.Render(() =>
            {
                RenderFrame frame = CaptureTestScene.Frame() with { DebugState = new RenderDebugState { HideTransparent = true } };
                DefaultViewPipeline.FlushRenderers(rig.Scene.Device, rig.View, in frame, rig.Renderers);
            });
            AssertNear(Glass(Background), rig.Center(pixels), "sprite alone");
        });
    }

    // The camera stands behind the scene: the larger z is the farther.
    [GpuFact]
    public void ACameraThatLooksTowardsTheLargerZ_ReversesTheOrder()
    {
        Run(rig =>
        {
            foreach (float z in new[] { Behind, InFront })
            {
                rig.Sprite(rig.Solid(GlassColor), blendMode: SpriteBlendMode.AlphaBlend, translucent: true, faceCamera: true);
                rig.Mesh(Mesh.StaticAlpha, z);
                Color[] pixels = rig.Render(() =>
                {
                    var eye = new Vector3(0f, 0f, -10f);
                    RenderFrame front = CaptureTestScene.Frame();
                    RenderFrame frame = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up), front.Projection, eye, front.ViewportRect)
                        with { Lighting = front.Lighting };
                    DefaultViewPipeline.FlushRenderers(rig.Scene.Device, rig.View, in frame, rig.Renderers);
                });
                Color expected = z < 0f ? Over(Mesh.StaticAlpha, Glass(Background)) : Glass(Over(Mesh.StaticAlpha, Background));
                AssertNear(expected, rig.Center(pixels), $"mesh at z = {z}");
            }
        });
    }

    // Static and skinned meshes alternate with the sprites: each is drawn once, with one draw call, in the order of the depths.
    [GpuFact]
    public void AlternatingSpritesAndMeshes_AreAllDrawnOnce()
    {
        Run(rig =>
        {
            Color expected = Background;
            for (int i = 0; i < 12; i++)
            {
                float z = -6f + i;
                if (i % 2 == 0)
                {
                    rig.Sprite(rig.Solid(GlassColor), z: z, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
                    expected = Glass(expected);
                }
                else
                {
                    Mesh kind = i % 4 == 1 ? Mesh.StaticAlpha : Mesh.SkinnedAlpha;
                    rig.Mesh(kind, z);
                    expected = Over(kind, expected);
                }
            }

            long before = rig.Scene.Device.Metrics.DrawCount;
            AssertNear(expected, rig.Center(rig.Render()), "twelve layers");
            Assert.Equal(12, rig.Scene.Device.Metrics.DrawCount - before);
            Assert.Empty(rig.Scene.Harness.Queue);
        });
    }

    // The worst case of the merge: each sprite between two meshes. Against the same objects without alternation, the same draw
    // calls and no more allocation.
    [GpuFact]
    public void TwoHundredSpritesAlternatingWithTwoHundredMeshes_CostNoMoreDrawCallsNorAllocations()
    {
        Run(rig =>
        {
            Texture2D glass = rig.Solid(GlassColor);
            (long groupedDraws, long groupedBytes) = Measure(alternating: false);
            (long alternatingDraws, long alternatingBytes) = Measure(alternating: true);

            Assert.Equal(400, groupedDraws);
            Assert.Equal(400, alternatingDraws);
            Assert.True(alternatingBytes <= groupedBytes, $"{alternatingBytes} bytes alternating, {groupedBytes} grouped.");

            (long Draws, long Bytes) Measure(bool alternating)
            {
                for (int i = 0; i < 3; i++)
                {
                    Submit(alternating);
                    rig.Render();
                }

                Submit(alternating);
                rig.Scene.BindTarget(Background);
                RenderFrame frame = CaptureTestScene.Frame();
                long draws = rig.Scene.Device.Metrics.DrawCount;
                long bytes = AllocationWindow.Start();
                DefaultViewPipeline.FlushRenderers(rig.Scene.Device, rig.View, in frame, rig.Renderers);
                bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
                return (rig.Scene.Device.Metrics.DrawCount - draws, bytes);
            }

            void Submit(bool alternating)
            {
                for (int i = 0; i < 200; i++)
                {
                    float z = -4f + i * 0.02f;
                    rig.Mesh(Mesh.StaticAlpha, z);
                    rig.Sprite(glass, z: alternating ? z + 0.01f : z + 5f, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
                }
            }
        });
    }
}
