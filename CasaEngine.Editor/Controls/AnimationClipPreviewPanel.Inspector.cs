#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices.Animations;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The Inspector of a clip document follows the selection of its events (ADR-0557): one event shows its fields, several
/// show what can be done with them, none shows the clip, read only. Each written field is one entry of the history.
/// </summary>
internal sealed partial class AnimationClipPreviewPanel
{
    private const string SoundAssetEditorKey = "clip-event-sound";
    private const string TimeRow = "time";
    private const string NameRow = "name";
    private const string SoundRow = "sound";
    private const string VolumeRow = "volume";
    private const string BoneRow = "bone";
    private const string FollowRow = "follow";
    private const string GroupRow = "group";
    private const string SurfacesRow = "surfaces";
    private const string NeverFiredWarning = "The game never fires an event at time 0.";

    private InspectorShape? _shownShape;
    private MGButton? _backButton;
    private MGTextBlock? _fileText;
    private MGTextBlock? _surfacesError;
    private string? _unknownBone;
    private string? _unknownBoneError;
    private string? _refusedRow;
    private string? _refusal;
    private string _rootMotionText = "0.000";
    private string _lastEventText = "<none>";

    /// <summary>The "Back to the clip" button, shown while an event is selected. For tests.</summary>
    internal MGButton? BackToClipButton => _backButton;

    /// <summary>Validates a value being typed in the Inspector, before what it belongs to changes.</summary>
    internal void CommitPendingEdit() => _inspector?.CommitPendingEdit();

    private static InspectorEditorRegistry CreateInspectorRegistry()
    {
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<CutsceneChoice>(PreviewJointProperty.JointEditorKey, window => new CutsceneChoiceValueEditor(window));
        registry.Register<Guid>(SoundAssetEditorKey, window =>
        {
            var editor = new EditorAssetValueEditor(window);
            editor.Selector.Filter = info => info.FileName.EndsWith(Constants.FileNameExtensions.Sound, StringComparison.OrdinalIgnoreCase);
            return editor;
        });
        return registry;
    }

    // The rows are built again only when their set changes: an editor keeps its focus while its value changes.
    private void RefreshInspector()
    {
        RefreshBackButton();
        if (_inspector == null)
        {
            return;
        }

        int count = _selectedEventIds.Count;
        int id = count == 1 ? _selectedEventIds[0] : 0;
        AnimationEventSoundAsset? sound = count == 1 ? EventOf(id).Sound : null;
        var shape = new InspectorShape(count, id, sound != null, sound?.Surfaces.Count ?? 0, ShowsLoopPeriod);
        if (_shownShape == shape)
        {
            if (_fileText != null)
            {
                _fileText.Text = FileLine();
            }

            _inspector.RefreshValues();
            RefreshSurfacesError();
            return;
        }

        _shownShape = shape;
        _surfacesError = null;
        var builder = new InspectorBuilder();
        if (count == 0)
        {
            AddClipCategory(builder);
        }
        else if (count > 1)
        {
            AddSelectionCategory(builder, count);
        }
        else
        {
            AddEventCategory(builder, id);
            AddSoundCategory(builder, id, sound != null);
            if (sound != null)
            {
                AddSurfacesCategory(builder, id, sound.Surfaces.Count);
            }
        }

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    private void RefreshBackButton()
    {
        if (_backButton != null)
        {
            _backButton.Visibility = _selectedEventIds.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private bool ShowsLoopPeriod => _selectedClip != null && _selectedClip.LoopPeriodSeconds > _selectedClip.DurationSeconds;

    private void AddClipCategory(InspectorBuilder builder)
    {
        InspectorNodeBuilder clip = builder.Category("clip", "Clip");
        // The whole width of the Inspector: in the value column the path of a clip is cut.
        _fileText = new MGTextBlock(_window, FileLine()) { WrapText = true };
        clip.CustomRow("file", _fileText, "File", spansRow: true);
        clip.Property("skeleton", new InspectorProperty<string>(() => DescribeAsset(_animationClipAsset?.SkeletonAssetId ?? Guid.Empty)), "Skeleton");
        clip.Property("preview_model", new InspectorProperty<string>(() => _resolvedPreviewMeshAssetInfo?.Name ?? "<no compatible mesh>"), "Preview model");
        clip.Property("blend_clip", new InspectorProperty<string>(() => _blendReferenceClip?.Name ?? "<none>"), "Blend clip");
        if (ShowsLoopPeriod)
        {
            clip.Property(
                "loop_period",
                new InspectorProperty<string>(() => string.Create(CultureInfo.InvariantCulture, $"{_selectedClip?.LoopPeriodSeconds ?? 0f:0.###} s")),
                "Loop period");
        }

        clip.Property("root_motion", new InspectorProperty<string>(() => _rootMotionText), "Root Motion Δ");
        clip.Property("last_event", new InspectorProperty<string>(() => _lastEventText), "Last event");
        clip.CustomRow("hint", Hint("To add an event, double-click the Events track, right-click it, or press + Event in the playback bar."), spansRow: true);
    }

    private void AddSelectionCategory(InspectorBuilder builder, int count)
    {
        string text = string.Create(CultureInfo.InvariantCulture, $"{count} events");
        InspectorNodeBuilder selection = builder.Category("selection", "Selection");
        selection.Property("count", new InspectorProperty<string>(() => text), "Selected");
        selection.CustomRow("hint", Hint("Drag one of them to move them together. Delete removes them, Ctrl+C copies them and Ctrl+D duplicates them."), spansRow: true);
    }

    private void AddEventCategory(InspectorBuilder builder, int id)
    {
        float duration = _selectedClip?.DurationSeconds ?? _animationClipAsset?.DurationSeconds ?? 0f;
        InspectorNodeBuilder category = builder.Category("event", "Event");
        category.Property(
            "time",
            new InspectorProperty<float>(
                    () => EventOf(id).TimeSeconds,
                    value => TryEditEvent(TimeRow, "Set event time", id, item => item with { TimeSeconds = Math.Clamp(value, 0f, duration) }))
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = duration, Step = 1.0 / 60.0 })
                .WithErrorMessage(() => ErrorOf(TimeRow) ?? (EventOf(id).TimeSeconds <= 0f ? NeverFiredWarning : null)),
            "Time (s)");
        category.Property(
            "name",
            new InspectorProperty<string>(
                    () => EventOf(id).EventName,
                    value => TryEditEvent(NameRow, "Set event name", id, item => item with { EventName = value ?? string.Empty }))
                .WithErrorMessage(() => ErrorOf(NameRow)),
            "Name");
    }

    private void AddSoundCategory(InspectorBuilder builder, int id, bool hasSound)
    {
        InspectorNodeBuilder category = builder.Category("sound", "Sound");
        category.Property(
            "asset",
            new InspectorProperty<Guid>(
                    () => EventOf(id).Sound?.SoundAssetId ?? Guid.Empty,
                    value => TryEditEvent(SoundRow, "Set event sound", id, item => WithSoundAsset(item, value)))
                .WithDefaultValue(Guid.Empty)
                .WithEditorKey(SoundAssetEditorKey)
                .WithErrorMessage(() => ErrorOf(SoundRow)),
            "Sound");
        if (!hasSound)
        {
            return;
        }

        category.Property(
            "volume",
            new InspectorProperty<float>(
                    () => EventOf(id).Sound?.Volume ?? 1f,
                    value => TryEditSound(VolumeRow, "Set event volume", id, sound => sound with { Volume = value }))
                .WithDefaultValue(1f)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.05 })
                .WithErrorMessage(() => ErrorOf(VolumeRow)),
            "Volume");
        category.Property(
            "bone",
            new PreviewJointProperty(
                SkeletonJoints(),
                () => EventOf(id).Sound?.BoneName,
                value => TryEditSound(BoneRow, "Set event bone", id, sound => sound with { BoneName = value ?? string.Empty }),
                () => ErrorOf(BoneRow) ?? UnknownBoneError(id)),
            "Bone");
        category.Property(
            "follow",
            new InspectorProperty<bool>(
                    () => EventOf(id).Sound?.Follow ?? false,
                    value => TryEditSound(FollowRow, "Set event follow", id, sound => sound with { Follow = value }))
                .WithDefaultValue(false)
                .WithErrorMessage(() => ErrorOf(FollowRow)),
            "Follow");
        category.Property(
            "group",
            new InspectorProperty<string>(
                    () => EventOf(id).Sound?.Group ?? string.Empty,
                    value => TryEditSound(GroupRow, "Set event sound group", id, sound => sound with { Group = value ?? string.Empty }))
                .WithDefaultValue(string.Empty)
                .WithErrorMessage(() => ErrorOf(GroupRow)),
            "Group");
        category.CustomRow("play", CreateButton("Play sound", PlaySelectedSound), spansRow: true);
    }

    private void AddSurfacesCategory(InspectorBuilder builder, int id, int count)
    {
        InspectorNodeBuilder category = builder.Category("surfaces", "Surfaces");
        for (int index = 0; index < count; index++)
        {
            int entry = index;
            string tagRow = SurfacesRow + entry.ToString(CultureInfo.InvariantCulture) + ".tag";
            string soundRow = SurfacesRow + entry.ToString(CultureInfo.InvariantCulture) + ".sound";
            InspectorNodeBuilder surface = category.Group($"surface{entry}", $"Surface {entry + 1}");
            surface.Property(
                "tag",
                new InspectorProperty<string>(
                        () => SurfaceOf(id, entry)?.Surface ?? string.Empty,
                        value => TryEditSurface(tagRow, "Set surface tag", id, entry, item => item with { Surface = value ?? string.Empty }))
                    .WithErrorMessage(() => ErrorOf(tagRow)),
                "Surface");
            surface.Property(
                "sound",
                new InspectorProperty<Guid>(
                        () => SurfaceOf(id, entry)?.SoundAssetId ?? Guid.Empty,
                        value => TryEditSurface(soundRow, "Set surface sound", id, entry, item => item with { SoundAssetId = value }))
                    .WithEditorKey(SoundAssetEditorKey)
                    .WithErrorMessage(() => ErrorOf(soundRow)),
                "Sound");
            surface.CustomRow("remove", CreateButton("Remove", () => RemoveSurface(entry)), spansRow: true);
        }

        category.CustomRow("add", CreateButton("Add surface", AddSurface), spansRow: true);
        _surfacesError = new MGTextBlock(_window, string.Empty) { WrapText = true };
        category.CustomRow("error", _surfacesError, spansRow: true);
        RefreshSurfacesError();
    }

    /// <summary>
    /// Adds a surface to the selected event: a free tag and the sound of the event, so the clip stays one the game loads.
    /// </summary>
    internal void AddSurface()
    {
        if (_selectedEventIds.Count != 1)
        {
            return;
        }

        CommitPendingEdit();
        TryEditSound(SurfacesRow, "Add surface", _selectedEventIds[0], sound =>
        {
            var surfaces = new List<AnimationEventSurfaceSoundAsset>(sound.Surfaces);
            string tag = "surface";
            for (int suffix = 2; surfaces.Exists(item => string.Equals(item.Surface, tag, StringComparison.OrdinalIgnoreCase)); suffix++)
            {
                tag = "surface" + suffix.ToString(CultureInfo.InvariantCulture);
            }

            surfaces.Add(new AnimationEventSurfaceSoundAsset(tag, sound.SoundAssetId));
            return sound with { Surfaces = surfaces.ToArray() };
        });
    }

    internal void RemoveSurface(int index)
    {
        if (_selectedEventIds.Count != 1)
        {
            return;
        }

        CommitPendingEdit();
        TryEditSound(SurfacesRow, "Remove surface", _selectedEventIds[0], sound =>
        {
            var surfaces = new List<AnimationEventSurfaceSoundAsset>(sound.Surfaces);
            if (index < surfaces.Count)
            {
                surfaces.RemoveAt(index);
            }

            return sound with { Surfaces = surfaces.ToArray() };
        });
    }

    private bool TryEditSurface(string row, string label, int id, int index, Func<AnimationEventSurfaceSoundAsset, AnimationEventSurfaceSoundAsset> change)
        => TryEditSound(row, label, id, sound =>
        {
            var surfaces = new List<AnimationEventSurfaceSoundAsset>(sound.Surfaces);
            if (index < surfaces.Count)
            {
                surfaces[index] = change(surfaces[index]);
            }

            return sound with { Surfaces = surfaces.ToArray() };
        });

    private bool TryEditSound(string row, string label, int id, Func<AnimationEventSoundAsset, AnimationEventSoundAsset> change)
        => TryEditEvent(row, label, id, item => item.Sound == null ? item : item with { Sound = change(item.Sound) });

    // Writes one field as one entry of the history; a value the game would refuse stays out and is named under its row.
    private bool TryEditEvent(string row, string label, int id, Func<AnimationEventAsset, AnimationEventAsset> change)
    {
        AnimationEventAsset current = EventOf(id);
        AnimationEventAsset value = change(current);
        _refusedRow = null;
        if (value.Equals(current))
        {
            return true;
        }

        if (_selectedClip == null)
        {
            return false;
        }

        string? error = AnimationClipEventsWriter.Validate(
            new[] { WithoutStandingBone(current, value) }, _selectedClip.Skeleton, _animationClipAsset?.Name ?? _selectedClip.Name);
        if (error == null)
        {
            AnimationEventListEdit edit = AnimationEventListEdits.Replace(_events, id, value, _selectedClip.DurationSeconds);
            ApplyEventEdit(label, edit);
            error = edit.Message;
        }

        if (error == null)
        {
            return true;
        }

        _refusedRow = row;
        _refusal = error;
        _inspector?.RefreshValues();
        RefreshSurfacesError();
        return false;
    }

    private string? ErrorOf(string row) => _refusedRow == row ? _refusal : null;

    // The line under the Add surface button: what refused the last surface added or removed.
    private void RefreshSurfacesError()
    {
        if (_surfacesError == null)
        {
            return;
        }

        string? error = ErrorOf(SurfacesRow);
        _surfacesError.Text = FTTokenizer.EscapeMarkdown(error ?? string.Empty);
        _surfacesError.Visibility = error == null ? Visibility.Collapsed : Visibility.Visible;
    }

    private bool LacksJoint(string? boneName)
        => !string.IsNullOrEmpty(boneName) && _selectedClip != null && !_selectedClip.Skeleton.TryGetJointIndex(boneName, out _);

    // A pasted event can name a bone of another skeleton. Its other fields stay writable: the bone is said under its row, and
    // saving still refuses it.
    private AnimationEventAsset WithoutStandingBone(AnimationEventAsset current, AnimationEventAsset value)
        => value.Sound != null && LacksJoint(value.Sound.BoneName)
           && string.Equals(value.Sound.BoneName, current.Sound?.BoneName, StringComparison.Ordinal)
            ? value with { Sound = value.Sound with { BoneName = string.Empty } }
            : value;

    // Read every frame by the Bone row: the message is built when the name changes only.
    private string? UnknownBoneError(int id)
    {
        string? boneName = EventOf(id).Sound?.BoneName;
        if (!LacksJoint(boneName))
        {
            return null;
        }

        if (!string.Equals(_unknownBone, boneName, StringComparison.Ordinal))
        {
            _unknownBone = boneName;
            _unknownBoneError = $"The skeleton of this clip has no bone '{boneName}': the clip cannot be saved with it.";
        }

        return _unknownBoneError;
    }

    private static AnimationEventAsset WithSoundAsset(AnimationEventAsset item, Guid soundAssetId)
    {
        if (soundAssetId == Guid.Empty)
        {
            return item with { Sound = null };
        }

        return item with { Sound = item.Sound == null ? new AnimationEventSoundAsset(soundAssetId) : item.Sound with { SoundAssetId = soundAssetId } };
    }

    // Read every frame by the rows: no allocation.
    private AnimationEventAsset EventOf(int id)
    {
        for (int index = 0; index < _events.Count; index++)
        {
            if (_events[index].Id == id)
            {
                return _events[index].Event;
            }
        }

        return default;
    }

    private AnimationEventSurfaceSoundAsset? SurfaceOf(int id, int index)
    {
        AnimationEventSoundAsset? sound = EventOf(id).Sound;
        return sound != null && index < sound.Surfaces.Count ? sound.Surfaces[index] : null;
    }

    private IReadOnlyList<PreviewJoint> SkeletonJoints()
    {
        var joints = new List<PreviewJoint>();
        SkeletonDefinition? skeleton = _selectedClip?.Skeleton;
        for (int index = 0; index < (skeleton?.Joints.Count ?? 0); index++)
        {
            joints.Add(new PreviewJoint(skeleton!.Joints[index].Name, index, IsSkinBone: true));
        }

        return joints;
    }

    private static string DescribeAsset(Guid assetId)
    {
        if (assetId == Guid.Empty)
        {
            return "<none>";
        }

        string? name = AssetCatalog.Get(assetId)?.Name;
        return string.IsNullOrWhiteSpace(name) ? assetId.ToString("D") : name;
    }

    private string FileLine() => FTTokenizer.EscapeMarkdown($"File: {_loadedRelativePath ?? "No asset loaded."}");

    private MGTextBlock Hint(string text) => new(_window, text) { WrapText = true };

    private readonly record struct InspectorShape(int Count, int Id, bool HasSound, int Surfaces, bool ShowsLoopPeriod);
}
