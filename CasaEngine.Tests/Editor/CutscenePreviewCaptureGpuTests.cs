using System.Reflection;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The images of the effects a cutscene plays, in the preview of the cutscene (ADR-0568): whatever the way the preview reaches a time, an
/// image is the one of its own step, with the pose and the camera of that step.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class CutscenePreviewCaptureGpuTests
{
    private static readonly Guid Panel = new("c8c92f39-006d-5fef-af14-59a4309bfe4f");
    private static readonly GameTime Frame = new(TimeSpan.Zero, TimeSpan.FromSeconds(CutscenePreviewTransport.StepSeconds));

    [GpuTheory]
    [InlineData(VisualEffectCaptureCameraType.Declared)]
    [InlineData(VisualEffectCaptureCameraType.View)]
    public void ASeekPastAnImage_ShowsTheOneOfItsOwnStep(VisualEffectCaptureCameraType camera)
        => Run(camera, preview =>
        {
            CutsceneAsset cutscene = Cutscene(preview.EffectId);
            Color[] expected = PlayedPicture(preview, cutscene);

            // The body and the camera move on: an image taken where the seek ends would be another one. The play that was stopped is
            // not gone on with: the seek builds the world again.
            preview.Session.Stop();
            Assert.True(preview.Seek(cutscene, 0.8), preview.Session.Error);
            Assert.True(preview.Session.ElapsedSeconds > 0.75);
            Assert.False(preview.World.Entities.Single(entity => entity.Name == "Body").IsVisible);
            Assert.Equal(expected, preview.Picture());

            int taken = preview.TakenCount;
            Assert.True(preview.Seek(cutscene, 0.9));
            Assert.Equal(expected, preview.Picture());
            Assert.Equal(taken, preview.TakenCount);

            // Back before the image, the world is built again and nothing is drawn.
            Assert.True(preview.Seek(cutscene, 0.1));
            Assert.Null(preview.World.CutsceneDirector.FindEffect(1));
            Assert.Equal(taken, preview.TakenCount);
        });

    [GpuFact]
    public void FrameStepsMadeAtOnce_ShowTheImageOfItsOwnStep()
        => Run(VisualEffectCaptureCameraType.Declared, preview =>
        {
            CutsceneAsset cutscene = Cutscene(preview.EffectId);
            Color[] expected = PlayedPicture(preview, cutscene);

            Assert.True(preview.Seek(cutscene, 0.1));
            preview.Session.StepFrames(30);
            preview.Tick();
            Assert.Equal(expected, preview.Picture());
        });

    [GpuFact]
    public void AnImageOfACompanionThatStartsBefore_IsTheOneOfItsOwnStep()
        => Run(VisualEffectCaptureCameraType.View, preview =>
        {
            Color[] expected = PlayedPicture(preview, Cutscene(preview.EffectId));

            // The same cutscene, as a companion whose image comes in the steps made before the edited one starts.
            preview.Companion = preview.AddCutscene(() => Cutscene(preview.EffectId));
            var edited = new CutsceneAsset { AssetId = Preview.EditedId, RootAction = new WaitCutsceneActionData { Seconds = 1f } };
            Assert.True(preview.Session.Play(edited), preview.Session.Error);
            preview.Show();
            preview.Tick();
            Assert.Equal(expected, preview.Picture());
        });

    // What the game shows: every step is drawn.
    private static Color[] PlayedPicture(Preview preview, CutsceneAsset cutscene)
    {
        Assert.True(preview.Session.Play(cutscene), preview.Session.Error);
        preview.Show();
        for (int step = 0; step < 60 && !preview.HasPicture; step++)
        {
            preview.Tick();
        }

        return preview.Picture();
    }

    // The body and the camera move from the start on; at a quarter of a second the effect takes the place of the body.
    private static CutsceneAsset Cutscene(Guid effect) => new()
    {
        RootAction = new ParallelCutsceneActionData
        {
            Actions =
            {
                new MoveByCutsceneActionData { EntityName = "Body", Offset = new Vector3(0f, 1.5f, 0f), Seconds = 1f },
                new MoveByCutsceneActionData { EntityName = "Camera", Offset = new Vector3(2f, 0f, 0f), Seconds = 1f },
                At(new PlayEffectCutsceneActionData { EffectAssetId = effect }),
                At(new SetVisibleCutsceneActionData { EntityName = "Body", Visible = false }),
            },
        },
    };

    private static AtCutsceneActionData At(CutsceneActionData action)
    {
        var at = new AtCutsceneActionData { Seconds = 0.25f };
        at.Actions.Add(action);
        return at;
    }

    private static void Run(VisualEffectCaptureCameraType camera, Action<Preview> test) => GpuDeviceHost.Instance.Invoke(() =>
    {
        using var preview = new Preview(camera);
        test(preview);
    });

    /// <summary>The preview of a cutscene in a world with a body and a camera, looked at through that camera.</summary>
    private sealed class Preview : IDisposable
    {
        public static readonly Guid EditedId = Guid.NewGuid();

        private readonly PreviewCaptureRuntime _runtime = new();
        private readonly RenderView _view;

        public Preview(VisualEffectCaptureCameraType camera)
        {
            EffectId = _runtime.AddAsset(() => CreateEffect(camera));
            Guid world = _runtime.AddAsset(CreateWorld);
            Session = new CutscenePreviewSession(_runtime.Game);

            // Every step of a seek is made in one update, whatever the machine does.
            ((CutscenePreviewTransport)typeof(CutscenePreviewSession).GetField("_transport", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(Session)!).BudgetMilliseconds = 60_000;
            Session.PrerollStarting += Show;
            Assert.True(Session.SetWorld(world), Session.Error);
            _view = _runtime.AddView(World);
            Show();
        }

        public CutscenePreviewSession Session { get; }

        public World World => Session.World;

        public Guid EffectId { get; }

        public Guid Companion { get; set; }

        public int TakenCount => _runtime.Pipeline.SceneCaptures.TakenCount;

        public bool HasPicture => Texture != null;

        // The effect of the edited cutscene, or the one of its companion, on a director of its own.
        private Texture2D Texture => ((IEnumerable<CutsceneDirector>)typeof(WorldRuntimeSystems)
                .GetField("_extraCutsceneDirectors", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(World.RuntimeSystems)!)
            .Prepend(World.CutsceneDirector).Select(director => director.FindEffect(1)).SingleOrDefault(effect => effect != null)?.FindCapture("cut")?.Texture;

        public Guid AddCutscene(Func<CutsceneAsset> create) => _runtime.AddAsset(create);

        /// <summary>Gives the view the world of the preview and its camera, as the document does after it launched a play.</summary>
        public void Show()
        {
            _view.World = World;
            _view.Camera = World.Entities.Select(entity => entity.GetComponent<CameraComponent>()).First(camera => camera != null);
            _view.Camera.OnScreenResized(PreviewCaptureRuntime.Pixels, PreviewCaptureRuntime.Pixels);
        }

        /// <summary>One frame of the editor: the steps of the preview, then the views.</summary>
        public void Tick()
        {
            Session.Tick(Frame);
            _runtime.Draw();
        }

        public bool Seek(CutsceneAsset cutscene, double seconds)
        {
            if (!Session.Seek(cutscene, seconds))
            {
                return false;
            }

            Show();
            do
            {
                Tick();
            }
            while (Session.TransportMode == CutscenePreviewTransportMode.Seeking);
            return true;
        }

        public Color[] Picture() => PreviewCaptureRuntime.Read(Texture);

        public void Dispose()
        {
            Session.Dispose();
            _runtime.Dispose();
        }

        private static VisualEffectAsset CreateEffect(VisualEffectCaptureCameraType camera)
        {
            var capture = new VisualEffectCapture { Name = "cut", PixelWidth = PreviewCaptureRuntime.Pixels, PixelHeight = PreviewCaptureRuntime.Pixels, Transparent = true };
            capture.Targets.Add("Body");
            capture.Camera.Type = camera;
            capture.Camera.Anchor = new EffectAnchorData { Position = new Vector3(0f, 1f, 0f) };
            capture.Camera.Width = capture.Camera.Height = 4f;
            if (camera == VisualEffectCaptureCameraType.Declared)
            {
                capture.Camera.Anchor.Position = new Vector3(0f, 1f, 5f);
                capture.Camera.Near = 0.1f;
                capture.Camera.Far = 20f;
            }

            var effect = new VisualEffectAsset { Name = "Cut", DurationSeconds = 5.0 };
            effect.Captures.Add(capture);
            effect.Elements.Add(new VisualEffectMeshElement { ModelAssetId = Panel, TextureCapture = "cut", Anchor = new EffectAnchorData { Position = Vector3.Zero } });
            Assert.True(effect.Validate().IsValid, string.Join("; ", effect.Validate().Errors));
            return effect;
        }

        // A square before a larger one, so that a camera that moves sideways sees another picture of them.
        private World CreateWorld()
        {
            var world = new World();
            Entity body = Quad("Body", Color.Red, 1f);
            Entity back = Quad("Back", Color.Lime, 2f);
            back.RootComponent.LocalPosition = new Vector3(0f, 0f, -2f);
            body.AddChild(back);
            world.AddEntity(body);

            var camera = new PerspectiveCameraComponent { NearPlane = 0.1f, FarPlane = 100f };
            camera.SetPositionAndTarget(new Vector3(0f, 1f, 6f), new Vector3(0f, 1f, 0f));
            world.AddEntity(new Entity { Name = "Camera", RootComponent = camera });

            if (Companion != Guid.Empty)
            {
                var binding = new CutsceneBindingComponent { CutsceneAssetId = EditedId };
                binding.AddCompanion(Companion, -0.75f);
                var bound = new Entity { Name = "Binding" };
                bound.AddComponent(binding);
                world.AddEntity(bound);
            }

            return world;
        }

        private Entity Quad(string name, Color color, float side) => new()
        {
            Name = name,
            RootComponent = new StaticModelSubMeshComponent
            {
                ModelMesh = _runtime.Renderers.Quad(side, new UnlitTextureMaterial { Tint = color, RasterizerState = RasterizerState.CullNone }),
            },
        };
    }
}
