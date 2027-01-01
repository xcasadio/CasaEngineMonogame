using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0462 on a real device: the mask of a skinned material follows the frame of a texture flipbook region when it is read from the
/// texture of the colour, and keeps the coordinates of the mesh when it comes from another texture; in the colour pass (every kind of
/// mask and blend, renderer list and view queue), the scene depth pre-pass and the shadow pass. The quad fills the 32 x 32 target with
/// the texture coordinates 0 to 1, so each texel of the 4 x 4 texture covers 8 x 8 pixels. First row: opaque red, transparent blue,
/// transparent green, opaque green; every other texel is opaque white. The region is one of the first two texels, its frame one of
/// the last two. Skipped where no device can be created.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class SkinnedMeshFlipbookMaskGpuTests
{
    private const int Size = SkinnedGpuScene.Size;
    private const int TexelPixels = Size / 4;

    // Half the side of a quad at the distance of the scene that fills a vertical field of view of 60 degrees.
    private static readonly float FillHalf = SkinnedGpuScene.Distance * MathF.Tan(MathF.PI / 6.0f);

    private static readonly SkinningModeSelection[] Modes = { SkinningModeSelection.LinearBlend, SkinningModeSelection.DualQuaternion };
    private static readonly bool[] Booleans = { false, true };
    private static readonly Kind[] Kinds = Enum.GetValues<Kind>().Where(kind => kind != Kind.Opaque).ToArray();

    // The opaque texel shows the transparent frame, and the transparent texel shows the opaque frame.
    private static readonly Region ToTransparent = new(0, 2);
    private static readonly Region ToOpaque = new(1, 3);

    private enum Kind
    {
        /// <summary>An imported <c>MASK</c> material.</summary>
        Mask,

        /// <summary>No imported material: the cutoff of the mesh, on its own texture.</summary>
        MeshCutoff,

        /// <summary>An imported <c>BLEND</c> material.</summary>
        Blend,

        /// <summary>A <c>MASK</c> material faded by the component (opacity 0.6).</summary>
        FadedMask,

        /// <summary>A <c>MASK</c> material faded by the component, its nearest layer only.</summary>
        FadedMaskNearestLayer,

        /// <summary>An imported <c>OPAQUE</c> material: only the test of held images draws it.</summary>
        Opaque,
    }

    private enum Source
    {
        /// <summary>The colour is the texture of the mesh.</summary>
        Mesh,

        /// <summary>A material override binds the image of the mask explicitly.</summary>
        SameImage,

        /// <summary>A material override binds another texture, opaque everywhere: the mask stays the one of the mesh.</summary>
        OtherTexture,
    }

    [GpuFact]
    public void AMaskOfTheSameTexture_ShowsTheFrame()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var kind in Kinds)
            foreach (var source in new[] { Source.Mesh, Source.SameImage })
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            foreach (bool viewQueue in Booleans)
            {
                if (IsNotAPair(kind, source))
                {
                    continue;
                }

                string label = $"{kind}, {source}, {mode}, pbr={pbr}, viewQueue={viewQueue}";
                Color[] plain = rig.Draw(kind, source, mode, pbr, viewQueue, null);
                Assert.True(TexelOf(plain, 2) == SkinnedGpuScene.BackgroundBytes, $"{label}: the transparent frame is drawn, {TexelOf(plain, 2)}");
                Assert.True(TexelOf(plain, 3) != SkinnedGpuScene.BackgroundBytes, $"{label}: the opaque frame is not drawn");

                foreach (var region in new[] { ToTransparent, ToOpaque })
                {
                    Color[] animated = rig.Draw(kind, source, mode, pbr, viewQueue, region);
                    Assert.True(Near(TexelOf(plain, region.Frame), TexelOf(animated, region.Texel)),
                        $"{label}: texel {region.Texel} shows {TexelOf(animated, region.Texel)}, its frame is {TexelOf(plain, region.Frame)}");
                    AssertSameOutside(plain, animated, region.Texel, label);
                }
            }
        });
    }

    [GpuFact]
    public void AMaskOfAnotherTexture_KeepsTheCoordinatesOfTheMesh()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var kind in Kinds)
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            foreach (bool viewQueue in Booleans)
            {
                string label = $"{kind}, {mode}, pbr={pbr}, viewQueue={viewQueue}";
                Color[] plain = rig.Draw(kind, Source.OtherTexture, mode, pbr, viewQueue, null);

                // The mask is opaque at the texel of the region: the frame is drawn, green, although the mask is transparent there.
                Color[] shown = rig.Draw(kind, Source.OtherTexture, mode, pbr, viewQueue, ToTransparent);
                Color texel = TexelOf(shown, ToTransparent.Texel);
                Assert.True(Near(TexelOf(plain, 3), texel), $"{label}: the frame of the other texture is {texel}, not {TexelOf(plain, 3)}");
                AssertSameOutside(plain, shown, ToTransparent.Texel, label);

                // The mask is transparent at the texel of the region: nothing is drawn, although it is opaque at the frame.
                Color[] hidden = rig.Draw(kind, Source.OtherTexture, mode, pbr, viewQueue, ToOpaque);
                Assert.True(TexelOf(hidden, ToOpaque.Texel) == SkinnedGpuScene.BackgroundBytes, $"{label}: {TexelOf(hidden, ToOpaque.Texel)} drawn");
                AssertSameOutside(plain, hidden, ToOpaque.Texel, label);
            }
        });
    }

    [GpuFact]
    public void WithoutAnAnimation_OrOnItsOwnImage_TheRegionChangesNothing()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var kind in Kinds)
            foreach (var source in Enum.GetValues<Source>())
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            {
                string label = $"{kind}, {source}, {mode}, pbr={pbr}";
                Color[] plain = rig.Draw(kind, source, mode, pbr, false, null);
                Assert.True(plain.AsSpan().SequenceEqual(rig.Draw(kind, source, mode, pbr, false, new Region(1, 3, applies: false))), $"{label}: no animation");
                Assert.True(plain.AsSpan().SequenceEqual(rig.Draw(kind, source, mode, pbr, false, new Region(0, 0))), $"{label}: default image, opaque");
                Assert.True(plain.AsSpan().SequenceEqual(rig.Draw(kind, source, mode, pbr, false, new Region(1, 1))), $"{label}: default image, transparent");
            }
        });
    }

    [GpuFact]
    public void TheSceneDepthAndTheShadow_AreCutLikeTheColour()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var kind in new[] { Kind.Mask, Kind.MeshCutoff })
            foreach (var source in Enum.GetValues<Source>())
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            foreach (var region in new[] { null, ToTransparent, ToOpaque })
            {
                if (IsNotAPair(kind, source))
                {
                    continue;
                }

                string label = $"{kind}, {source}, {mode}, pbr={pbr}, region={region?.Texel}";
                // The first row as the mask must give it: opaque, transparent, transparent, opaque, with the region over its texel.
                bool[] expected = { true, false, false, true };
                if (region != null && source != Source.OtherTexture)
                {
                    expected[region.Texel] = expected[region.Frame];
                }

                bool[] colour = Array.ConvertAll(rig.Draw(kind, source, mode, pbr, false, region), pixel => pixel != SkinnedGpuScene.BackgroundBytes);
                bool[] depth = Array.ConvertAll(rig.DrawSceneDepth(kind, source, mode, pbr, region), value => value != SceneDepthPrepass.BackgroundDepth);
                bool[] shadow = Array.ConvertAll(rig.DrawShadow(kind, source, mode, pbr, region), value => value < 0.999f);
                for (int texel = 0; texel < expected.Length; texel++)
                {
                    Assert.True(TexelOf(colour, texel) == expected[texel], $"{label}: colour of texel {texel}");
                    Assert.True(TexelOf(depth, texel) == expected[texel], $"{label}: scene depth of texel {texel}");
                    Assert.True(TexelOf(shadow, texel) == expected[texel], $"{label}: shadow of texel {texel}");
                }

                Assert.True(colour.AsSpan().SequenceEqual(depth), $"{label}: the scene depth is not cut like the colour");
                Assert.True(colour.AsSpan().SequenceEqual(shadow), $"{label}: the shadow is not cut like the colour");
            }
        });
    }

    [GpuFact]
    public void TheShadowOfAComponent_IsTheSame_InViewAndOutOfView()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var kind in new[] { Kind.Mask, Kind.MeshCutoff })
            foreach (var mode in Modes)
            foreach (var region in new[] { ToTransparent, ToOpaque })
            {
                // 0.1 s on the image of the region itself, then the animated image.
                SkinnedMeshComponent component = rig.CreateComponent(kind, mode, region);
                for (int frame = 0; frame < 2; frame++)
                {
                    string label = $"{kind}, {mode}, region={region.Texel}, frame={frame}";
                    bool[] expected = { true, false, false, true };
                    expected[region.Texel] = expected[frame == 0 ? region.Texel : region.Frame];

                    Assert.Equal(frame, component.GetTextureFlipbookFrame(0));
                    float[] inView = rig.DrawComponentShadow(component, inView: true);
                    float[] outOfView = rig.DrawComponentShadow(component, inView: false);
                    for (int texel = 0; texel < expected.Length; texel++)
                    {
                        Assert.True(TexelOf(inView, texel) < 0.999f == expected[texel], $"{label}: in view, shadow of texel {texel}");
                        Assert.True(TexelOf(outOfView, texel) < 0.999f == expected[texel], $"{label}: out of view, shadow of texel {texel}");
                    }

                    Assert.True(inView.AsSpan().SequenceEqual(outOfView), $"{label}: the two shadows differ");
                    component.Update(0.15f);
                }
            }
        });
    }

    [GpuFact]
    public void ACasterOutOfView_AllocatesNothingMoreWithARegion()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            rig.MeasureOffScreenShadows(null);
            rig.MeasureOffScreenShadows(ToOpaque);
            long without = rig.MeasureOffScreenShadows(null);
            long with = rig.MeasureOffScreenShadows(ToOpaque);
            Assert.True(with == without, $"64 shadows: {with} bytes with a region, {without} without");
        });
    }

    [GpuFact]
    public void AHeldImage_IsDrawnInTheColourTheSceneDepthAndTheShadow_AndAnEmptyOneAsItsAlphaModeSays()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var rig = new Rig();
            foreach (var mode in Modes)
            foreach (var kind in new[] { Kind.Mask, Kind.Blend, Kind.Opaque })
            {
                // The region is the opaque red texel; "empty" is a transparent green texel, "green" an opaque green one.
                SkinnedMeshComponent component = rig.CreateImageComponent(kind, mode, 0, ("empty", 2), ("green", 3));
                Color[] plain = rig.DrawComponent(component);

                component.ShowTextureFlipbookImage(0, "green");
                Color[] green = rig.DrawComponent(component);
                Assert.True(Near(TexelOf(plain, 3), TexelOf(green, 0)), $"{kind}, {mode}: {TexelOf(green, 0)} is not the held image");
                AssertSameOutside(plain, green, 0, $"{kind}, {mode}");

                component.ShowTextureFlipbookImage(0, "empty");
                Color[] empty = rig.DrawComponent(component);
                bool[] shadow = Array.ConvertAll(rig.DrawComponentShadow(component, inView: true), value => value < 0.999f);
                bool[] depth = Array.ConvertAll(rig.DrawComponentSceneDepth(component), value => value != SceneDepthPrepass.BackgroundDepth);
                bool drawn = TexelOf(empty, 0) != SkinnedGpuScene.BackgroundBytes;
                Assert.True(drawn == (kind == Kind.Opaque), $"{kind}, {mode}: colour of the empty image {TexelOf(empty, 0)}");
                if (kind != Kind.Blend)
                {
                    Assert.True(TexelOf(shadow, 0) == drawn, $"{kind}, {mode}: shadow of the empty image");
                    Assert.True(TexelOf(depth, 0) == drawn, $"{kind}, {mode}: scene depth of the empty image");
                }

                AssertSameOutside(plain, empty, 0, $"{kind}, {mode}");
                component.PlayTextureFlipbook(0);
                Assert.True(plain.AsSpan().SequenceEqual(rig.DrawComponent(component)), $"{kind}, {mode}: the model is not back");
            }
        });
    }

    [GpuFact]
    public void AFilteredMask_NeverReadsTheTexelsAroundTheFrame()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            // One opaque texel, the frame, in a transparent texture: its filtered mask is 1 over the whole region.
            var texels = new Color[16];
            Array.Fill(texels, new Color(255, 255, 255, 0));
            texels[2 * 4 + 2] = Color.White;
            using var rig = new Rig(texels, nearest: false);
            foreach (var mode in Modes)
            foreach (bool pbr in Booleans)
            {
                Color[] pixels = rig.Draw(Kind.Mask, Source.Mesh, mode, pbr, false, new Region(0, 2 * 4 + 2));
                for (int y = 0; y < TexelPixels; y++)
                for (int x = 0; x < TexelPixels; x++)
                {
                    Assert.True(pixels[y * Size + x] != SkinnedGpuScene.BackgroundBytes, $"{mode}, pbr={pbr}: pixel ({x}, {y}) is cut");
                }
            }
        });
    }

    /// <summary>Without an imported material the mask is the texture of the mesh itself, never an image shared with an override.</summary>
    private static bool IsNotAPair(Kind kind, Source source) => kind == Kind.MeshCutoff && source == Source.SameImage;

    /// <summary>The value at the centre of a texel of the first row.</summary>
    private static T TexelOf<T>(T[] pixels, int texel) => pixels[TexelPixels / 2 * Size + texel * TexelPixels + TexelPixels / 2];

    private static bool Near(Color expected, Color actual)
        => Math.Abs(expected.R - actual.R) <= 1 && Math.Abs(expected.G - actual.G) <= 1 && Math.Abs(expected.B - actual.B) <= 1 && Math.Abs(expected.A - actual.A) <= 1;

    private static void AssertSameOutside(Color[] expected, Color[] actual, int texel, string label)
    {
        for (int i = 0; i < expected.Length; i++)
        {
            bool inside = i / Size < TexelPixels && i % Size / TexelPixels == texel;
            Assert.True(inside || expected[i] == actual[i], $"{label}: pixel ({i % Size}, {i / Size}), outside the region, is {actual[i]}, not {expected[i]}");
        }
    }

    /// <summary>A region of one texel, whose frame is another texel of the 4 x 4 texture (indices in reading order).</summary>
    private sealed class Region(int texel, int frame, bool applies = true) : ISkinnedMeshTextureRegionSource
    {
        public int Texel => texel;

        public int Frame => frame;

        public bool TryGetTextureFlipbookRegion(RiggedModel.RiggedModelMesh mesh, out Rectangle source, out Point frameOrigin)
        {
            source = new Rectangle(texel % 4, texel / 4, 1, 1);
            frameOrigin = new Point(frame % 4, frame / 4);
            return applies;
        }
    }

    private sealed class Rig : IDisposable
    {
        private readonly Game _game = GpuDeviceHost.Instance.Game;
        private readonly GraphicsDevice _device = GpuDeviceHost.Instance.GraphicsDevice;
        private readonly SkinnedMeshRendererComponent _renderer;
        private readonly RenderTarget2D _target;
        private readonly RenderTarget2D _depth;
        private readonly RenderTarget2D _atlas;
        private readonly RiggedMaterialImage _image;
        private readonly Texture2D _other;
        private readonly RiggedModel.RiggedModelMesh _mesh;
        private readonly RiggedModel _model;
        private readonly RenderFrame _frame;
        private readonly ForwardShadowResources _shadows;
        private readonly bool _nearest;

        public Rig()
            : this(FirstRow(new Color(255, 0, 0, 255), new Color(0, 0, 255, 0), new Color(0, 255, 0, 0), new Color(0, 255, 0, 255)), nearest: true)
        {
        }

        public Rig(Color[] texels, bool nearest)
        {
            _nearest = nearest;
            _target = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.PreserveContents);
            _depth = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);
            _atlas = new RenderTarget2D(_device, Size, Size, false, SurfaceFormat.Single, DepthFormat.Depth24, 0, RenderTargetUsage.PreserveContents);

            // The image of an imported material: the straight texture and the legacy one, two objects of the same image.
            using (var seed = new Texture2D(_device, 4, 4))
            using (var stream = new MemoryStream())
            {
                seed.SetData(texels);
                seed.SaveAsPng(stream, 4, 4);
                _image = new RiggedMaterialImage(stream.ToArray(), "flipbook-mask-test", 0);
                _image.UseLegacyTexture(_device);
            }

            _other = new Texture2D(_device, 4, 4);
            _other.SetData(FirstRow(new Color(255, 0, 0, 255), new Color(0, 0, 255, 255), new Color(0, 255, 0, 255), new Color(0, 255, 0, 255)));

            _mesh = SkinnedGpuScene.Quad(_device, FillHalf);
            _mesh.Texture = _image.LegacyTexture;
            _mesh.TextureName = "Face";
            _mesh.UseNearestFiltering = nearest;
            _model = new RiggedModel { Meshes = new[] { _mesh } };
            _frame = SkinnedGpuScene.Frame() with { Lighting = new LightingContext { AmbientColor = Vector3.One } };

            // The light sees what the camera sees: the three passes rasterize the same pixels.
            _shadows = new ForwardShadowResources { ShadowMapAtlas = _atlas };
            _shadows.AddVisibleLight(new ShadowLight(ShadowLightType.Directional, 0, _frame.ViewProjection, new Rectangle(0, 0, Size, Size), 0.0f, 0.0f));

            _renderer = new SkinnedMeshRendererComponent(_game);
            _renderer.Initialize();
            _renderer.MountShaders(new AssetContentManager());
        }

        public Color[] Draw(Kind kind, Source source, SkinningModeSelection mode, bool pbr, bool viewQueue, Region region)
        {
            SkinnedGpuScene.Begin(_device, _target);
            Add(kind, source, mode, pbr, region);
            if (viewQueue)
            {
                var queue = new ViewTransparentQueue();
                _renderer.FlushForView(_frame, new RenderStats(), queue);
                queue.Draw(_device, _frame, new RenderStats());
            }
            else
            {
                _renderer.Flush(_frame, new RenderStats());
            }

            return Read<Color>(_target);
        }

        public float[] DrawSceneDepth(Kind kind, Source source, SkinningModeSelection mode, bool pbr, Region region)
        {
            var prepass = new SceneDepthPrepass();
            SkinnedGpuScene.Begin(_device, _target);
            Assert.True(prepass.Activate(_device, _depth));
            Add(kind, source, mode, pbr, region);
            _renderer.Flush(_frame with { SceneDepth = prepass }, new RenderStats());
            prepass.Deactivate();
            return Read<float>(_depth);
        }

        public float[] DrawShadow(Kind kind, Source source, SkinningModeSelection mode, bool pbr, Region region)
        {
            ClearShadows();
            Add(kind, source, mode, pbr, region);
            DrawShadows(new RenderStats());
            return Read<float>(_atlas);
        }

        /// <summary>A component that shows the mesh, with a flipbook of two images: the one of the region, then its frame.</summary>
        public SkinnedMeshComponent CreateComponent(Kind kind, SkinningModeSelection mode, Region region)
        {
            SetMaterial(kind);
            var asset = new SkinnedMesh();
            asset.SetRiggedModel(_model);
            var component = new SkinnedMeshComponent
            {
                SkinnedMesh = asset, SkinningModeSelection = mode, LocalPosition = new Vector3(0.0f, 0.0f, -SkinnedGpuScene.Distance),
            };
            component.AddTextureFlipbook(new SkinnedMeshTextureFlipbook("Face", new Rectangle(region.Texel, 0, 1, 1),
                new[] { new TextureFlipbookFrame(new Point(region.Texel, 0), 0.1f), new TextureFlipbookFrame(new Point(region.Frame, 0), 100.0f) }));
            RenderInterpolationDrawPathTests.SetSubmissionRenderer(component, _renderer);
            component.Update(0.0f);
            return component;
        }

        /// <summary>A component that shows the mesh, with a flipbook of images of one texel and no frame.</summary>
        public SkinnedMeshComponent CreateImageComponent(Kind kind, SkinningModeSelection mode, int texel, params (string Name, int Texel)[] images)
        {
            SetMaterial(kind);
            var asset = new SkinnedMesh();
            asset.SetRiggedModel(_model);
            var component = new SkinnedMeshComponent
            {
                SkinnedMesh = asset, SkinningModeSelection = mode, LocalPosition = new Vector3(0.0f, 0.0f, -SkinnedGpuScene.Distance),
                Material = new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White, SamplerState = SamplerState.PointClamp },
            };
            component.AddTextureFlipbook(new SkinnedMeshTextureFlipbook("Face", new Rectangle(texel, 0, 1, 1),
                Array.Empty<TextureFlipbookFrame>(),
                images: Array.ConvertAll(images, image => new TextureFlipbookImage(image.Name, new Point(image.Texel, 0)))));
            RenderInterpolationDrawPathTests.SetSubmissionRenderer(component, _renderer);
            component.Update(0.0f);
            return component;
        }

        public Color[] DrawComponent(SkinnedMeshComponent component)
        {
            SkinnedGpuScene.Begin(_device, _target);
            component.Draw(0.0f);
            _renderer.Flush(_frame, new RenderStats());
            return Read<Color>(_target);
        }

        public float[] DrawComponentSceneDepth(SkinnedMeshComponent component)
        {
            var prepass = new SceneDepthPrepass();
            SkinnedGpuScene.Begin(_device, _target);
            Assert.True(prepass.Activate(_device, _depth));
            component.Draw(0.0f);
            _renderer.Flush(_frame with { SceneDepth = prepass }, new RenderStats());
            prepass.Deactivate();
            return Read<float>(_depth);
        }

        /// <summary>The shadow map with what the component submits when the camera sees it, or when only the light does.</summary>
        public float[] DrawComponentShadow(SkinnedMeshComponent component, bool inView)
        {
            ClearShadows();
            if (inView)
            {
                component.Draw(0.0f);
            }
            else
            {
                component.SubmitShadowCasters();
            }

            Assert.Equal(inView ? 0 : 1, _renderer.PendingShadowCasterCount);
            DrawShadows(new RenderStats());
            return Read<float>(_atlas);
        }

        /// <summary>The bytes allocated by 64 shadows of a caster out of view, after 32 draws to warm up.</summary>
        public long MeasureOffScreenShadows(Region region)
        {
            SetMaterial(Kind.Mask);
            var pose = new SkinnedGpuScene.Pose();
            var stats = new RenderStats();
            long total = 0;
            for (int draw = 0; draw < 96; draw++)
            {
                ClearShadows();
                long start = AllocationWindow.Start();
                _renderer.AddShadowCaster(_model, Matrix.Identity, pose, SkinningModeSelection.LinearBlend, null, null, null, 1.0f,
                    SkinnedDissolve.None, region);
                DrawShadows(stats);
                long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
                total += draw < 32 ? 0 : bytes;
            }

            _device.SetRenderTarget(null);
            return total;
        }

        public void Dispose()
        {
            _game.Components.Remove(_renderer);
            _renderer.Dispose();
            _image.Dispose();
            _other.Dispose();
            _atlas.Dispose();
            _depth.Dispose();
            _target.Dispose();
        }

        private void ClearShadows()
        {
            _device.SetRenderTarget(_atlas);
            _device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Vector4.One, 1.0f, 0);
            SkinnedGpuScene.Begin(_device, _target);
        }

        // The flush then empties the submissions.
        private void DrawShadows(RenderStats stats)
        {
            var context = new RenderContext { Device = _device, Frame = _frame, Stats = stats, Shadows = _shadows };
            _renderer.DrawShadowCasters(in context);
            _renderer.Flush(in _frame, stats);
        }

        private void SetMaterial(Kind kind)
        {
            _mesh.AlphaCutoff = kind == Kind.Blend ? -1.0f : 0.5f;
            if (kind == Kind.Opaque)
            {
                _mesh.AlphaCutoff = -1.0f;
            }

            _mesh.ImportedMaterial = kind == Kind.MeshCutoff ? null : new RiggedModelMaterial
            {
                AlphaMode = kind switch
                {
                    Kind.Blend => RiggedMaterialAlphaMode.Blend,
                    Kind.Opaque => RiggedMaterialAlphaMode.Opaque,
                    _ => RiggedMaterialAlphaMode.Mask,
                },
                AlphaCutoff = 0.5f,
                BaseColorTexture = new RiggedMaterialTexture { Image = _image },
            };
        }

        private void Add(Kind kind, Source source, SkinningModeSelection mode, bool pbr, Region region)
        {
            SetMaterial(kind);
            Texture2D texture = source switch
            {
                Source.SameImage => _image.Texture,
                Source.OtherTexture => _other,
                _ => null,
            };
            SamplerState sampler = _nearest ? SamplerState.PointClamp : SamplerState.LinearClamp;
            var diffuse = pbr ? null : new LitDiffuseMaterial { AmbientColor = Vector3.One, DiffuseColor = Color.White, SamplerState = sampler, BasColor = texture };
            var pbrMaterial = pbr ? new LitPbrMaterial { SamplerState = sampler, BaseColorTexture = texture } : null;
            bool faded = kind is Kind.FadedMask or Kind.FadedMaskNearestLayer;
            _renderer.AddMesh(_model, Matrix.Identity, new SkinnedGpuScene.Pose(), mode, true, true, diffuse, pbrMaterial,
                Vector3.One, 0.0f, faded ? RiggedMaterialBlendMode.Alpha : null, faded ? 0.6f : 1.0f, Vector3.One, 0.0f,
                kind == Kind.FadedMaskNearestLayer ? SkinnedBlendLayering.NearestLayer : SkinnedBlendLayering.AllLayers, region);
        }

        private T[] Read<T>(RenderTarget2D target) where T : struct
        {
            _device.SetRenderTarget(null);
            var values = new T[Size * Size];
            target.GetData(values);
            return values;
        }

        private static Color[] FirstRow(params Color[] row)
        {
            var texels = new Color[16];
            Array.Fill(texels, Color.White);
            row.CopyTo(texels, 0);
            return texels;
        }
    }
}
