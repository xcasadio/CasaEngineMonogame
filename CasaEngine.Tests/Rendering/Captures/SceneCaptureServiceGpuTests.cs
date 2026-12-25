using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering.Captures;

/// <summary>
/// When <see cref="RenderPipeline.Render"/> takes the requested images, in which colours, and what becomes of their targets
/// (ADR-0413). The pixels of an image are the business of <see cref="SceneCapturePassGpuTests"/>.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class SceneCaptureServiceGpuTests
{
    private const int Size = 32;
    private static readonly Quaternion LookDown = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathHelper.PiOver2);

    [GpuFact]
    public void AnImageIsTakenAfterTheTexturesOfTheWorld_AndBeforeItsViews()
    {
        Run(rig =>
        {
            GraphicsDevice device = rig.Scene.Device;
            using var screen = new WorldUIComponent(device, 8, 8) { UIView = FakeUI.Create(() => device.Clear(Color.Red)) };
            rig.World.RegisterWorldUI(screen);
            screen.BindToMaterial(rig.GroundMaterial);
            rig.GroundMaterial.Tint = Color.White;
            RenderView view = rig.AddView();
            SceneCapture capture = rig.Request();
            var seen = new List<SceneCaptureState>();
            rig.OnView = _ => seen.Add(capture.State);
            Assert.Null(capture.Texture);

            rig.Render(view);

            Assert.Equal([SceneCaptureState.Taken], seen);
            Assert.Equal(Color.Red, rig.Center(capture));
        });
    }

    [GpuFact]
    public void AnImageIsTakenOnce()
    {
        Run(rig =>
        {
            RenderView first = rig.AddView();
            RenderView second = rig.AddView();
            SceneCapture capture = rig.Request();
            rig.Render(first, second);
            Texture2D texture = capture.Texture;

            rig.GroundMaterial.Tint = Color.Red;
            rig.Ground.RootComponent.LocalPosition = new Vector3(100f, 0f, 0f);
            rig.Render(first, second);
            rig.Render(first, second);

            Assert.Equal(1, rig.Service.TakenCount);
            Assert.Same(texture, capture.Texture);
            Assert.Equal(Color.Lime, rig.Center(capture));
        });
    }

    [GpuFact]
    public void TheColoursFollowTheActiveViewOfTheWorld_ElseItsFirstDrawnOne()
    {
        Run(rig =>
        {
            RenderView legacy = rig.AddView(ColorPipelineMode.Legacy);
            RenderView linear = rig.AddView(ColorPipelineMode.LinearHdr);
            RenderView elsewhere = rig.AddView(ColorPipelineMode.LinearHdr, rig.Scene.Harness.NewWorld("Elsewhere"));

            linear.IsActive = true;
            Assert.True(IsLinear(legacy, linear));
            Assert.True(IsLinear(linear, legacy));

            linear.IsActive = false;
            Assert.False(IsLinear(legacy, linear));
            Assert.True(IsLinear(linear, legacy));

            // An active view of another world does not decide, nor does an active view that is not drawn.
            elsewhere.IsActive = true;
            Assert.False(IsLinear(elsewhere, legacy, linear));
            elsewhere.IsActive = false;
            linear.IsActive = true;
            linear.IsVisible = false;
            Assert.False(IsLinear(linear, legacy));
            linear.IsVisible = true;
            linear.IsActive = false;

            // The views with a render target are drawn before the ones of the back buffer.
            var backBuffer = new RenderView(rig.World, linear.Camera, new BackBufferSurface(new Rectangle(0, 0, Size, Size)))
            {
                Pipeline = linear.Pipeline,
                EnvironmentOverride = legacy.EnvironmentOverride,
            };
            Assert.True(IsLinear(backBuffer, linear));

            bool IsLinear(params RenderView[] views)
            {
                SceneCapture capture = rig.Request();
                rig.Render(views);
                Assert.Equal(SceneCaptureState.Taken, capture.State);
                SurfaceFormat expected = capture.IsLinear ? SurfaceFormat.HalfVector4 : SurfaceFormat.Color;
                Assert.Equal(expected, capture.Texture.Format);
                bool result = capture.IsLinear;
                rig.Service.Release(capture);
                return result;
            }
        });
    }

    [GpuFact]
    public void WithoutTheToneCurve_AnImageHoldsDisplayColours_LikeTheViews()
    {
        Run(rig =>
        {
            SceneCapture capture = rig.Request();
            rig.Render(rig.AddView(ColorPipelineMode.LinearHdr));

            Assert.False(capture.IsLinear);
            Assert.Equal(Color.Lime, rig.Center(capture));
        }, withTonemap: false);
    }

    [GpuFact]
    public void AnImageGivenBackBeforeItIsTaken_IsNeverTaken()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            int targets = rig.Pool.TotalCount;
            SceneCapture capture = rig.Request();

            rig.Service.Release(capture);
            rig.Render(view);

            Assert.Equal(SceneCaptureState.Released, capture.State);
            Assert.Null(capture.Texture);
            Assert.Equal(0, rig.Service.TakenCount);
            Assert.Equal(targets, rig.Pool.TotalCount);
        });
    }

    [GpuFact]
    public void AnImageWaitsUntilItsWorldIsDrawn()
    {
        Run(rig =>
        {
            RenderView elsewhere = rig.AddView(world: rig.Scene.Harness.NewWorld("Elsewhere"));
            RenderView view = rig.AddView();
            SceneCapture capture = rig.Request();

            rig.Render(elsewhere);
            view.Enabled = false;
            rig.Render(elsewhere, view);
            view.Enabled = true;
            view.IsVisible = false;
            rig.Render(elsewhere, view);
            Assert.Equal(SceneCaptureState.Waiting, capture.State);

            view.IsVisible = true;
            rig.Render(elsewhere, view);
            Assert.Equal(SceneCaptureState.Taken, capture.State);
        });
    }

    [GpuFact]
    public void AHundredImages_UseOneTarget()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            int targets = rig.Pool.TotalCount;
            for (int play = 0; play < 100; play++)
            {
                SceneCapture capture = rig.Request();
                rig.Render(view);
                Assert.NotNull(capture.Texture);
                rig.Service.Release(capture);
                rig.Service.Release(capture);
                Assert.Null(capture.Texture);
                Assert.Equal(targets + 1, rig.Pool.TotalCount);
            }

            Assert.Equal(100, rig.Service.TakenCount);
            Assert.Equal(1, rig.Pool.FreeCount);
        });
    }

    [GpuFact]
    public void ATargetGivenBack_IsFreedAfterFourRenders_AndTheCountersOfThePipelineDoNotMove()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView(ColorPipelineMode.LinearHdr);
            rig.Render(view);
            int targets = rig.Pool.TotalCount;
            SceneCapture kept = rig.Request();
            SceneCapture released = rig.Request();
            rig.Render(view);
            Assert.Equal(targets + 2, rig.Pool.TotalCount);
            rig.Service.Release(released);

            for (int render = 0; render < HdrTargetEviction.MaxIdleRenders; render++)
            {
                rig.Render(view);
            }

            Assert.Equal(targets + 2, rig.Pool.TotalCount);
            rig.Render(view);
            Assert.Equal(targets + 1, rig.Pool.TotalCount);
            Assert.Equal(1, rig.Service.TargetDisposalCount);
            Assert.NotNull(kept.Texture);
            Assert.False(kept.Texture.IsDisposed);
            Assert.Equal(0, rig.Pipeline.SceneDepthTargetDisposalCount);
            Assert.Equal(0, rig.Pipeline.HdrTargetDisposalCount);
            Assert.Equal(1, rig.Pipeline.HdrTargetCreationCount);
        });
    }

    [GpuFact]
    public void ALostImageIsTakenAgainOnce_ThenNoLongerShown()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            SceneCapture capture = rig.Request();
            rig.Render(view);
            RenderTarget2D lost = null;
            rig.Service.ContentLostProbe = target => ReferenceEquals(target, lost);
            var log = new MessageLogger();
            Logs.AddLogger(log);

            rig.GroundMaterial.Tint = Color.Red;
            lost = capture.Target;
            RenderTarget2D firstTarget = lost;
            rig.OnView = _ => lost = null;
            rig.Render(view);
            Assert.Equal(SceneCaptureState.Taken, capture.State);
            Assert.Equal(2, rig.Service.TakenCount);
            Assert.Equal(Color.Red, rig.Center(capture));

            lost = capture.Target;
            rig.OnView = null;
            rig.Render(view);
            rig.Render(view);
            Assert.Equal(SceneCaptureState.Lost, capture.State);
            Assert.Null(capture.Texture);
            Assert.Equal(2, rig.Service.TakenCount);
            Assert.False(firstTarget.IsDisposed);
            log.Active = false;
            Assert.Single(log.Warnings, message => message.StartsWith("[SceneCapture]", StringComparison.Ordinal));

            rig.Service.Release(capture);
            Assert.Equal(SceneCaptureState.Released, capture.State);
        });
    }

    [GpuFact]
    public void AnImageOfTheViewCamera_IsSeenFromTheViewThatDecides_AndKeepsItsEyeWhenItIsTakenAgain()
    {
        Run(rig =>
        {
            RenderView first = rig.AddView();
            RenderView active = rig.AddView();
            active.IsActive = true;
            active.Camera.SetPositionAndTarget(new Vector3(3f, 9f, 4f), Vector3.Zero);
            Matrix view = active.Camera.ViewMatrix;
            SceneCapture capture = rig.RequestOfView(Vector3.Zero);
            Assert.Null(capture.Shot);

            rig.Render(first, active);

            Assert.Equal(Color.Lime, rig.Center(capture));
            SceneCaptureShot shot = capture.Shot!.Value;
            Assert.Equal(view, shot.View);
            Assert.Equal(new Vector3(3f, 9f, 4f), shot.Eye);

            // The panels that show the image stay where it was first taken.
            active.Camera.SetPositionAndTarget(new Vector3(0f, 9f, 0.1f), Vector3.Zero);
            RenderTarget2D lost = capture.Target;
            rig.Service.ContentLostProbe = target => ReferenceEquals(target, lost);
            rig.OnView = _ => lost = null;
            rig.Render(first, active);
            Assert.Equal(2, rig.Service.TakenCount);
            Assert.Equal(shot, capture.Shot);
        });
    }

    [GpuFact]
    public void AnImageOfAShakenView_IsSeenFromTheShakenEye_WithTheLightsOfTheStillOne()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            CameraComponent camera = view.Camera;
            camera.SetPositionAndTarget(new Vector3(0f, 9f, 4f), Vector3.Zero);
            Matrix still = camera.ViewMatrix;
            camera.AddOffset(new CameraOffsetLayer { Offset = new CameraShakeOffset(new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0f, 20f)) });
            Matrix shaken = camera.ViewMatrix;
            Assert.NotEqual(still, shaken);
            SceneCapture capture = rig.RequestOfView(Vector3.Zero);

            rig.Render(view);

            Assert.Equal(Color.Lime, rig.Center(capture));
            SceneCaptureShot shot = capture.Shot!.Value;
            Assert.Equal(shaken, shot.View);
            Assert.True(Vector3.Distance(Matrix.Invert(shaken).Translation, shot.Eye) < 1e-4f, $"eye {shot.Eye}");
            Assert.Equal(new Vector3(0f, 9f, 4f), shot.LightEye);
        });
    }

    [GpuFact]
    public void AnImageWaitsUntilItsRequesterWantsIt()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            bool due = false;
            int asked = 0;
            SceneCapture capture = rig.RequestOfView(Vector3.Zero, () =>
            {
                asked++;
                return due;
            });
            var seen = new List<SceneCaptureState>();
            rig.OnView = _ => seen.Add(capture.State);

            rig.Render(view);
            view.Camera.SetPositionAndTarget(new Vector3(0f, 9f, 3f), Vector3.Zero);
            due = true;
            rig.Render(view);
            rig.Render(view);

            Assert.Equal([SceneCaptureState.Waiting, SceneCaptureState.Taken, SceneCaptureState.Taken], seen);
            Assert.Equal(2, asked);
            Assert.Equal(new Vector3(0f, 9f, 3f), capture.Shot!.Value.Eye);
        });
    }

    [GpuFact]
    public void AnImageOfTheViewCamera_WaitsForAViewOnDemand_EvenWhenAnotherViewIsDrawn()
    {
        Run(rig =>
        {
            RenderView other = rig.AddView();
            RenderView active = rig.AddView();
            active.IsActive = true;
            active.UpdateMode = ViewUpdateMode.OnDemand;
            active.IsDirty = false;
            SceneCapture capture = rig.RequestOfView(Vector3.Zero);
            SceneCapture declared = rig.Request();

            rig.Render(other, active);
            Assert.Equal(SceneCaptureState.Waiting, capture.State);
            Assert.Equal(SceneCaptureState.Taken, declared.State);

            active.IsDirty = true;
            rig.Render(other, active);
            Assert.Equal(SceneCaptureState.Taken, capture.State);
            Assert.False(active.IsDirty);
        });
    }

    [GpuFact]
    public void AThrottledView_KeepsItsPace_AndItsImageIsTakenWhenItIsDrawn()
    {
        Run(rig =>
        {
            Assert.Equal([3, 6, 9], Draws(captured: false));
            Assert.Equal([3, 6, 9], Draws(captured: true));

            List<int> Draws(bool captured)
            {
                RenderView view = rig.AddView();
                view.UpdateMode = ViewUpdateMode.Throttled;
                view.TargetFrameRate = 10f;
                SceneCapture capture = captured ? rig.RequestOfView(Vector3.Zero) : null;
                var drawn = new List<int>();
                int render = 0;
                rig.OnView = _ => drawn.Add(render);
                for (render = 1; render <= 10; render++)
                {
                    rig.Pipeline.Render([view], 0.04f);
                    if (captured)
                    {
                        Assert.Equal(render >= 3 ? SceneCaptureState.Taken : SceneCaptureState.Waiting, capture.State);
                    }
                }

                return drawn;
            }
        });
    }

    [GpuFact]
    public void RenderTargetViewsAreDrawnBeforeTheOnesOfTheBackBuffer()
    {
        Run(rig =>
        {
            RenderView first = rig.AddView();
            RenderView second = rig.AddView();
            RenderView hidden = rig.AddView();
            hidden.IsVisible = false;
            var backBuffer = new RenderView(rig.World, first.Camera, new BackBufferSurface(new Rectangle(0, 0, Size, Size)))
            {
                Pipeline = first.Pipeline,
                EnvironmentOverride = first.EnvironmentOverride,
            };
            var drawn = new List<RenderView>();
            rig.OnView = drawn.Add;

            rig.Render(backBuffer, first, hidden, second);

            Assert.Equal([first, second, backBuffer], drawn);
        });
    }

    [GpuFact]
    public void AnAnchorBehindTheEye_GivesNoImage_AndOneWarning()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            SceneCapture capture = rig.RequestOfView(new Vector3(0f, 0f, 20f));
            int targets = rig.Pool.TotalCount;
            var drawn = new List<RenderView>();
            rig.OnView = drawn.Add;
            var log = new MessageLogger();
            Logs.AddLogger(log);

            rig.Render(view);
            rig.Render(view);
            log.Active = false;

            Assert.Equal(SceneCaptureState.Failed, capture.State);
            Assert.Null(capture.Texture);
            Assert.Equal(targets, rig.Pool.TotalCount);
            Assert.Equal([view, view], drawn);
            string warning = Assert.Single(log.Warnings, message => message.StartsWith("[SceneCapture]", StringComparison.Ordinal));
            Assert.Contains("'Panels'", warning, StringComparison.Ordinal);
        });
    }

    [GpuFact]
    public void ATransparentImage_GivesItsWorkingTargetsBack_EvenWhenItFails()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView(ColorPipelineMode.LinearHdr);
            rig.Render(view);
            int targets = rig.Pool.TotalCount;
            int free = rig.Pool.FreeCount;
            SceneCapture capture = rig.RequestTransparent(rig.Ground);
            rig.Render(view);

            Assert.True(capture.IsLinear);
            Assert.Equal(SurfaceFormat.HalfVector4, capture.Texture.Format);
            Assert.Equal(DepthFormat.None, capture.Target.DepthStencilFormat);
            Assert.Equal(targets + 3, rig.Pool.TotalCount);
            Assert.Equal(free + 2, rig.Pool.FreeCount);

            var entity = new Entity { Name = "Broken", RootComponent = new BrokenComponent() };
            rig.Scene.Harness.AddToWorld(entity);
            SceneCapture failing = rig.RequestTransparent(rig.Ground, entity);
            rig.Render(view);
            Assert.Equal(SceneCaptureState.Failed, failing.State);
            Assert.Equal(targets + 4, rig.Pool.TotalCount);
            Assert.Equal(free + 3, rig.Pool.FreeCount);

            for (int render = 0; render <= HdrTargetEviction.MaxIdleRenders; render++)
            {
                rig.Render(view);
            }

            Assert.Equal(targets + 1, rig.Pool.TotalCount);
            Assert.Equal(3, rig.Service.TargetDisposalCount);
            Assert.NotNull(capture.Texture);
        });
    }

    [GpuFact]
    public void ATransparentImage_DoesNotSeeTheDepthOfThePreviousOne()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            var material = new UnlitTextureMaterial { Tint = Color.Red, RasterizerState = RasterizerState.CullNone };
            var roof = new Entity { Name = "Roof", RootComponent = new StaticModelSubMeshComponent { ModelMesh = rig.Scene.Quad(20f, material) } };
            roof.RootComponent.LocalPosition = new Vector3(0f, 5f, 0f);
            roof.RootComponent.LocalOrientation = LookDown;
            rig.Scene.Harness.AddToWorld(roof);

            SceneCapture above = rig.RequestTransparent(roof);
            SceneCapture below = rig.RequestTransparent(rig.Ground);
            rig.Render(view);

            Assert.Equal(Color.Red, rig.Center(above));
            Assert.Equal(Color.Lime, rig.Center(below));
        });
    }

    [GpuFact]
    public void AnImageThatFails_IsGivenUpWithOneError_AndTheOthersAndTheViewsAreDrawn()
    {
        Run(rig =>
        {
            RenderView first = rig.AddView();
            RenderView second = rig.AddView();
            var broken = new BrokenComponent();
            var entity = new Entity { Name = "Broken", RootComponent = broken };
            rig.Scene.Harness.AddToWorld(entity);
            SceneCapture before = rig.Request();
            SceneCapture failing = rig.RequestNamed("Raised ground", entity, rig.Ground);
            SceneCapture after = rig.Request();
            int targets = rig.Pool.TotalCount;
            var drawn = new List<RenderView>();
            rig.OnView = drawn.Add;
            var log = new MessageLogger();
            Logs.AddLogger(log);

            rig.Render(first, second);

            // The third image took the target the failed one gave back.
            Assert.Equal(targets + 2, rig.Pool.TotalCount);
            Assert.Equal(0, rig.Pool.FreeCount);
            broken.Fails = false;
            rig.Render(first, second);
            log.Active = false;

            Assert.Equal([first, second, first, second], drawn);
            Assert.Equal(SceneCaptureState.Failed, failing.State);
            Assert.Null(failing.Texture);
            Assert.Equal(1, broken.Draws);
            Assert.Equal(Color.Lime, rig.Center(before));
            Assert.Equal(Color.Lime, rig.Center(after));
            Assert.Equal(2, rig.Service.TakenCount);
            string error = Assert.Single(log.Errors, message => message.StartsWith("[SceneCapture]", StringComparison.Ordinal));
            Assert.Contains("'Raised ground'", error, StringComparison.Ordinal);
            Assert.Contains("Broken component", error, StringComparison.Ordinal);

            rig.Service.Release(failing);
            Assert.Equal(SceneCaptureState.Released, failing.State);
        });
    }

    [GpuFact]
    public void ARequesterThatFails_GivesUpItsImageAlone_WithOneError()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            int asked = 0;
            SceneCapture failing = rig.RequestOfView(Vector3.Zero, () =>
            {
                asked++;
                throw new InvalidOperationException("Broken requester");
            });
            SceneCapture after = rig.Request();
            var drawn = new List<RenderView>();
            rig.OnView = drawn.Add;
            var log = new MessageLogger();
            Logs.AddLogger(log);

            rig.Render(view);
            rig.Render(view);
            log.Active = false;

            Assert.Equal([view, view], drawn);
            Assert.Equal(1, asked);
            Assert.Equal(SceneCaptureState.Failed, failing.State);
            Assert.Equal(Color.Lime, rig.Center(after));
            string error = Assert.Single(log.Errors, message => message.StartsWith("[SceneCapture]", StringComparison.Ordinal));
            Assert.Contains("'Panels'", error, StringComparison.Ordinal);
            Assert.Contains("Broken requester", error, StringComparison.Ordinal);
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnImageGivenBackWhileItIsServed_KeepsNoTarget_AndTheNextOneIsTakenInTheSameRender(bool whileDrawn)
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            SceneCapture released = null;
            void GiveBack() => rig.Service.Release(released);
            if (whileDrawn)
            {
                var entity = new Entity { Name = "Releasing", RootComponent = new BrokenComponent { Fails = false, OnDraw = GiveBack } };
                rig.Scene.Harness.AddToWorld(entity);
                released = rig.RequestNamed("Released", entity);
            }
            else
            {
                released = rig.RequestOfView(Vector3.Zero, () =>
                {
                    GiveBack();
                    return true;
                });
            }

            SceneCapture next = rig.Request();
            rig.Render(view);

            Assert.Equal(SceneCaptureState.Released, released.State);
            Assert.Null(released.Texture);
            Assert.Null(released.Target);
            Assert.Equal(SceneCaptureState.Taken, next.State);
            Assert.Equal(1, rig.Service.TakenCount);
            Assert.Equal(whileDrawn ? 1 : 0, rig.Pool.FreeCount);
            for (int render = 0; render < 8; render++)
            {
                rig.Render(view);
            }

            Assert.Equal(0, rig.Pool.FreeCount);
            Assert.Equal(Color.Lime, rig.Center(next));
        });
    }

    [GpuFact]
    public void AnImageWhoseEntitiesAreGone_IsNotTaken_WithOneWarning_AndTheOthersStillShow()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            var gone = new Entity { Name = "Gone", RootComponent = new BrokenComponent { Fails = false } };
            rig.Scene.Harness.AddToWorld(gone);
            SceneCapture alone = rig.RequestNamed("Alone", gone);
            SceneCapture withGround = rig.RequestNamed("With the ground", gone, rig.Ground);
            gone.Destroy();
            var log = new MessageLogger();
            Logs.AddLogger(log);

            rig.Render(view);
            rig.Render(view);
            log.Active = false;

            Assert.Equal(SceneCaptureState.Failed, alone.State);
            Assert.Equal(Color.Lime, rig.Center(withGround));
            Assert.Contains("'Alone'", Assert.Single(log.Warnings, message => message.StartsWith("[SceneCapture]", StringComparison.Ordinal)), StringComparison.Ordinal);
        });
    }

    [GpuFact]
    public void AWorldThatSleeps_KeepsItsImages_AndTakesNoneBeforeItWakes()
    {
        Run(rig =>
        {
            // An entity the world itself holds, unlike the ground of the rig: asleep, it is not active, so an image of it would be empty.
            RenderView view = rig.AddView();
            var ground = new Entity { Name = "Held", RootComponent = new StaticModelSubMeshComponent { ModelMesh = rig.Scene.Quad(16f, rig.GroundMaterial) } };
            ground.RootComponent.LocalOrientation = LookDown;
            rig.World.AddRuntimeEntityImmediate(ground);
            SceneCapture taken = rig.Request(ground);
            rig.Render(view);
            rig.World.Sleep();
            Assert.False(ground.IsActiveInWorld);
            SceneCapture waiting = rig.Request(ground);

            rig.Render(view);
            rig.Render(view);

            Assert.Equal(SceneCaptureState.Waiting, waiting.State);
            Assert.Equal(Color.Lime, rig.Center(taken));
            Assert.Equal(1, rig.Service.TakenCount);

            rig.World.Wake();
            rig.Render(view);
            Assert.Equal(Color.Lime, rig.Center(waiting));
            Assert.Equal(2, rig.Service.TakenCount);
        });
    }

    [GpuFact]
    public void ThePipelineGivesTheImagesBack_WhenItIsDisposed()
    {
        Run(rig =>
        {
            SceneCapture taken = rig.Request();
            rig.Render(rig.AddView());
            SceneCapture waiting = rig.Request();

            rig.Pipeline.Dispose();

            Assert.Equal(SceneCaptureState.Released, taken.State);
            Assert.Equal(SceneCaptureState.Released, waiting.State);
            Assert.Null(taken.Texture);
            rig.Service.Release(taken);
            Assert.Equal(1, rig.Pool.FreeCount);
        });
    }

    [GpuFact]
    public void ARenderAfterTheImage_AllocatesNoMoreThanWithoutIt()
    {
        Run(rig =>
        {
            RenderView view = rig.AddView();
            RenderView[] views = [view];
            for (int warmUp = 0; warmUp < 3; warmUp++)
            {
                rig.Pipeline.Render(views);
            }

            long without = Measure();
            SceneCapture capture = rig.Request();
            SceneCapture ofView = rig.RequestOfView(Vector3.Zero, static () => true);
            SceneCapture transparent = rig.RequestTransparent(rig.Ground);
            for (int render = 0; render < 6; render++)
            {
                rig.Pipeline.Render(views);
            }

            Assert.NotNull(capture.Texture);
            Assert.NotNull(ofView.Texture);
            Assert.NotNull(transparent.Texture);
            long with = Measure();
            rig.Service.Release(capture);
            rig.Service.Release(ofView);
            rig.Service.Release(transparent);
            rig.Pipeline.Render(views);
            long after = Measure();

            Assert.Equal(without, with);
            Assert.Equal(without, after);

            long Measure()
            {
                long before = AllocationWindow.Start();
                for (int render = 0; render < 3; render++)
                {
                    rig.Pipeline.Render(views);
                }

                return GC.GetAllocatedBytesForCurrentThread() - before;
            }
        });
    }

    private static void Run(Action<Rig> test, bool withTonemap = true) => GpuDeviceHost.Instance.Invoke(() =>
    {
        using var rig = new Rig(withTonemap);
        test(rig);
    });

    /// <summary>A pipeline over the renderers of the scene, on a private pool installed as the shared one, and a ground to capture.</summary>
    private sealed class Rig : IDisposable, IViewRenderPipeline
    {
        private readonly RenderTargetPool _previousShared = RenderTargetPool.Shared;
        private readonly SpriteBatch _spriteBatch;

        public Rig(bool withTonemap)
        {
            Scene = new CaptureTestScene();
            Pool = new RenderTargetPool(Scene.Device);
            RenderTargetPool.Shared = Pool;
            _spriteBatch = new SpriteBatch(Scene.Device);
            Pipeline = new RenderPipeline(Scene.Device, [Scene.Static, Scene.Skinned, Scene.Sprites, Scene.Particles], _spriteBatch);
            Pipeline.SetCaptureCoverageEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.CaptureCoverageContentName));
            if (withTonemap)
            {
                Pipeline.SetTonemapEffect(GpuDeviceHost.Instance.Game.Content.Load<Effect>(BuiltInShaderCatalog.TonemapContentName));
            }

            GroundMaterial = new UnlitTextureMaterial { Tint = Color.Lime, RasterizerState = RasterizerState.CullNone };
            Ground = new Entity { Name = "Ground", RootComponent = new StaticModelSubMeshComponent { ModelMesh = Scene.Quad(16f, GroundMaterial) } };
            Ground.RootComponent.LocalOrientation = LookDown;
            Scene.Harness.AddToWorld(Ground);
        }

        public CaptureTestScene Scene { get; }

        public World World => Scene.World;

        public RenderTargetPool Pool { get; }

        public RenderPipeline Pipeline { get; }

        public SceneCaptureService Service => Pipeline.SceneCaptures;

        public UnlitTextureMaterial GroundMaterial { get; }

        public Entity Ground { get; }

        /// <summary>Runs when a view is drawn. The views of this rig draw nothing else.</summary>
        public Action<RenderView> OnView { get; set; }

        public RenderView AddView(ColorPipelineMode mode = ColorPipelineMode.Legacy, World world = null)
        {
            var camera = new PerspectiveCameraComponent { NearPlane = 0.5f, FarPlane = 100f };
            camera.SetPositionAndTarget(new Vector3(0f, 0f, 10f), Vector3.Zero);
            camera.OnScreenResized(Size, Size);
            var environment = new WorldEnvironmentSettings();
            environment.ColorPipeline.Mode = mode;

            // A target of its own, so that the pool holds the targets of the pipeline and of the captures only.
            RenderTarget2D target = Scene.Own(new RenderTarget2D(Scene.Device, Size, Size, false, SurfaceFormat.Color, DepthFormat.Depth24));
            return new RenderView(world ?? World, camera, new FixedSurface(target)) { Pipeline = this, EnvironmentOverride = environment };
        }

        public SceneCapture Request(params Entity[] targets) => RequestNamed("Capture", targets);

        public SceneCapture RequestNamed(string name, params Entity[] targets)
        {
            var camera = new SceneCaptureCamera(new Vector3(0f, 10f, 0f), LookDown, Size, Size, 0.1f, 50f);
            return Service.Request(new SceneCaptureDescription(name, World, targets.Length > 0 ? targets : [Ground], in camera, Size, Size, Color.Black));
        }

        public SceneCapture RequestTransparent(params Entity[] targets)
        {
            var camera = new SceneCaptureCamera(new Vector3(0f, 10f, 0f), LookDown, Size, Size, 0.1f, 50f);
            return Service.Request(new SceneCaptureDescription("Transparent", World, targets, in camera, Size, Size, null));
        }

        public SceneCapture RequestOfView(Vector3 center, Func<bool> isDue = null)
        {
            SceneCaptureCamera camera = SceneCaptureCamera.OfView(center, 4f, 4f);
            return Service.Request(new SceneCaptureDescription("Panels", World, [Ground], in camera, Size, Size, Color.Black), isDue);
        }

        public void Render(params RenderView[] views) => Pipeline.Render(views);

        public Color Center(SceneCapture capture)
        {
            Assert.NotNull(capture.Texture);
            return Scene.Read(capture.Target)[Size / 2 * Size + Size / 2];
        }

        void IViewRenderPipeline.RenderView(
            GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame, IReadOnlyList<IViewFlushableRenderer> renderers)
            => OnView?.Invoke(view);

        public void Dispose()
        {
            Pipeline.Dispose();
            _spriteBatch.Dispose();
            RenderTargetPool.Shared = _previousShared;
            Pool.Dispose();
            Scene.Dispose();
        }
    }

    private sealed class FixedSurface(RenderTarget2D target) : IRenderSurface
    {
        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => target.Bounds;

        public RenderTarget2D RenderTarget => target;

        public void Apply(GraphicsDevice graphicsDevice) => graphicsDevice.SetRenderTarget(target);

        public void Restore(GraphicsDevice graphicsDevice) => graphicsDevice.SetRenderTarget(null);
    }

    private sealed class BrokenComponent : PrimitiveComponent
    {
        public bool Fails { get; set; } = true;

        public int Draws { get; private set; }

        public Action OnDraw { get; init; }

        public override void Draw(float elapsedTime)
        {
            Draws++;
            OnDraw?.Invoke();
            if (Fails)
            {
                throw new InvalidOperationException("Broken component");
            }
        }

        public override BrokenComponent Clone() => throw new NotSupportedException();
    }

    // Loggers cannot be removed one by one: this one stops listening at the end of its test.
    private sealed class MessageLogger : ILogger
    {
        public bool Active { get; set; } = true;

        public List<string> Warnings { get; } = new();

        public List<string> Errors { get; } = new();

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg)
        {
            if (Active)
            {
                Warnings.Add(msg);
            }
        }

        public void WriteError(string msg)
        {
            if (Active)
            {
                Errors.Add(msg);
            }
        }
    }

    /// <summary>An interface runtime that only draws.</summary>
    public class FakeUI : DispatchProxy
    {
        private Action _draw;

        public static IUIViewRuntime Create(Action draw)
        {
            IUIViewRuntime runtime = Create<IUIViewRuntime, FakeUI>();
            ((FakeUI)(object)runtime)._draw = draw;
            return runtime;
        }

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            if (targetMethod?.Name == nameof(IUIViewRuntime.Draw))
            {
                _draw();
            }

            return null;
        }
    }
}
