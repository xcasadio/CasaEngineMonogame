using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Effects.EffectCaptureScene;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// Meshes on the frame of an image taken by the camera of the view (ADR-0568): they cover what the view showed, then slide in the
/// plane of the picture. The rectangle is the middle quarter of the view, so that the image has the pixels of the view.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VisualEffectCaptureFrameGpuTests
{
    private const int Pixels = Size / 2;

    // The side of the middle quarter of the view, 10 metres away from the eye, and that of one of its pixels.
    private static readonly float Side = 10f * MathF.Tan(PerspectiveCameraComponent.DefaultFieldOfView * 0.5f);
    private static readonly float Pixel = Side / Pixels;

    // ---- The hand-over --------------------------------------------------------------------------------------------

    [GpuTheory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void TwoStillPartsOnTheFrame_AreTheEntityTheyReplace(bool perspective, bool warp)
    {
        Run(scene =>
        {
            if (!perspective)
            {
                var camera = new OrthographicCamera { NearPlane = 0.5f, FarPlane = 100f };
                camera.SetPositionAndTarget(new Vector3(0f, 0f, 10f), Vector3.Zero);
                camera.OnScreenResized(Size, Size);
                scene.View.Camera = camera;
            }

            Entity body = AddBody(scene);
            VisualEffectCapture capture = ViewCapture("cut", "Body", Side);
            if (warp)
            {
                const float pivot = 1f;
                const float strength = 0.02f;
                DepthWarpSettings settings = scene.View.EnvironmentOverride.DepthWarp;
                settings.Enabled = true;
                settings.PivotHeight = pivot;
                settings.Strength = strength;

                // The point the view draws at its centre.
                capture.Camera.Anchor.Offset = new Vector3(0f, pivot - pivot / (1f - strength * 10f), 0f);
            }

            Color[] before = scene.Render();
            scene.Play(Effect(20, [capture], Part(scene, 0f, 0.5f), Part(scene, 0.5f, 1f)));
            body.IsVisible = false;
            Color[] after = scene.Render();

            Assert.True(before.Distinct().Count() >= 4, "the body and what is behind it should be seen");
            AssertSame(before, after);

            // The panels are what is seen, and not a body that stayed.
            scene.Director.StopEffects();
            Assert.DoesNotContain(Color.Red, scene.Render());
        }, interpolated: false);
    }

    [GpuFact]
    public void OnARenderClock_TheImageIsTakenInTheRenderThatShowsThePanels_WithItsCamera()
    {
        const int start = 2;
        const int shown = (start + 1) * ImagesPerStep;
        var still = new Color[shown + 1][];
        Run(scene =>
        {
            AddBody(scene);
            for (int image = 0; image <= shown; image++)
            {
                MoveCamera(scene, image);
                still[image] = scene.NextImage(steps: image % ImagesPerStep == 0);
            }
        });

        Run(scene =>
        {
            Entity body = AddBody(scene);
            Guid effect = scene.AddAsset(Effect(20, [ViewCapture("cut", "$body", Side)], Part(scene, 0f, 0.5f), Part(scene, 0.5f, 1f)));
            var together = new ParallelCutsceneActionData();
            together.Actions.Add(new SetVisibleCutsceneActionData { EntityName = "$body", Visible = false });
            together.Actions.Add(new PlayEffectCutsceneActionData { EffectAssetId = effect });
            var at = new AtCutsceneActionData { Seconds = start / (float)Rate };
            at.Actions.Add(together);
            scene.Director.Play(
                new CutsceneAsset { Name = "Cut", Roles = { "body" }, RootAction = at }, new Dictionary<string, Entity> { ["body"] = body });

            for (int image = 0; image <= shown; image++)
            {
                MoveCamera(scene, image);
                Color[] pixels = scene.NextImage(steps: image % ImagesPerStep == 0);
                Assert.Equal(image == shown ? 1 : 0, scene.Service.TakenCount);
                AssertSame(still[image], pixels);
            }
        });

        // The view turns about the point it looks at, at every render: only the one that shows the panels gives this picture.
        static void MoveCamera(EffectCaptureScene scene, int image)
        {
            float angle = image * 0.04f;
            scene.Camera.SetPositionAndTarget(new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * 10f, Vector3.Zero);
        }
    }

    [GpuFact]
    public void DuringAShakeOfTheCamera_ThePanelsAreTheEntityAsThisPictureShowsIt()
    {
        Run(scene =>
        {
            Entity body = AddBody(scene);
            Color[] steady = scene.Render();

            // The eye and the axes of the picture, not those of the camera component.
            var shake = new CameraOffsetLayer { Offset = new CameraShakeOffset(new Vector3(0.35f, -0.2f, 0.4f), new Vector3(2f, -1.5f, 12f)) };
            scene.Camera.AddOffset(shake);
            Matrix shaken = scene.Camera.ViewMatrix;
            Color[] before = scene.Render();
            Assert.True(Different(steady, before) > 200, "the shake should move the picture");

            // The rectangle is brought on the pixels of the shaken picture.
            Vector3 center = Vector3.Transform(Vector3.Zero, shaken);
            float side = Side * -center.Z / 10f;
            float pixel = side / Pixels;
            center = new Vector3(MathF.Round(center.X / pixel) * pixel, MathF.Round(center.Y / pixel) * pixel, center.Z);
            VisualEffectCapture capture = ViewCapture("cut", "Body", side);
            capture.Camera.Anchor.Offset = Vector3.Transform(center, Matrix.Invert(shaken));
            VisualEffectRuntime effect = scene.Play(Effect(
                20, [capture], FramePanel(scene.AddPart(side, 0f, 0.5f), "cut"), FramePanel(scene.AddPart(side, 0.5f, 1f), "cut")));
            body.IsVisible = false;
            Color[] after = scene.Render();
            AssertSame(before, after);
            Assert.Equal(shaken, effect.FindCapture("cut").Shot!.Value.View);

            // The shake ends: the panels stay in the world, where the picture was taken.
            scene.Camera.RemoveOffset(shake);
            Color[] rest = scene.Render();
            Assert.Equal(Color.Red, scene.At(rest, new Vector3(-0.77f, 0.41f, 0f)));
            Assert.Equal(1, scene.Service.TakenCount);
        }, interpolated: false);
    }

    // ---- After it -------------------------------------------------------------------------------------------------

    [GpuFact]
    public void ThePartsSlideInThePlaneOfThePicture_AtEachRender_AndKeepIt()
    {
        Run(scene =>
        {
            const int steps = 4;
            const int perStep = 4;
            Entity body = AddBody(scene);
            Color[] whole = scene.Render();
            VisualEffectMeshElement left = Slide(Part(scene, 0f, 0.5f), -1f);
            VisualEffectMeshElement right = Slide(Part(scene, 0.5f, 1f), 1f);
            scene.Play(Effect(20, [ViewCapture("cut", "Body", Side)], left, right));

            body.IsVisible = false;
            Color[] backdrop = null;
            for (int image = 0; image <= (steps + 2) * ImagesPerStep; image++)
            {
                Color[] pixels = scene.Image(image);
                if (image < ImagesPerStep)
                {
                    backdrop = pixels;
                    continue;
                }

                if (image == ImagesPerStep)
                {
                    // What becomes of the body is not in its picture.
                    scene.MoveTo(body, new Vector3(40f, 0f, 0f));
                    body.IsVisible = true;
                }

                int offset = Math.Min(image - ImagesPerStep, steps * perStep);
                AssertSame(Slid(whole, backdrop, offset), pixels);
            }

            // The camera leaves, the parts stay where they are in the world.
            scene.Camera.SetPositionAndTarget(new Vector3(4f, 3f, 9f), Vector3.Zero);
            Color[] aside = scene.Render();
            var slid = new Vector3(steps * perStep * Pixel, 0f, 0f);
            Assert.Equal(Color.Red, scene.At(aside, new Vector3(-0.75f, 0.5f, 0f) - slid));
            Assert.Equal(Color.Lime, scene.At(aside, new Vector3(0.75f, 0.5f, 0f) + slid));
            Assert.Equal(1, scene.Service.TakenCount);

            static VisualEffectMeshElement Slide(VisualEffectMeshElement part, float direction)
            {
                var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
                track.AddVectorKey(0d, Vector3.Zero);
                track.AddVectorKey(steps / (double)Rate, new Vector3(direction * steps * perStep * Pixel, 0f, 0f));
                part.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, track));
                return part;
            }
        });

        // Each half of the picture moved by a number of pixels, on what is behind it.
        static Color[] Slid(Color[] whole, Color[] backdrop, int offset)
        {
            Color[] result = [.. backdrop];
            const int middle = Size / 2;
            for (int y = middle - Pixels / 2; y < middle + Pixels / 2; y++)
            {
                for (int x = 0; x < Pixels / 2; x++)
                {
                    int left = middle - 1 - x;
                    int right = middle + x;
                    if (left - offset >= 0)
                    {
                        result[y * Size + left - offset] = whole[y * Size + left];
                    }

                    if (right + offset < Size)
                    {
                        result[y * Size + right + offset] = whole[y * Size + right];
                    }
                }
            }

            return result;
        }
    }

    [GpuFact]
    public void WithTwoViews_TheActiveOneTakesTheImage_AndBothShowThePanelsAtTheSamePlace()
    {
        Run(scene =>
        {
            var camera = new PerspectiveCameraComponent { NearPlane = 0.5f, FarPlane = 100f };
            camera.SetPositionAndTarget(new Vector3(5f, 0f, 9f), Vector3.Zero);
            RenderView second = scene.AddView(camera);
            scene.View.IsActive = false;
            second.IsActive = true;
            Entity body = AddBody(scene);
            VisualEffectRuntime effect = scene.Play(Effect(20, [ViewCapture("cut", "Body", 4f, pixels: 64)], FramePanel(scene.AddPanel(4f), "cut")));

            scene.Draw(scene.View, second);
            body.IsVisible = false;
            scene.Draw(scene.View, second);

            SceneCaptureShot shot = effect.FindCapture("cut").Shot!.Value;
            Assert.Equal(camera.ViewMatrix, shot.View);
            foreach (RenderView view in new[] { scene.View, second })
            {
                Color[] pixels = scene.Read(view);
                Assert.Equal(Color.Red, At(pixels, Vector3.Transform(new Vector3(-0.6f, 0.5f, 0f), shot.Frame), view));
                Assert.Equal(Color.Lime, At(pixels, Vector3.Transform(new Vector3(0.6f, 0.5f, 0f), shot.Frame), view));
            }
        }, interpolated: false);
    }

    [GpuFact]
    public void APanelOnAnImageDrawnAtEveryRender_FollowsItsFrame()
    {
        Run(scene =>
        {
            Entity body = AddBody(scene);
            VisualEffectCapture capture = ViewCapture("cut", "Body", 4f, pixels: 64);
            capture.Update = VisualEffectCaptureUpdate.EveryFrame;
            capture.Camera.Anchor.Follow = true;
            scene.Play(Effect(20, [capture], FramePanel(scene.AddPanel(4f), "cut")));
            body.IsVisible = false;

            for (int step = 1; step < 6; step++)
            {
                var place = new Vector3(-1f + step * 0.3f, 0.2f * step, 0f);
                scene.MoveTo(body, place);
                scene.Step();
                Color[] pixels = scene.Render();
                Assert.Equal(Color.Red, scene.At(pixels, place + new Vector3(-0.75f, 0.5f, 0f)));
                Assert.Equal(Color.Lime, scene.At(pixels, place + new Vector3(0.75f, 0.5f, 0f)));
            }

            // Out of the depths of the view: neither the image nor its panel, until it is back.
            List<string> messages = Messages(() =>
            {
                scene.MoveTo(body, new Vector3(0f, 0f, 12f));
                scene.Step();
                scene.Render();
                Assert.DoesNotContain(Color.Red, scene.Render());
            });
            Assert.Single(messages);
            scene.MoveTo(body, Vector3.Zero);
            scene.Step();
            Assert.Contains(Color.Red, scene.Render());
        }, interpolated: false);
    }

    // ---- No image -------------------------------------------------------------------------------------------------

    [GpuFact]
    public void ACenterBehindTheEye_GivesNoImage_NoPanel_AndOneWarning()
    {
        Run(scene =>
        {
            scene.AddQuad("Body", Color.Red, new Vector3(0f, 0f, 14f));
            Color[] empty = scene.Render();
            VisualEffectMeshElement plain = FramePanel(scene.AddPanel(4f), "cut");
            plain.TextureCapture = null;
            List<string> messages = Messages(() =>
            {
                scene.Play(Effect(20, [ViewCapture("cut", "Body", 4f)], FramePanel(scene.AddPanel(4f), "cut"), plain));
                for (int image = 0; image < 4 * ImagesPerStep; image++)
                {
                    Assert.Equal(empty, scene.Image(image));
                }
            });

            string message = Assert.Single(messages);
            Assert.Contains("cut", message);
            Assert.Contains("near and far planes", message);
        });
    }

    [GpuFact]
    public void AThrottledView_TakesTheImageWhenItIsDrawn_AndKeepsItsPace()
    {
        Run(scene =>
        {
            Entity body = AddBody(scene);
            scene.View.UpdateMode = ViewUpdateMode.Throttled;
            scene.View.TargetFrameRate = 8f;
            scene.Play(Effect(20, [ViewCapture("cut", "Body", Side)], FramePanel(scene.AddPanel(Side), "cut")));
            body.IsVisible = false;
            var drawn = new List<int>();
            int render = 0;
            scene.Pipeline.BeforeViewRender = _ => drawn.Add(render);
            for (render = 1; render <= 16; render++)
            {
                scene.Draw(0.04f, scene.View);
                Assert.Equal(render >= 4 ? 1 : 0, scene.Service.TakenCount);
                if (render == 4)
                {
                    Assert.Contains(Color.Red, scene.Read(scene.View));
                }
            }

            // Eight images a second out of twenty-five renders: one render in four, over four periods. An even period, since a clock that
            // moves twice a render falls on the same renders for an odd one.
            Assert.Equal([4, 8, 12, 16], drawn);
        }, interpolated: false);
    }

    [GpuFact]
    public void AViewInvalidatedByTheOneDrawnBefore_IsDrawnWithItsImage_InTheSameRender()
    {
        Run(scene =>
        {
            Entity body = AddBody(scene);
            RenderView before = scene.AddView(new PerspectiveCameraComponent { NearPlane = 0.5f, FarPlane = 100f });
            scene.View.UpdateMode = ViewUpdateMode.OnDemand;
            scene.Draw(before, scene.View);
            scene.Play(Effect(20, [ViewCapture("cut", "Body", Side)], FramePanel(scene.AddPanel(Side), "cut")));
            body.IsVisible = false;
            scene.Draw(before, scene.View);
            Assert.Equal(0, scene.Service.TakenCount);

            scene.Pipeline.BeforeViewRender = view =>
            {
                if (ReferenceEquals(view, before))
                {
                    scene.View.Invalidate();
                }
            };
            scene.Draw(before, scene.View);
            Assert.Equal(1, scene.Service.TakenCount);
            Assert.Contains(Color.Red, scene.Read(scene.View));
        }, interpolated: false);
    }

    [GpuFact]
    public void APanelOnAFrame_AllocatesNoMoreAtEachRender_ThanOneInTheWorld()
    {
        Run(scene =>
        {
            AddBody(scene);
            Guid model = scene.AddPanel(4f);
            long inTheWorld = Allocated(scene, Panel(model, "cut", Vector3.Zero));
            long onTheFrame = Allocated(scene, FramePanel(model, "cut"));

            Assert.Equal(inTheWorld, onTheFrame);
        }, interpolated: false);

        static long Allocated(EffectCaptureScene scene, VisualEffectMeshElement panel)
        {
            scene.Director.StopEffects();
            scene.Play(Effect(20, [ViewCapture("cut", "Body", 4f)], panel));
            RenderView[] views = [scene.View];
            for (int render = 0; render < 20; render++)
            {
                scene.Pipeline.Render(views);
            }

            long before = AllocationWindow.Start();
            for (int render = 0; render < 20; render++)
            {
                scene.Pipeline.Render(views);
            }

            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }

    // ---- The scene ------------------------------------------------------------------------------------------------

    /// <summary>A red left, a green right, an orange part nearer to the eye and a yellow one farther, before a blue wall that is not captured.</summary>
    private static Entity AddBody(EffectCaptureScene scene)
    {
        scene.AddQuad("Wall", Color.Blue, new Vector3(0f, 0f, -6f), side: 30f);
        Entity body = scene.AddQuad("Body", Color.White, Vector3.Zero, side: 0.4f);
        scene.AddQuad("Left", Color.Red, new Vector3(-0.77f, 0.41f, 0f), side: 1.3f, parent: body);
        scene.AddQuad("Right", Color.Lime, new Vector3(0.77f, 0.41f, 0f), side: 1.3f, parent: body);
        scene.AddQuad("Near", Color.Orange, new Vector3(0.13f, -0.6f, 1.5f), side: 0.7f, parent: body);
        scene.AddQuad("Far", Color.Yellow, new Vector3(-0.2f, 0.9f, -2f), side: 1.5f, parent: body);
        return body;
    }

    private static VisualEffectMeshElement Part(EffectCaptureScene scene, float left, float right)
        => FramePanel(scene.AddPart(Side, left, right), "cut");

    // A pixel on the edge of a face can go to either side of it.
    private static void AssertSame(Color[] expected, Color[] actual)
    {
        int different = Different(expected, actual);
        Assert.True(different <= 4, $"{different} pixels differ");
    }

    private static int Different(Color[] expected, Color[] actual)
    {
        int different = 0;
        for (int index = 0; index < expected.Length; index++)
        {
            Color a = expected[index];
            Color b = actual[index];
            different += Math.Abs(a.R - b.R) > 1 || Math.Abs(a.G - b.G) > 1 || Math.Abs(a.B - b.B) > 1 ? 1 : 0;
        }

        return different;
    }

    private sealed class OrthographicCamera : PerspectiveCameraComponent
    {
        protected override void ComputeProjectionMatrix()
        {
            _projectionMatrix = Matrix.CreateOrthographic(Side * 2f, Side * 2f, _viewport.MinDepth, _viewport.MaxDepth);
            _needToComputeProjectionMatrix = false;
        }
    }
}
