using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering.Captures;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The place of the translucent meshes among the sprites of a view (ADR-0570, ADR-0571), on the real device, through
/// <see cref="DefaultViewPipeline.FlushRenderers(GraphicsDevice, RenderView, in RenderFrame, IReadOnlyList{IViewFlushableRenderer}, bool)"/>.
/// The camera looks down -Z: a larger z is nearer. The sprites stand at z = 0, the mesh in front of them or behind them.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed partial class TranslucentMeshSpriteOrderGpuTests
{
    private const float InFront = 2f;
    private const float Behind = -2f;

    private static readonly Color Background = new(20, 40, 60);
    private static readonly Color SpriteColor = new(200, 0, 40);
    private static readonly Color GlassColor = new(0, 200, 0, 128);
    private static readonly Vector3 MeshTint = new(0.2f, 0.6f, 1f);

    public enum Mesh
    {
        StaticAlpha,
        StaticAdditive,
        SkinnedAlpha,
        SkinnedAdditive,
    }

    public static TheoryData<Mesh> Meshes => new() { Mesh.StaticAlpha, Mesh.StaticAdditive, Mesh.SkinnedAlpha, Mesh.SkinnedAdditive };

    [GpuTheory]
    [MemberData(nameof(Meshes))]
    public void AnOpaqueSprite_IsSeenThroughTheMeshInFrontOfIt_AndHidesTheMeshBehindIt(Mesh kind)
    {
        Run(rig =>
        {
            rig.Sprite(rig.Solid(SpriteColor));
            rig.Mesh(kind, InFront);
            AssertNear(Over(kind, SpriteColor), rig.Center(rig.Render()), "mesh in front");

            rig.Sprite(rig.Solid(SpriteColor));
            rig.Mesh(kind, Behind);
            AssertNear(SpriteColor, rig.Center(rig.Render()), "mesh behind");
        });
    }

    [GpuTheory]
    [MemberData(nameof(Meshes))]
    public void ACutOutSprite_ShowsTheMeshBehindIt_ThroughItsHolesOnly(Mesh kind)
    {
        Run(rig =>
        {
            // The left half of the sprite is a hole.
            rig.Sprite(rig.HalfCut(SpriteColor));
            rig.Mesh(kind, InFront);
            Color[] front = rig.Render();
            AssertNear(Over(kind, Background), CaptureTestScene.At(front, -2f, 0f), "mesh in front, over the hole");
            AssertNear(Over(kind, SpriteColor), CaptureTestScene.At(front, 2f, 0f), "mesh in front, over the kept texels");

            rig.Sprite(rig.HalfCut(SpriteColor));
            rig.Mesh(kind, Behind);
            Color[] behind = rig.Render();
            AssertNear(Over(kind, Background), CaptureTestScene.At(behind, -2f, 0f), "mesh behind, through the hole");
            AssertNear(SpriteColor, CaptureTestScene.At(behind, 2f, 0f), "mesh behind the kept texels");
        });
    }

    // At the same depth the mesh is drawn first (ADR-0571).
    [GpuTheory]
    [MemberData(nameof(Meshes))]
    public void ATranslucentSprite_AndTheMesh_AreDrawnFromTheFarthest(Mesh kind)
    {
        Run(rig =>
        {
            foreach (float z in new[] { Behind, 0f, InFront })
            {
                rig.Sprite(rig.Solid(GlassColor), blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
                rig.Mesh(kind, z);
                Color expected = z > 0f ? Over(kind, Glass(Background)) : Glass(Over(kind, Background));
                AssertNear(expected, rig.Center(rig.Render()), $"mesh at z = {z}");
            }
        });
    }

    [GpuFact]
    public void OpaqueAndTranslucentSprites_StandOnBothSidesOfTheMesh()
    {
        Run(rig =>
        {
            rig.Sprite(rig.Solid(GlassColor), z: 4f, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
            rig.Sprite(rig.Solid(SpriteColor));
            rig.Mesh(Mesh.StaticAlpha, InFront);

            AssertNear(Glass(Over(Mesh.StaticAlpha, SpriteColor)), rig.Center(rig.Render()), "scenery, mesh, glass");
            Assert.Empty(rig.Scene.Harness.Queue);
        });
    }

    [GpuFact]
    public void AViewWithoutATranslucentMesh_KeepsItsImageAndItsDrawCalls()
    {
        Run(rig =>
        {
            Submit(rig);
            long before = rig.Scene.Device.Metrics.DrawCount;
            Color[] expected = rig.Render(() =>
            {
                RenderFrame frame = CaptureTestScene.Frame();
                rig.Scene.Static.Flush(in frame, rig.View.RenderStats);
                rig.Scene.Sprites.Flush(in frame, rig.View.RenderStats);
            });
            long expectedDraws = rig.Scene.Device.Metrics.DrawCount - before;

            Submit(rig);
            before = rig.Scene.Device.Metrics.DrawCount;
            Color[] actual = rig.Render();

            Assert.Equal(expected, actual);
            Assert.Equal(expectedDraws, rig.Scene.Device.Metrics.DrawCount - before);
        });

        static void Submit(Rig rig)
        {
            rig.OpaqueMesh(-1f);
            rig.Sprite(rig.HalfCut(SpriteColor));
            rig.Sprite(rig.Solid(GlassColor), z: 1f, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
        }
    }

    // With the sprites before the meshes in the list, nothing is cut: the same draws, in one flush of the sprites.
    [GpuFact]
    public void CuttingTheSprites_AllocatesNothingMoreThanOneFlush()
    {
        Run(rig =>
        {
            Texture2D scenery = rig.Solid(SpriteColor);
            Texture2D glass = rig.Solid(GlassColor);
            IViewFlushableRenderer[] cut = rig.Renderers;
            long uncutBytes = Measure([rig.Scene.Sprites, rig.Scene.Static, rig.Scene.Skinned]);
            long cutBytes = Measure(cut);

            Assert.True(cutBytes <= uncutBytes, $"{cutBytes} bytes with the cut, {uncutBytes} without.");

            long Measure(IViewFlushableRenderer[] renderers)
            {
                rig.Renderers = renderers;
                for (int i = 0; i < 3; i++)
                {
                    Submit();
                    rig.Render();
                }

                Submit();
                rig.Scene.BindTarget(Background);
                RenderFrame frame = CaptureTestScene.Frame();
                long before = AllocationWindow.Start();
                DefaultViewPipeline.FlushRenderers(rig.Scene.Device, rig.View, in frame, renderers);
                return GC.GetAllocatedBytesForCurrentThread() - before;
            }

            void Submit()
            {
                rig.Sprite(scenery);
                rig.Sprite(glass, z: 4f, blendMode: SpriteBlendMode.AlphaBlend, translucent: true);
                rig.Mesh(Mesh.StaticAlpha, InFront);
            }
        });
    }

    private static void Run(Action<Rig> test)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            test(rig);
        });

    /// <summary>The colour of the mesh, at half opacity, over <paramref name="below"/>.</summary>
    private static Color Over(Mesh kind, Color below)
    {
        float kept = kind is Mesh.StaticAdditive or Mesh.SkinnedAdditive ? 1f : 0.5f;
        return new Color(Vector3.Min(MeshTint * 0.5f + below.ToVector3() * kept, Vector3.One));
    }

    private static Color Glass(Color below)
        => new(Vector3.Lerp(below.ToVector3(), new Color(GlassColor.R, GlassColor.G, GlassColor.B).ToVector3(), GlassColor.A / 255f));

    private static void AssertNear(Color expected, Color actual, string what)
        => Assert.True(Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2 && Math.Abs(expected.B - actual.B) <= 2,
            $"{what}: expected {expected}, got {actual}");

    private sealed class Rig : IDisposable
    {
        private const int TextureSize = 12;
        private static readonly Rectangle WholeTarget = new(0, 0, CaptureTestScene.Size, CaptureTestScene.Size);

        private readonly StaticModelMesh _alpha;
        private readonly StaticModelMesh _additive;
        private readonly StaticModelMesh _overlay;
        private readonly StaticModelMesh _opaque;
        private readonly RiggedModel _rig;
        private readonly SkinnedGpuScene.Pose _pose = new(0f);

        public Rig()
        {
            Scene = new CaptureTestScene();
            View = new RenderView(Scene.World, null, null);
            Renderers = [Scene.Static, Scene.Skinned, Scene.Sprites, Scene.Particles, Scene.Lines];
            _alpha = Scene.Quad(8f, Translucent(BlendState.NonPremultiplied));
            _additive = Scene.Quad(8f, Translucent(BlendState.Additive));
            _overlay = Scene.Quad(8f, Translucent(BlendState.NonPremultiplied, RenderQueue.Overlay));
            _opaque = Scene.Quad(20f, new Color(90, 90, 10));
            var skinnedQuad = SkinnedGpuScene.Quad(Scene.Device, 4f);
            Scene.Own(skinnedQuad.VertexBuffer);
            Scene.Own(skinnedQuad.IndexBuffer);
            _rig = new RiggedModel { Meshes = [skinnedQuad] };
        }

        public CaptureTestScene Scene { get; }

        public RenderView View { get; }

        public IViewFlushableRenderer[] Renderers { get; set; }

        public Texture2D Solid(Color color) => Scene.Texture(color, TextureSize);

        public Texture2D HalfCut(Color color)
        {
            Texture2D texture = Scene.Own(new Texture2D(Scene.Device, TextureSize, TextureSize));
            var texels = new Color[TextureSize * TextureSize];
            for (int i = 0; i < texels.Length; i++)
            {
                texels[i] = i % TextureSize < TextureSize / 2 ? Color.Transparent : color;
            }

            texture.SetData(texels);
            return texture;
        }

        /// <summary>A sprite of 12 units centred on the view; <paramref name="drawOrder"/> is not given to a sprite with a key.</summary>
        public void Sprite(Texture2D texture, float z = 0f, SpriteBlendMode blendMode = SpriteBlendMode.Opaque, bool translucent = false,
            RenderSortKey2D? key = null, int drawOrder = 0, bool faceCamera = false)
        {
            Sprite sprite = CreateSprite(texture);
            Matrix world = Matrix.CreateTranslation(0f, 0f, z);
            if (key is { } sortKey)
            {
                Scene.Sprites.DrawSprite(sprite, in world, Color.White, 1f, in sortKey, blendMode, WholeTarget, drawDebug: false,
                    screenTexelOwner: null, faceCamera, translucent: translucent);
                return;
            }

            Scene.Sprites.DrawSprite(sprite, in world, Color.White, 1f, blendMode, drawOrder, translucent, WholeTarget, drawDebug: false,
                screenTexelOwner: null, faceCamera);
        }

        /// <summary>A sprite component of 12 units centred on the view, with a default sort key when <paramref name="keyed"/>.</summary>
        public void Component(Texture2D texture, float z, SpriteBlendMode blendMode, bool translucent, bool keyed)
        {
            var sprite = new StaticSpriteComponent { BlendMode = blendMode, Translucent = translucent };
            var entity = new Entity { Name = "Sprite", RootComponent = sprite };
            sprite.LocalPosition = new Vector3(0f, 0f, z);
            Scene.Harness.AddToWorld(entity);
            Sprite picture = CreateSprite(texture);
            SetField(sprite, "_sprite", picture);
            SetField(sprite, "_spriteData", picture.SpriteData);
            SetField(sprite, "_spriteRendererComponent", Scene.Sprites);
            SetField(sprite, "_depthSortable2DComponent", keyed ? new DepthSortable2DComponent() : null);
            sprite.Submit(WholeTarget);
        }

        /// <summary>A square of 12 units that neither tests nor writes depth: a veil or a film.</summary>
        public void WithoutDepth(Texture2D texture, float z, RenderSortKey2D? key, float x = 0f)
        {
            var origin = new Point(TextureSize / 2, TextureSize / 2);
            if (key is { } sortKey)
            {
                Scene.Sprites.DrawSprite(texture, texture.Bounds, origin, new Vector2(x, 0f), 0f, Vector2.One, Color.White, z, in sortKey,
                    SpriteEffects.None, WholeTarget, SpriteBlendMode.Opaque, ignoresDepth: true);
                return;
            }

            Scene.Sprites.DrawSprite(texture, texture.Bounds, origin, new Vector2(x, 0f), 0f, Vector2.One, Color.White, z, SpriteEffects.None,
                ignoresDepth: true);
        }

        public void Mesh(Mesh kind, float z)
        {
            Matrix world = Matrix.CreateTranslation(0f, 0f, z);
            if (kind is TranslucentMeshSpriteOrderGpuTests.Mesh.StaticAlpha or TranslucentMeshSpriteOrderGpuTests.Mesh.StaticAdditive)
            {
                AddStatic(kind == TranslucentMeshSpriteOrderGpuTests.Mesh.StaticAlpha ? _alpha : _additive, world);
                return;
            }

            var blendMode = kind == TranslucentMeshSpriteOrderGpuTests.Mesh.SkinnedAdditive
                ? RiggedMaterialBlendMode.Additive
                : RiggedMaterialBlendMode.Alpha;
            Scene.Skinned.AddMesh(_rig, world, _pose, SkinningModeSelection.LinearBlend, false, false, null, null, MeshTint, 1f, blendMode,
                0.5f, Vector3.One, 0f, SkinnedBlendLayering.AllLayers, false, MeshRenderLayer.Default, 0, SkinnedDissolve.None);
        }

        public void OverlayMesh(float z) => AddStatic(_overlay, Matrix.CreateTranslation(0f, 0f, z));

        public void OpaqueMesh(float z) => AddStatic(_opaque, Matrix.CreateTranslation(0f, 0f, z));

        public Color[] Render(Action draw = null)
        {
            Scene.BindTarget(Background);
            if (draw != null)
            {
                draw();
            }
            else
            {
                RenderFrame frame = CaptureTestScene.Frame();
                DefaultViewPipeline.FlushRenderers(Scene.Device, View, in frame, Renderers);
            }

            return Scene.ReadTarget();
        }

        public Color Center(Color[] pixels) => CaptureTestScene.At(pixels, 1f, 1f);

        public void Dispose() => Scene.Dispose();

        private static UnlitTextureMaterial Translucent(BlendState blendState, RenderQueue queue = RenderQueue.Transparent) => new()
        {
            Tint = new Color(MeshTint),
            Alpha = 0.5f,
            BlendState = blendState,
            Queue = queue,
            DepthStencilState = DepthStencilState.DepthRead,
            RasterizerState = RasterizerState.CullNone,
        };

        private void AddStatic(StaticModelMesh mesh, Matrix world)
            => Scene.Static.AddMesh(mesh, world, Matrix.Identity, null, null, null, false, false, null, MeshRenderLayer.Default, 0);
    }

    private static Sprite CreateSprite(Texture2D texture)
    {
        var data = new SpriteData { PositionInTexture = texture.Bounds, Origin = new Point(texture.Width / 2, texture.Height / 2) };
        var sprite = (Sprite)RuntimeHelpers.GetUninitializedObject(typeof(Sprite));
        SetBackingField(sprite, nameof(Sprite.Texture), new CasaEngine.Framework.Assets.Textures.Texture { Resource = texture });
        SetBackingField(sprite, nameof(Sprite.SpriteData), data);
        return sprite;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
        => instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(instance, value);
}
