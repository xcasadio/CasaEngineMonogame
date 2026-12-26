using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Tests.UI;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The cutscene preview behind the shared playback bar of its timeline (ADR-0550).</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class CutsceneTransportTests
{
    private static readonly GameTime Frame = new(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 60.0));

    [GpuFact]
    public void TheBarDrivesTheCutscenePreview()
    {
        WithDocument((window, document) =>
        {
            var timeline = new CutsceneTimelinePanel(window);
            timeline.CreateContent();
            var bar = timeline.Bar!;
            timeline.Update();
            Assert.Null(bar.Transport);

            timeline.SetEditorPanel(document);
            ITimelineTransport transport = timeline;
            Assert.Same(transport, bar.Transport);
            Assert.Same(transport, timeline.Timeline!.Transport);
            Assert.Null(transport.UnavailableReason);
            Assert.Equal(0.5, transport.DurationSeconds!.Value, 3);
            Assert.False(transport.Loop);
            Assert.Equal(1f, transport.Speed);

            // Next image before any play goes to that time, and leaves the preview paused there.
            transport.StepFrame(1);
            Run(document, 4);
            Assert.Equal(TimelineTransportStatus.Paused, transport.Status);
            Assert.Equal(transport.FrameSeconds, transport.TimeSeconds, 3);

            transport.StepFrame(1);
            Run(document, 2);
            Assert.Equal(2 * transport.FrameSeconds, transport.TimeSeconds, 3);
            transport.StepFrame(-1);
            Run(document, 4);
            Assert.Equal(transport.FrameSeconds, transport.TimeSeconds, 3);

            transport.GoToStart();
            Assert.Equal(0d, transport.TimeSeconds);
            Assert.False(document.IsPreviewPlayActive);

            transport.SetSpeed(0.5f);
            Assert.Equal(0.5f, document.PreviewSpeed);
            TimelineTransportCommands.PlayPause(transport);
            Run(document, 12);
            Assert.Equal(TimelineTransportStatus.Playing, transport.Status);
            Assert.Equal(0.1, transport.TimeSeconds, 2);
            Assert.False(document.IsDirty);

            // A paused play goes on from where it is.
            TimelineTransportCommands.PlayPause(transport);
            double paused = transport.TimeSeconds;
            TimelineTransportCommands.PlayPause(transport);
            Run(document, 2);
            Assert.True(transport.TimeSeconds > paused);

            timeline.SetEditorPanel(null);
            Assert.Null(bar.Transport);
        });
    }

    [GpuFact]
    public void ALoopingPlayStartsAgain_WithNoTimeline_AndASeekToTheEndStaysThere()
    {
        WithDocument((_, document) =>
        {
            Assert.True(document.TryStartPreviewPlay());
            Run(document, 60);
            Assert.Equal(CutscenePreviewStatus.Ended, document.PreviewStatus);

            document.SetPreviewLoop(true);
            Assert.True(document.TryStartPreviewPlay());
            Run(document, 75);
            Assert.Equal(CutscenePreviewStatus.Playing, document.PreviewStatus);
            Assert.InRange(document.Preview!.ElapsedSeconds, 0d, 0.45);

            Assert.True(document.SeekPreview(2d));
            Run(document, 20);
            Assert.Equal(CutscenePreviewStatus.Ended, document.PreviewStatus);

            // Nothing is after the end: next image replays nothing.
            double end = document.Preview!.ElapsedSeconds;
            Assert.True(document.StepPreviewForward());
            Assert.Equal(CutscenePreviewStatus.Ended, document.PreviewStatus);
            Assert.Equal(end, document.Preview!.ElapsedSeconds);

            // The play command starts an ended play from its beginning.
            Assert.True(document.TogglePreviewPlayback());
            Assert.Equal(0d, document.Preview!.ElapsedSeconds);
        });
    }

    [GpuFact]
    public void TheDocumentKeepsNoPlaybackButton()
    {
        WithDocument((_, document) =>
        {
            var row = (MGElement)typeof(CutsceneAssetInspectorPanel)
                .GetMethod("CreatePreviewWorldRow", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(document, null)!;
            Assert.DoesNotContain(row.TraverseVisualTree().OfType<MGButton>(), button => button.Content is MGTextBlock);
        });
    }

    private static void Run(CutsceneAssetInspectorPanel document, int updates)
    {
        for (int update = 0; update < updates; update++)
        {
            document.Update(Frame);
        }
    }

    private static void WithDocument(Action<MGWindow, CutsceneAssetInspectorPanel> test)
    {
        VisualEffectPreviewOpeningGpuTests.WithSample((runtime, _, _, _) =>
        {
            var directory = Directory.CreateTempSubdirectory("casaengine-cutscene-transport-");
            try
            {
                string path = Path.Combine(directory.FullName, "Short.cutscene");
                File.WriteAllText(path, new JObject
                {
                    ["id"] = Guid.NewGuid().ToString(),
                    ["name"] = "Short",
                    ["type"] = "CutsceneAsset",
                    ["version"] = CutsceneAsset.CurrentVersion,
                    ["schema_version"] = CutsceneAsset.CurrentVersion,
                    ["root_action"] = new JObject { ["type"] = "Wait", ["seconds"] = 0.5 },
                }.ToString());
                Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(path, out var session));

                var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
                var window = new MGWindow(desktop, 0, 0, 900, 400);
                desktop.Windows.Add(window);
                using var preview = new CutscenePreviewSession(runtime);
                using var document = new CutsceneAssetInspectorPanel(window);
                typeof(CutsceneAssetInspectorPanel).GetField("_preview", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(document, preview);
                document.LoadAsset(session!, path);
                preview.SetNeutralWorld();
                test(window, document);
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        });
    }
}
