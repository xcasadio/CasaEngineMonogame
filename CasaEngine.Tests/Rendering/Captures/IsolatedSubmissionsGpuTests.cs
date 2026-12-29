using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.Captures;

/// <summary>
/// The four renderers a capture draws with, and the one of the debug lines, keep the submissions pending for the views out of an isolated pass and give them back
/// (ADR-0568). The pending batch of each family overlaps itself, so that its image also tells its order.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class IsolatedSubmissionsGpuTests
{
    private const float PendingX = -8f;
    private const float IsolatedX = 8f;

    public enum Family
    {
        Static,
        Skinned,
        Sprite,
        Particle,
        Line,
    }

    [GpuTheory]
    [InlineData(Family.Static)]
    [InlineData(Family.Skinned)]
    [InlineData(Family.Sprite)]
    [InlineData(Family.Particle)]
    [InlineData(Family.Line)]
    public void AnIsolatedPass_DrawsItsOwnSubmissionsOnly_AndThePendingOnesComeBackUntouched(Family family)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new CaptureTestScene();
            var submitter = new Submitter(scene, family);
            var frame = CaptureTestScene.Frame();

            scene.BindTarget(Color.Black);
            submitter.SubmitPending();
            submitter.Renderer.Flush(in frame);
            Color[] expected = scene.ReadTarget();
            Assert.NotEqual(Color.Black, CaptureTestScene.At(expected, PendingX, 0f));

            submitter.SubmitPending();
            submitter.Isolation.BeginIsolatedSubmissions();
            submitter.SubmitIsolated();
            scene.BindTarget(Color.Black);
            submitter.Renderer.Flush(in frame);
            Color[] isolated = scene.ReadTarget();
            submitter.Isolation.EndIsolatedSubmissions();
            scene.BindTarget(Color.Black);
            submitter.Renderer.Flush(in frame);
            Color[] pending = scene.ReadTarget();

            Assert.NotEqual(Color.Black, CaptureTestScene.At(isolated, IsolatedX, 0f));
            Assert.Equal(Color.Black, CaptureTestScene.At(isolated, PendingX, 0f));
            Assert.Equal(expected, pending);
        });
    }

    [GpuTheory]
    [InlineData(Family.Static)]
    [InlineData(Family.Skinned)]
    [InlineData(Family.Sprite)]
    [InlineData(Family.Particle)]
    [InlineData(Family.Line)]
    public void AnIsolatedPassThatNeverFlushes_LeavesNothingBehind(Family family)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new CaptureTestScene();
            var submitter = new Submitter(scene, family);
            var frame = CaptureTestScene.Frame();

            scene.BindTarget(Color.Black);
            submitter.SubmitPending();
            submitter.Renderer.Flush(in frame);
            Color[] expected = scene.ReadTarget();

            // What a capture that throws between its submissions and its flush does. The same number of submissions on both sides: the
            // buffers of a renderer must not be taken for those of the other queue.
            submitter.SubmitPending();
            submitter.Isolation.BeginIsolatedSubmissions();
            submitter.SubmitIsolated();
            submitter.Isolation.EndIsolatedSubmissions();
            scene.BindTarget(Color.Black);
            submitter.Renderer.Flush(in frame);
            Assert.Equal(expected, scene.ReadTarget());

            submitter.Isolation.BeginIsolatedSubmissions();
            scene.BindTarget(Color.Black);
            submitter.Renderer.Flush(in frame);
            Assert.All(scene.ReadTarget(), pixel => Assert.Equal(Color.Black, pixel));
            submitter.Isolation.EndIsolatedSubmissions();
        });
    }

    [GpuTheory]
    [InlineData(Family.Static)]
    [InlineData(Family.Skinned)]
    public void TheShadowCastersPendingForAView_StayOutOfAnIsolatedPass(Family family)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new CaptureTestScene();
            var submitter = new Submitter(scene, family);
            var frame = CaptureTestScene.Frame();
            submitter.SubmitShadowCaster();
            Assert.Equal(1, submitter.PendingShadowCasters);

            submitter.Isolation.BeginIsolatedSubmissions();
            Assert.Equal(0, submitter.PendingShadowCasters);
            submitter.SubmitIsolated();
            scene.BindTarget(Color.Black);
            submitter.Renderer.Flush(in frame);
            submitter.SubmitShadowCaster();
            submitter.SubmitShadowCaster();
            submitter.Isolation.EndIsolatedSubmissions();

            Assert.Equal(1, submitter.PendingShadowCasters);
            submitter.Renderer.Flush(in frame);
            Assert.Equal(0, submitter.PendingShadowCasters);
        });
    }

    [GpuTheory]
    [InlineData(Family.Static)]
    [InlineData(Family.Skinned)]
    [InlineData(Family.Sprite)]
    [InlineData(Family.Particle)]
    [InlineData(Family.Line)]
    public void Isolating_AllocatesNothing_AndCannotBeNested(Family family)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new CaptureTestScene();
            var submitter = new Submitter(scene, family);
            submitter.SubmitPending();
            submitter.Isolation.BeginIsolatedSubmissions();
            Assert.Throws<InvalidOperationException>(() => submitter.Isolation.BeginIsolatedSubmissions());
            submitter.Isolation.EndIsolatedSubmissions();

            long before = AllocationWindow.Start();
            for (int i = 0; i < 100; i++)
            {
                submitter.Isolation.BeginIsolatedSubmissions();
                submitter.Isolation.EndIsolatedSubmissions();
            }

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        });
    }

    private sealed class Submitter
    {
        private readonly CaptureTestScene _scene;
        private readonly Family _family;
        private readonly StaticModelMesh _red;
        private readonly StaticModelMesh _green;
        private readonly RiggedModel _rig;
        private readonly SkinnedGpuScene.Pose _pose = new(0f);
        private readonly Texture2D _sprite;

        public Submitter(CaptureTestScene scene, Family family)
        {
            _scene = scene;
            _family = family;
            _red = scene.Quad(6f, Color.Red);
            _green = scene.Quad(6f, Color.Lime);
            var skinnedQuad = SkinnedGpuScene.Quad(scene.Device, 3f);
            scene.Own(skinnedQuad.VertexBuffer);
            scene.Own(skinnedQuad.IndexBuffer);
            _rig = new RiggedModel { Meshes = [skinnedQuad] };
            _sprite = scene.Texture(Color.White, 6);
            Renderer = family switch
            {
                Family.Static => scene.Static,
                Family.Skinned => scene.Skinned,
                Family.Sprite => scene.Sprites,
                Family.Line => scene.Lines,
                _ => scene.Particles,
            };
        }

        public IViewFlushableRenderer Renderer { get; }

        public IIsolatedSubmissions Isolation => (IIsolatedSubmissions)Renderer;

        /// <summary>Two overlapping items of the scene, and one of the background layer for the families that have it.</summary>
        public void SubmitPending()
        {
            Submit(PendingX, 0f, first: true);
            Submit(PendingX + 2f, 2f, first: false);
            if (_family is Family.Static or Family.Skinned)
            {
                Submit(PendingX - 3f, -4f, first: false, MeshRenderLayer.Background);
            }
        }

        public void SubmitIsolated()
        {
            Submit(IsolatedX, 0f, first: true);
            Submit(IsolatedX + 2f, 2f, first: false);
            if (_family is Family.Static or Family.Skinned)
            {
                Submit(IsolatedX - 3f, -4f, first: false, MeshRenderLayer.Background);
            }
        }

        public int PendingShadowCasters
            => _family == Family.Static ? _scene.Static.PendingShadowCasterCount : _scene.Skinned.PendingShadowCasterCount;

        /// <summary>A mesh the camera of the view does not see, for its shadow map only (ADR-0429).</summary>
        public void SubmitShadowCaster()
        {
            if (_family == Family.Static)
            {
                _scene.Static.AddShadowCaster(_red, Matrix.Identity, null, null, 0.0, null);
            }
            else
            {
                _scene.Skinned.AddShadowCaster(_rig, Matrix.Identity, _pose, SkinningModeSelection.LinearBlend, null, null, null, 1f,
                    SkinnedDissolve.None, null);
            }
        }

        private void Submit(float x, float y, bool first, MeshRenderLayer layer = MeshRenderLayer.Default)
        {
            Matrix world = Matrix.CreateTranslation(x, y, 0f);
            switch (_family)
            {
                case Family.Static:
                    _scene.Static.AddMesh(first ? _red : _green, world, Matrix.Identity, null, null, null, false, false, null, layer, 0);
                    break;
                case Family.Skinned:
                    _scene.Skinned.AddMesh(_rig, world, _pose, SkinningModeSelection.LinearBlend, false, false, null, null,
                        first ? Vector3.UnitX : Vector3.UnitY, 1f, null, first ? 1f : 0.5f, Vector3.One, 0f,
                        SkinnedBlendLayering.AllLayers, false, layer, 0, SkinnedDissolve.None);
                    break;
                case Family.Sprite:
                    _scene.Sprites.DrawSprite(_sprite, new Vector2(x - 3f, y + 3f), 0f, Vector2.One, first ? Color.Red : Color.Lime, 0f,
                        SpriteEffects.None);
                    break;
                case Family.Line:
                    // A horizontal line, crossed by a vertical one submitted after it.
                    _scene.Lines.AddLine(new Vector3(x - 3f, 0.5f, 0f), new Vector3(x + 3f, 0.5f, 0f), first ? Color.Red : Color.Lime);
                    _scene.Lines.AddOverlayLine(new Vector3(x + 0.5f, -3f, 0f), new Vector3(x + 0.5f, 3f, 0f), first ? Color.Red : Color.Lime);
                    break;
                default:
                    if (first)
                    {
                        var packet = new ParticleRenderPacket
                        {
                            Position = new Vector3(x, y, 0f), Size = new Vector2(6f), Color = Color.Red, BlendMode = ParticleBlendMode.Alpha,
                            FlipbookColumns = 1, FlipbookRows = 1,
                        };
                        _scene.Particles.Submit(in packet);
                    }
                    else
                    {
                        // A free quad keeps its corners in a buffer of its own.
                        var quad = new ParticleExplicitQuad
                        {
                            Position0 = new Vector3(x - 3f, y + 3f, 0f), Position1 = new Vector3(x + 3f, y + 3f, 0f),
                            Position2 = new Vector3(x + 3f, y - 3f, 0f), Position3 = new Vector3(x - 3f, y - 3f, 0f),
                            Color0 = Color.Lime, Color1 = Color.Yellow, Color2 = Color.Lime, Color3 = Color.Yellow,
                        };
                        var packet = new ParticleRenderPacket { Position = new Vector3(x, y, 0f), BlendMode = ParticleBlendMode.Alpha };
                        _scene.Particles.SubmitExplicitQuad(in packet, in quad);
                    }

                    break;
            }
        }
    }
}
