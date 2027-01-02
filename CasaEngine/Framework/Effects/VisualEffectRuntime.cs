using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// A visual effect that is playing (ADR-0351): the elements of a <see cref="VisualEffectAsset"/> built in a world, each
/// living from its start to its end, its tracks applied to the entity of the element at every step or every update.
/// <para/>
/// <b>Clock.</b> On a game-driven clock (<c>stepsPerSecond</c> above zero) the effect counts whole steps: it shows step 0 when it
/// starts, and each <see cref="AdvanceStep"/> shows the next one; the time of step <c>k</c> is <c>k / stepsPerSecond</c> as a
/// double, an instant within <see cref="EffectTrack.StepSnapSeconds"/> of a step counts as that step, and an element or an
/// effect lives from its start inclusive to its end exclusive. Without a clock (<c>stepsPerSecond</c> zero) the effect follows the
/// elapsed time it is given (<see cref="Advance"/>).
/// <para/>
/// <b>Allocation.</b> Everything is built when the effect starts (the entities, the particle instances, the tracks); advancing the
/// effect allocates nothing.
/// <para/>
/// <b>Render clock (ADR-0378).</b> On a game-driven clock, a mesh, particles, trail or beam element whose anchor is drawn on a render
/// interpolation clock is drawn at the render time of that clock: its root is interpolated with the bodies of the clock, its
/// visibility and its draw values are drawn by step, and its entity lives one more commit after the end of its logic, so that
/// its last step is drawn. Its logic does not change. The tint of a render group (ADR-0436), which has no anchor, is drawn on
/// the clock of the director.
/// </summary>
public sealed partial class VisualEffectRuntime
{
    private const double InstantSnapSeconds = EffectTrack.StepSnapSeconds;

    private readonly World _world;
    private readonly VisualEffectAsset _asset;
    private readonly int _stepsPerSecond;
    private readonly string _label;
    private readonly uint _seed;
    private readonly Dictionary<string, float> _parameters = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Entity> _roles = new(StringComparer.Ordinal);
    private readonly List<ElementState> _elements = new();
    private readonly RenderInterpolationClock _directorClock;
    private readonly ScreenEffectService _screenEffects;
    private readonly List<EffectElementRenderState> _pendingReleases;
    private readonly int _totalSteps;
    private readonly BoneWalkState[] _walks;
    private int _step;
    private double _time;
    private float _delta;
    private bool _ended;

    private VisualEffectRuntime(
        World world,
        VisualEffectAsset asset,
        int stepsPerSecond,
        int playToken,
        string label,
        uint seed,
        RenderInterpolationClock directorClock,
        List<EffectElementRenderState> pendingReleases,
        ScreenEffectService screenEffects)
    {
        _world = world;
        _screenEffects = screenEffects;
        _directorClock = directorClock;
        _pendingReleases = pendingReleases;
        _asset = asset;
        _stepsPerSecond = stepsPerSecond;
        PlayToken = playToken;
        _label = label;
        _seed = seed;
        _walks = new BoneWalkState[asset.BoneWalks.Count];
        if (stepsPerSecond > 0)
        {
            // The steps k that live: k / c < duration, an instant within the snap of a step being that step.
            _totalSteps = (int)Math.Max(1.0, Math.Ceiling(asset.DurationSeconds * stepsPerSecond - InstantSnapSeconds * stepsPerSecond));
        }
    }

    /// <summary>The identifier the director gave this effect, positive; 0 for an effect that no director holds.</summary>
    public int Id { get; internal set; }

    /// <summary>The asset this effect plays.</summary>
    public VisualEffectAsset Asset => _asset;

    /// <summary>True once the effect ended, by reaching its duration or by <see cref="Stop"/>: its elements are gone.</summary>
    public bool IsEnded => _ended;

    /// <summary>The steps per second of the game-driven clock the effect counts, or 0 when it follows elapsed time.</summary>
    public int StepsPerSecond => _stepsPerSecond;

    /// <summary>The step the effect shows, from 0 (a game-driven clock only).</summary>
    public int StepIndex => _step;

    /// <summary>The number of steps an effect on a game-driven clock shows before it ends (0 without a clock).</summary>
    public int TotalSteps => _totalSteps;

    /// <summary>
    /// The seed of the random stream of the bone walk at <paramref name="walkIndex"/> in <see cref="VisualEffectAsset.BoneWalks"/>
    /// (ADR-0385): the seed of the play mixed with the index of the walk, so that the streams of the particles (seed of the play
    /// plus element index) do not change.
    /// </summary>
    public static uint GetBoneWalkSeed(uint seed, int walkIndex) => unchecked(seed ^ ((uint)(walkIndex + 1) * 0x9E3779B9u));

    /// <summary>
    /// The joint the anchor of the element at <paramref name="elementIndex"/> drew from its bone walk (ADR-0385), with its rank in
    /// the candidates of the walk. False when the element names no walk or has not drawn yet.
    /// </summary>
    public bool TryGetDrawnBone(int elementIndex, out string jointName, out int rank)
    {
        jointName = null;
        rank = -1;
        if ((uint)elementIndex >= (uint)_elements.Count || _elements[elementIndex].Anchor is not { BoneDrawn: true } anchor)
        {
            return false;
        }

        jointName = anchor.Sources[0].Skeleton.GetJoint(anchor.Sources[0].Joint).Name;
        rank = anchor.DrawnRank;
        return true;
    }

    /// <summary>
    /// The place of the path of the element at <paramref name="elementIndex"/> at a progress (ADR-0411), between its anchors as they were
    /// last read: the line and the arc, without the wave, which is a motion and not a place. False when the element has no
    /// path or is not on it yet. Allocates nothing.
    /// </summary>
    public bool TryGetPathPoint(int elementIndex, float progress, out Vector3 point)
    {
        if ((uint)elementIndex >= (uint)_elements.Count || _elements[elementIndex] is not { Path: { Placed: true } way } state)
        {
            point = default;
            return false;
        }

        point = EffectPath.Position(state.Anchor.Last.Position, way.End.Last.Position, progress, way.Frame, way.Arc, Vector2.Zero);
        return true;
    }

    /// <summary>The time the effect shows, in seconds: <c>step / stepsPerSecond</c> on a game-driven clock.</summary>
    public double ElapsedSeconds => _stepsPerSecond > 0 ? _step / (double)_stepsPerSecond : _time;

    /// <summary>The seed of the random draws of this play: the play parameter <c>seed</c>, else the one drawn for an asset that asks for a new one, else the seed of the asset.</summary>
    public uint Seed => _seed;

    /// <summary>The value a play parameter has for this play (the supplied one, else the default of the asset), false for an undeclared name.</summary>
    public bool TryGetParameter(string name, out float value) => _parameters.TryGetValue(name, out value);

    /// <summary>The play of a cutscene that started this effect, or 0 for an effect the game started and no play owns.</summary>
    internal int PlayToken { get; }

    /// <summary>The number of elements drawn at the render time of a clock (ADR-0378).</summary>
    internal int RenderClockElementCount { get; private set; }

    /// <summary>True for an effect that started during the coroutines of the step the director is running: its first advance is the next step (P5).</summary>
    internal bool SkipNextAdvance { get; set; }

    /// <summary>The hold the effect keeps on its asset while it plays (ADR-0037), given back when it ends. Null when the caller owns the asset.</summary>
    internal AssetHandle<VisualEffectAsset> AssetHandle { get; set; }

    /// <summary>
    /// True when the next <see cref="AdvanceStep"/> ends the effect: what a <c>wait</c> of the action <c>PlayEffect</c> waits for
    /// on a game-driven clock, so that it ends on the step a <c>Wait</c> of the same duration ends.
    /// </summary>
    internal bool EndsOnNextStep => _stepsPerSecond > 0 && !_ended && AtOrAfter((_step + 1) / (double)_stepsPerSecond, _asset.DurationSeconds);

    /// <summary>
    /// Starts <paramref name="asset"/> in <paramref name="world"/>: checks the asset, resolves the roles and the anchors, builds
    /// the entities of the elements (disabled and hidden), then shows the effect at its step 0 (or time 0). Returns null, with
    /// the reason in <paramref name="failure"/>, when it cannot start; nothing of it is left in the world then.
    /// </summary>
    /// <param name="actionAnchor">The anchor of the elements that have none of their own, or null when there is none.</param>
    /// <param name="roles">The entities of the <c>$role</c> references, copied. May be null.</param>
    /// <param name="parameters">The play parameters, copied; the ones the asset does not declare are ignored. May be null.</param>
    /// <param name="stepsPerSecond">The steps per second of the game-driven clock, or 0 to follow elapsed time.</param>
    /// <param name="playToken">The play of a cutscene that owns this effect, or 0.</param>
    /// <param name="directorClock">The render interpolation clock of the director, or null (ADR-0378).</param>
    /// <param name="pendingReleases">
    /// Where an element drawn on a clock waits, once its logic ended, for the commits that draw its last step; null when no
    /// element may be drawn on a clock (an effect that follows elapsed time).
    /// </param>
    /// <param name="drawnSeed">The seed of an effect that asks for a new one at each play (ADR-0416); a valid play parameter <c>seed</c> replaces it.</param>
    internal static VisualEffectRuntime Start(
        World world,
        VisualEffectAsset asset,
        EffectAnchorData actionAnchor,
        IReadOnlyDictionary<string, Entity> roles,
        IReadOnlyDictionary<string, float> parameters,
        int stepsPerSecond,
        int playToken,
        string label,
        RenderInterpolationClock directorClock,
        List<EffectElementRenderState> pendingReleases,
        ScreenEffectService screenEffects,
        uint drawnSeed,
        out string failure)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(asset);

        VisualEffectValidationResult validation = asset.Validate();
        if (!validation.IsValid)
        {
            failure = $"the visual effect '{label}' is not valid: {DescribeErrors(validation)}";
            return null;
        }

        uint seed = asset.Seed;
        if (parameters != null
            && parameters.TryGetValue(VisualEffectValidator.SeedParameterName, out float seedValue)
            && float.IsFinite(seedValue)
            && seedValue >= 0f
            && seedValue <= uint.MaxValue)
        {
            seed = (uint)MathF.Round(seedValue);
        }
        else if (asset.RandomSeed)
        {
            seed = drawnSeed;
        }

        var effect = new VisualEffectRuntime(world, asset, stepsPerSecond, playToken, label, seed, directorClock, pendingReleases, screenEffects);
        if (roles != null)
        {
            foreach (KeyValuePair<string, Entity> binding in roles)
            {
                effect._roles[binding.Key] = binding.Value;
            }
        }

        for (int index = 0; index < asset.Parameters.Count; index++)
        {
            VisualEffectParameter parameter = asset.Parameters[index];
            float value = parameter.DefaultValue;
            if (parameters != null && parameters.TryGetValue(parameter.Name, out float supplied) && float.IsFinite(supplied))
            {
                value = supplied;
            }

            effect._parameters[parameter.Name] = value;
        }

        if (!effect.Build(actionAnchor, out failure) || !effect.TrySampleInitialPlacements(out failure))
        {
            effect.Discard();
            return null;
        }

        effect.Apply();
        failure = null;
        return effect;
    }

    /// <summary>
    /// Shows the next step of an effect on a game-driven clock: elements that start are activated, elements that end are removed,
    /// the tracks are applied and the particles advance by one step. Does nothing for an effect that ended. Allocates nothing.
    /// </summary>
    internal void AdvanceStep()
    {
        if (_ended)
        {
            return;
        }

        _step++;
        Apply();
    }

    /// <summary>
    /// Shows the effect <paramref name="deltaSeconds"/> later, for an effect that follows elapsed time. Does nothing for an effect
    /// that ended. Allocates nothing.
    /// </summary>
    internal void Advance(float deltaSeconds)
    {
        if (_ended)
        {
            return;
        }

        _delta = deltaSeconds;
        _time += deltaSeconds;
        Apply();
    }

    /// <summary>
    /// Ends the effect now: the entities of its elements are destroyed, and the skinned meshes it touched get back the values they had,
    /// except the properties of an element marked <c>keep_at_end</c>, which keep the value they reached. Does nothing twice.
    /// </summary>
    public void Stop()
    {
        if (_ended)
        {
            return;
        }

        End(deferDrawnElements: false);
    }

    /// <summary>
    /// Ends the effect because the play that owns it completed: as <see cref="Stop"/>, except that an element drawn at the render
    /// time of a clock is released once its last step was drawn (ADR-0378), as at the end of its own logic.
    /// </summary>
    internal void StopWithCompletedPlay()
    {
        if (_ended)
        {
            return;
        }

        if (EndsOnNextStep)
        {
            // The play completed on the step that ends the effect, as with an action that waits for it: its paths end all the same.
            _step++;
            FinishPaths(ElapsedSeconds);
        }

        End(deferDrawnElements: true);
    }

    private static string DescribeErrors(VisualEffectValidationResult validation)
    {
        var builder = new StringBuilder();
        int count = Math.Min(validation.Errors.Count, 3);
        for (int index = 0; index < count; index++)
        {
            if (index > 0)
            {
                builder.Append("; ");
            }

            builder.Append(validation.Errors[index].Path).Append(": ").Append(validation.Errors[index].Message);
        }

        if (validation.Errors.Count > count)
        {
            builder.Append(CultureInfo.InvariantCulture, $"; and {validation.Errors.Count - count} more");
        }

        return builder.ToString();
    }

    // ---- Building ----------------------------------------------------------------------------------------------

    private bool Build(EffectAnchorData actionAnchor, out string failure)
    {
        Vector3 up = CutsceneActionCoroutineFactory.ResolveUp(_world);
        if (!ResolveCaptures(up, out failure))
        {
            return false;
        }

        for (int index = 0; index < _asset.Elements.Count; index++)
        {
            VisualEffectElement element = _asset.Elements[index];
            var state = new ElementState(element, index)
            {
                Start = element.StartSeconds,
                End = element.EndSeconds ?? _asset.DurationSeconds,
            };
            _elements.Add(state);
            ResolveTracks(state);

            string path = $"element {index} ({DescribeElement(element)})";
            bool built;
            switch (element)
            {
                case VisualEffectMeshElement mesh:
                    built = BuildMesh(state, mesh, actionAnchor, up, path, out failure);
                    break;
                case VisualEffectParticlesElement particles:
                    built = BuildParticles(state, particles, actionAnchor, up, path, out failure);
                    break;
                case VisualEffectBoundMeshesElement bound:
                    built = BuildBound(state, bound, path, out failure);
                    break;
                case VisualEffectTrailElement trail:
                    built = BuildTrail(state, trail, up, path, out failure);
                    break;
                case VisualEffectGroupTintElement groupTint:
                    BuildGroupTint(state, groupTint);
                    failure = null;
                    built = true;
                    break;
                case VisualEffectScreenVeilElement veil:
                    BuildScreenVeil(state, veil);
                    failure = null;
                    built = true;
                    break;
                case VisualEffectBeamElement beam:
                    built = BuildBeam(state, beam, actionAnchor, up, path, out failure);
                    break;
                default:
                    failure = $"{path}: unknown element type.";
                    built = false;
                    break;
            }

            if (!built)
            {
                failure = $"effect '{_label}', {path}: {failure}";
                return false;
            }
        }

        if (!BindLineSources(actionAnchor, out failure))
        {
            return false;
        }

        RequestCaptures();
        failure = null;
        return true;
    }

    private static string DescribeElement(VisualEffectElement element)
    {
        string type = element.Type switch
        {
            VisualEffectElementType.Mesh => "mesh",
            VisualEffectElementType.Particles => "particles",
            VisualEffectElementType.Trail => "trail",
            VisualEffectElementType.GroupTint => "group_tint",
            VisualEffectElementType.ScreenVeil => "screen_veil",
            VisualEffectElementType.Beam => "beam",
            _ => "bound_meshes",
        };
        return string.IsNullOrEmpty(element.Name) ? type : $"{type} '{element.Name}'";
    }

    private bool TrySampleInitialPlacements(out string failure)
    {
        // ADR-0385, R1: the bones of every element of step 0 are drawn here, in the order of the element indices, before any
        // anchor of step 0 is read; the elements of later steps draw at their activation.
        foreach (ElementState state in _elements)
        {
            if (state.Anchor is { Walk: not null } drawn && AtOrAfter(0.0, state.Start))
            {
                DrawBone(drawn);
            }
        }

        foreach (ElementState state in _elements)
        {
            if (!AtOrAfter(0.0, state.Start))
            {
                continue;
            }

            if (!TrySampleInitialPlacement(state, state.Anchor, out string readFailure)
                || !TrySampleInitialPlacement(state, state.EndAnchor, out readFailure))
            {
                failure = $"effect '{_label}', element {state.Index} ({DescribeElement(state.Element)}): {readFailure}.";
                return false;
            }
        }

        failure = null;
        return true;
    }

    private bool TrySampleInitialPlacement(ElementState state, AnchorState anchor, out string failure)
    {
        failure = null;
        if (anchor is not { HasExtendedPlacement: true })
        {
            return true;
        }

        if (state.VelocityFrame != null && ReferenceEquals(anchor, state.Anchor))
        {
            return ReadIndependentPlacement(state, starting: true, warn: false, out failure);
        }

        if (!TryReadAnchor(state, anchor, out anchor.Last))
        {
            failure = anchor.ReadFailure;
            return false;
        }

        anchor.HasLast = true;
        return true;
    }

    private void ResolveTracks(ElementState state)
    {
        for (int index = 0; index < state.Element.Tracks.Count; index++)
        {
            VisualEffectPropertyTrack entry = state.Element.Tracks[index];
            EffectTrack track = entry.Track;
            float multiplier = 1f;
            if (track.ScaleByParameter != null && _parameters.TryGetValue(track.ScaleByParameter, out float value))
            {
                multiplier = value;
            }

            switch (entry.Property)
            {
                case VisualEffectProperty.Scale:
                    state.ScaleTrack = track;
                    state.ScaleMultiplier = multiplier;
                    break;
                case VisualEffectProperty.Color:
                    state.ColorTrack = track;
                    state.ColorMultiplier = multiplier;
                    break;
                case VisualEffectProperty.Opacity:
                    state.OpacityTrack = track;
                    state.OpacityMultiplier = multiplier;
                    break;
                case VisualEffectProperty.TintColor:
                    state.TintColorTrack = track;
                    state.TintColorMultiplier = multiplier;
                    break;
                case VisualEffectProperty.TintAmount:
                    state.TintAmountTrack = track;
                    state.TintAmountMultiplier = multiplier;
                    break;
                case VisualEffectProperty.Blend:
                    state.BlendTrack = track;
                    break;
                case VisualEffectProperty.Layering:
                    state.LayeringTrack = track;
                    break;
                case VisualEffectProperty.Visible:
                    state.VisibleTrack = track;
                    break;
                case VisualEffectProperty.Rotation:
                    state.RotationTrack = track;
                    state.RotationMultiplier = multiplier;
                    break;
                case VisualEffectProperty.DissolveAmount:
                    state.DissolveAmountTrack = track;
                    state.DissolveAmountMultiplier = multiplier;
                    break;
                case VisualEffectProperty.DissolveEdgeColor:
                    state.DissolveEdgeColorTrack = track;
                    state.DissolveEdgeColorMultiplier = multiplier;
                    break;
                case VisualEffectProperty.DissolveEdgeWidth:
                    state.DissolveEdgeWidthTrack = track;
                    state.DissolveEdgeWidthMultiplier = multiplier;
                    break;
                case VisualEffectProperty.Position:
                    state.PositionTrack = track;
                    state.PositionMultiplier = multiplier;
                    break;
                case VisualEffectProperty.UvOffset:
                    state.UvOffsetTrack = track;
                    state.UvOffsetMultiplier = multiplier;
                    break;
                case VisualEffectProperty.PathProgress:
                    state.PathProgressTrack = track;
                    state.PathProgressMultiplier = multiplier;
                    break;
                case VisualEffectProperty.VisibleLength:
                    state.VisibleLengthTrack = track;
                    state.VisibleLengthMultiplier = multiplier;
                    break;
            }
        }
    }

    private bool BuildMesh(ElementState state, VisualEffectMeshElement mesh, EffectAnchorData actionAnchor, Vector3 up, string path, out string failure)
    {
        EffectAnchorData anchor = mesh.Anchor ?? actionAnchor;
        if (VisualEffectValidator.GetFacingError(mesh, anchor) is { } facingError)
        {
            failure = $"facing {facingError}";
            return false;
        }

        if (!BuildAnchor(state, anchor, up, out failure) || !BuildPath(state, mesh, anchor, up, out failure))
        {
            return false;
        }

        var draw = new StaticModelEffectDraw
        {
            BlendMode = mesh.Blend,
            DoubleSided = mesh.DoubleSided,
            IsOpaque = mesh.Surface == VisualEffectMeshSurface.Opaque,
            ViewPlacement = mesh.Facing == CameraFacingMode.None && !state.Anchor.IsPosedInView
                ? null
                : new ViewPlacement { Facing = mesh.Facing, Up = state.Anchor.Up, Camera = state.Anchor.Camera, IsOnImage = state.Anchor.IsOnImage },
        };
        var model = new StaticModelComponent
        {
            StaticModelAssetId = mesh.ModelAssetId,
            EffectDraw = draw,
            RenderLayer = mesh.RenderLayer,
            BackgroundPriority = mesh.BackgroundPriority,
            MorphClipName = mesh.Morph?.Clip,
            MorphLoop = mesh.Morph?.Loop ?? false,
        };
        Vector3 rotation = mesh.RotationDegrees;
        if (rotation != Vector3.Zero)
        {
            model.LocalOrientation = ComposeRotation(rotation);
        }

        state.BaseRotationDegrees = rotation;
        state.ElementOrientation = model.LocalOrientation;
        state.Flipbook = mesh.Flipbook;
        state.Morph = mesh.Morph;
        state.Draw = draw;
        state.Root = model;
        draw.MorphTime = mesh.Morph?.StartSeconds ?? 0.0;
        if (!CreateEntity(state, model, path, out failure))
        {
            return false;
        }

        if (mesh.Morph != null && model.MorphClip == null)
        {
            failure = model.StaticModel is { } loaded
                ? $"the model '{loaded.Name}' ({mesh.ModelAssetId}) has no morph clip '{mesh.Morph.Clip}'."
                : $"the model {mesh.ModelAssetId} of the morph clip '{mesh.Morph.Clip}' is not loaded.";
            return false;
        }

        DrawOnRenderClock(state);
        return true;
    }

    private bool BuildParticles(ElementState state, VisualEffectParticlesElement particles, EffectAnchorData actionAnchor, Vector3 up, string path, out string failure)
    {
        EffectAnchorData anchor = particles.Anchor ?? actionAnchor;
        if (VisualEffectValidator.GetParticlesCameraError(particles, anchor) is { } cameraError)
        {
            failure = $"{cameraError.Key} {cameraError.Problem}";
            return false;
        }

        if (!BuildAnchor(state, anchor, up, out failure) || !BuildPath(state, particles, anchor, up, out failure))
        {
            return false;
        }

        if (particles.VelocityFrame is { } frame)
        {
            if (!BuildVelocityFrame(state, frame, out failure))
            {
                return false;
            }

            state.Anchor.RequireValidPlacement = true;
        }

        if (_world.Game?.AssetContentManager == null)
        {
            failure = "the world has no game to load the particle effect from.";
            return false;
        }

        try
        {
            state.ParticleHandle = _world.Game.AssetContentManager.Acquire<ParticleEffectAsset>(particles.ParticleAssetId);
        }
        catch (Exception exception)
        {
            failure = $"the particle effect {particles.ParticleAssetId} cannot be loaded: {exception.Message}";
            return false;
        }

        ParticleEffectAsset particleAsset = state.ParticleHandle.Asset;
        var component = new ParticleSystemComponent { OwnerDriven = true, PlayOnStart = true, DrawOrder = _asset.DrawOrder };
        component.SetParticleEffectAsset(particleAsset, _seed + (uint)state.Index);

        for (int emitterIndex = 0; emitterIndex < component.RuntimeInstance.Emitters.Length; emitterIndex++)
        {
            var emitter = component.RuntimeInstance.Emitters[emitterIndex];
            if (state.VelocityFrame != null && !emitter.IsEventTarget
                && emitter.Definition.SimulationSpace == ParticleSimulationSpace.Local)
            {
                failure = $"velocity_frame requires ordinary emitters to use World simulation space; particle effect "
                    + $"{particles.ParticleAssetId}, emitter {emitterIndex} ('{emitter.Definition.Name}') uses Local.";
                return false;
            }

            if (state.Anchor.Camera != null && GetCameraEmitterError(emitter.Definition) is { } emitterError)
            {
                failure = $"a camera anchor {emitterError}; particle effect {particles.ParticleAssetId}, emitter {emitterIndex} ('{emitter.Definition.Name}').";
                return false;
            }
        }

        if (!GiveParticleParameters(component, particles, path, out failure))
        {
            return false;
        }

        if (particles.CameraOffsetParameter != null && _parameters.TryGetValue(particles.CameraOffsetParameter, out float cameraOffset))
        {
            component.RuntimeInstance.CameraOffsetOverride = cameraOffset;
        }

        if (state.Anchor.Camera != null)
        {
            component.ViewPlacement = new ViewPlacement { Camera = state.Anchor.Camera };
        }

        state.Root = component;
        state.Particles = component;
        if (!CreateEntity(state, component, path, out failure))
        {
            return false;
        }

        DrawOnRenderClock(state);
        return true;
    }

    // ADR-0657: what the element gives the parameters of its particle effect, once, when the effect starts.
    private bool GiveParticleParameters(ParticleSystemComponent component, VisualEffectParticlesElement particles, string path, out string failure)
    {
        foreach ((string name, VisualEffectParticleParameter given) in particles.Parameters)
        {
            ParticleParameter declared = component.ParticleEffectAsset.FindParameter(name);
            int length = given.Value?.Length ?? given.Parameters?.Length ?? 1;
            int expected = declared?.Type switch { ParticleParameterType.Number => 1, ParticleParameterType.Vector => 3, ParticleParameterType.Color => 4, _ => 0 };
            if (declared == null)
            {
                failure = $"{path}.parameters.{name}: the particle effect {particles.ParticleAssetId} declares no parameter of this name.";
                return false;
            }

            if (length != expected)
            {
                failure = $"{path}.parameters.{name}: does not fit a {declared.Type.ToString().ToLowerInvariant()} parameter.";
                return false;
            }

            switch (declared.Type)
            {
                case ParticleParameterType.Number:
                    component.SetParameter(name, GivenComponent(given, 0, declared.DefaultNumber));
                    break;
                case ParticleParameterType.Vector:
                    component.SetParameter(name, new Vector3(GivenComponent(given, 0, declared.DefaultVector.X),
                        GivenComponent(given, 1, declared.DefaultVector.Y), GivenComponent(given, 2, declared.DefaultVector.Z)));
                    break;
                default:
                    Vector4 color = declared.DefaultColor.ToVector4();
                    component.SetParameter(name, new Color(new Vector4(GivenComponent(given, 0, color.X), GivenComponent(given, 1, color.Y),
                        GivenComponent(given, 2, color.Z), GivenComponent(given, 3, color.W))));
                    break;
            }
        }

        failure = null;
        return true;
    }

    private float GivenComponent(VisualEffectParticleParameter given, int index, float fallback)
    {
        if (given.Value is { } value)
        {
            return value[index];
        }

        string name = given.Parameters != null ? given.Parameters[index] : given.Parameter;
        return !string.IsNullOrEmpty(name) && _parameters.TryGetValue(name, out float read) && float.IsFinite(read) ? read : fallback;
    }

    // ADR-0412: a particle of World simulation has one absolute position for every view. An emitter that collides with the ground is of
    // World simulation too.
    private static string GetCameraEmitterError(ParticleEmitterDefinition definition)
        => definition.SimulationSpace != ParticleSimulationSpace.Local ? "needs emitters in Local simulation" : null;

    // ADR-0380: a trail reads its own anchor (never the one of the action), and its ring of samples is allocated here, once.
    private bool BuildTrail(ElementState state, VisualEffectTrailElement trail, Vector3 up, string path, out string failure)
    {
        bool followsElement = trail.Mode == VisualEffectTrailMode.Line && trail.SourceElement != null;
        if (!followsElement)
        {
            if (trail.Anchor == null)
            {
                failure = "a trail element needs an anchor with a target.";
                return false;
            }

            if (!BuildAnchor(state, trail.Anchor, up, out failure))
            {
                return false;
            }
        }

        state.Trail = trail;
        state.TrailSamples = new EffectTrailSamples(trail.MaxSamples, trail.SegmentLifetimeSeconds);

        // The entity of the element stays at the identity: the corners of the ribbon are in world coordinates (C2).
        var component = new EffectTrailComponent(trail, state.TrailSamples)
        {
            DrawOrder = _asset.DrawOrder,
            JitterSeed = unchecked((uint)_seed + (uint)state.Index * 0x9E3779B9u),
        };
        state.TrailComponent = component;
        state.Root = component;
        if (!CreateEntity(state, component, path, out failure))
        {
            return false;
        }

        // The root follows the clock as for the other elements, but the ribbon does not read it (C2). A line that follows an
        // element takes the clock of that element, once every element is built.
        if (!followsElement)
        {
            if (trail.Mode == VisualEffectTrailMode.Line)
            {
                component.LineSource = new LineSource(this, state);
            }

            DrawOnRenderClock(state);
        }
        return true;
    }

    // ADR-0416: the entity of the element is at the first end, not turned; the component keeps the way to the second one.
    private bool BuildBeam(ElementState state, VisualEffectBeamElement beam, EffectAnchorData actionAnchor, Vector3 up, string path, out string failure)
    {
        EffectAnchorData anchor = beam.Anchor ?? actionAnchor;
        if (VisualEffectValidator.GetBeamAnchorError(anchor) is { } anchorError)
        {
            failure = $"anchor {anchorError.Key} {anchorError.Problem}";
            return false;
        }

        if (!BuildAnchor(state, anchor, up, out failure))
        {
            return false;
        }

        if (!TryCreateAnchor(beam.EndAnchor, up, out AnchorState end, out failure))
        {
            failure = $"end_anchor: {failure}";
            return false;
        }

        end.Description = $"end_anchor, {end.Description}";
        var component = new EffectBeamComponent(beam, EffectBeamShape.GetElementSeed(_seed, state.Index), end.Up) { DrawOrder = _asset.DrawOrder };
        state.Beam = new BeamState(component, end);
        state.Root = component;
        if (!CreateEntity(state, component, path, out failure))
        {
            return false;
        }

        DrawOnRenderClock(state);
        return true;
    }

    // ADR-0436: the tint is held from the start of the effect, without effect until the element starts, so that its rank among the
    // tints of the group is the one of the element and that nothing is allocated later.
    private void BuildGroupTint(ElementState state, VisualEffectGroupTintElement groupTint)
    {
        RenderInterpolationClock clock = _stepsPerSecond > 0 && _pendingReleases != null ? _directorClock : null;
        state.GroupTint = _world.RuntimeSystems.RenderGroups.AddTint(groupTint.Group, Vector3.One, 0f, clock);
        if (clock != null)
        {
            // The tint keeps its own steps; this state only holds it until its last step was drawn.
            state.Render = new EffectElementRenderState(_world, clock, this, null, null, null) { GroupTint = state.GroupTint };
            RenderClockElementCount++;
        }
    }

    // The veil exists from the build, without opacity, so that the veils of an effect draw in the order of its elements. Without a
    // screen effect service (a world without a game), the element only lasts.
    private void BuildScreenVeil(ElementState state, VisualEffectScreenVeilElement element)
    {
        if (_screenEffects == null)
        {
            return;
        }

        RenderInterpolationClock clock = _stepsPerSecond > 0 && _pendingReleases != null ? _directorClock : null;
        ScreenVeil veil = _screenEffects.AddVeil(_world, clock);
        veil.Blend = element.Blend;
        veil.Layer = element.Layer;
        veil.SortOrder = element.SortOrder;
        state.Veil = veil;
        if (clock != null)
        {
            // As the tint of a group: the veil keeps its own steps, this state only holds it until its last step was drawn.
            state.Render = new EffectElementRenderState(_world, clock, this, null, null, null) { Veil = veil, VeilService = _screenEffects };
            RenderClockElementCount++;
        }
    }

    // ADR-0378: a mesh, particles, trail or beam element whose anchor resolves a render clock is drawn at the render time of that clock.
    private void DrawOnRenderClock(ElementState state) => DrawOnRenderClock(state, ResolveRenderClock(state));

    private void DrawOnRenderClock(ElementState state, RenderInterpolationClock clock)
    {
        if (clock == null)
        {
            return;
        }

        var render = new EffectElementRenderState(_world, clock, this, state.Entity, state.Draw, state.Particles, state.TrailComponent, state.Beam?.Component)
        {
            ParticleHandle = state.ParticleHandle,
            InterpolatesUvOffset = state.UvOffsetTrack != null,
            InterpolatesMorphTime = state.Morph != null,
        };
        state.ParticleHandle = null;
        state.Render = render;
        if (state.Draw != null)
        {
            state.Draw.RenderState = render;
        }

        if (state.Particles != null)
        {
            state.Particles.EffectRenderState = render;
        }

        if (state.TrailComponent != null)
        {
            state.TrailComponent.EffectRenderState = render;
        }

        if (state.Beam != null)
        {
            state.Beam.Component.EffectRenderState = render;
        }

        // The root first: at a commit the element reads the two states its root is drawn between.
        state.Root.AttachRenderInterpolation(clock);
        clock.Attach(render);
        RenderClockElementCount++;
    }

    /// <summary>
    /// The render clock an element is drawn on (ADR-0378), resolved once: only on a game-driven clock; for an entity anchor, the
    /// clock of its root or the first one found up its parent entities, else the clock of the director; for a fixed position,
    /// the clock of the director; for several targets, or for the two anchors of a path or of a beam (ADR-0411, ADR-0416, a fixed position having no clock of
    /// its own), their common clock, else the clock of the director with a warning. Null when none is found. A velocity frame does
    /// not count.
    /// </summary>
    private RenderInterpolationClock ResolveRenderClock(ElementState state)
    {
        AnchorState anchor = state.Anchor;
        if (_stepsPerSecond <= 0 || _pendingReleases == null || anchor == null)
        {
            return null;
        }

        List<CutsceneActionCoroutineFactory.SoundSource> sources = [.. anchor.Sources ?? [], .. state.EndAnchor?.Sources ?? []];
        if (sources.Count == 0)
        {
            return _directorClock;
        }

        RenderInterpolationClock common = FindRenderClock(sources[0]);
        for (int index = 1; index < sources.Count; index++)
        {
            if (!ReferenceEquals(FindRenderClock(sources[index]), common))
            {
                string outcome = _directorClock != null ? "on the render clock of its director" : "at its logic state";
                Logs.WriteWarning($"Visual effect '{_label}', element {state.Index} ({DescribeElement(state.Element)}): "
                    + $"the anchor entities are not drawn on the same render clock; the element is drawn {outcome}.");
                return _directorClock;
            }
        }

        return common ?? _directorClock;
    }

    // The clock of the component, else of what places it: parent components, the bone attachment an entity names, the root of
    // the parent entity (as SharesRenderClock).
    private static RenderInterpolationClock FindRenderClock(in CutsceneActionCoroutineFactory.SoundSource source)
    {
        SceneComponent component = (SceneComponent)source.Mesh ?? source.Entity.RootComponent;
        while (component != null)
        {
            if (component.RenderInterpolationClock != null)
            {
                return component.RenderInterpolationClock;
            }

            component = component.SpatialParent;
        }

        return null;
    }

    private bool CreateEntity(ElementState state, SceneComponent root, string path, out string failure)
    {
        var entity = new Entity { Name = $"Effect '{_label}' element {state.Index}", RootComponent = root, IsEffectElement = true };
        entity.IsEnabled = false;
        entity.IsVisible = false;
        state.Entity = entity;
        try
        {
            _world.AddRuntimeEntityImmediate(entity, posedInView: state.Anchor is { IsPosedInView: true });
        }
        catch (Exception exception)
        {
            state.Entity = null;
            failure = $"the entity of the element cannot enter the world: {exception.Message}";
            return false;
        }

        failure = null;
        return true;
    }

    private bool BuildBound(ElementState state, VisualEffectBoundMeshesElement bound, string path, out string failure)
    {
        if (!TryResolveTarget(bound.Target, bound.ChildPath, out Entity target, out failure))
        {
            return false;
        }

        var meshes = new List<SkinnedMeshComponent>();
        CollectSkinnedMeshes(target.RootComponent, bound.ComponentNameFilter, meshes);
        if (meshes.Count == 0)
        {
            string description = DescribeTarget(bound.Target, bound.ChildPath);
            failure = bound.ComponentNameFilter == null
                ? $"the entity {description} has no SkinnedMeshComponent."
                : $"the entity {description} has no SkinnedMeshComponent named '{bound.ComponentNameFilter}'.";
            return false;
        }

        state.Target = target;
        state.TargetIsChild = bound.ChildPath != null;
        state.Meshes = meshes.ToArray();
        state.SavedOpacity = new float[meshes.Count];
        state.SavedBaseTintColor = new Vector3[meshes.Count];
        state.SavedBaseTintAmount = new float[meshes.Count];
        state.SavedBlend = new (RiggedMaterialBlendMode?, bool)[meshes.Count];
        state.SavedLayering = new SkinnedBlendLayering[meshes.Count];
        state.SavedDissolve = new SkinnedDissolve[meshes.Count];
        failure = null;
        return true;
    }

    // The skinned meshes the entity carries: its root component and the scene components under it. The entities under it are
    // other entities of the world and are not read.
    private static void CollectSkinnedMeshes(SceneComponent component, string nameFilter, List<SkinnedMeshComponent> meshes)
    {
        if (component == null)
        {
            return;
        }

        if (component is SkinnedMeshComponent mesh && (nameFilter == null || string.Equals(mesh.Name, nameFilter, StringComparison.Ordinal)))
        {
            meshes.Add(mesh);
        }

        for (int index = 0; index < component.Children.Count; index++)
        {
            CollectSkinnedMeshes(component.Children[index], nameFilter, meshes);
        }
    }

    private Entity ResolveEntity(string reference)
    {
        if (CutsceneRoles.IsRoleReference(reference))
        {
            return _roles.TryGetValue(CutsceneRoles.GetRoleName(reference), out Entity bound)
                && bound != null
                && CutsceneActionCoroutineFactory.IsEntityInWorld(_world, bound)
                    ? bound
                    : null;
        }

        return CutsceneActionCoroutineFactory.FindEntityByName(_world, reference);
    }

    private static string DescribeTarget(string reference, string childPath)
        => childPath == null ? $"'{reference}'" : $"'{reference}' at child_path '{childPath}'";

    private bool TryResolveTarget(string reference, string childPath, out Entity target, out string failure, bool isAnchor = false)
    {
        target = ResolveEntity(reference);
        if (target == null)
        {
            failure = $"the {(isAnchor ? "anchor entity" : "entity")} '{reference}' was not found in the world"
                + (childPath == null ? "." : $" for child_path '{childPath}'.");
            return false;
        }

        if (childPath == null)
        {
            failure = null;
            return true;
        }

        if (!EffectChildPath.TryResolve(target, reference, childPath, out target, out failure))
        {
            return false;
        }

        if (!IsChildInWorld(_world, target))
        {
            failure = $"entity '{reference}', child_path '{childPath}': descendant is not in the world.";
            target = null;
            return false;
        }

        failure = null;
        return true;
    }

    private static bool IsChildInWorld(World world, Entity entity)
    {
        for (Entity current = entity; current != null; current = current.Parent)
        {
            if (current.ToBeRemoved || current.WorldPhase != EntityWorldPhase.Entered || !ReferenceEquals(current.World, world))
            {
                return false;
            }

            Entity parent = current.Parent;
            if (parent == null)
            {
                return CutsceneActionCoroutineFactory.IsEntityInWorld(world, current);
            }

            bool found = false;
            IReadOnlyList<Entity> children = parent.ChildList;
            for (int index = 0; index < children.Count; index++)
            {
                if (ReferenceEquals(children[index], current))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return false;
            }
        }

        return false;
    }

    private bool BuildAnchor(ElementState state, EffectAnchorData anchor, Vector3 up, out string failure)
        => TryCreateAnchor(anchor, up, out state.Anchor, out failure, ofMesh: state.Element is VisualEffectMeshElement mesh && ReferenceEquals(mesh.Anchor, anchor));

    // ADR-0411: the second anchor of the element and what bends its path, the parameters read once.
    private bool BuildPath(ElementState state, IVisualEffectPathElement element, EffectAnchorData start, Vector3 up, out string failure)
    {
        failure = null;
        if (element.EndAnchor == null)
        {
            return true;
        }

        if (VisualEffectValidator.GetPathStartError(element, start) is { } startError)
        {
            failure = $"{startError.Key} {startError.Problem}";
            return false;
        }

        if (!TryCreateAnchor(element.EndAnchor, up, out AnchorState end, out failure))
        {
            failure = $"end_anchor: {failure}";
            return false;
        }

        end.Description = $"end_anchor, {end.Description}";
        EffectPathData way = element.Path ?? new EffectPathData();
        EffectPathFrame frame = EffectPath.WorldFrame(end.Up);
        EffectPath.TryGetOrientation(frame.Forward, end.Up, frame, out Quaternion along);
        state.Path = new PathState(way, end)
        {
            Arc = way.Arc is { } arc ? new Vector2(arc.Side, arc.Up) * GetMultiplier(arc.ScaleByParameter) : Vector2.Zero,
            Wave = way.Wave is { } wave ? new Vector2(wave.Side, wave.Up) * GetMultiplier(wave.ScaleByParameter) : Vector2.Zero,
            Frame = frame,
            Along = along,
        };
        return true;
    }

    private float GetMultiplier(string parameter)
        => parameter != null && _parameters.TryGetValue(parameter, out float value) ? value : 1f;

    private bool TryCreateAnchor(EffectAnchorData anchor, Vector3 up, out AnchorState anchorState, out string failure, bool ofMesh = false)
    {
        anchorState = null;
        if (anchor == null)
        {
            failure = "the element has no anchor and the play gives none.";
            return false;
        }

        foreach ((string key, string problem) in VisualEffectValidator.GetCameraAnchorErrors(anchor))
        {
            failure = $"anchor {key} {problem}";
            return false;
        }

        if (anchor.Camera != null && (anchor.Position.HasValue || anchor.Target != null || anchor.Targets.Count > 0))
        {
            failure = "an anchor needs exactly one of position, target, targets and camera.";
            return false;
        }

        if (anchor.Capture != null && !ofMesh)
        {
            failure = "anchor capture is only read from the anchor of a mesh element.";
            return false;
        }

        if (anchor.ChildPath != null
            && (anchor.Target == null || anchor.Position.HasValue || anchor.Targets.Count > 0
                || !VisualEffectValidator.IsValidChildPath(anchor.ChildPath)))
        {
            failure = $"anchor target '{anchor.Target}', child_path '{anchor.ChildPath}': requires a single target and a valid relative child path.";
            return false;
        }

        // ADR-0385: without a bone, the two options read the rigid axes of the root of the single target.
        if (anchor.RequiresBonePose && !anchor.HasSingleTarget)
        {
            failure = "inherit_bone_rotation and offset_in_bone_space need a single target, with or without a bone.";
            return false;
        }

        if (VisualEffectValidator.GetBonePoseSampleError(anchor) is { } bonePoseSampleError)
        {
            failure = $"bone_pose_sample: {bonePoseSampleError}";
            return false;
        }

        if (VisualEffectValidator.GetAxesError(anchor) is { } axesError)
        {
            failure = $"axes: {axesError}";
            return false;
        }

        if (anchor.GroundHeight is { } height && !float.IsFinite(height))
        {
            failure = "ground_height must be a finite number.";
            return false;
        }

        if (!CutsceneActionCoroutineFactory.TryResolveAnchorOffset(
                anchor.Offset,
                anchor.OffsetScaleParameters,
                anchor.OffsetTurnParameter,
                anchor.OffsetAddParameters,
                anchor.OffsetInBoneSpace || anchor.Camera != null || anchor.Capture != null ? Vector3.Up : up,
                _parameters.TryGetValue,
                out Vector3 offset,
                out string missingParameter))
        {
            failure = $"the play parameter '{missingParameter}' is not supplied.";
            return false;
        }

        anchorState = new AnchorState
        {
            Follow = anchor.Follow,
            Offset = offset,
            IsChild = anchor.ChildPath != null,
            SampleStepStart = anchor.BonePoseSample == EffectBonePoseSample.StepStart,
            InheritBoneRotation = anchor.InheritBoneRotation,
            OffsetInBoneSpace = anchor.OffsetInBoneSpace,
            Axes = anchor.Axes,
            Up = up.LengthSquared() > 0f ? Vector3.Normalize(up) : Vector3.Up,
            GroundHeight = anchor.GroundHeight,
            Camera = anchor.Camera,
            IsOnImage = anchor.Capture != null,
        };
        if (anchor.Capture != null)
        {
            // As in the frame of the camera: the frame of an image is known when it is taken (ADR-0568).
            anchorState.HasFixed = true;
            anchorState.Description = "the frame of the image";
        }
        else if (anchor.Camera != null)
        {
            // The logic only knows the pose in the frame of the camera, the same at every step and for every view (ADR-0412).
            anchorState.HasFixed = true;
            anchorState.Description = "the frame of the camera";
        }
        else if (anchor.Position.HasValue)
        {
            anchorState.Fixed = anchor.Position.Value;
            anchorState.HasFixed = true;
            anchorState.Description = "the fixed position";
        }
        else
        {
            int count = anchor.Targets.Count > 0 ? anchor.Targets.Count : 1;
            anchorState.Sources = new CutsceneActionCoroutineFactory.SoundSource[count];
            for (int index = 0; index < count; index++)
            {
                string name = anchor.Targets.Count > 0 ? anchor.Targets[index] : anchor.Target;
                if (!TryResolveTarget(name, anchor.ChildPath, out Entity entity, out failure, isAnchor: true))
                {
                    return false;
                }

                if (entity.RootComponent == null)
                {
                    failure = $"the anchor entity {DescribeTarget(name, anchor.ChildPath)} has no root component to read.";
                    return false;
                }

                if (anchor.BoneWalk != null)
                {
                    if (!TryResolveBoneWalk(anchor, entity, out BoneWalkState walk, out failure))
                    {
                        return false;
                    }

                    // Read once its bone is drawn, when the element is activated.
                    anchorState.Walk = walk;
                    anchorState.Sources[index] = new CutsceneActionCoroutineFactory.SoundSource(entity, walk.Mesh, walk.Skeleton, walk.Candidates[0]);
                }
                else if (string.IsNullOrEmpty(anchor.Bone))
                {
                    anchorState.Sources[index] = new CutsceneActionCoroutineFactory.SoundSource(entity, null, null, -1);
                }
                else if (!CutsceneActionCoroutineFactory.TryGetJointSource("PlayEffect", entity, name, anchor.Bone, out anchorState.Sources[index], out failure))
                {
                    if (anchor.ChildPath != null)
                    {
                        failure = $"entity '{name}', child_path '{anchor.ChildPath}': {failure}";
                    }

                    return false;
                }
            }

            if (anchor.Targets.Count > 0)
            {
                anchorState.Description = $"the anchor of the centre of {count} entities";
            }
            else
            {
                string description = DescribeTarget(anchor.Target, anchor.ChildPath);
                anchorState.Description = anchor.BoneWalk != null
                    ? $"the anchor bone drawn by bone walk '{anchor.BoneWalk}' of entity {description}"
                    : string.IsNullOrEmpty(anchor.Bone)
                        ? $"the anchor entity {description}"
                        : $"the anchor bone '{anchor.Bone}' of entity {description}";
            }
        }

        failure = null;
        return true;
    }

    // ADR-0385: a walk is resolved once, by the first anchor that names it; every anchor that names it shares its stream and its
    // previous rank. The candidates are the skeleton bones (ADR-0395: the joints of the skin palette that are not declared attach
    // points) sorted by palette index, or the named joints in their order.
    private bool TryResolveBoneWalk(EffectAnchorData anchor, Entity entity, out BoneWalkState walk, out string failure)
    {
        walk = null;
        int walkIndex = -1;
        for (int index = 0; index < _asset.BoneWalks.Count; index++)
        {
            if (string.Equals(_asset.BoneWalks[index].Name, anchor.BoneWalk, StringComparison.Ordinal))
            {
                walkIndex = index;
                break;
            }
        }

        if (walkIndex < 0)
        {
            failure = $"bone_walk '{anchor.BoneWalk}' names no bone walk of the effect.";
            return false;
        }

        VisualEffectBoneWalk data = _asset.BoneWalks[walkIndex];
        if (anchor.Bone != null || !string.Equals(data.Target, anchor.Target, StringComparison.Ordinal)
            || !string.Equals(data.ChildPath, anchor.ChildPath, StringComparison.Ordinal))
        {
            failure = $"bone_walk '{data.Name}' needs an anchor without bone, on the target and child_path of the walk.";
            return false;
        }

        if (_walks[walkIndex] is { } resolved)
        {
            walk = resolved;
            failure = null;
            return true;
        }

        string target = DescribeTarget(data.Target, data.ChildPath);
        SkinnedMeshComponent mesh = entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>();
        if (mesh?.CurrentModelPose?.Skeleton is not { } skeleton)
        {
            failure = $"bone walk '{data.Name}': entity {target} has no SkinnedMeshComponent with a skeleton to draw bones from.";
            return false;
        }

        int[] candidates;
        if (data.Bones == null)
        {
            var skin = new List<int>();
            for (int joint = 0; joint < skeleton.Count; joint++)
            {
                if (skeleton.GetJoint(joint).IsSkeletonBone)
                {
                    skin.Add(joint);
                }
            }

            skin.Sort((left, right) => skeleton.GetJoint(left).SkinPaletteIndex.CompareTo(skeleton.GetJoint(right).SkinPaletteIndex));
            candidates = skin.ToArray();
        }
        else
        {
            candidates = new int[data.Bones.Count];
            for (int index = 0; index < candidates.Length; index++)
            {
                if (!skeleton.TryGetJointIndex(data.Bones[index], out candidates[index]))
                {
                    failure = $"bone walk '{data.Name}': joint '{data.Bones[index]}' was not found in the skeleton of entity {target}.";
                    return false;
                }
            }
        }

        if (candidates.Length == 0)
        {
            failure = $"bone walk '{data.Name}': entity {target} has no skeleton bone to draw.";
            return false;
        }

        walk = new BoneWalkState(data, mesh, skeleton, candidates, GetBoneWalkSeed(_seed, walkIndex));
        _walks[walkIndex] = walk;
        failure = null;
        return true;
    }

    // ADR-0385: one draw per element, when it is activated (step 0 before the initial placements). Allocates nothing.
    private static void DrawBone(AnchorState anchor)
    {
        BoneWalkState walk = anchor.Walk;
        int count = walk.Candidates.Length;
        int rank = walk.Data.Law == VisualEffectBoneWalkLaw.Uniform
            ? walk.Random.NextInt(0, count - 1)
            : (int)((walk.Previous + (long)walk.Random.NextInt(walk.Data.StepMin, walk.Data.StepMax ?? walk.Data.StepMin)) % count);
        walk.Previous = rank;
        CutsceneActionCoroutineFactory.SoundSource source = anchor.Sources[0];
        anchor.Sources[0] = new CutsceneActionCoroutineFactory.SoundSource(source.Entity, walk.Mesh, walk.Skeleton, walk.Candidates[rank]);
        anchor.DrawnRank = rank;
        anchor.BoneDrawn = true;
    }

    private bool BuildVelocityFrame(ElementState state, EffectVelocityFrameData frame, out string failure)
    {
        if (!TryResolveTarget(frame.Target, frame.ChildPath, out Entity entity, out failure))
        {
            failure = $"velocity_frame: {failure}";
            return false;
        }

        string target = DescribeTarget(frame.Target, frame.ChildPath);
        if (entity.RootComponent == null)
        {
            failure = $"velocity_frame: entity {target} has no root component to read.";
            return false;
        }

        var source = new CutsceneActionCoroutineFactory.SoundSource(entity, null, null, -1);
        if (frame.Bone != null
            && !CutsceneActionCoroutineFactory.TryGetJointSource("velocity_frame", entity, frame.Target, frame.Bone, out source, out failure))
        {
            failure = $"velocity_frame for entity {target}: {failure}";
            return false;
        }

        string description = frame.Bone == null ? $"entity {target}" : $"bone '{frame.Bone}' of entity {target}";
        state.VelocityFrame = new VelocityFrameState(source, frame.ChildPath != null, frame.Follow,
            $"velocity_frame {description} cannot provide a valid rigid rotation");
        failure = null;
        return true;
    }

    // ---- Time ---------------------------------------------------------------------------------------------------

    // True when time has reached the instant: an instant within the snap above the time counts as reached, so that an instant
    // written as k / c is reached at the step k.
    private static bool AtOrAfter(double time, double instant) => time >= instant - InstantSnapSeconds;

    private Vector4 Evaluate(EffectTrack track, float multiplier)
        => _stepsPerSecond > 0 ? track.EvaluateAtStep(_step, _stepsPerSecond, multiplier) : track.Evaluate(_time, multiplier);

    private void Apply()
    {
        double time = ElapsedSeconds;
        if (AtOrAfter(time, _asset.DurationSeconds))
        {
            FinishPaths(time);
            End(deferDrawnElements: true);
            return;
        }

        // The lines that follow an element come after the others: they read where it is at this step (ADR-0409).
        for (int order = 0; order < _elements.Count * 2; order++)
        {
            ElementState state = _elements[order % _elements.Count];
            if ((state.Source != null) != (order >= _elements.Count))
            {
                continue;
            }

            UpdateElement(state, time);

            // The effects advance after the entity loop of the world, which is when it moves its entities in the spatial index. An element
            // drawn on a render clock holds the bounds taken at the commit instead (EffectElementRenderState), until the world releases
            // the clock: it is drawn at its logic state from then on.
            if (state.Phase == ElementPhase.Active && state.Entity != null && state.Render is null or { IsClockReleased: true })
            {
                _world.RefreshSpatialBounds(state.Entity);
            }
        }

        UpdateCaptures(time);
    }

    private void UpdateElement(ElementState state, double time)
    {
        bool starting = state.Phase == ElementPhase.NotStarted;
        if (starting)
        {
            if (!AtOrAfter(time, state.Start))
            {
                return;
            }

            state.Phase = ElementPhase.Active;
            state.ActivationStep = _step;
            state.ActivationTime = time;
            if (state.Anchor is { Walk: not null, BoneDrawn: false } drawn)
            {
                DrawBone(drawn);
            }

            if (state.Element.Type == VisualEffectElementType.BoundMeshes)
            {
                ActivateBound(state);
            }
            else if (state.Element is VisualEffectGroupTintElement groupTint
                && !_world.RuntimeSystems.RenderGroups.HasMembers(groupTint.Group))
            {
                Logs.WriteWarning($"Visual effect '{_label}', element {state.Index} ({DescribeElement(state.Element)}): "
                    + $"no entity of the world is in the render group '{groupTint.Group}'.");
            }
            else if (state.Element.Type == VisualEffectElementType.ScreenVeil && state.Veil == null)
            {
                Logs.WriteWarning($"Visual effect '{_label}', element {state.Index} ({DescribeElement(state.Element)}): "
                    + "there is no screen effect service to draw it.");
            }
        }

        if (state.Phase != ElementPhase.Active)
        {
            return;
        }

        if (AtOrAfter(time, state.End))
        {
            FinishPath(state, time);
            EndElement(state, restore: true, deferDrawnElement: true);
            return;
        }

        if (state.TrailSamples != null)
        {
            if (starting)
            {
                state.Entity.IsVisible = true;
                state.Entity.IsEnabled = true;
            }

            if (state.Trail.Mode == VisualEffectTrailMode.Line)
            {
                UpdateLine(state, time);
            }
            else
            {
                UpdateTrail(state, time);
            }

            ApplyTrail(state, time);
            return;
        }

        if (state.Beam != null)
        {
            UpdateBeam(state, starting, time);
            return;
        }

        bool shown = false;
        if (state.Anchor != null)
        {
            bool hadPlacement = state.Path?.Placed ?? state.Anchor.HasLast;
            if (state.Path != null ? !PlaceOnPath(state, starting, time) : !Place(state, starting))
            {
                return;
            }

            if (state.Path is { HasArrived: true, Data.AtArrival: EffectPathArrival.End })
            {
                // Its place at the arrival is written: on a render clock the element is drawn up to it before it goes (ADR-0411).
                EndElement(state, restore: true, deferDrawnElement: true);
                return;
            }

            if (starting || (!hadPlacement && (state.Path != null || state.Anchor.HasExtendedPlacement)))
            {
                state.Entity.IsVisible = true;
                state.Entity.IsEnabled = true;
                shown = true;
                if (state.Render != null)
                {
                    state.Render.LogicVisible = true;
                }
            }
        }

        switch (state.Element.Type)
        {
            case VisualEffectElementType.Mesh:
                ApplyMesh(state, time);
                break;
            case VisualEffectElementType.Particles:
                ApplyParticles(state);
                break;
            case VisualEffectElementType.GroupTint:
                ApplyGroupTint(state);
                break;
            case VisualEffectElementType.ScreenVeil:
                ApplyScreenVeil(state);
                break;
            default:
                ApplyBound(state);
                break;
        }

        if (shown && state.Render != null)
        {
            // Drawn from its first step, without gliding from where the element waited before it (ADR-0378).
            state.Root.ResetInterpolation();
            state.Render.ResetBounds();
        }
    }

    // ADR-0380: one sample per active step, the base and the tip placed in the rigid axes of the bone (or of the root). An unreadable
    // anchor adds nothing, and the samples already taken keep ageing.
    private void UpdateTrail(ElementState state, double time)
    {
        AnchorState anchor = state.Anchor;
        bool read = anchor.TryReadRigidFrame(_world, out Vector3 position, out Quaternion rotation, out bool usedLogicalFallback);
        if (usedLogicalFallback && !anchor.PoseFallbackWarned)
        {
            anchor.PoseFallbackWarned = true;
            Logs.WriteWarning($"Visual effect '{_label}', element {state.Index} ({DescribeElement(state.Element)}): "
                + "bone_pose_sample step_start has no valid driven clip sample; using the current logical pose.");
        }

        if (!read)
        {
            if (!anchor.LostWarned)
            {
                anchor.LostWarned = true;
                Logs.WriteWarning($"Visual effect '{_label}', element {state.Index} ({DescribeElement(state.Element)}): "
                    + $"{anchor.ReadFailure}; the trail adds no sample until it can be read.");
            }

            return;
        }

        VisualEffectTrailElement trail = state.Trail;
        state.TrailSamples.Add(
            position + Vector3.Transform(trail.Base, rotation),
            position + Vector3.Transform(trail.Tip, rotation),
            time);
    }

    private void ApplyTrail(ElementState state, double time)
    {
        ApplyVisible(state);
        EffectTrailComponent component = state.TrailComponent;
        component.LogicTime = time;

        // The ribbon moves without its root.
        component.MarkBoundingBoxDirty();
        if (state.ColorTrack != null)
        {
            Vector4 color = Evaluate(state.ColorTrack, state.ColorMultiplier);
            component.ColorMultiplier = new Vector3(color.X, color.Y, color.Z);
        }

        if (state.OpacityTrack != null)
        {
            component.Opacity = Evaluate(state.OpacityTrack, state.OpacityMultiplier).X;
        }

        if (state.BlendTrack != null)
        {
            component.Blend = (RiggedMaterialBlendMode)(int)MathF.Round(Evaluate(state.BlendTrack, 1f).X);
        }
    }

    // ADR-0416: as an element on a path, the beam waits, hidden, for the first step that reads both ends. Its age does not: it counts
    // from the declared start, so that the shape at an instant does not depend on the rate of the steps.
    private void UpdateBeam(ElementState state, bool starting, double time)
    {
        bool shown = !state.Beam.Placed;
        if (!PlaceBeam(state, starting, time))
        {
            return;
        }

        ApplyVisible(state);
        EffectBeamComponent component = state.Beam.Component;
        if (state.ColorTrack != null)
        {
            Vector4 color = Evaluate(state.ColorTrack, state.ColorMultiplier);
            component.ColorMultiplier = new Vector3(color.X, color.Y, color.Z);
        }

        if (state.OpacityTrack != null)
        {
            component.Opacity = Evaluate(state.OpacityTrack, state.OpacityMultiplier).X;
        }

        if (state.BlendTrack != null)
        {
            component.Blend = (RiggedMaterialBlendMode)(int)MathF.Round(Evaluate(state.BlendTrack, 1f).X);
        }

        if (shown)
        {
            state.Entity.IsEnabled = true;
            if (state.Render != null)
            {
                // Drawn from its first step, without gliding from where the element waited before it (ADR-0378).
                state.Entity.IsVisible = true;
                state.Root.ResetInterpolation();
                state.Render.ResetBounds();
            }
        }
    }

    // Writes what a render clock draws between two steps: the two ends, the age, the visible length and the texture offset.
    private bool PlaceBeam(ElementState state, bool starting, double time)
    {
        BeamState beam = state.Beam;
        bool startKnown = ReadPathAnchor(state, state.Anchor, starting);
        if (!ReadPathAnchor(state, beam.End, starting) || !startKnown)
        {
            return false;
        }

        beam.Placed = true;
        EffectBeamComponent component = beam.Component;
        component.LocalPosition = state.Anchor.Last.Position;
        component.Span = beam.End.Last.Position - state.Anchor.Last.Position;
        component.Age = Math.Max(0d, time - state.Start);
        if (state.VisibleLengthTrack != null)
        {
            component.VisibleLength = MathHelper.Clamp(Evaluate(state.VisibleLengthTrack, state.VisibleLengthMultiplier).X, 0f, 1f);
            component.VisibleLengthJumps = _stepsPerSecond > 0 && state.VisibleLengthTrack.JumpsAtStep(_step, _stepsPerSecond);
        }

        if (state.UvOffsetTrack != null)
        {
            Vector4 offset = Evaluate(state.UvOffsetTrack, state.UvOffsetMultiplier);
            component.UvOffset = new Vector2(offset.X, offset.Y);
            component.UvOffsetJumps = _stepsPerSecond > 0 && state.UvOffsetTrack.JumpsAtStep(_step, _stepsPerSecond);
        }

        // The second end can move alone: a root that keeps its place marks nothing, and the spatial index would keep the old box.
        component.MarkBoundingBoxDirty();
        return true;
    }

    /// <summary>The samples of the trail element at <paramref name="elementIndex"/>, or null when it is not a trail (ADR-0380).</summary>
    internal EffectTrailSamples GetTrailSamples(int elementIndex) => _elements[elementIndex].TrailSamples;

    private void ActivateBound(ElementState state)
    {
        if (!IsTargetInWorld(state))
        {
            state.TargetLost = true;
            return;
        }

        for (int index = 0; index < state.Meshes.Length; index++)
        {
            SkinnedMeshComponent mesh = state.Meshes[index];
            state.SavedOpacity[index] = mesh.Opacity;
            state.SavedBaseTintColor[index] = mesh.BaseTintColor;
            state.SavedBaseTintAmount[index] = mesh.BaseTintAmount;
            state.SavedBlend[index] = mesh.BlendOverride;
            state.SavedLayering[index] = mesh.BlendLayering;
            state.SavedDissolve[index] = mesh.Dissolve;
            if (state.HasDissolveTrack)
            {
                // The noise of the element: its size from the file, its offset from the seed of the instance and the index of
                // the element, as for particles, so two plays of the same seed dissolve the same way (ADR-0386).
                mesh.DissolveNoiseCells = ((VisualEffectBoundMeshesElement)state.Element).DissolveNoiseCells;
                mesh.DissolveSeed = _seed + (uint)state.Index;
            }
        }

        state.SavedVisible = state.Target.IsVisible;
    }

    private bool IsInWorld(Entity entity)
        => entity != null && !entity.ToBeRemoved && CutsceneActionCoroutineFactory.IsEntityInWorld(_world, entity);

    private bool IsTargetInWorld(ElementState state)
        => state.TargetIsChild ? IsChildInWorld(_world, state.Target) : IsInWorld(state.Target);

    private bool Place(ElementState state, bool starting)
    {
        AnchorState anchor = state.Anchor;
        if (state.VelocityFrame != null)
        {
            if (!ReadIndependentPlacement(state, starting, warn: true, out _))
            {
                return false;
            }
        }
        else if (starting ? !anchor.HasLast : anchor.Follow || (!anchor.HasExtendedPlacement && !anchor.HasLast))
        {
            if (TryReadAnchor(state, anchor, out var placement))
            {
                anchor.Last = placement;
                anchor.HasLast = true;
            }
            else if (!anchor.LostWarned)
            {
                anchor.LostWarned = true;
                string outcome = anchor.HasLast ? "keeps its last placement"
                    : anchor.HasExtendedPlacement ? "is not shown or advanced without a valid placement"
                    : "keeps its current place";
                Logs.WriteWarning($"Visual effect '{_label}', element {state.Index}: {anchor.ReadFailure}; the element {outcome}.");
            }
        }

        if (anchor.HasLast)
        {
            state.Root.LocalPosition = anchor.Last.Position;
            WriteOrientation(state);
        }

        return anchor.HasLast || !anchor.HasExtendedPlacement;
    }

    // The orientation the element takes from outside: the one of its anchor, or the direction of its path (ADR-0411). Never both.
    private static Quaternion? GetGivenOrientation(ElementState state)
        => state.Path is { Data.Orient: EffectPathOrientation.Along } way ? way.Along
            : state.Anchor is { InheritBoneRotation: true, HasLast: true } anchor ? anchor.Last.Rotation
            : null;

    // The orientation of the root and of what an emitter gives birth to; an element that takes none from outside keeps its own.
    private static void WriteOrientation(ElementState state)
    {
        if (GetGivenOrientation(state) is { } given)
        {
            state.Root.LocalOrientation = Quaternion.Concatenate(state.ElementOrientation, given);
            if (state.Particles?.RuntimeInstance is { } instance)
            {
                foreach (var emitter in instance.Emitters)
                {
                    emitter.WorldEmissionRotation = given;
                }
            }
        }

        if (state.VelocityFrame is { } frame)
        {
            var emitters = state.Particles.RuntimeInstance.Emitters;
            for (int index = 0; index < emitters.Length; index++)
            {
                if (!emitters[index].IsEventTarget)
                {
                    emitters[index].WorldInitialVelocityRotation = frame.Last;
                }
            }
        }
    }

    // ---- Path (ADR-0411) ----------------------------------------------------------------------------------------

    // Writes the root between the two anchors as they are now. False while one of them was never read: the element waits, neither
    // shown nor advanced, and its path starts on the first step that reads both.
    private bool PlaceOnPath(ElementState state, bool starting, double time)
    {
        PathState way = state.Path;
        AnchorState from = state.Anchor;
        AnchorState to = way.End;
        bool fromKnown = state.VelocityFrame != null
            ? ReadIndependentPlacement(state, starting, warn: true, out _)
            : ReadPathAnchor(state, from, starting);
        if (!ReadPathAnchor(state, to, starting) || !fromKnown)
        {
            return false;
        }

        Vector3 start = from.Last.Position;
        Vector3 end = to.Last.Position;
        if (!way.Placed)
        {
            way.Placed = true;
            way.PlacedTime = time;
            way.SpeedDuration = way.Data.Speed is { } speed ? EffectPath.Duration(start, end, speed) : 0.0;
        }

        float progress = GetPathProgress(state, time);
        way.HasArrived = progress >= 1f;
        if (EffectPath.TryGetFrame(start, end, from.Up, out EffectPathFrame frame))
        {
            way.Frame = frame;
        }

        Vector2 wave = Vector2.Zero;
        if (way.Data.Wave is { } data)
        {
            wave = way.Wave * EffectPath.Oscillation(time - state.ActivationTime, data.FrequencyHz, data.PhaseDegrees);
            if (data.Taper)
            {
                wave *= EffectPath.Bell(progress);
            }
        }

        Vector3 position = EffectPath.Position(start, end, progress, way.Frame, way.Arc, wave);
        state.Root.LocalPosition = state.PositionTrack == null ? position : position + EvaluatePivot(state);
        if (way.Data.Orient == EffectPathOrientation.Along
            && EffectPath.TryGetOrientation(EffectPath.Tangent(start, end, progress, way.Frame, way.Arc), from.Up, way.Frame, out Quaternion along))
        {
            way.Along = along;
        }

        WriteOrientation(state);
        return true;
    }

    // An anchor that does not follow is read once; one that was never read is tried again at every step, following or not.
    private bool ReadPathAnchor(ElementState state, AnchorState anchor, bool starting)
    {
        if (anchor.HasLast && (starting || !anchor.Follow))
        {
            return true;
        }

        if (TryReadAnchor(state, anchor, out AnchorPlacement placement))
        {
            anchor.Last = placement;
            anchor.HasLast = true;
        }
        else if (!anchor.LostWarned)
        {
            anchor.LostWarned = true;
            string outcome = anchor.HasLast ? "keeps its last placement"
                : state.Beam != null ? "is not shown until both of its ends are read"
                : "is not shown or advanced until both ends of its path are read";
            Logs.WriteWarning($"Visual effect '{_label}', element {state.Index}: {anchor.ReadFailure}; the element {outcome}.");
        }

        return anchor.HasLast;
    }

    // One source: the track, the speed from the first step the path could be read, or the life of the element. Exactly 1 from the
    // instant of the arrival on, an instant being reached as everywhere else.
    private float GetPathProgress(ElementState state, double time)
    {
        if (state.PathProgressTrack != null)
        {
            return Evaluate(state.PathProgressTrack, state.PathProgressMultiplier).X;
        }

        bool atSpeed = state.Path.Data.Speed.HasValue;
        double start = atSpeed ? state.Path.PlacedTime : state.ActivationTime;
        double duration = atSpeed ? state.Path.SpeedDuration : state.End - state.ActivationTime;
        return AtOrAfter(time, start + duration) ? 1f : (float)((time - start) / duration);
    }

    // The end of an element is exclusive, so its path would stop one step before the arrival, and a beam would freeze: the place of the end is written before
    // the element ends, and a render clock draws it up to there during the last interval. Without such a clock it is gone at once.
    private void FinishPath(ElementState state, double time)
    {
        if (state.Phase == ElementPhase.Active && state.Render != null && state.Path is { Placed: true })
        {
            PlaceOnPath(state, starting: false, time);
        }
        else if (state.Phase == ElementPhase.Active && state.Render != null && state.Beam is { Placed: true })
        {
            PlaceBeam(state, starting: false, time);
        }
    }

    private void FinishPaths(double time)
    {
        for (int index = 0; index < _elements.Count; index++)
        {
            FinishPath(_elements[index], time);
        }
    }

    private bool TryReadAnchor(ElementState state, AnchorState anchor, out AnchorPlacement placement)
    {
        bool read = anchor.TryRead(_world, out placement, out bool usedLogicalFallback);
        if (usedLogicalFallback && !anchor.PoseFallbackWarned)
        {
            anchor.PoseFallbackWarned = true;
            Logs.WriteWarning($"Visual effect '{_label}', element {state.Index} ({DescribeElement(state.Element)}): "
                + "bone_pose_sample step_start has no valid driven clip sample; using the current logical pose.");
        }

        return read;
    }

    private bool ReadIndependentPlacement(ElementState state, bool starting, bool warn, out string failure)
    {
        AnchorState anchor = state.Anchor;
        VelocityFrameState frame = state.VelocityFrame;
        bool hasPlacement = anchor.HasLast;
        AnchorPlacement placement = anchor.Last;
        Quaternion rotation = frame.Last;
        bool anchorOk = (hasPlacement && (starting || !anchor.Follow)) || TryReadAnchor(state, anchor, out placement);
        bool frameOk = (hasPlacement && (starting || !frame.Follow)) || frame.TryRead(_world, out rotation);
        failure = null;

        if (!anchorOk && (!warn || !anchor.LostWarned))
        {
            failure = anchor.ReadFailure;
            if (warn)
            {
                anchor.LostWarned = true;
                string outcome = hasPlacement ? "keeps its last anchor placement" : "waits for a valid spawn placement";
                Logs.WriteWarning($"Visual effect '{_label}', element {state.Index}: {failure}; the element {outcome}.");
            }
        }

        if (!frameOk && (!warn || !frame.LostWarned))
        {
            failure ??= frame.ReadFailure;
            if (warn)
            {
                frame.LostWarned = true;
                string outcome = hasPlacement ? "keeps its last velocity frame" : "waits for a valid spawn placement";
                Logs.WriteWarning($"Visual effect '{_label}', element {state.Index}: {frame.ReadFailure}; the element {outcome}.");
            }
        }

        // Activation needs two valid reads on the same step. Once active, each source can recover independently.
        if (!hasPlacement && (!anchorOk || !frameOk))
        {
            return false;
        }

        if (anchorOk)
        {
            anchor.Last = placement;
        }

        if (frameOk)
        {
            frame.Last = rotation;
        }

        anchor.HasLast = true;
        return true;
    }

    private void ApplyScale(ElementState state)
    {
        if (state.ScaleTrack == null)
        {
            return;
        }

        Vector4 value = Evaluate(state.ScaleTrack, state.ScaleMultiplier);
        state.Root.LocalScale = state.ScaleTrack.Kind == EffectTrackKind.Number
            ? new Vector3(value.X, value.X, value.X)
            : new Vector3(value.X, value.Y, value.Z);
    }

    private void ApplyVisible(ElementState state)
    {
        bool visible = state.VisibleTrack == null || Evaluate(state.VisibleTrack, 1f).X >= 0.5f;
        if (state.Render != null)
        {
            // Drawn by step from the state of the element; the entity stays visible until it is released (ADR-0378).
            state.Render.LogicVisible = visible;
        }
        else
        {
            state.Entity.IsVisible = visible;
        }
    }

    /// <summary>
    /// The orientation of <c>rotation_degrees</c> (and of a <c>rotation</c> track, ADR-0384): <c>CreateFromYawPitchRoll(Y, X, Z)</c>,
    /// the column-vector matrix Ry · Rx · Rz, so Z turns a vertex first, then X, then Y.
    /// </summary>
    internal static Quaternion ComposeRotation(Vector3 degrees)
        => Quaternion.CreateFromYawPitchRoll(
            MathHelper.ToRadians(degrees.Y),
            MathHelper.ToRadians(degrees.X),
            MathHelper.ToRadians(degrees.Z));

    // ADR-0384: the angles of the track are added axis by axis to rotation_degrees, composed again, and written at every step, with
    // the rotation the anchor keeps (follow: false included) applied after that of the element.
    private void ApplyRotation(ElementState state)
    {
        if (state.RotationTrack == null)
        {
            return;
        }

        Vector4 value = Evaluate(state.RotationTrack, state.RotationMultiplier);
        state.ElementOrientation = ComposeRotation(state.BaseRotationDegrees + new Vector3(value.X, value.Y, value.Z));
        state.Root.LocalOrientation = GetGivenOrientation(state) is { } given
            ? Quaternion.Concatenate(state.ElementOrientation, given)
            : state.ElementOrientation;
    }

    // ADR-0384: the image is counted from the activation of the element, after start_frame; the cell of the atlas comes from the
    // pages of the flipbook and is drawn by the UV transform of the draw, identity without a flipbook.
    private void ApplyFlipbook(ElementState state, double time)
    {
        VisualEffectMeshFlipbook flipbook = state.Flipbook;
        if (flipbook == null)
        {
            return;
        }

        double images = _stepsPerSecond > 0
            ? FloorNear((_step - state.ActivationStep) * flipbook.FramesPerSecond / _stepsPerSecond)
            : Math.Floor(Math.Max(0d, time - state.ActivationTime) * flipbook.FramesPerSecond);
        int cell = flipbook.GetCell(flipbook.StartFrame + (long)images);
        int columns = flipbook.Columns;
        int rows = flipbook.Rows;
        state.Draw.UvTransform = new Vector4(1f / columns, 1f / rows, cell % columns / (float)columns, cell / columns / (float)rows);
    }

    // ADR-0410: the time of the clip counted from the activation of the element. It goes on past the end of the clip, so that a clip
    // that loops is folded once it is drawn, after the interpolation between two steps.
    private void ApplyMorph(ElementState state, double time)
    {
        if (state.Morph is not { } morph)
        {
            return;
        }

        double age = _stepsPerSecond > 0 ? (_step - state.ActivationStep) / (double)_stepsPerSecond : Math.Max(0d, time - state.ActivationTime);
        state.Draw.MorphTime = morph.StartSeconds + age * morph.Speed;
    }

    // The floor of a number of images, a value within 1e-9 of a whole number counting as that number (as the particles).
    private static double FloorNear(double value)
    {
        double nearest = Math.Round(value, MidpointRounding.AwayFromZero);
        return Math.Abs(value - nearest) < 1e-9 ? nearest : Math.Floor(value);
    }

    // ADR-0396: the pivot of the model is the position of the anchor (offset and ground_height included) plus the track, in the axes
    // of the offset; written at every step from the placement the anchor keeps (follow: false included). Neither the scale nor
    // the orientation of the element moves it. Without a placement the element keeps its place, as without the track.
    private void ApplyPosition(ElementState state)
    {
        // An element on a path had its track added when it was placed (ADR-0411).
        if (state.PositionTrack == null || state.Path != null || state.Anchor is not { HasLast: true } anchor)
        {
            return;
        }

        state.Root.LocalPosition = anchor.Last.Position + EvaluatePivot(state);
    }

    private Vector3 EvaluatePivot(ElementState state)
    {
        Vector4 value = Evaluate(state.PositionTrack, state.PositionMultiplier);
        var pivot = new Vector3(value.X, value.Y, value.Z);
        return state.Anchor.OffsetInBoneSpace ? Vector3.Transform(pivot, state.Anchor.Last.Rotation) : pivot;
    }

    private void ApplyMesh(ElementState state, double time)
    {
        ApplyPosition(state);
        ApplyRotation(state);
        ApplyFlipbook(state, time);
        ApplyMorph(state, time);
        ApplyScale(state);
        ApplyVisible(state);
        StaticModelEffectDraw draw = state.Draw;
        if (state.UvOffsetTrack != null)
        {
            // ADR-0414: in texture sizes, not brought back to 0..1; the addressing of the material repeats or clamps.
            Vector4 offset = Evaluate(state.UvOffsetTrack, state.UvOffsetMultiplier);
            draw.UvTransform = new Vector4(1f, 1f, offset.X, offset.Y);
            if (state.Render != null)
            {
                state.Render.UvOffsetJumps = state.UvOffsetTrack.JumpsAtStep(_step, _stepsPerSecond);
            }
        }

        if (state.OpacityTrack != null)
        {
            draw.Opacity = Evaluate(state.OpacityTrack, state.OpacityMultiplier).X;
        }

        if (state.ColorTrack != null)
        {
            Vector4 color = Evaluate(state.ColorTrack, state.ColorMultiplier);
            draw.ColorMultiplier = new Vector3(color.X, color.Y, color.Z);
        }

        if (state.TintColorTrack != null)
        {
            Vector4 color = Evaluate(state.TintColorTrack, state.TintColorMultiplier);
            draw.BaseTintColor = new Vector3(color.X, color.Y, color.Z);
        }

        if (state.TintAmountTrack != null)
        {
            draw.BaseTintAmount = Evaluate(state.TintAmountTrack, state.TintAmountMultiplier).X;
        }

        if (state.BlendTrack != null)
        {
            draw.BlendMode = (RiggedMaterialBlendMode)(int)MathF.Round(Evaluate(state.BlendTrack, 1f).X);
        }
    }

    private void ApplyParticles(ElementState state)
    {
        ApplyScale(state);
        ApplyVisible(state);
        if (state.ColorTrack != null)
        {
            // ADR-0397: the HDR factor of every particle of the element, after the tint of the component.
            Vector4 color = Evaluate(state.ColorTrack, state.ColorMultiplier);
            state.Particles.ColorScale = new Vector3(color.X, color.Y, color.Z);
        }
        if (_stepsPerSecond > 0)
        {
            state.Particles.StepByOwner(_stepsPerSecond);
        }
        else if (_delta > 0f)
        {
            state.Particles.UpdateByOwner(_delta);
        }
    }

    private void ApplyGroupTint(ElementState state)
    {
        Vector4 color = Evaluate(state.TintColorTrack, state.TintColorMultiplier);
        float amount = Evaluate(state.TintAmountTrack, state.TintAmountMultiplier).X;
        _world.RuntimeSystems.RenderGroups.SetTint(state.GroupTint, new Vector3(color.X, color.Y, color.Z), amount);
    }

    private void ApplyScreenVeil(ElementState state)
    {
        if (state.Veil == null)
        {
            return;
        }

        Vector4 color = Evaluate(state.ColorTrack, state.ColorMultiplier);
        bool visible = state.VisibleTrack == null || Evaluate(state.VisibleTrack, 1f).X >= 0.5f;
        state.Veil.Color = new Vector3(color.X, color.Y, color.Z);
        state.Veil.Opacity = !visible ? 0f : state.OpacityTrack == null ? 1f : Evaluate(state.OpacityTrack, state.OpacityMultiplier).X;
    }

    private void ApplyBound(ElementState state)
    {
        if (state.TargetLost)
        {
            return;
        }

        if (!IsTargetInWorld(state))
        {
            state.TargetLost = true;
            return;
        }

        float opacity = state.OpacityTrack != null ? Evaluate(state.OpacityTrack, state.OpacityMultiplier).X : 1f;
        bool useImplicitBlend = state.BlendTrack == null && opacity < 1f;
        for (int index = 0; index < state.Meshes.Length; index++)
        {
            SkinnedMeshComponent mesh = state.Meshes[index];
            if (state.OpacityTrack != null)
            {
                mesh.Opacity = opacity;
            }

            if (state.TintColorTrack != null)
            {
                Vector4 color = Evaluate(state.TintColorTrack, state.TintColorMultiplier);
                mesh.BaseTintColor = new Vector3(color.X, color.Y, color.Z);
            }

            if (state.TintAmountTrack != null)
            {
                mesh.BaseTintAmount = Evaluate(state.TintAmountTrack, state.TintAmountMultiplier).X;
            }

            if (state.BlendTrack != null)
            {
                mesh.BlendModeOverride = (RiggedMaterialBlendMode)(int)MathF.Round(Evaluate(state.BlendTrack, 1f).X);
            }
            else if (useImplicitBlend)
            {
                var previousBlend = state.SavedBlend[index];
                mesh.BlendOverride = (RiggedMaterialBlendMode.Alpha,
                    state.LayeringTrack == null && (previousBlend.Mode == null || previousBlend.UseNearestFadedSurface));
            }
            else if (state.ImplicitBlendApplied)
            {
                mesh.BlendOverride = state.SavedBlend[index];
            }

            if (state.LayeringTrack != null)
            {
                mesh.BlendLayering = (SkinnedBlendLayering)(int)MathF.Round(Evaluate(state.LayeringTrack, 1f).X);
            }

            if (state.DissolveAmountTrack != null)
            {
                mesh.DissolveAmount = Evaluate(state.DissolveAmountTrack, state.DissolveAmountMultiplier).X;
            }

            if (state.DissolveEdgeColorTrack != null)
            {
                Vector4 edge = Evaluate(state.DissolveEdgeColorTrack, state.DissolveEdgeColorMultiplier);
                mesh.DissolveEdgeColor = new Vector3(edge.X, edge.Y, edge.Z);
            }

            if (state.DissolveEdgeWidthTrack != null)
            {
                mesh.DissolveEdgeWidth = Evaluate(state.DissolveEdgeWidthTrack, state.DissolveEdgeWidthMultiplier).X;
            }
        }

        state.ImplicitBlendApplied = useImplicitBlend;
        if (state.VisibleTrack != null)
        {
            state.Target.IsVisible = Evaluate(state.VisibleTrack, 1f).X >= 0.5f;
        }
    }

    // ---- Ending -------------------------------------------------------------------------------------------------

    private void End(bool deferDrawnElements)
    {
        _ended = true;

        // Last element first, so that two elements that touch the same property give back what each found.
        for (int index = _elements.Count - 1; index >= 0; index--)
        {
            EndElement(_elements[index], restore: true, deferDrawnElements);
        }

        EndCaptures(deferDrawnElements);
        ReleaseAsset();
    }

    private void ReleaseAsset()
    {
        AssetHandle?.Dispose();
        AssetHandle = null;
    }

    // Used by Start when it fails half way: nothing of the effect stays, and nothing it touched needs to be given back.
    private void Discard()
    {
        _ended = true;
        for (int index = _elements.Count - 1; index >= 0; index--)
        {
            EndElement(_elements[index], restore: false, deferDrawnElement: false);
        }

        EndCaptures(deferDrawnElements: false);
        ReleaseAsset();
    }

    private void EndElement(ElementState state, bool restore, bool deferDrawnElement)
    {
        ElementPhase phase = state.Phase;
        state.Phase = ElementPhase.Ended;
        if (phase == ElementPhase.Ended)
        {
            return;
        }

        state.EndStep = _step;

        if (state.Element.Type == VisualEffectElementType.BoundMeshes)
        {
            if (phase == ElementPhase.Active && restore && !state.TargetLost && IsTargetInWorld(state))
            {
                RestoreBound(state);
            }

            return;
        }

        if (state.Render is { } render)
        {
            // An element drawn on a clock stays until its last step was drawn (ADR-0378), unless it never showed.
            if (deferDrawnElement && phase == ElementPhase.Active
                && (state.Element.Type is VisualEffectElementType.GroupTint or VisualEffectElementType.ScreenVeil || IsInWorld(state.Entity)))
            {
                render.MarkEnded();
                _pendingReleases.Add(render);
            }
            else
            {
                render.Release();
            }

            return;
        }

        if (state.Element.Type == VisualEffectElementType.GroupTint)
        {
            _world.RuntimeSystems.RenderGroups.RemoveTint(state.GroupTint);
            return;
        }

        if (state.Element.Type == VisualEffectElementType.ScreenVeil)
        {
            _screenEffects?.RemoveVeil(state.Veil);
            return;
        }

        if (state.Entity != null && IsInWorld(state.Entity))
        {
            state.Entity.Destroy();
        }

        // Released at once: the samples go with the element (ADR-0380).
        state.TrailSamples?.Clear();
        state.ParticleHandle?.Dispose();
        state.ParticleHandle = null;
    }

    private static void RestoreBound(ElementState state)
    {
        var bound = (VisualEffectBoundMeshesElement)state.Element;
        if (bound.KeepAtEnd)
        {
            return;
        }

        for (int index = 0; index < state.Meshes.Length; index++)
        {
            SkinnedMeshComponent mesh = state.Meshes[index];
            if (state.OpacityTrack != null)
            {
                mesh.Opacity = state.SavedOpacity[index];
            }

            if (state.TintColorTrack != null)
            {
                mesh.BaseTintColor = state.SavedBaseTintColor[index];
            }

            if (state.TintAmountTrack != null)
            {
                mesh.BaseTintAmount = state.SavedBaseTintAmount[index];
            }

            if (state.BlendTrack != null || state.ImplicitBlendApplied)
            {
                mesh.BlendOverride = state.SavedBlend[index];
            }

            if (state.LayeringTrack != null)
            {
                mesh.BlendLayering = state.SavedLayering[index];
            }

            if (state.HasDissolveTrack)
            {
                SkinnedDissolve saved = state.SavedDissolve[index];
                mesh.DissolveAmount = saved.Amount;
                mesh.DissolveEdgeColor = saved.EdgeColor;
                mesh.DissolveEdgeWidth = saved.EdgeWidth;
                mesh.DissolveNoiseCells = saved.NoiseCells;
                mesh.DissolveSeed = saved.Seed;
            }
        }

        if (state.VisibleTrack != null)
        {
            state.Target.IsVisible = state.SavedVisible;
        }
    }

    // ---- State of an element ------------------------------------------------------------------------------------

    private enum ElementPhase
    {
        NotStarted,
        Active,
        Ended,
    }

    private readonly record struct AnchorPlacement(Vector3 Position, Quaternion Rotation);

    // The random stream and the previous rank of one bone walk of a play (ADR-0385), shared by the anchors that name it.
    private sealed class BoneWalkState(
        VisualEffectBoneWalk data, SkinnedMeshComponent mesh, SkeletonDefinition skeleton, int[] candidates, uint seed)
    {
        public VisualEffectBoneWalk Data { get; } = data;
        public SkinnedMeshComponent Mesh { get; } = mesh;
        public SkeletonDefinition Skeleton { get; } = skeleton;
        public int[] Candidates { get; } = candidates;
        public ParticleRandom Random = new(seed);
        public long Previous = data.Initial;
    }

    private sealed class AnchorState
    {
        public BoneWalkState Walk;
        public bool BoneDrawn;
        public int DrawnRank = -1;
        public bool HasFixed;
        public Vector3 Fixed;
        public CutsceneActionCoroutineFactory.SoundSource[] Sources;
        public bool Follow;
        public Vector3 Offset;
        public string Description;
        public bool HasLast;
        public AnchorPlacement Last;
        public bool LostWarned;
        public bool PoseFallbackWarned;
        public bool IsChild;
        public bool SampleStepStart;
        public bool InheritBoneRotation;
        public bool OffsetInBoneSpace;
        public EffectAnchorAxes Axes;
        public Vector3 Up;
        public float? GroundHeight;
        public EffectCameraAnchorData Camera;
        public bool IsOnImage;
        public bool RequireValidPlacement;

        /// <summary>True when the place of the element in the world is known at the drawing only.</summary>
        public bool IsPosedInView => Camera != null || IsOnImage;

        public bool RequiresBonePose => InheritBoneRotation || OffsetInBoneSpace;
        public bool HasExtendedPlacement => RequireValidPlacement || RequiresBonePose || GroundHeight.HasValue;
        public string ReadFailure => $"{Description} {(RequiresBonePose ? "cannot provide a valid rigid pose" : "cannot be read")}";

        public bool TryRead(World world, out AnchorPlacement placement, out bool usedLogicalFallback)
        {
            placement = default;
            usedLogicalFallback = false;
            Quaternion rotation = Quaternion.Identity;
            Vector3 position;
            if (RequiresBonePose)
            {
                // The joint of the bone, or the root of the target without a bone (ADR-0385); the axes from the root or its heading,
                // the position still from the bone (ADR-0396).
                if (!TryReadRigidFrame(world, out position, out rotation, out usedLogicalFallback)
                    || (Axes != EffectAnchorAxes.Bone && !TryReadRootAxes(out rotation)))
                {
                    return false;
                }
            }
            else if (!TryReadPosition(world, out position, out usedLogicalFallback))
            {
                return false;
            }

            position += OffsetInBoneSpace ? Vector3.Transform(Offset, rotation) : Offset;
            if (HasExtendedPlacement && !IsFinite(position))
            {
                return false;
            }

            if (GroundHeight is { } height)
            {
                position.Y = height;
            }

            placement = new AnchorPlacement(position, rotation);
            return true;
        }

        private bool TryReadPosition(World world, out Vector3 position, out bool usedLogicalFallback)
        {
            usedLogicalFallback = false;
            if (HasFixed)
            {
                position = Fixed;
                return true;
            }

            Vector3 sum = Vector3.Zero;
            for (int index = 0; index < Sources.Length; index++)
            {
                CutsceneActionCoroutineFactory.SoundSource source = Sources[index];
                if (!SourceIsInWorld(world, source.Entity) || (HasExtendedPlacement && source.Entity.ToBeRemoved))
                {
                    position = default;
                    return false;
                }

                if (SampleStepStart)
                {
                    var pose = ReadBonePose(source, out usedLogicalFallback);
                    if (pose == null || !ReferenceEquals(pose.Skeleton, source.Skeleton))
                    {
                        position = default;
                        return false;
                    }

                    sum += Vector3.Transform(pose.GetTransform(source.Joint).Translation, source.Mesh.WorldMatrixWithScale);
                }
                else
                {
                    if (!CutsceneActionCoroutineFactory.TryGetDrawnSourcePosition(source, out Vector3 sourcePosition))
                    {
                        position = default;
                        return false;
                    }

                    sum += sourcePosition;
                }
            }

            position = sum / Sources.Length;
            return true;
        }

        /// <summary>
        /// The rigid frame of the single source of a trail (ADR-0380) or of an anchor that inherits rotation or offsets in bone
        /// axes (ADR-0385): the joint of its bone in the chosen pose, or the root of its entity without a bone; scale and shear
        /// removed. False when the source left the world or gives no proper rotation.
        /// </summary>
        public bool TryReadRigidFrame(World world, out Vector3 position, out Quaternion rotation, out bool usedLogicalFallback)
        {
            position = default;
            rotation = default;
            usedLogicalFallback = false;
            CutsceneActionCoroutineFactory.SoundSource source = Sources[0];
            if (!SourceIsInWorld(world, source.Entity) || source.Entity.ToBeRemoved)
            {
                return false;
            }

            if (source.Mesh != null)
            {
                return TryReadRigidJoint(source, ReadBonePose(source, out usedLogicalFallback), out position, out rotation);
            }

            if (source.Entity.RootComponent is not { } root)
            {
                return false;
            }

            Matrix matrix = root.WorldMatrixWithScale;
            position = matrix.Translation;
            return IsFinite(position) && TryReadRigidRotation(matrix, out rotation);
        }

        /// <summary>
        /// The rigid rotation of the root of the resolved entity (ADR-0396), or only its heading about <see cref="Up"/>: the rotation
        /// about up by the signed angle from the projection of the world forward to the projection of the forward of the root.
        /// False when the root gives no proper rotation, or when a projection is shorter than 1e-6.
        /// </summary>
        public bool TryReadRootAxes(out Quaternion rotation)
        {
            rotation = default;
            if (Sources[0].Entity.RootComponent is not { } root || !TryReadRigidRotation(root.WorldMatrixWithScale, out rotation))
            {
                return false;
            }

            return Axes != EffectAnchorAxes.RootYaw || TryReduceToHeading(rotation, Up, out rotation);
        }

        private SkeletonPoseModel ReadBonePose(in CutsceneActionCoroutineFactory.SoundSource source, out bool usedLogicalFallback)
        {
            if (SampleStepStart && source.Mesh.StepStartAnchorPose is { } sample)
            {
                usedLogicalFallback = false;
                return sample;
            }

            usedLogicalFallback = SampleStepStart;
            return source.Mesh.CurrentModelPose;
        }

        private bool SourceIsInWorld(World world, Entity entity)
            => IsChild ? IsChildInWorld(world, entity) : CutsceneActionCoroutineFactory.IsEntityInWorld(world, entity);
    }

    // The path of an element between its two anchors (ADR-0411).
    private sealed class PathState(EffectPathData data, AnchorState end)
    {
        public EffectPathData Data { get; } = data;
        public AnchorState End { get; } = end;
        public Vector2 Arc;
        public Vector2 Wave;
        public EffectPathFrame Frame;
        public Quaternion Along;
        public bool Placed;
        public double PlacedTime;
        public double SpeedDuration;
        public bool HasArrived;
    }

    // A beam between its two anchors (ADR-0416).
    private sealed class BeamState(EffectBeamComponent component, AnchorState end)
    {
        public EffectBeamComponent Component { get; } = component;
        public AnchorState End { get; } = end;
        public bool Placed;
    }

    private sealed class VelocityFrameState(
        CutsceneActionCoroutineFactory.SoundSource source, bool isChild, bool follow, string readFailure)
    {
        public bool Follow { get; } = follow;
        public string ReadFailure { get; } = readFailure;
        public Quaternion Last;
        public bool LostWarned;

        public bool TryRead(World world, out Quaternion rotation)
        {
            rotation = default;
            Entity entity = source.Entity;
            if (entity.ToBeRemoved || !(isChild ? IsChildInWorld(world, entity) : CutsceneActionCoroutineFactory.IsEntityInWorld(world, entity)))
            {
                return false;
            }

            return source.Mesh != null
                ? TryReadRigidJoint(source, source.Mesh.CurrentModelPose, out _, out rotation)
                : entity.RootComponent is { } root && TryReadRigidRotation(root.WorldMatrixWithScale, out rotation);
        }
    }

    private static bool TryReadRigidJoint(in CutsceneActionCoroutineFactory.SoundSource source, SkeletonPoseModel pose, out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = default;
        if (pose == null || !ReferenceEquals(pose.Skeleton, source.Skeleton) || !ReferenceEquals(source.Mesh.Owner, source.Entity))
        {
            return false;
        }

        Matrix joint = pose.GetTransform(source.Joint) * source.Mesh.WorldMatrixWithScale;
        position = joint.Translation;
        return IsFinite(position) && TryReadRigidRotation(joint, out rotation);
    }

    /// <summary>The heading of <paramref name="rotation"/> about <paramref name="up"/> (a unit vector), ADR-0396.</summary>
    internal static bool TryReduceToHeading(Quaternion rotation, Vector3 up, out Quaternion heading)
    {
        heading = default;
        Vector3 forward = Vector3.Transform(Vector3.Forward, rotation);
        Vector3 projected = forward - up * Vector3.Dot(forward, up);
        Vector3 reference = Vector3.Forward - up * Vector3.Dot(Vector3.Forward, up);
        if (projected.Length() < 1e-6f || reference.Length() < 1e-6f)
        {
            return false;
        }

        projected.Normalize();
        reference.Normalize();
        float angle = MathF.Atan2(Vector3.Dot(Vector3.Cross(reference, projected), up), Vector3.Dot(reference, projected));
        heading = Quaternion.CreateFromAxisAngle(up, angle);
        return true;
    }

    private static bool TryReadRigidRotation(Matrix matrix, out Quaternion rotation)
    {
        rotation = default;
        if (!TryNormalize(matrix.Right, out var right) || !TryNormalize(matrix.Up, out var up)
            || !TryNormalize(matrix.Backward, out var back))
        {
            return false;
        }

        // Preserve up under shear. A collapsed or reflected basis does not give a proper rotation.
        Vector3 rigidRight = Vector3.Cross(up, back);
        if (Vector3.Dot(right, rigidRight) <= 1e-6f)
        {
            return false;
        }

        rigidRight.Normalize();
        var rigid = Matrix.Identity;
        rigid.Right = rigidRight;
        rigid.Up = up;
        rigid.Backward = Vector3.Cross(rigidRight, up);
        rotation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(rigid));
        return true;
    }

    private static bool TryNormalize(Vector3 axis, out Vector3 unit)
    {
        float scale = Math.Max(Math.Abs(axis.X), Math.Max(Math.Abs(axis.Y), Math.Abs(axis.Z)));
        if (!(scale > 0f) || !IsFinite(axis))
        {
            unit = default;
            return false;
        }

        unit = Vector3.Normalize(new Vector3(axis.X / scale, axis.Y / scale, axis.Z / scale));
        return true;
    }

    private static bool IsFinite(Vector3 value) =>
        float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

    private sealed class ElementState
    {
        public ElementState(VisualEffectElement element, int index)
        {
            Element = element;
            Index = index;
        }

        public VisualEffectElement Element { get; }

        public int Index { get; }

        public double Start;
        public double End;
        public ElementPhase Phase;

        public EffectTrack ScaleTrack;
        public EffectTrack ColorTrack;
        public EffectTrack OpacityTrack;
        public EffectTrack TintColorTrack;
        public EffectTrack TintAmountTrack;
        public EffectTrack BlendTrack;
        public EffectTrack LayeringTrack;
        public EffectTrack VisibleTrack;
        public EffectTrack RotationTrack;
        public EffectTrack PositionTrack;
        public EffectTrack UvOffsetTrack;
        public EffectTrack PathProgressTrack;
        public EffectTrack VisibleLengthTrack;
        public float RotationMultiplier = 1f;
        public float PositionMultiplier = 1f;
        public float UvOffsetMultiplier = 1f;
        public float PathProgressMultiplier = 1f;
        public float VisibleLengthMultiplier = 1f;
        public EffectTrack DissolveAmountTrack;
        public EffectTrack DissolveEdgeColorTrack;
        public EffectTrack DissolveEdgeWidthTrack;
        public float ScaleMultiplier = 1f;
        public float ColorMultiplier = 1f;
        public float OpacityMultiplier = 1f;
        public float TintColorMultiplier = 1f;
        public float TintAmountMultiplier = 1f;
        public float DissolveAmountMultiplier = 1f;
        public float DissolveEdgeColorMultiplier = 1f;
        public float DissolveEdgeWidthMultiplier = 1f;

        public bool HasDissolveTrack => DissolveAmountTrack != null || DissolveEdgeColorTrack != null || DissolveEdgeWidthTrack != null;

        // Mesh and particles elements.
        public AnchorState Anchor;
        public PathState Path;
        public BeamState Beam;
        public AnchorState EndAnchor => Path?.End ?? Beam?.End;
        public VelocityFrameState VelocityFrame;
        public Quaternion ElementOrientation = Quaternion.Identity;
        public Vector3 BaseRotationDegrees;
        public VisualEffectMeshFlipbook Flipbook;
        public VisualEffectMeshMorph Morph;
        public int ActivationStep;
        public double ActivationTime;
        public Entity Entity;
        public SceneComponent Root;
        public StaticModelEffectDraw Draw;
        public ParticleSystemComponent Particles;
        public AssetHandle<ParticleEffectAsset> ParticleHandle;
        public EffectElementRenderState Render;

        // Bound meshes elements.
        public Entity Target;
        public bool TargetIsChild;
        public SkinnedMeshComponent[] Meshes;
        public bool TargetLost;
        public bool ImplicitBlendApplied;
        public float[] SavedOpacity;
        public Vector3[] SavedBaseTintColor;
        public float[] SavedBaseTintAmount;
        public (RiggedMaterialBlendMode? Mode, bool UseNearestFadedSurface)[] SavedBlend;
        public SkinnedBlendLayering[] SavedLayering;
        public SkinnedDissolve[] SavedDissolve;
        public bool SavedVisible;

        // Trail elements (ADR-0380).
        public VisualEffectTrailElement Trail;
        public EffectTrailSamples TrailSamples;
        public EffectTrailComponent TrailComponent;

        /// <summary>The element a line follows (ADR-0409); null for a line that follows its anchor, and for the other elements.</summary>
        public ElementState Source;

        /// <summary>The step the logic of the element ended at.</summary>
        public int EndStep = -1;

        // The tint of a render group (ADR-0436).
        public RenderGroupTintHandle GroupTint;

        /// <summary>The veil of a screen_veil element; null for the others, and without a screen effect service.</summary>
        public ScreenVeil Veil;
    }
}
