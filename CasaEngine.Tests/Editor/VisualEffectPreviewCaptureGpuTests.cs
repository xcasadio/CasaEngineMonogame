using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The images of an effect in its preview (ADR-0568): the stand-in they show, the original that hides, and the picture the Inspector
/// draws, for a floor, a render group and an entity cut in two.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VisualEffectPreviewCaptureGpuTests
{
    private const int Pixels = PreviewCaptureRuntime.Pixels;
    private static readonly Guid Panel = new("c8c92f39-006d-5fef-af14-59a4309bfe4f");
    private static readonly Guid WavingGrid = new("c9eabaa9-714d-5986-b69e-23097e73dcf3");

    [GpuFact]
    public void AFloorTakenFromAbove_IsTheFloorOfThePreview_AndLeavesItsPlaceToItsImage()
        => Run((preview, soldier) =>
        {
            VisualEffectAsset effect = Effect(
                Capture("ground", capture =>
                {
                    capture.StartSeconds = 0.2;
                    capture.Targets.Add("$ground");
                    capture.Camera.Anchor = new EffectAnchorData { Target = "$ground", Offset = new Vector3(0f, 5f, 0f) };
                    capture.Camera.RotationDegrees = new Vector3(-90f, 0f, 0f);
                    capture.Camera.Width = capture.Camera.Height = 4f;
                    capture.Camera.Near = 0.1f;
                    capture.Camera.Far = 10f;
                }),
                new VisualEffectMeshElement
                {
                    ModelAssetId = WavingGrid,
                    TextureCapture = "ground",
                    Surface = VisualEffectMeshSurface.Opaque,
                    StartSeconds = 0.2,
                    Anchor = new EffectAnchorData { Target = "$ground" },
                    Morph = new VisualEffectMeshMorph { Clip = "wave", Loop = true },
                });
            preview.Viewport.SetStandIn(soldier);
            preview.Viewport.CapturedStandIn = VisualEffectCapturedStandIn.Floor;
            preview.Start(effect);
            Entity floor = preview.Viewport.GroupFloor!;
            Assert.True(preview.Viewport.IsFloorRole(effect, "$ground"));

            // Steps 0 to 2 are before the image: the floor is there, and nothing is taken.
            for (int step = 0; step < 3; step++)
            {
                preview.Draw();
                Assert.Equal(step, preview.Viewport.Playback.StepIndex);
                Assert.True(floor.IsVisible);
                Assert.Null(preview.Picture("ground"));
                Assert.StartsWith("Not taken yet", preview.Viewport.DescribeCaptured(effect.Captures[0]));
                preview.Viewport.Playback.StepOnce();
            }

            Assert.False(floor.IsVisible);
            Assert.True(preview.Viewport.StandIn!.IsVisible);
            preview.Draw();

            // Its checks of one metre, lighter and darker by turns, opaque everywhere.
            Color[] picture = Read(preview.Picture("ground")!);
            Assert.All(picture, pixel => Assert.Equal(255, pixel.A));
            const int check = Pixels / 4;
            for (int row = 0; row < 4; row++)
            {
                int[] tones = Enumerable.Range(0, 4).Select(column => (int)picture[(row * check + check / 2) * Pixels + column * check + check / 2].G).ToArray();
                Assert.True((tones[0] < tones[1]) != (tones[1] < tones[2]) && (tones[1] < tones[2]) != (tones[2] < tones[3]), string.Join(" ", tones));
            }

            Assert.Equal("Shows the floor of the preview.", preview.Viewport.DescribeCaptured(effect.Captures[0]));

            preview.Viewport.Playback.Stop();
            Assert.True(floor.IsVisible);
            Assert.Null(preview.Picture("ground"));

            // The floor goes with the choice: the roles are those of the preview entity again.
            preview.Viewport.CapturedStandIn = VisualEffectCapturedStandIn.Entity;
            preview.Start(effect);
            Assert.Null(preview.Viewport.GroupFloor);
            Assert.False(preview.Viewport.IsFloorRole(effect, "$ground"));

            // The soldier that stood on the floor was not in the picture: it is the same without it.
            preview.Viewport.SetStandIn(Guid.Empty);
            preview.Viewport.CapturedStandIn = VisualEffectCapturedStandIn.Floor;
            preview.Start(effect);
            for (int step = 0; step < 3; step++)
            {
                preview.Viewport.Playback.StepOnce();
            }

            preview.Draw();
            Assert.Equal(picture, Read(preview.Picture("ground")!));
        });

    [GpuFact]
    public void AGroupTakenOnNoBackground_IsThePreviewEntity_PutInTheGroup()
        => Run((preview, soldier) =>
        {
            VisualEffectAsset effect = Effect(
                Capture("party", capture =>
                {
                    capture.Group = "party";
                    capture.Transparent = true;
                    capture.Update = VisualEffectCaptureUpdate.EveryFrame;
                    capture.Camera.Anchor = new EffectAnchorData { Position = new Vector3(0f, 1f, 5f) };
                    capture.Camera.Width = capture.Camera.Height = 4f;
                    capture.Camera.Near = 0.1f;
                    capture.Camera.Far = 10f;
                }),
                new VisualEffectMeshElement
                {
                    ModelAssetId = WavingGrid,
                    TextureCapture = "party",
                    Morph = new VisualEffectMeshMorph { Clip = "wave", Loop = true },
                });

            // A tint of the same group must not put the floor next to the entity in the picture.
            var tint = (VisualEffectGroupTintElement)VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.GroupTint);
            tint.Group = "party";
            preview.Viewport.SetStandIn(soldier);
            preview.Start(effect);
            Assert.Null(preview.Viewport.GroupFloor);
            Entity standIn = preview.Viewport.StandIn!;
            Assert.Equal("party", preview.World.RuntimeSystems.RenderGroups.GetGroup(standIn));
            Assert.False(standIn.IsVisible);
            preview.Draw();
            AssertStandsInTheMiddle(Read(preview.Picture("party")!));
            Assert.Contains(standIn.Name, preview.Viewport.DescribeCaptured(effect.Captures[0]));

            // The floor instead of the entity: it is seen from the side here, at the feet, and the entity left the group.
            preview.Viewport.CapturedStandIn = VisualEffectCapturedStandIn.Floor;
            preview.Start(effect);
            Assert.Equal("party", preview.World.RuntimeSystems.RenderGroups.GetGroup(preview.Viewport.GroupFloor!));
            Assert.Null(preview.World.RuntimeSystems.RenderGroups.GetGroup(preview.Viewport.StandIn!));
            Assert.True(preview.Viewport.StandIn!.IsVisible);
            Assert.False(preview.Viewport.GroupFloor!.IsVisible);
        });

    [GpuFact]
    public void AnEntityCutInTwo_IsThePreviewEntity_AndIsHiddenOrNot()
        => Run((preview, soldier) =>
        {
            VisualEffectAsset effect = Effect(
                Capture("cut", capture =>
                {
                    capture.Targets.Add("$target");
                    capture.Transparent = true;
                    capture.Camera.Type = VisualEffectCaptureCameraType.View;
                    capture.Camera.Anchor = new EffectAnchorData { Target = "$target", Offset = new Vector3(0f, 1f, 0f) };
                    capture.Camera.Width = capture.Camera.Height = 4f;
                }),
                Half(-1f),
                Half(1f));
            preview.Viewport.SetStandIn(soldier);
            preview.Viewport.Playback.StepsPerSecond = 15;
            preview.Viewport.Open(effect);
            Assert.Equal(VisualEffectPreviewState.Ready, preview.Viewport.Assessment.State);
            Entity standIn = preview.Viewport.StandIn!;

            // Its pieces have no place before the image: the view frames the entity they come from.
            Assert.Equal(standIn.GetBoundingBox(), preview.Viewport.GetFocusBounds());
            Assert.False(standIn.IsVisible);
            preview.Draw();
            AssertStandsInTheMiddle(Read(preview.Picture("cut")!));

            // The same picture with the original left in place.
            Color[] hidden = Read(preview.Picture("cut")!);
            preview.Viewport.HideOriginal = false;
            preview.Start(effect);
            Assert.True(preview.Viewport.StandIn!.IsVisible);
            preview.Draw();
            Assert.Equal(hidden, Read(preview.Picture("cut")!));

            // Without an entity there is nothing to cut: the preview says so and does not play.
            preview.Viewport.SetStandIn(Guid.Empty);
            Assert.False(preview.Viewport.Start(effect));
            Assert.Contains(preview.Viewport.Assessment.Problems, problem => problem.Contains("captures.cut", StringComparison.Ordinal));

            static VisualEffectMeshElement Half(float side)
            {
                var offset = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
                offset.AddVectorKey(0, Vector3.Zero);
                offset.AddVectorKey(0.5, new Vector3(side, 0f, 0f));
                var half = new VisualEffectMeshElement { ModelAssetId = Panel, TextureCapture = "cut", Anchor = new EffectAnchorData { Capture = "cut" } };
                half.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, offset));
                return half;
            }
        });

    [GpuFact]
    public void ABeamAndAnImageOfARandomEffect_PlayInThePreview_TheSameWayAtEachStart()
        => Run((preview, soldier) =>
        {
            VisualEffectAsset effect = Effect(
                Capture("cut", capture =>
                {
                    capture.Targets.Add("$target");
                    capture.Transparent = true;
                    capture.Camera.Type = VisualEffectCaptureCameraType.View;
                    capture.Camera.Anchor = new EffectAnchorData { Target = "$target", Offset = new Vector3(0f, 1f, 0f) };
                    capture.Camera.Width = capture.Camera.Height = 4f;
                }),
                new VisualEffectMeshElement { ModelAssetId = Panel, TextureCapture = "cut", Anchor = new EffectAnchorData { Capture = "cut" } },
                new VisualEffectBeamElement
                {
                    Anchor = new EffectAnchorData { Position = new Vector3(0f, 8f, 0f) },
                    EndAnchor = new EffectAnchorData { Target = "$target" },
                    Segments = 8,
                    Width = 0.2f,
                    Jitter = 0.5f,
                });
            effect.RandomSeed = true;
            preview.Viewport.SetStandIn(soldier);
            Color[][] pictures = new Color[2][];
            Color[][] views = new Color[2][];
            for (int start = 0; start < 2; start++)
            {
                preview.Start(effect);
                Assert.False(preview.Viewport.StandIn!.IsVisible);
                preview.Draw();
                pictures[start] = Read(preview.Picture("cut")!);
                AssertStandsInTheMiddle(pictures[start]);
                views[start] = preview.ReadView();
                Assert.Single(preview.World.Entities, entity => VisualEffectPreviewPlayback.TryGetBeamBounds(entity, out _));
            }

            Assert.Equal(pictures[0], pictures[1]);
            Assert.Equal(views[0], views[1]);

            preview.Viewport.Playback.Stop();
            Assert.Null(preview.Picture("cut"));
            Assert.True(preview.Viewport.StandIn!.IsVisible);
        });

    [GpuTheory]
    [InlineData(VisualEffectCaptureCameraType.Declared, 15)]
    [InlineData(VisualEffectCaptureCameraType.View, 15)]
    [InlineData(VisualEffectCaptureCameraType.Declared, 0)]
    public void ASeekPastAnImage_ShowsTheOneOfItsOwnStep(VisualEffectCaptureCameraType camera, int stepsPerSecond)
        => Run((preview, _) =>
        {
            VisualEffectAsset effect = Effect(
                Capture("cut", capture =>
                {
                    capture.StartSeconds = 0.2;
                    capture.Targets.Add("$target");
                    capture.Transparent = true;
                    capture.Camera.Type = camera;
                    capture.Camera.Anchor = new EffectAnchorData { Target = "$target", Offset = new Vector3(0f, 1f, 0f) };
                    capture.Camera.Width = capture.Camera.Height = 4f;
                    if (camera == VisualEffectCaptureCameraType.Declared)
                    {
                        capture.Camera.Anchor.Offset = new Vector3(0f, 1f, 5f);
                        capture.Camera.Near = 0.1f;
                        capture.Camera.Far = 10f;
                    }
                }),
                new VisualEffectMeshElement
                {
                    ModelAssetId = Panel, TextureCapture = "cut", StartSeconds = 0.2, Anchor = new EffectAnchorData { Position = new Vector3(0f, 1f, 0f) },
                });
            preview.Viewport.SetStandIn(preview.AnimatedSoldierId);
            preview.Viewport.SetPreviewClip("Soldier_Run", 1f, true);
            VisualEffectPreviewPlayback playback = preview.Viewport.Playback;
            playback.StepsPerSecond = stepsPerSecond;

            // What the game shows: every step is drawn.
            preview.Start(effect);
            while (preview.Picture("cut") == null)
            {
                Assert.True(playback.HasEffect);
                playback.StepOnce();
                preview.Draw();
            }

            Color[] expected = Read(preview.Picture("cut"));
            for (int step = 0; step < 4; step++)
            {
                playback.StepOnce();
            }

            // The runner moves: an image taken where the seek ends would be another one.
            preview.Start(effect);
            Seek(preview, 0.6);
            Assert.Equal(expected, Read(preview.Picture("cut")));
            int taken = preview.TakenCount;

            // Every seek plays the effect again: no image when it stops before its step, and a single one when it goes past it.
            Seek(preview, 0.1);
            Assert.Null(preview.Picture("cut"));
            Assert.Equal(taken, preview.TakenCount);
            Seek(preview, 0.4);
            Seek(preview, 0.8);
            Assert.Equal(expected, Read(preview.Picture("cut")));
            Assert.Equal(taken + 2, preview.TakenCount);

            // A document that opens has no view on the screen yet: a declared camera does not wait for it, the camera of the view does.
            preview.IsShown = false;
            Seek(preview, 0.6);
            Assert.Equal(camera == VisualEffectCaptureCameraType.Declared, preview.Picture("cut") != null);
            preview.IsShown = true;
            preview.Draw();
            Assert.Equal(camera == VisualEffectCaptureCameraType.Declared, expected.SequenceEqual(Read(preview.Picture("cut"))));
        });

    // Eight steps an update at most, and a render after each update, as in the editor.
    private static void Seek(Preview preview, double seconds)
    {
        preview.Viewport.RequestSeek(seconds);
        do
        {
            preview.Viewport.Update(1f / 60f);
            preview.Draw();
        }
        while (preview.Viewport.SeekTargetSeconds.HasValue);
    }

    [Theory]
    [InlineData(64, 64, 60, 0, 120, 120)]
    [InlineData(512, 128, 0, 30, 240, 60)]
    [InlineData(64, 256, 105, 0, 30, 120)]
    public void APictureKeepsItsProportions(int width, int height, int x, int y, int fitWidth, int fitHeight)
        => Assert.Equal(new Rectangle(x, y, fitWidth, fitHeight), VisualEffectCaptureThumbnail.Fit(new Rectangle(0, 0, 240, 120), width, height));

    // Something in the middle, and nothing at the corners.
    private static void AssertStandsInTheMiddle(Color[] picture)
    {
        int covered = picture.Count(pixel => pixel.A > 200);
        Assert.InRange(covered, picture.Length / 40, picture.Length / 2);
        Assert.True(Enumerable.Range(0, Pixels).Any(y => picture[y * Pixels + Pixels / 2].A > 200));
        foreach (int corner in new[] { 0, Pixels - 1, Pixels * (Pixels - 1), Pixels * Pixels - 1 })
        {
            Assert.Equal(default, picture[corner]);
        }
    }

    private static Color[] Read(Texture2D picture) => PreviewCaptureRuntime.Read(picture);

    private static VisualEffectCapture Capture(string name, Action<VisualEffectCapture> set)
    {
        var capture = new VisualEffectCapture { Name = name, PixelWidth = Pixels, PixelHeight = Pixels };
        set(capture);
        return capture;
    }

    private static VisualEffectAsset Effect(VisualEffectCapture capture, params VisualEffectElement[] elements)
    {
        var effect = new VisualEffectAsset { Name = capture.Name, DurationSeconds = 1.0 };
        effect.Captures.Add(capture);
        effect.Elements.AddRange(elements);
        Assert.True(effect.Validate().IsValid, string.Join("; ", effect.Validate().Errors));
        return effect;
    }

    private static void Run(Action<Preview, Guid> test) => GpuDeviceHost.Instance.Invoke(() =>
    {
        using var preview = new Preview();
        test(preview, preview.SoldierId);
    });

    /// <summary>A preview viewport of the sample project, drawn by a render pipeline as the editor draws it.</summary>
    private sealed class Preview : IDisposable
    {
        private readonly PreviewCaptureRuntime _runtime = new();
        private readonly RenderView _view;

        public Preview()
        {
            Viewport = new VisualEffectPreviewViewport(_runtime.Game);
            _view = _runtime.AddView(World);
            _view.EnvironmentOverride = Viewport.EnvironmentOverride;
        }

        public VisualEffectPreviewViewport Viewport { get; }

        public Guid SoldierId => _runtime.SoldierId;

        public Guid AnimatedSoldierId => _runtime.AnimatedSoldierId;

        public int TakenCount => _runtime.Pipeline.SceneCaptures.TakenCount;

        public CasaEngine.Framework.Scene.World.World World => Viewport.GetOrCreatePreviewWorld();

        /// <summary>Plays the effect from its step 0, paused.</summary>
        public void Start(VisualEffectAsset effect)
        {
            Viewport.Playback.Pause();
            Assert.True(Viewport.Start(effect), string.Join("\n", Viewport.Assessment.Problems));
            Assert.Equal(VisualEffectPreviewState.Ready, Viewport.Assessment.State);
        }

        public void Draw() => _runtime.Draw();

        public Color[] ReadView()
        {
            var pixels = new Color[Pixels * Pixels];
            _view.Surface.RenderTarget.GetData(pixels);
            return pixels;
        }

        public bool IsShown
        {
            get => _view.IsVisible;
            set => _view.IsVisible = value;
        }

        public Texture2D Picture(string name) => Viewport.Playback.GetCaptureTexture(name);

        public void Dispose()
        {
            Viewport.Dispose();
            _runtime.Dispose();
        }
    }
}
