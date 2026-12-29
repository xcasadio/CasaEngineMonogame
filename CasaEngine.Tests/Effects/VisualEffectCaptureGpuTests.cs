using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using static CasaEngine.Tests.Effects.EffectCaptureScene;

namespace CasaEngine.Tests.Effects;

/// <summary>When an effect that plays takes its images, shows them on its meshes and gives them back (ADR-0568).</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VisualEffectCaptureGpuTests
{
    private static readonly Vector3 GroundPlace = new(-2f, 0f, 0f);
    private static readonly Vector3 PanelPlace = new(2f, 0f, 0f);

    // ---- The hand-over from the entity to its image ---------------------------------------------------------------

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheEntityLeaves_OnTheImageItsPictureAppears_AndItsShadowIsNotInThePicture(bool hidesTheGroup)
    {
        Run(scene =>
        {
            const int start = 3;

            // Drawn on no clock before the cutscene hides it. Its shadow is an entity under it, in a group of its own.
            Entity ground = scene.AddQuad("Ground", Color.Lime, GroundPlace);
            scene.AddQuad("Shadow", Color.Blue, new Vector3(0f, 0f, 0.1f), side: 1f, parent: ground).AddComponent(new RenderGroupComponent { Group = "shadows" });
            ground.AddComponent(new RenderGroupComponent { Group = "scenery" });
            VisualEffectCapture capture = Capture("ground", "$ground");
            Guid effect = scene.AddAsset(Effect(4, [capture], Panel(scene.AddPanel(), "ground", PanelPlace)));
            var hide = new SetVisibleCutsceneActionData { Visible = false };
            if (hidesTheGroup)
            {
                hide.Group = "scenery";
            }
            else
            {
                hide.EntityName = "$ground";
            }

            var at = new AtCutsceneActionData { Seconds = start / (float)Rate };
            var together = new ParallelCutsceneActionData();
            together.Actions.Add(hide);
            together.Actions.Add(new SetVisibleCutsceneActionData { Group = "shadows", Visible = false });
            together.Actions.Add(new PlayEffectCutsceneActionData { EffectAssetId = effect });
            at.Actions.Add(together);
            scene.Director.Play(
                new CutsceneAsset { Name = "Relay", Roles = { "ground" }, RootAction = at }, new Dictionary<string, Entity> { ["ground"] = ground });

            int groundImages = 0;
            int panelImages = 0;
            for (int image = 0; image < 7 * ImagesPerStep; image++)
            {
                Color[] pixels = scene.NextImage(steps: image % ImagesPerStep == 0);
                Color onGround = scene.At(pixels, GroundPlace);
                Color onPanel = scene.At(pixels, PanelPlace);
                bool isGone = image >= (start + 1) * ImagesPerStep;
                Assert.True(onGround == (isGone ? Color.Black : Color.Blue), $"image {image}: the ground is {onGround}");
                Assert.True(onPanel == (isGone ? Color.Lime : Color.Black), $"image {image}: the panel is {onPanel}");
                groundImages += isGone ? 0 : 1;
                panelImages += isGone ? 1 : 0;
            }

            Assert.Equal((16, 12), (groundImages, panelImages));
            Assert.Equal(1, scene.Service.TakenCount);
        });
    }

    [GpuTheory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void AnImage_IsTakenWhenItsStepIsDrawn_ThenKept(bool interpolated, bool stepped)
    {
        Run(scene =>
        {
            const int start = 2;
            Entity ground = scene.AddQuad("Ground", Color.Lime, GroundPlace);
            VisualEffectRuntime effect = scene.Play(Effect(
                20, [Capture("ground", "Ground", startStep: start)], Panel(scene.AddPanel(), "ground", PanelPlace, startStep: start)));
            SceneCapture image = effect.FindCapture("ground");
            var ground2 = (UnlitTextureMaterial)((StaticModelSubMeshComponent)ground.RootComponent).ModelMesh.Material;

            int first = -1;
            for (int index = 0; index < 8 * ImagesPerStep; index++)
            {
                Color[] pixels;
                if (stepped)
                {
                    pixels = scene.Image(index);
                }
                else
                {
                    scene.Director.AdvanceEffects(index == 0 ? 0f : 1f / (Rate * ImagesPerStep));
                    pixels = scene.Render();
                }

                if (image.State == SceneCaptureState.Taken && first < 0)
                {
                    first = index;

                    // What happens to the entity afterwards is not in the image.
                    ground2.Tint = Color.Red;
                }

                Assert.Equal(first >= 0 ? Color.Lime : Color.Black, scene.At(pixels, PanelPlace));
            }

            Assert.Equal((start + (interpolated ? 1 : 0)) * ImagesPerStep, first);
            Assert.Equal(1, scene.Service.TakenCount);
        }, interpolated: interpolated, stepped: stepped);
    }

    [GpuFact]
    public void TwoImagesOfTheSameEntity_ShowItAtTheirOwnInstants()
    {
        Run(scene =>
        {
            var material = new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone };
            scene.AddQuad("Ground", material, GroundPlace);
            Guid panel = scene.AddPanel(side: 1f);
            scene.Play(Effect(
                20,
                [Capture("first", "Ground"), Capture("second", "Ground", startStep: 3)],
                Panel(panel, "first", PanelPlace),
                Panel(panel, "second", PanelPlace + Vector3.UnitY * 2f, startStep: 3)));

            scene.NextImage(steps: true);
            for (int image = 0; image < ImagesPerStep; image++)
            {
                scene.NextImage(steps: false);
            }

            material.Tint = Color.Red;
            Color[] pixels = null;
            for (int image = 0; image < 5 * ImagesPerStep; image++)
            {
                pixels = scene.Image(image);
            }

            Assert.Equal(Color.Lime, scene.At(pixels, PanelPlace));
            Assert.Equal(Color.Red, scene.At(pixels, PanelPlace + Vector3.UnitY * 2f));
            Assert.Equal(2, scene.Service.TakenCount);
        });
    }

    // ---- An image drawn at every render -------------------------------------------------------------------------

    [GpuFact]
    public void AnImageDrawnAtEveryRender_FilmsABodyThatMoves_WithoutLaggingBehindIt()
    {
        Run(scene =>
        {
            Entity body = scene.AddQuad("Body", Color.Lime, new Vector3(-3f, -3f, 0f), side: 1f);
            body.RootComponent.AttachRenderInterpolation(scene.Clock);
            VisualEffectCapture capture = Capture("body", "Body");
            capture.Update = VisualEffectCaptureUpdate.EveryFrame;
            scene.Play(Effect(30, [capture], Panel(scene.AddPanel(), "body", PanelPlace)));

            Color[] first = null;
            for (int image = 0; image < 10 * ImagesPerStep; image++)
            {
                if (image % ImagesPerStep == 0)
                {
                    scene.MoveTo(body, new Vector3(-3f + image * 0.05f, -3f, 0f));
                }

                Color[] pixels = scene.Image(image);
                if (image < ImagesPerStep)
                {
                    continue;
                }

                // The body is at the centre of its image at every render, and covers a quarter of it.
                Color[] panel = Region(scene, pixels, PanelPlace, 1.2f);
                first ??= panel;
                Assert.Contains(Color.Lime, panel);
                Assert.Contains(Color.Black, panel);
                Assert.True(first.SequenceEqual(panel), $"image {image}: the body slides in its image");
            }

            Assert.Equal(9 * ImagesPerStep, scene.Service.TakenCount);
        });
    }

    [GpuFact]
    public void AnImageDrawnAtEveryRender_IsLeftOnceItsLastMeshEnded_AndIsTakenOnceWithoutAny()
    {
        Run(scene =>
        {
            scene.AddQuad("Ground", Color.Lime, GroundPlace);
            VisualEffectCapture shown = Capture("shown", "Ground");
            shown.Update = VisualEffectCaptureUpdate.EveryFrame;
            VisualEffectCapture unused = Capture("unused", "Ground");
            unused.Update = VisualEffectCaptureUpdate.EveryFrame;
            Guid panel = scene.AddPanel();
            VisualEffectRuntime effect = scene.Play(Effect(
                20, [shown, unused], Panel(panel, "shown", PanelPlace, endStep: 2), Panel(panel, "shown", PanelPlace, startStep: 4, endStep: 6)));

            var taken = new List<int>();
            for (int image = 0; image < 10 * ImagesPerStep; image++)
            {
                int before = scene.Service.TakenCount;
                scene.Image(image);
                taken.Add(scene.Service.TakenCount - before);
            }

            // Both start on the image the step 0 is drawn; the last mesh is drawn until its last step ended.
            Assert.All(taken.Take(ImagesPerStep), count => Assert.Equal(0, count));
            Assert.Equal(2, taken[ImagesPerStep]);
            Assert.All(taken.Skip(ImagesPerStep + 1).Take(6 * ImagesPerStep - 1), count => Assert.Equal(1, count));
            Assert.All(taken.Skip(7 * ImagesPerStep), count => Assert.Equal(0, count));
            Assert.Equal(SceneCaptureState.Taken, effect.FindCapture("shown").State);
        });
    }

    // ---- The camera ---------------------------------------------------------------------------------------------

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADeclaredCamera_TurnsWithTheHeadingOfItsTarget_OnlyWhenItsAnchorAsksForIt(bool inherits)
    {
        Run(scene =>
        {
            // The sign is seen from the front of its target, which is turned a quarter turn away from the eye.
            Quaternion quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);
            Entity actor = scene.AddQuad("Actor", Color.Lime, GroundPlace);
            actor.RootComponent.LocalOrientation = quarter;
            VisualEffectCapture capture = Capture("actor", "Actor");
            capture.Camera.Anchor.InheritBoneRotation = inherits;
            capture.Camera.Anchor.OffsetInBoneSpace = inherits;
            capture.Camera.Anchor.Axes = inherits ? EffectAnchorAxes.RootYaw : EffectAnchorAxes.Bone;
            scene.Play(Effect(20, [capture], Panel(scene.AddPanel(), "actor", PanelPlace)));

            Color[] pixels = scene.Render();

            // Without it, the camera sees the square by its edge.
            Assert.Equal(inherits ? Color.Lime : Color.Black, scene.At(pixels, PanelPlace));
        }, interpolated: false);
    }

    // ---- What a play waits for, and gives back ------------------------------------------------------------------

    [GpuFact]
    public void AnImage_StaysThroughAPauseAndASleep_AndWaitsForASleepingWorldToWake()
    {
        Run(scene =>
        {
            scene.AddQuad("Ground", Color.Lime, GroundPlace);
            Guid panel = scene.AddPanel();
            VisualEffectAsset asset = Effect(20, [Capture("ground", "Ground")], Panel(panel, "ground", PanelPlace));
            scene.World.Sleep();
            VisualEffectRuntime effect = scene.Play(asset);
            scene.Render();
            Assert.Equal(SceneCaptureState.Waiting, effect.FindCapture("ground").State);

            scene.World.Wake();
            Assert.Equal(Color.Lime, scene.At(scene.Render(), PanelPlace));
            for (int image = 0; image < 10; image++)
            {
                Assert.Equal(Color.Lime, scene.At(scene.Render(), PanelPlace));
            }

            scene.World.Sleep();
            scene.Render();
            scene.World.Wake();
            Assert.Equal(Color.Lime, scene.At(scene.Render(), PanelPlace));
            Assert.Equal(1, scene.Service.TakenCount);
        }, interpolated: false);
    }

    [GpuFact]
    public void AnEffectStoppedBeforeItsImage_CancelsIt()
    {
        Run(scene =>
        {
            scene.AddQuad("Ground", Color.Lime, GroundPlace);
            int id = scene.Director.PlayEffect(Effect(20, [Capture("ground", "Ground", startStep: 4)], Panel(scene.AddPanel(), "ground", PanelPlace, startStep: 4)));
            SceneCapture image = scene.Director.FindEffect(id).FindCapture("ground");
            scene.NextImage(steps: true);

            scene.Director.StopEffect(id);

            Assert.Equal(SceneCaptureState.Released, image.State);
            for (int index = 0; index < 6 * ImagesPerStep; index++)
            {
                scene.Image(index);
            }

            Assert.Equal((0, 0), (scene.Service.TakenCount, scene.Pool.TotalCount));
        });
    }

    [GpuTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheLastStepOfAMesh_IsDrawnWithItsImage_WhichIsThenGivenBack(bool interpolated)
    {
        Run(scene =>
        {
            const int steps = 3;
            scene.AddQuad("Ground", Color.Lime, GroundPlace);
            SceneCapture image = scene.Play(Effect(steps, [Capture("ground", "Ground")], Panel(scene.AddPanel(), "ground", PanelPlace))).FindCapture("ground");

            int shown = 0;
            for (int index = 0; index < 8 * ImagesPerStep; index++)
            {
                Color pixel = scene.At(scene.Image(index), PanelPlace);
                Assert.True(pixel == Color.Lime || pixel == Color.Black);
                shown += pixel == Color.Lime ? 1 : 0;
            }

            Assert.Equal(steps * ImagesPerStep, shown);
            Assert.Equal(SceneCaptureState.Released, image.State);
            Assert.Equal(0, scene.Pool.TotalCount - scene.Pool.FreeCount);
        }, interpolated: interpolated);
    }

    [GpuFact]
    public void APlayStoppedHalfway_AndAWorldThatIsCleared_GiveTheImagesBackAtOnce()
    {
        Run(scene =>
        {
            scene.AddQuad("Ground", Color.Lime, GroundPlace);
            VisualEffectAsset asset = Effect(20, [Capture("ground", "Ground")], Panel(scene.AddPanel(), "ground", PanelPlace));
            var cutscene = new CutsceneAsset { Name = "Play", RootAction = new PlayEffectCutsceneActionData { EffectAssetId = scene.AddAsset(asset) } };
            scene.Director.Play(cutscene);
            for (int image = 0; image < 3 * ImagesPerStep; image++)
            {
                scene.Image(image);
            }

            Assert.Equal(1, scene.Pool.TotalCount - scene.Pool.FreeCount);
            scene.Director.Stop();
            Assert.Equal(0, scene.Pool.TotalCount - scene.Pool.FreeCount);

            SceneCapture image2 = scene.Play(asset).FindCapture("ground");
            for (int image = 0; image < 3 * ImagesPerStep; image++)
            {
                scene.Image(image);
            }

            Assert.Equal(SceneCaptureState.Taken, image2.State);
            scene.World.RuntimeSystems.Clear();
            Assert.Equal(SceneCaptureState.Released, image2.State);
            Assert.Equal(0, scene.Pool.TotalCount - scene.Pool.FreeCount);
        });
    }

    [GpuFact]
    public void ABeamAndAnImage_PlayInOneEffect_WhichDrawsItsOwnSeed_AndGivesTheImageBack()
    {
        Run(scene =>
        {
            scene.AddQuad("Ground", Color.Lime, GroundPlace);
            VisualEffectAsset asset = Effect(
                4,
                [Capture("ground", "Ground")],
                new VisualEffectBeamElement
                {
                    Anchor = new EffectAnchorData { Position = new Vector3(0f, 3f, 0f) },
                    EndAnchor = new EffectAnchorData { Position = new Vector3(0f, -3f, 0f) },
                    Segments = 4,
                    Width = 1f,
                },
                Panel(scene.AddPanel(), "ground", PanelPlace));
            asset.RandomSeed = true;
            Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));
            var seeds = new HashSet<uint>();
            for (int play = 0; play < 3; play++)
            {
                VisualEffectRuntime effect = scene.Play(asset);
                seeds.Add(effect.Seed);
                SceneCapture capture = effect.FindCapture("ground");
                for (int image = 0; image < 3 * ImagesPerStep; image++)
                {
                    // The render clock shows the step before the last one: the first images are those before the play.
                    Color[] pixels = scene.Image(image);
                    if (image < ImagesPerStep)
                    {
                        continue;
                    }

                    Assert.True(scene.At(pixels, PanelPlace) == Color.Lime, $"play {play}, image {image}: the panel is {scene.At(pixels, PanelPlace)}");
                    Assert.True(scene.At(pixels, Vector3.Zero) == Color.White, $"play {play}, image {image}: the beam is {scene.At(pixels, Vector3.Zero)}");
                }

                // The beam is not in the image, which is the ground alone.
                Assert.All(scene.Scene.Read((RenderTarget2D)capture.Texture), pixel => Assert.Equal(Color.Lime, pixel));
                for (int image = 3 * ImagesPerStep; image < 7 * ImagesPerStep; image++)
                {
                    scene.Image(image);
                }

                Assert.Equal((SceneCaptureState.Released, 0), (capture.State, scene.Director.EffectCount));
                Assert.Equal(0, scene.Pool.TotalCount - scene.Pool.FreeCount);
            }

            Assert.Equal(3, seeds.Count);
        });
    }

    [GpuTheory]
    [InlineData(VisualEffectCaptureUpdate.Once)]
    [InlineData(VisualEffectCaptureUpdate.EveryFrame)]
    public void AViewThatChangesItsSize_KeepsTheImage_WhichIsGivenBackAtTheEnd(VisualEffectCaptureUpdate update)
    {
        Run(scene =>
        {
            Entity ground = scene.AddQuad("Ground", Color.Lime, Vector3.Zero);
            VisualEffectCapture data = ViewCapture("cut", "Ground", 2f);
            data.Update = update;
            VisualEffectAsset asset = Effect(8, [data], FramePanel(scene.AddPanel(), "cut"));
            ground.IsVisible = false;
            SceneCapture capture = scene.Play(asset).FindCapture("cut");
            for (int image = 0; image < 2 * ImagesPerStep; image++)
            {
                scene.Image(image);
            }

            Assert.Equal(Color.Lime, scene.At(scene.Render(), Vector3.Zero));
            Texture2D texture = capture.Texture;
            foreach ((int width, int height) in new[] { (160, 90), (40, 80) })
            {
                scene.Resize(width, height);
                Color[] pixels = scene.NextImage(steps: true);
                Assert.Equal(width * height, pixels.Length);
                Assert.Equal(Color.Lime, pixels[height / 2 * width + width / 2]);
                Assert.Equal(Color.Black, pixels[0]);
                Assert.Same(texture, capture.Texture);
                Assert.Equal(1, scene.Pool.TotalCount - scene.Pool.FreeCount);
            }

            scene.Director.Stop();
            scene.World.RuntimeSystems.Clear();
            Assert.Equal((SceneCaptureState.Released, 0), (capture.State, scene.Pool.TotalCount - scene.Pool.FreeCount));
        });
    }

    [GpuFact]
    public void AHundredPlays_ReuseTheSameTargets()
    {
        Run(scene =>
        {
            scene.AddQuad("Ground", Color.Lime, GroundPlace);
            Guid panel = scene.AddPanel();
            VisualEffectCapture transparent = Capture("cut", "Ground");
            transparent.Transparent = true;
            VisualEffectAsset asset = Effect(1, [Capture("ground", "Ground"), transparent], Panel(panel, "ground", PanelPlace), Panel(panel, "cut", PanelPlace));
            for (int play = 0; play < 100; play++)
            {
                scene.Play(asset);
                scene.Render();
                scene.Step();
                Assert.Equal(0, scene.Director.EffectCount);
                Assert.Equal(0, scene.Pool.TotalCount - scene.Pool.FreeCount);
            }

            Assert.Equal(200, scene.Service.TakenCount);

            // The opaque image and the two working targets of the transparent one share a size; the transparent one has no depth.
            Assert.InRange(scene.Pool.TotalCount, 1, 4);
        }, interpolated: false);
    }

    [GpuFact]
    public void AnEffectThatShowsItsImage_AllocatesNothingMoreAtEachStepAndRender()
    {
        Run(scene =>
        {
            scene.AddQuad("Ground", Color.Lime, GroundPlace);
            VisualEffectCapture capture = Capture("ground", "Ground");
            capture.Update = VisualEffectCaptureUpdate.EveryFrame;
            VisualEffectRuntime effect = scene.Play(Effect(200, [capture], Panel(scene.AddPanel(), "ground", PanelPlace)));
            for (int image = 0; image < 20 * ImagesPerStep; image++)
            {
                scene.Image(image);
            }

            Assert.Equal(SceneCaptureState.Taken, effect.FindCapture("ground").State);
            long before = AllocationWindow.Start();
            for (int step = 0; step < 10; step++)
            {
                scene.Clock.Advance(1d / Rate);
                scene.Step();
            }

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        });
    }

    // ---- Seen smaller than it was taken -------------------------------------------------------------------------

    [GpuTheory]
    [InlineData(false, ColorPipelineMode.Legacy)]
    [InlineData(true, ColorPipelineMode.Legacy)]
    [InlineData(false, ColorPipelineMode.LinearHdr)]
    [InlineData(true, ColorPipelineMode.LinearHdr)]
    public void AnImageSeenSmall_ShowsTheAverageOfItsPixels_EvenDrawnAgain(bool transparent, ColorPipelineMode mode)
    {
        Run(scene =>
        {
            // One pixel of the image on two is lime.
            var pixels = new Color[128 * 128];
            for (int index = 0; index < pixels.Length; index++)
            {
                pixels[index] = (index + index / 128) % 2 == 0 ? Color.Lime : Color.Black;
            }

            Texture2D checks = scene.Scene.Texture(Color.White, 128);
            checks.SetData(pixels);
            scene.AddQuad("Ground", new UnlitTextureMaterial { BasColor = checks, RasterizerState = RasterizerState.CullNone, SamplerState = SamplerState.PointClamp }, GroundPlace);
            VisualEffectCapture capture = Capture("ground", "Ground", pixels: 128);
            capture.Update = VisualEffectCaptureUpdate.EveryFrame;
            capture.Transparent = transparent;
            scene.Play(Effect(20, [capture], Panel(scene.AddPanel(sampler: SamplerState.LinearClamp), "ground", PanelPlace)));

            // Eight pixels of the image for one of the view. The average of linear light is brighter on the screen.
            (int low, int high) = mode == ColorPipelineMode.Legacy ? (126, 129) : (180, 215);
            Assert.All(Region(scene, scene.Render(), PanelPlace, 1.5f), color => Assert.InRange(color.G, low, high));

            Array.Fill(pixels, Color.Red);
            checks.SetData(pixels);
            Assert.All(Region(scene, scene.Render(), PanelPlace, 1.5f), color => Assert.True(color.R > 200 && color.G == 0, $"{color}"));
        }, mode, interpolated: false);
    }

    // ---- What does not start, or does not show ------------------------------------------------------------------

    [GpuFact]
    public void ARoleThatIsMissing_AndAnElementOfAnEffect_StopTheStart_WithTheNameOfTheImage()
    {
        Run(scene =>
        {
            Entity ground = scene.AddQuad("Ground", Color.Lime, GroundPlace);
            Guid panel = scene.AddPanel();
            VisualEffectAsset asset = Effect(20, [Capture("floor", "$ground")], Panel(panel, "floor", PanelPlace));

            Assert.Equal(0, scene.Director.PlayEffect(asset));
            Assert.Contains("captures.floor", scene.Director.LastEffectFailure);
            Assert.Contains("'$ground'", scene.Director.LastEffectFailure);

            scene.Play(asset, new Dictionary<string, Entity> { ["ground"] = ground });
            Entity element = Assert.Single(scene.World.Entities, entity => entity.Name.StartsWith("Effect '", StringComparison.Ordinal));
            Assert.Equal(0, scene.Director.PlayEffect(asset, roles: new Dictionary<string, Entity> { ["ground"] = element }));
            Assert.Contains("captures.floor", scene.Director.LastEffectFailure);
            Assert.Contains("element of a visual effect", scene.Director.LastEffectFailure);
            Assert.Equal(1, scene.World.Entities.Count(entity => entity.Name.StartsWith("Effect '", StringComparison.Ordinal)));
        });
    }

    [GpuFact]
    public void WhenAnImageCannotBeTaken_TheMeshIsNotDrawn_AndOneWarningSaysWhy()
    {
        Run(scene =>
        {
            Entity ground = scene.AddQuad("Ground", Color.Lime, GroundPlace);
            VisualEffectAsset asset = Effect(20, [Capture("ground", "Ground", startStep: 1)], Panel(scene.AddPanel(), "ground", PanelPlace, startStep: 1));
            List<string> messages = Messages(() =>
            {
                scene.Play(asset);
                ground.Destroy();
                scene.World.Update(0f);
                for (int image = 0; image < 5 * ImagesPerStep; image++)
                {
                    Assert.Equal(Color.Black, scene.At(scene.Image(image), PanelPlace));
                }
            });

            string message = Assert.Single(messages, text => text.Contains("ground", StringComparison.Ordinal));
            Assert.Contains("captures.ground", message);
        });
    }

    // ---- The colours --------------------------------------------------------------------------------------------

    /// <summary>The picture of an entity, shown at its place by the camera of the same axis, is the entity.</summary>
    [GpuTheory]
    [InlineData(ColorPipelineMode.Legacy, false, VisualEffectMeshSurface.Opaque)]
    [InlineData(ColorPipelineMode.Legacy, false, VisualEffectMeshSurface.Transparent)]
    [InlineData(ColorPipelineMode.Legacy, true, VisualEffectMeshSurface.Transparent)]
    [InlineData(ColorPipelineMode.LinearHdr, false, VisualEffectMeshSurface.Opaque)]
    [InlineData(ColorPipelineMode.LinearHdr, false, VisualEffectMeshSurface.Transparent)]
    [InlineData(ColorPipelineMode.LinearHdr, true, VisualEffectMeshSurface.Transparent)]
    public void AStandIn_HasTheColoursOfWhatItReplaces(ColorPipelineMode mode, bool transparent, VisualEffectMeshSurface surface)
    {
        Run(scene =>
        {
            Color[] colors = [new(200, 90, 30), new(20, 60, 240), new(128, 128, 128), new(250, 250, 5)];
            for (int index = 0; index < colors.Length; index++)
            {
                scene.AddQuad($"Tile{index}", colors[index], Place(index), side: 1f);
            }

            Color[] before = scene.Render();
            VisualEffectCapture capture = Capture("ground", "Tile0", side: 2f);
            capture.Camera.Anchor.Target = null;
            capture.Camera.Anchor.Position = new Vector3(0f, 0f, 5f);
            capture.Camera.Anchor.Offset = Vector3.Zero;
            for (int index = 1; index < colors.Length; index++)
            {
                capture.Targets.Add($"Tile{index}");
            }

            capture.Transparent = transparent;
            VisualEffectMeshElement panel = Panel(scene.AddPanel(), "ground", Vector3.Zero);
            panel.Surface = surface;
            scene.Play(Effect(20, [capture], panel));
            for (int index = 0; index < colors.Length; index++)
            {
                scene.World.Entities.Single(entity => entity.Name == $"Tile{index}").IsVisible = false;
            }

            Color[] after = scene.Render();

            for (int index = 0; index < colors.Length; index++)
            {
                Color expected = scene.At(before, Place(index));
                Color actual = scene.At(after, Place(index));
                Assert.NotEqual(Color.Black, expected);
                Assert.True(
                    Math.Abs(expected.R - actual.R) <= 1 && Math.Abs(expected.G - actual.G) <= 1 && Math.Abs(expected.B - actual.B) <= 1,
                    $"tile {index}: {actual} for {expected}");
            }

            static Vector3 Place(int index) => new(index % 2 - 0.5f, index / 2 - 0.5f, 0f);
        }, mode, interpolated: false);
    }

    private static Color[] Region(EffectCaptureScene scene, Color[] pixels, Vector3 center, float side)
    {
        var region = new List<Color>();
        for (float y = -side * 0.5f; y <= side * 0.5f; y += 0.13f)
        {
            for (float x = -side * 0.5f; x <= side * 0.5f; x += 0.13f)
            {
                region.Add(scene.At(pixels, center + new Vector3(x, y, 0f)));
            }
        }

        return [.. region];
    }
}
