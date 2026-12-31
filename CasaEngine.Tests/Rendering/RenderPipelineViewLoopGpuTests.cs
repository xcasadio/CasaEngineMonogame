using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Effects;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>A view changed while another one is drawn, by a view pipeline or a component: the render that runs takes the change into account.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class RenderPipelineViewLoopGpuTests
{
    [GpuTheory]
    [InlineData("disable", false)]
    [InlineData("hide", false)]
    [InlineData("remove", false)]
    [InlineData("invalidate", true)]
    [InlineData("nothing", false)]
    public void AViewChangedWhileAnotherIsDrawn_IsDrawnOrNot_InTheSameRender(string change, bool isDrawn)
        => EffectCaptureScene.Run(scene =>
        {
            RenderView second = scene.AddView(new PerspectiveCameraComponent { NearPlane = 0.5f, FarPlane = 100f });

            // Clean, so only an invalidation draws it; the others are about a view drawn at every render.
            bool isOnDemand = change is "invalidate" or "nothing";
            second.UpdateMode = isOnDemand ? ViewUpdateMode.OnDemand : ViewUpdateMode.RealTime;
            var views = new List<RenderView> { scene.View, second };
            var drawn = new List<RenderView>();
            scene.Pipeline.BeforeViewRender = drawn.Add;
            scene.Pipeline.Render(views);
            Assert.Equal([scene.View, second], drawn);

            drawn.Clear();
            scene.Pipeline.BeforeViewRender = view =>
            {
                drawn.Add(view);
                if (!ReferenceEquals(view, scene.View))
                {
                    return;
                }

                switch (change)
                {
                    case "disable":
                        second.Enabled = false;
                        break;
                    case "hide":
                        second.IsVisible = false;
                        break;
                    case "remove":
                        views.Remove(second);
                        break;
                    case "invalidate":
                        second.Invalidate();
                        break;
                }
            };
            scene.Pipeline.Render(views);
            Assert.Equal(isDrawn ? [scene.View, second] : [scene.View], drawn);
        });

    [GpuFact]
    public void AThrottledViewEnabledWhileAnotherIsDrawn_StartsItsClockInTheSameRender()
        => EffectCaptureScene.Run(scene =>
        {
            RenderView second = scene.AddView(new PerspectiveCameraComponent { NearPlane = 0.5f, FarPlane = 100f });
            second.UpdateMode = ViewUpdateMode.Throttled;
            second.TargetFrameRate = 10f;
            second.Enabled = false;
            var drawn = new List<int>();
            int render = 0;
            scene.Pipeline.BeforeViewRender = view =>
            {
                second.Enabled = true;
                if (ReferenceEquals(view, second))
                {
                    drawn.Add(render);
                }
            };
            for (render = 1; render <= 6; render++)
            {
                scene.Pipeline.Render([scene.View, second], 0.04f);
            }

            Assert.Equal([3, 6], drawn);
        });
}
