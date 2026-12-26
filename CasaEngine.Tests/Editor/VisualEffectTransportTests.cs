using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Framework.Effects;
using CasaEngine.Tests.UI;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The effect preview behind the shared playback bar of its timeline (ADR-0550).</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class VisualEffectTransportTests
{
    private static readonly GameTime Frame = new(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0));

    [GpuFact]
    public void TheBarStepsSeeksCancelsAndScalesTheEffectPreview()
    {
        VisualEffectPreviewOpeningGpuTests.WithSample((viewport, sample, _) =>
        {
            var catalog = JObject.Parse(File.ReadAllText(Path.Combine(sample, "AssetInfos.json")));
            var effectEntry = Assert.Single(catalog["asset_infos"]!, entry => (string)entry["name"] == "TextureFlow");
            string effectPath = Path.Combine(sample, ((string)effectEntry["file_name"]).Replace('\\', Path.DirectorySeparatorChar));
            var effect = new VisualEffectAsset();
            effect.Load(JObject.Parse(File.ReadAllText(effectPath)));
            viewport.Playback.StepsPerSecond = 15;
            viewport.Open(effect);
            Assert.True(viewport.Playback.HasEffect, string.Join("\n", viewport.Assessment.Problems));

            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 640, 900);
            desktop.Windows.Add(window);
            using var panel = new VisualEffectAssetInspectorPanel(window, null, null);
            panel.CreateInspectorContent();
            panel.LoadAsset(effect, effectPath);
            typeof(VisualEffectAssetInspectorPanel).GetField("_viewport", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(panel, viewport);
            ITimelineTransport transport = panel;

            var timeline = new VisualEffectTimelinePanel(window);
            timeline.SetDocument(panel);
            Assert.Same(transport, timeline.Bar.Transport);
            Assert.Same(transport, timeline.Timeline.Transport);

            Assert.Null(transport.UnavailableReason);
            transport.GoToStart();
            Assert.Equal(0, viewport.Playback.StepIndex);
            Assert.Equal(TimelineTransportStatus.Paused, transport.Status);

            for (int step = 0; step < 6; step++)
            {
                transport.StepFrame(1);
            }

            Assert.Equal(6, viewport.Playback.StepIndex);
            transport.StepFrame(-1);
            Finish();
            Assert.Equal(5, viewport.Playback.StepIndex);
            Assert.Equal(TimelineTransportStatus.Paused, transport.Status);

            // The same time gives the same step whatever the speed; only the time it takes to get there changes.
            Assert.Equal(StepAfter(1f, 30), StepAfter(0.5f, 60));

            transport.GoToStart();
            transport.SeekTo(effect.DurationSeconds);
            Assert.Equal(TimelineTransportStatus.Seeking, transport.Status);
            transport.CancelSeek();
            Assert.Equal(TimelineTransportStatus.Paused, transport.Status);

            timeline.SetDocument(null);
            Assert.Null(timeline.Bar.Transport);

            void Finish()
            {
                for (int update = 0; update < 100 && transport.Status == TimelineTransportStatus.Seeking; update++)
                {
                    panel.Update(Frame);
                }
            }

            int StepAfter(float speed, int updates)
            {
                transport.GoToStart();
                transport.SetSpeed(speed);
                transport.TogglePlayPause();
                for (int update = 0; update < updates; update++)
                {
                    panel.Update(Frame);
                }

                transport.TogglePlayPause();
                return viewport.Playback.StepIndex;
            }
        });
    }
}
