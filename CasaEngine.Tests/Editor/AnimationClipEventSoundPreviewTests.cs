#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline.Playback;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Audio;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The event sounds of the clip preview, off when the document opens (ADR-0557).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimationClipEventSoundPreviewTests : IDisposable
{
    private const float EventVolume = 0.5f;

    private readonly FakeAudioBackend _backend = new();
    private readonly FakeAudioClipProvider _clips = new();
    private readonly AudioService _service;
    private readonly FakeAudioClip _stepClip = new("step");
    private readonly FakeAudioClip _hitClip = new("hit");
    private readonly Dictionary<Guid, SoundAsset> _sounds = new();
    private readonly List<Hold> _holds = new();
    private readonly Guid _step;
    private readonly Guid _hit;

    public AnimationClipEventSoundPreviewTests()
    {
        _service = new AudioService(_backend) { ClipProvider = _clips };
        _step = AddSound(_stepClip);
        _hit = AddSound(_hitClip);
    }

    public void Dispose() => _service.Dispose();

    [Fact]
    public void TheSoundIsOffAtOpeningAndTheButtonSaysItsState()
    {
        var (document, timeline) = Open();

        Cross(document, 0.2f, 0.4f);
        Assert.Equal(0, _backend.PlayCount);
        Assert.Equal(CutsceneAssetInspectorPanel.SoundOffToolTip, timeline.SoundButton.ToolTipText);

        document.SetSoundOn(true);
        timeline.Update();

        Assert.Equal(CutsceneAssetInspectorPanel.SoundOnToolTip, timeline.SoundButton.ToolTipText);
        Assert.Equal(2, _holds.Count);
    }

    [Fact]
    public void TheCrossedEventIsHeardAtItsVolumeAndAtEachLoopTurn()
    {
        var (document, _) = Open();
        document.SetSoundOn(true);

        Cross(document, 0.2f, 0.4f);
        Assert.Same(_stepClip, _backend.GetClip(Voice()));
        Assert.Equal(_sounds[_step].Volume * EventVolume, _backend.GetParameters(Voice()).Volume, 3);

        Cross(document, 1.9f, 0.4f);
        Assert.Equal(2, _backend.PlayCount);
    }

    [Fact]
    public void TheLastEventWithASoundOfAStepIsHeard()
    {
        var (document, _) = Open();
        document.SetSoundOn(true);

        Cross(document, 0.1f, 1.5f);

        Assert.Equal(1, _backend.PlayCount);
        Assert.Same(_hitClip, _backend.GetClip(Voice()));
    }

    [Fact]
    public void NothingSoundsWhilePausedDraggingOrInAnotherTab()
    {
        var (document, _) = Open();
        document.SetSoundOn(true);

        ((ITimelineTransport)document).SeekTo(0.1);
        Cross(document, 0.2f, 0.4f);
        ((ITimelineTransport)document).TogglePlayPause();
        document.IsEventDragged = true;
        Cross(document, 0.2f, 0.4f);
        document.IsEventDragged = false;
        document.IsActiveDocument = false;
        Cross(document, 0.2f, 0.4f);

        Assert.Equal(0, _backend.PlayCount);
    }

    [Fact]
    public void PlaySoundPlaysTheSelectedEventWithTheSoundOff()
    {
        var (document, _) = Open();
        document.SelectEvents(new[] { document.EditableEvents[1].Id });

        document.PlaySelectedSound();

        Assert.Same(_hitClip, _backend.GetClip(Voice()));
    }

    [Fact]
    public void TheSoundsAreGivenBackWhenTheDocumentCloses()
    {
        var (document, _) = Open();
        document.SetSoundOn(true);

        document.Dispose();

        Assert.Equal(2, _holds.Count);
        Assert.All(_holds, hold => Assert.True(hold.IsDisposed));
    }

    [Fact]
    public void PlayingAllocatesNothing()
    {
        var (document, _) = Open();
        document.SetSoundOn(true);
        var play = (Action<float, float>)typeof(AnimationClipPreviewPanel)
            .GetMethod("PlayCrossedSound", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate(typeof(Action<float, float>), document);
        for (int turn = 0; turn < 8; turn++)
        {
            play(0.2f, 0.4f);
            play(0.4f, 0.5f);
        }

        long before = AllocationWindow.Start();
        for (int turn = 0; turn < 100; turn++)
        {
            play(0.2f, 0.4f);
            play(0.4f, 0.5f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private Guid AddSound(FakeAudioClip clip)
    {
        Guid id = Guid.NewGuid();
        _sounds[id] = new SoundAsset { AudioFileAssetId = _clips.Register(clip), Volume = 0.8f };
        return id;
    }

    // One sound at a time: the one alive voice of the first slot.
    private AudioVoiceHandle Voice()
    {
        for (int generation = 0; generation < 64; generation++)
        {
            var voice = new AudioVoiceHandle(0, generation);
            if (_backend.IsVoiceAlive(voice))
            {
                return voice;
            }
        }

        throw new InvalidOperationException("No voice plays.");
    }

    private static void Cross(AnimationClipPreviewPanel document, float previousTime, float currentTime)
    {
        var node = (AnimationClipNode)Get(document, "_selectedClipNode")!;
        node.TimeSeconds = currentTime;
        typeof(AnimationClipPreviewPanel).GetMethod("RecordCrossedEvent", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(document, new object[] { previousTime });
    }

    private (AnimationClipPreviewPanel Document, AnimationClipTimelinePanel Timeline) Open()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 320);
        desktop.Windows.Add(window);

        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var document = new AnimationClipPreviewPanel(window, null, runtime)
        {
            SoundPlayer = new EditorAudioPreviewPlayer(() => _service),
            SoundLoader = id =>
            {
                var hold = new Hold();
                _holds.Add(hold);
                return (_sounds[id], hold);
            },
        };

        var skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0) });
        var clip = new AnimationClip("Walk", skeleton, Array.Empty<JointAnimationTrack>(), 2f);
        Set(document, "_selectedClip", clip);
        Set(document, "_selectedClipNode", new AnimationClipNode(clip));
        Set(document, "_skinnedMeshComponent", new SkinnedMeshComponent());
        document.ShowClipEvents(new[]
        {
            new AnimationEventAsset(0.3f, "Step") { Sound = new AnimationEventSoundAsset(_step, EventVolume) },
            new AnimationEventAsset(1.2f, "Hit") { Sound = new AnimationEventSoundAsset(_hit, EventVolume) },
        });

        var timeline = new AnimationClipTimelinePanel(window);
        window.SetContent(timeline.CreateContent());
        timeline.SetDocument(document);
        return (document, timeline);
    }

    private static object? Get(AnimationClipPreviewPanel document, string field)
        => typeof(AnimationClipPreviewPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(document);

    private static void Set(AnimationClipPreviewPanel document, string field, object value)
        => typeof(AnimationClipPreviewPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(document, value);

    private sealed class Hold : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }
}
