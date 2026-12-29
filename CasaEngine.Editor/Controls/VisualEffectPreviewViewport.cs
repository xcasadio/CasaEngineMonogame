#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Controls;

/// <summary>What stands for the entities the images of an effect show, in its preview (ADR-0568).</summary>
internal enum VisualEffectCapturedStandIn
{
    /// <summary>The preview entity.</summary>
    Entity,

    /// <summary>The floor of the preview.</summary>
    Floor,
}

/// <summary>
/// The preview world of a visual effect (ADR-0351), for the standard viewport (ADR-0307): a world with the neutral preview
/// lighting, an optional stand-in entity that the roles and the anchors of the effect are bound to (an entity asset of the
/// project, for example the character of a <c>bound_meshes</c> element), and the <see cref="VisualEffectPreviewPlayback"/> that
/// plays the effect in it. The viewport owns the world and the stand-in, not the effect asset.
/// </summary>
internal sealed class VisualEffectPreviewViewport : IDisposable
{
    private const int OpeningBudgetSeconds = 2;

    /// <summary>How far in front of the stand-in the end stand-in is, in metres, until the user says otherwise.</summary>
    public const float DefaultEndDistance = 3f;

    private static readonly BoundingBox OriginBounds = new(new Vector3(-1f), Vector3.One);
    private readonly WorldEnvironmentSettings _environmentOverride = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor);
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly PreviewWorldDriver _previewWorldDriver;
    private readonly HashSet<Entity> _initialEntities = [];
    private readonly Dictionary<SkinnedMeshComponent, MeshAppearance> _initialAppearance = [];
    private VisualEffectPreviewPlayback? _playback;
    private double? _queuedSeekSeconds;
    private double _lastPublishedSeconds;
    private VisualEffectPreviewFloor? _floor;
    private Entity? _standIn;
    private Guid _standInAssetId = Guid.Empty;
    private Entity? _endStandIn;
    private Guid _endStandInAssetId = Guid.Empty;
    private float _endDistance = DefaultEndDistance;
    private string? _endStandInFailure;
    private string? _clipName;
    private float _clipSpeed = 1f;
    private bool _clipLoop;
    private bool _disposed;

    public VisualEffectPreviewViewport(HostedEditorGameAdapter editorRuntime)
    {
        ArgumentNullException.ThrowIfNull(editorRuntime);
        _editorRuntime = editorRuntime;

        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "VisualEffectPreviewWorld",
        });
    }

    /// <summary>The neutral lighting environment of the preview, for the standard viewport that shows the world.</summary>
    public WorldEnvironmentSettings EnvironmentOverride => _environmentOverride;

    /// <summary>The playback of the effect; created with the world.</summary>
    public VisualEffectPreviewPlayback Playback
    {
        get
        {
            GetOrCreatePreviewWorld();
            return _playback!;
        }
    }

    /// <summary>The stand-in entity the roles are bound to, or null.</summary>
    public Entity? StandIn => _standIn;

    /// <summary>
    /// True (default) shows a floor in the first render group the effect tints (ADR-0436 D8), for an effect that tints one. Takes
    /// effect at the next start.
    /// </summary>
    public bool ShowGroupFloor { get; set; } = true;

    /// <summary>What the images of the effect show in the preview (ADR-0568). Takes effect at the next start.</summary>
    public VisualEffectCapturedStandIn CapturedStandIn { get; set; }

    /// <summary>
    /// True (default) hides what the images show from the step of the first one, as the cutscene that plays the effect would. Takes effect
    /// at the next start.
    /// </summary>
    public bool HideOriginal { get; set; } = true;

    /// <summary>The floor of the tinted render group or of the images, or null when the effect has neither or when it is hidden.</summary>
    internal Entity? GroupFloor => _floor?.Entity;

    /// <summary>The entity asset the stand-in comes from, or <see cref="Guid.Empty"/>.</summary>
    public Guid StandInAssetId => _standInAssetId;

    /// <summary>
    /// The entity the roles that only an end anchor names are bound to (ADR-0411), or null when the effect has none: the entity asset of
    /// <see cref="SetEndStandIn"/>, or an empty entity without one.
    /// </summary>
    public Entity? EndStandIn => _endStandIn;

    /// <summary>True when <paramref name="target"/> is a role that only an end anchor of <paramref name="asset"/> names.</summary>
    internal static bool IsEndRole(VisualEffectAsset asset, string? target)
        => Framework.Cutscenes.CutsceneRoles.IsRoleReference(target)
            && VisualEffectAssetEditing.CollectEndRoles(asset).Contains(Framework.Cutscenes.CutsceneRoles.GetRoleName(target!));

    /// <summary>True when <paramref name="target"/> is a role of <paramref name="asset"/> that the floor stands for.</summary>
    internal bool IsFloorRole(VisualEffectAsset asset, string? target)
        => CapturedStandIn == VisualEffectCapturedStandIn.Floor && Framework.Cutscenes.CutsceneRoles.IsRoleReference(target)
            && VisualEffectAssetEditing.CollectCapturedRoles(asset).Contains(Framework.Cutscenes.CutsceneRoles.GetRoleName(target!));

    /// <summary>What the image <paramref name="capture"/> shows in the preview, for its row in the Inspector.</summary>
    public string DescribeCaptured(VisualEffectCapture capture)
    {
        if (_playback is not { HasEffect: true } playback)
        {
            return "The preview plays no effect.";
        }

        bool isFloor = CapturedStandIn == VisualEffectCapturedStandIn.Floor;
        if (!playback.ShowsCapturedTarget(capture))
        {
            return capture.Group == null
                ? "Shows no stand-in of the preview."
                : isFloor || _standIn != null
                    ? $"Nothing of the preview is in the group '{capture.Group}': the stand-in is in the first captured group."
                    : $"Nothing of the preview is in the group '{capture.Group}': choose a Preview entity, or the floor as Captured stand-in.";
        }

        string standIn = isFloor ? "the floor of the preview" : $"the preview entity '{_standIn?.Name}'";
        return playback.GetCaptureTexture(capture.Name) == null ? $"Not taken yet. Shows {standIn}." : $"Shows {standIn}.";
    }

    public VisualEffectPreviewAssessment Assessment { get; private set; } = VisualEffectPreviewAssessment.Unchecked;

    public string OpeningNote { get; private set; } = string.Empty;

    public double? SeekTargetSeconds => _queuedSeekSeconds ?? _playback?.ReplayTargetSeconds;

    public double PublishedSeconds => SeekTargetSeconds.HasValue ? _lastPublishedSeconds : _playback?.ElapsedSeconds ?? 0;

    public void InvalidateAssessment()
    {
        Assessment = VisualEffectPreviewAssessment.Unchecked;
        OpeningNote = string.Empty;
    }

    public void ClearOpeningNote() => OpeningNote = string.Empty;

    public World GetOrCreatePreviewWorld()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_previewWorldDriver.World == null)
        {
            _previewWorldDriver.Rebuild(world => PreviewWorldLightRig.AddDefaultLights(world));
            _playback = new VisualEffectPreviewPlayback(_previewWorldDriver.World!);
        }

        return _previewWorldDriver.World!;
    }

    public void SetStandIn(Guid entityAssetId)
    {
        _standInAssetId = entityAssetId;
        InvalidateAssessment();
    }

    /// <summary>
    /// Where the paths of the effect arrive in the preview (ADR-0411): an entity asset, or <see cref="Guid.Empty"/> for an empty entity,
    /// <paramref name="distance"/> metres in front of the stand-in and turned towards it. Takes effect at the next <see cref="Start"/>.
    /// </summary>
    public void SetEndStandIn(Guid entityAssetId, float distance)
    {
        _endStandInAssetId = entityAssetId;
        _endDistance = distance;
        InvalidateAssessment();
    }

    /// <summary>
    /// The clip played on the stand-in with the effect (ADR-0377): its name (null or empty for none), speed and loop, as a PlayClip
    /// action. Takes effect at the next <see cref="Start"/>; a clip the stand-in does not have degrades the preview, which plays on.
    /// </summary>
    public void SetPreviewClip(string? clipName, float speed, bool loop)
    {
        _clipName = string.IsNullOrEmpty(clipName) ? null : clipName;
        _clipSpeed = speed;
        _clipLoop = loop;
        InvalidateAssessment();
    }

    /// <summary>The preview clip, or null.</summary>
    public string? PreviewClipName => _clipName;

    /// <summary>Adds the clips of the current stand-in to <paramref name="names"/>, found the way PlayClip finds them.</summary>
    public void CollectStandInClipNames(List<string> names) => PreviewClipLookup.CollectClipNames(_standIn, names);

    /// <summary>
    /// Adds the joints a <c>bone</c> of <paramref name="target"/> can name in the preview (ADR-0381): a <c>$role</c> is the
    /// stand-in, as the preview binds every role to it (<see cref="VisualEffectPreviewPlayback"/>), then its descendant at
    /// <paramref name="childPath"/>; a named entity or no stand-in gives nothing.
    /// </summary>
    internal static void CollectJoints(Entity? standIn, string? target, string? childPath, List<PreviewJoint> joints)
    {
        if (standIn != null && !string.IsNullOrEmpty(target) && Framework.Cutscenes.CutsceneRoles.IsRoleReference(target))
        {
            PreviewJointLookup.Collect(standIn, childPath, joints);
        }
    }

    /// <summary>
    /// Finds the joint <paramref name="bone"/> of <paramref name="target"/> among those <see cref="CollectJoints"/> offers: the mesh
    /// of the stand-in, or of its descendant at <paramref name="childPath"/>, that holds it, and its index. False for a named
    /// entity, no stand-in, an empty bone or a name the skeleton lacks.
    /// </summary>
    internal static bool TryFindJoint(Entity? standIn, string? target, string? childPath, string? bone, out SkinnedMeshComponent? mesh, out int index)
    {
        if (standIn != null && !string.IsNullOrEmpty(target) && Framework.Cutscenes.CutsceneRoles.IsRoleReference(target))
        {
            return PreviewJointLookup.TryFind(standIn, childPath, bone, out mesh, out index);
        }

        mesh = null;
        index = -1;
        return false;
    }

    public BoundingBox GetFocusBounds() => TryGetEffectBounds(out var bounds) ? bounds : OriginBounds;

    public void Open(VisualEffectAsset asset)
    {
        var playback = Playback;
        playback.Pause();
        if (!Start(asset))
        {
            OpeningNote = "Showing the origin; this effect cannot play.";
            return;
        }

        int budget = OpeningBudgetSeconds * (playback.StepsPerSecond > 0 ? playback.StepsPerSecond : ParticlePreviewOpening.StepsPerSecond);
        for (int step = 0; ; step++)
        {
            if (TryGetEffectBounds(out _) || HasDrawnVeil(playback))
            {
                OpeningNote = string.Create(CultureInfo.InvariantCulture, $"First visible effect at {playback.ElapsedSeconds:0.000} s. Preview paused.");
                return;
            }

            if (step == budget || !playback.HasEffect)
            {
                OpeningNote = playback.HasEffect
                    ? $"No visible effect in the first {OpeningBudgetSeconds} s. Showing the origin; Play continues the preview."
                    : "No visible effect before the end. Showing the origin.";
                return;
            }

            playback.StepOnce();
        }
    }

    /// <summary>Checks and plays the effect; when it cannot start, the assessment describes why.</summary>
    public bool Start(VisualEffectAsset asset)
    {
        ClearOpeningNote();
        _queuedSeekSeconds = null;
        UpdateFloor(asset);
        string? standInFailure = ResetStandIn(_standInAssetId, asset);
        // The clip is checked on the stand-in before the assessment, which reports a missing clip without blocking (ADR-0377).
        string? clipProblem = standInFailure == null ? VisualEffectPreviewPlayback.CheckClip(_standIn, _clipName) : null;
        var playback = Playback;
        playback.ClipName = clipProblem == null ? _clipName : null;
        playback.ClipSpeed = _clipSpeed;
        playback.ClipLoop = _clipLoop;
        playback.HidesCapturedTarget = HideOriginal;
        bool hasDrivenClip = playback.ClipName != null && playback.StepsPerSecond > 0;
        ParticlePreviewResources.BeginPreview(_editorRuntime);
        Assessment = VisualEffectPreviewAssessment.Check(asset, Probe, _editorRuntime.AssetContentManager, standInFailure ?? _endStandInFailure, clipProblem, hasDrivenClip);
        return Assessment.PlayableAsset != null && StartPlayable(Assessment.PlayableAsset);
    }

    public void RestartAt(VisualEffectAsset asset, double seconds)
    {
        double previousSeconds = PublishedSeconds;
        if (Start(asset))
        {
            _lastPublishedSeconds = previousSeconds;
            Playback.ReplayTo(Playback.GetReplayTarget(seconds));
        }
    }

    public void RequestSeek(double seconds)
    {
        if (Assessment.PlayableAsset == null || !double.IsFinite(seconds))
        {
            return;
        }

        var playback = Playback;
        double target = playback.GetReplayTarget(seconds);
        playback.Pause();
        ClearOpeningNote();
        if (SeekTargetSeconds == target || (!SeekTargetSeconds.HasValue && playback.StepsPerSecond > 0 && playback.ElapsedSeconds == target))
        {
            return;
        }

        _lastPublishedSeconds = PublishedSeconds;
        _queuedSeekSeconds = target;
    }

    public void CancelSeek()
    {
        _queuedSeekSeconds = null;
        _playback?.CancelReplay();
    }

    private void UpdateFloor(VisualEffectAsset asset)
    {
        string group = string.Empty;
        for (int index = 0; index < asset.Elements.Count && group.Length == 0; index++)
        {
            group = asset.Elements[index] is VisualEffectGroupTintElement tint ? tint.Group : string.Empty;
        }

        // The floor that stands for what the images show is in their group; next to an entity in that group, it would be captured with it.
        string? capturedGroup = FindCapturedGroup(asset);
        bool isCaptured = CapturedStandIn == VisualEffectCapturedStandIn.Floor && asset.Captures.Count > 0;
        bool isTinted = ShowGroupFloor && !string.IsNullOrWhiteSpace(group) && (_standInAssetId == Guid.Empty || group != capturedGroup);
        if (isCaptured)
        {
            group = capturedGroup ?? group;
        }

        World world = GetOrCreatePreviewWorld();
        GraphicsDevice? device = _editorRuntime.AssetContentManager?.GraphicsDevice;
        if ((!isCaptured && !isTinted) || device == null)
        {
            _floor?.Remove();
            return;
        }

        _floor ??= new VisualEffectPreviewFloor(device);
        _floor.Show(world, group);
        _previewWorldDriver.RefreshNow();
    }

    private static string? FindCapturedGroup(VisualEffectAsset asset) => asset.Captures.Find(static capture => capture.Group != null)?.Group;

    // The preview entity takes the place of the members of the captured group.
    private void PutInCapturedGroup(Entity? standIn, VisualEffectAsset asset)
    {
        if (standIn == null || CapturedStandIn != VisualEffectCapturedStandIn.Entity || FindCapturedGroup(asset) is not { } group)
        {
            return;
        }

        if (standIn.GetComponent<RenderGroupComponent>() is { } marker)
        {
            marker.Group = group;
        }
        else
        {
            standIn.AddComponent(new RenderGroupComponent { Group = group });
        }
    }

    private string? ResetStandIn(Guid standInAssetId, VisualEffectAsset asset)
    {
        var playback = Playback;
        playback.Stop();
        RemoveStandIn();
        string? standInFailure = TrySpawnStandIn(_previewWorldDriver, standInAssetId, out _standIn);
        PutInCapturedGroup(_standIn, asset);
        playback.Target = _standIn;
        playback.CapturedTarget = CapturedStandIn == VisualEffectCapturedStandIn.Floor && asset.Captures.Count > 0 ? _floor?.Entity : null;
        _endStandIn = SpawnEndStandIn(_previewWorldDriver, asset, _standIn, out _endStandInFailure);
        playback.EndTarget = _endStandIn;
        _initialEntities.Clear();
        _initialEntities.UnionWith(_previewWorldDriver.World.Entities);
        _initialAppearance.Clear();
        return standInFailure;
    }

    // Nothing for an effect whose paths and beams end on no role of their own. An asset that cannot be loaded gives the empty entity and
    // its reason: the effect plays on.
    private Entity? SpawnEndStandIn(PreviewWorldDriver driver, VisualEffectAsset asset, Entity? standIn, out string? failure)
    {
        failure = null;
        if (VisualEffectAssetEditing.CollectEndRoles(asset).Count == 0)
        {
            return null;
        }

        failure = TrySpawnStandIn(driver, _endStandInAssetId, out Entity? end);
        if (end?.RootComponent == null)
        {
            end = new Entity { Name = "Preview end", RootComponent = new StaticModelComponent() };
            driver.World!.AddEntity(end);
        }

        PlaceInFront(end.RootComponent!, standIn?.RootComponent, _endDistance);
        driver.RefreshNow();
        return end;
    }

    // In front of the stand-in, on its heading, and turned towards it; the origin and the forward of the world without one.
    internal static void PlaceInFront(SceneComponent end, SceneComponent? standIn, float distance)
    {
        Vector3 forward = standIn == null ? Vector3.Forward : Vector3.Transform(Vector3.Forward, standIn.LocalOrientation);
        forward.Y = 0f;
        forward = forward.LengthSquared() > 1e-6f ? Vector3.Normalize(forward) : Vector3.Forward;
        end.LocalPosition = (standIn?.LocalPosition ?? Vector3.Zero) + forward * distance;
        end.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(forward.X, forward.Z));
    }

    private bool StartPlayable(VisualEffectAsset asset)
    {
        if (_standIn != null && asset.Elements.Exists(element => element is VisualEffectBoundMeshesElement))
        {
            CaptureAppearance(_standIn);
        }

        if (Playback.Start(asset))
        {
            ReportClipFailure();
            return true;
        }

        MarkPlaybackFailure(Playback.Failure);
        return false;
    }

    private bool RestartPlayable(VisualEffectAsset asset)
    {
        string? failure = ResetStandIn(_standIn == null ? Guid.Empty : _standInAssetId, asset);
        if (failure != null)
        {
            MarkPlaybackFailure(failure);
            return false;
        }

        return StartPlayable(asset);
    }

    // A veil has no place in the world: it is seen without giving the camera anything to frame (ADR-0434).
    private static bool HasDrawnVeil(VisualEffectPreviewPlayback playback)
    {
        foreach (var veil in playback.ScreenEffects.Veils)
        {
            if (veil.TryGetDrawColor(out _))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryGetEffectBounds(out BoundingBox bounds)
    {
        bool found = false;
        BoundingBox combined = default;
        if (_previewWorldDriver.World != null)
        {
            foreach (var entity in _previewWorldDriver.World.Entities)
            {
                if (!entity.IsVisibleInHierarchy || !entity.IsActiveInWorld || entity.ToBeRemoved || _initialEntities.Contains(entity)
                    || VisualEffectPreviewPlayback.IsAnchoredToCamera(entity))
                {
                    continue;
                }

                // A mesh on the frame of an image has its place once the image is taken: where the captured entity is.
                if (VisualEffectPreviewPlayback.IsOnImage(entity))
                {
                    if ((_playback?.CapturedTarget ?? _standIn) is { } captured)
                    {
                        Include(captured.GetBoundingBox());
                    }
                }
                else if (entity.RootComponent is StaticModelComponent { StaticModel: not null, EffectDraw.Opacity: > 0f } mesh
                    && mesh.LocalScale.LengthSquared() > 1e-8f)
                {
                    Include(mesh.GetBoundingBox());
                }
                else if (entity.RootComponent is ParticleSystemComponent particles
                    && ParticlePreviewOpening.TryGetVisibleBounds(particles.RuntimeInstance, out var particleBounds))
                {
                    Include(particleBounds);
                }
                else if (VisualEffectPreviewPlayback.TryGetTrailBounds(entity, out var trailBounds))
                {
                    Include(trailBounds);
                }
                else if (VisualEffectPreviewPlayback.TryGetBeamBounds(entity, out var beamBounds))
                {
                    Include(beamBounds);
                }
            }
        }

        if (_floor?.Entity is { RootComponent: { } floor } floorEntity
            && _previewWorldDriver.World!.RuntimeSystems.RenderGroups is { } groups && groups.GetTint(groups.GetGroup(floorEntity)).Amount > 0f)
        {
            Include(floor.GetBoundingBox());
        }

        if (!found)
        {
            foreach (var (mesh, appearance) in _initialAppearance)
            {
                if (mesh.Owner.IsVisibleInHierarchy && mesh.IsActiveInWorld && mesh.SkinnedMesh != null
                    && mesh.Opacity > 0f && appearance != MeshAppearance.Read(mesh))
                {
                    Include(mesh.GetBoundingBox());
                }
            }
        }

        bounds = combined;
        return found;

        void Include(BoundingBox candidate)
        {
            if (ParticlePreviewOpening.IsUsable(candidate))
            {
                combined = found ? BoundingBox.CreateMerged(combined, candidate) : candidate;
                found = true;
            }
        }
    }

    private void CaptureAppearance(Entity entity)
    {
        RecordMesh(entity.RootComponent);
        foreach (var child in entity.Children)
        {
            CaptureAppearance(child);
        }

        void RecordMesh(SceneComponent? component)
        {
            if (component == null)
            {
                return;
            }

            if (component is SkinnedMeshComponent mesh)
            {
                _initialAppearance.Add(mesh, MeshAppearance.Read(mesh));
            }

            foreach (var child in component.Children)
            {
                RecordMesh(child);
            }
        }
    }

    private readonly record struct MeshAppearance(
        bool Visible, float Opacity, Vector3 Tint, float TintAmount, RiggedMaterialBlendMode? Blend, SkinnedBlendLayering Layering)
    {
        public static MeshAppearance Read(SkinnedMeshComponent mesh) => new(
            mesh.Owner.IsVisibleInHierarchy, mesh.Opacity, mesh.BaseTintColor, mesh.BaseTintAmount, mesh.BlendModeOverride, mesh.BlendLayering);
    }

    private string? Probe(VisualEffectAsset asset)
    {
        using var driver = new PreviewWorldDriver(_editorRuntime, new PreviewWorldDriverOptions { WorldName = "VisualEffectPreviewProbe" });
        var world = driver.Rebuild(PreviewWorldLightRig.AddDefaultLights);
        string? failure = TrySpawnStandIn(driver, _standIn == null ? Guid.Empty : _standInAssetId, out var standIn);
        if (failure != null)
        {
            return failure;
        }

        Entity? floor = Playback.CapturedTarget == null ? null : _floor?.AddCopy(world);
        PutInCapturedGroup(standIn, asset);
        driver.RefreshNow();
        using var playback = new VisualEffectPreviewPlayback(world)
        {
            Target = standIn,
            CapturedTarget = floor,
            EndTarget = SpawnEndStandIn(driver, asset, standIn, out _),
            StepsPerSecond = Playback.StepsPerSecond,
        };
        return playback.Start(asset) ? null : playback.Failure;
    }

    private static string? TrySpawnStandIn(PreviewWorldDriver driver, Guid assetId, out Entity? standIn)
    {
        standIn = null;
        if (assetId == Guid.Empty)
        {
            return null;
        }

        Entity? entity = null;
        try
        {
            entity = driver.World.SpawnEntity<Entity>(assetId);
            driver.RefreshNow();
            standIn = entity;
            return null;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            if (entity?.World == driver.World)
            {
                driver.World.RemoveEntity(entity);
                driver.RefreshNow();
            }

            return $"Preview entity {assetId} cannot be loaded: {exception.Message}";
        }
    }

    /// <summary>Runs the preview by <paramref name="seconds"/> of real time.</summary>
    public void Update(float seconds)
    {
        if (_disposed || _playback == null)
        {
            return;
        }

        if (Assessment.PlayableAsset is not { } asset)
        {
            return;
        }

        if (_queuedSeekSeconds is { } targetSeconds)
        {
            _queuedSeekSeconds = null;
            bool restart = !_playback.ReplayTargetSeconds.HasValue || targetSeconds < _playback.ElapsedSeconds;
            if (restart && !RestartPlayable(asset))
            {
                return;
            }

            _playback.ReplayTo(targetSeconds);
            if (!_playback.ReplayTargetSeconds.HasValue)
            {
                return;
            }
        }
        else if (_playback.HasEnded && _playback.Loop && !_playback.IsPaused)
        {
            RestartPlayable(asset);
            return;
        }

        _playback.Update(seconds);
        if (Assessment.PlayableAsset != null && _playback.Failure.Length > 0)
        {
            MarkPlaybackFailure(_playback.Failure);
        }

        ReportClipFailure();
    }

    // A clip that fails, at the start or later, degrades the preview once; the effect plays on (ADR-0377).
    private void ReportClipFailure()
    {
        string failure = _playback?.ClipFailure ?? string.Empty;
        if (failure.Length == 0 || Assessment.PlayableAsset == null)
        {
            return;
        }

        for (int index = 0; index < Assessment.Problems.Count; index++)
        {
            if (string.Equals(Assessment.Problems[index], failure, StringComparison.Ordinal))
            {
                return;
            }
        }

        var problems = new List<string>(Assessment.Problems) { failure };
        Assessment = new(VisualEffectPreviewState.Degraded, Assessment.PlayableAsset, problems);
    }

    private void MarkPlaybackFailure(string failure)
    {
        var errors = new List<string>(Assessment.Problems) { $"Visible playback cannot start: {failure}" };
        Assessment = new(VisualEffectPreviewState.Blocked, null, errors);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        CancelSeek();
        _playback?.Dispose();
        _playback = null;
        _disposed = true;
        _floor?.Dispose();
        _floor = null;
        _previewWorldDriver.Dispose();
        _standIn = null;
        _endStandIn = null;
    }

    private void RemoveStandIn()
    {
        if (_standIn != null)
        {
            _previewWorldDriver.World?.RemoveEntity(_standIn);
        }

        if (_endStandIn != null)
        {
            _previewWorldDriver.World?.RemoveEntity(_endStandIn);
        }

        if (_standIn != null || _endStandIn != null)
        {
            _previewWorldDriver.RefreshNow();
        }

        _standIn = null;
        _endStandIn = null;
        if (_playback != null)
        {
            _playback.CapturedTarget = null;
            _playback.Target = null;
            _playback.EndTarget = null;
        }
    }
}
