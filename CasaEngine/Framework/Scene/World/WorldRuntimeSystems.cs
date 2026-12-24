using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.CameraOcclusion;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Framework.Scripting.Coroutines;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.World;

public sealed class WorldRuntimeSystems
{
    private readonly World _world;
    private readonly List<CutsceneDirector> _extraCutsceneDirectors = [];
    private readonly List<RenderInterpolationClock> _renderInterpolationClocks = [];
    private readonly List<TargetGroupCameraComponent> _targetGroupCameras = [];
    private int _walkDepth;

    /// <summary>True when the time scale of the last update was zero: the held sounds of the plays on the time of the world are paused (ADR-0419).</summary>
    internal bool IsTimeStopped { get; private set; }

    public WorldRuntimeSystems(World world)
    {
        _world = world;
        CharacterMotion = new CharacterMotionSystem(world);
        CutsceneDirector = new CutsceneDirector(world);
        CameraShakes = new CameraShakeSystem(world);
    }

    public CharacterMotionSystem CharacterMotion { get; }
    public CoroutineManager CoroutineManager { get; } = new();
    public CutsceneDirector CutsceneDirector { get; }

    /// <summary>The camera occluders of the world, tested in each view it is drawn in (ADR-0394).</summary>
    public CameraOccluderSystem CameraOccluders { get; } = new();

    /// <summary>The shakes of the cameras of the world (ADR-0417).</summary>
    public CameraShakeSystem CameraShakes { get; }

    /// <summary>The render groups of the world and their tints (ADR-0436).</summary>
    public RenderGroupSystem RenderGroups { get; } = new();

    /// <summary>
    /// Creates a cutscene director in addition to <see cref="CutsceneDirector"/>, so that the world plays several cutscenes
    /// at once (ADR-0302). Each director plays one cutscene with the guarantees of the world's own: the world advances its
    /// play clock at every update, and <see cref="Clear"/> stops it. Release it with <see cref="ReleaseCutsceneDirector"/>
    /// when the game is done with it. A handler may call this during an update: the new director is neither advanced nor
    /// stopped by the pass in progress.
    /// </summary>
    public CutsceneDirector CreateCutsceneDirector()
    {
        var director = new CutsceneDirector(_world);
        _extraCutsceneDirectors.Add(director);
        return director;
    }

    /// <summary>
    /// Creates a cutscene director in addition to <see cref="CutsceneDirector"/>, on a clock the game advances (ADR-0304):
    /// the world never advances it, <see cref="Cutscenes.CutsceneDirector.Step"/> does, by one step of
    /// 1 / <paramref name="stepsPerSecond"/> seconds. <see cref="Clear"/> stops it and <see cref="ReleaseCutsceneDirector"/>
    /// releases it, as for the directors of <see cref="CreateCutsceneDirector()"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="stepsPerSecond"/> is not positive.</exception>
    public CutsceneDirector CreateCutsceneDirector(int stepsPerSecond)
    {
        var director = new CutsceneDirector(_world, stepsPerSecond);
        _extraCutsceneDirectors.Add(director);
        return director;
    }

    /// <summary>Creates a game-driven director that can sample clip poses for camera bone anchors.</summary>
    public CutsceneDirector CreateCutsceneDirector(int stepsPerSecond, bool sampleClipAnchorPoses)
    {
        var director = new CutsceneDirector(_world, stepsPerSecond, sampleClipAnchorPoses);
        _extraCutsceneDirectors.Add(director);
        return director;
    }

    /// <summary>
    /// Stops a director created by <see cref="CreateCutsceneDirector()"/> or <see cref="CreateCutsceneDirector(int)"/> at once, which raises its Ended, and unregisters it:
    /// at once outside an update or a clear, at the end of the pass in progress otherwise (the pass skips it).
    /// </summary>
    /// <exception cref="ArgumentException">The director is the world's own, was not created by this world, or was already released.</exception>
    public void ReleaseCutsceneDirector(CutsceneDirector director)
    {
        ArgumentNullException.ThrowIfNull(director);
        if (ReferenceEquals(director, CutsceneDirector))
        {
            throw new ArgumentException("The cutscene director of the world itself cannot be released.", nameof(director));
        }

        if (director.IsReleased || !_extraCutsceneDirectors.Contains(director))
        {
            throw new ArgumentException("This cutscene director was not created by this world, or was already released.", nameof(director));
        }

        director.IsReleased = true;
        director.Stop();
        director.StopEffects();
        director.DetachRenderAttachedRoots();
        if (_walkDepth == 0)
        {
            _extraCutsceneDirectors.Remove(director);
        }
    }

    /// <summary>Creates a clock with deferred skinned pose capture (ADR-0350).</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nominalStepSeconds"/> is not a positive finite number.</exception>
    public RenderInterpolationClock CreateRenderInterpolationClock(double nominalStepSeconds)
    {
        return CreateRenderInterpolationClock(nominalStepSeconds, captureSkinnedPosesSynchronously: false);
    }

    /// <summary>
    /// Creates a render interpolation clock for a logic that steps every <paramref name="nominalStepSeconds"/> seconds
    /// (ADR-0350). The world advances it with the time of each of its updates unless its
    /// <see cref="RenderInterpolationClock.AdvancesWithWorld"/> is false; the game opens its render scope around drawing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="nominalStepSeconds"/> is not a positive finite number.</exception>
    /// <param name="nominalStepSeconds">The step of the logic, used as the interval until two steps were committed.</param>
    /// <param name="captureSkinnedPosesSynchronously">
    /// Capture skinned poses at the root commit. Use only if logic finalizes the root and skeleton before each commit and reset.
    /// </param>
    public RenderInterpolationClock CreateRenderInterpolationClock(double nominalStepSeconds, bool captureSkinnedPosesSynchronously)
    {
        var clock = new RenderInterpolationClock(nominalStepSeconds, captureSkinnedPosesSynchronously);
        _renderInterpolationClocks.Add(clock);
        return clock;
    }

    /// <summary>
    /// Unregisters a clock created by <see cref="CreateRenderInterpolationClock(double)"/>: the world no longer advances nor draws it.
    /// Released while it is drawn, its render scope is closed at once, so it never stays open for the logic.
    /// </summary>
    /// <exception cref="ArgumentException">The clock was not created by this world, or was already released.</exception>
    public void ReleaseRenderInterpolationClock(RenderInterpolationClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (!_renderInterpolationClocks.Remove(clock))
        {
            throw new ArgumentException("This render interpolation clock was not created by this world, or was already released.", nameof(clock));
        }

        while (clock.IsRenderScopeOpen)
        {
            clock.CloseRenderScope();
        }
    }

    /// <summary>The render interpolation clocks of the world, in creation order.</summary>
    public IReadOnlyList<RenderInterpolationClock> RenderInterpolationClocks => _renderInterpolationClocks;

    /// <summary>Opens the render scope of every clock of the world (ADR-0350); <see cref="CloseRenderScopes"/> closes them.</summary>
    public void OpenRenderScopes()
    {
        for (int index = 0; index < _renderInterpolationClocks.Count; index++)
        {
            _renderInterpolationClocks[index].OpenRenderScope();
        }
    }

    /// <summary>Closes the scopes opened by <see cref="OpenRenderScopes"/>.</summary>
    public void CloseRenderScopes()
    {
        for (int index = 0; index < _renderInterpolationClocks.Count; index++)
        {
            RenderInterpolationClock clock = _renderInterpolationClocks[index];
            if (clock.IsRenderScopeOpen)
            {
                clock.CloseRenderScope();
            }
        }
    }

    /// <summary>
    /// Advances the clocks whose <see cref="RenderInterpolationClock.AdvancesWithWorld"/> is true by the time of the frame.
    /// The world calls it first in its update, before its gameplay mode, its systems and its entities, so that a step any of
    /// them commits during the update is dated at its time.
    /// </summary>
    public void AdvanceRenderInterpolationClocks(FrameTime frameTime)
    {
        for (int index = 0; index < _renderInterpolationClocks.Count; index++)
        {
            RenderInterpolationClock clock = _renderInterpolationClocks[index];
            if (clock.AdvancesWithWorld)
            {
                clock.Advance(frameTime.DeltaTime);
            }
        }
    }

    public void Update(FrameTime frameTime)
    {
        // Before the coroutines, so that a sound one of them starts in this update is already held.
        IsTimeStopped = frameTime.TimeScale == 0f;

        // Coroutines issue the motion requests that CharacterMotion consumes, so they must run
        // first: in the reverse order a request issued on frame N only takes effect on frame N+1.
        int playToken = CutsceneDirector.PlayToken;
        _walkDepth++;
        try
        {
            // The pass walks up to the count read here: a director created by a handler is not advanced by this pass, and
            // the list does not shrink during it, so an index stays the same director.
            int extraCount = _extraCutsceneDirectors.Count;
            for (int index = 0; index < extraCount; index++)
            {
                CutsceneDirector extra = _extraCutsceneDirectors[index];
                extra.PreUpdateToken = extra.PlayToken;
            }

            CoroutineManager.Update(new CoroutineUpdateContext(frameTime));
            CutsceneDirector.AdvancePlayClock(playToken, frameTime.DeltaTime);
            for (int index = 0; index < extraCount; index++)
            {
                CutsceneDirector extra = _extraCutsceneDirectors[index];
                // A director on a game-driven clock advances only by its own Step (ADR-0304).
                if (!extra.IsReleased && !extra.IsManualClock)
                {
                    extra.AdvancePlayClock(extra.PreUpdateToken, frameTime.DeltaTime);
                }
            }
        }
        finally
        {
            EndWalk();
        }

        CharacterMotion.Update(frameTime);
    }

    /// <summary>
    /// Poses the camera shots, advances the visual effects (ADR-0351 P8) and follows the held sounds (ADR-0419) of the directors
    /// the world advances (ADR-0355 P7), then advances the camera shakes of the game (ADR-0417). The world calls it at the end of its update,
    /// after its entities, so that a camera that follows a bone reads the bone of this update. A director on a game-driven clock
    /// poses its shots in its own <see cref="Cutscenes.CutsceneDirector.Step"/>.
    /// </summary>
    public void PoseCameraShots(FrameTime frameTime)
    {
        CutsceneDirector.PoseCameraShots(frameTime.DeltaTime);
        CutsceneDirector.AdvanceEffects(frameTime.DeltaTime);
        CutsceneDirector.RefreshHeldSounds();
        for (int index = 0; index < _extraCutsceneDirectors.Count; index++)
        {
            CutsceneDirector extra = _extraCutsceneDirectors[index];
            if (!extra.IsReleased && !extra.IsManualClock)
            {
                extra.PoseCameraShots(frameTime.DeltaTime);
                extra.AdvanceEffects(frameTime.DeltaTime);
                extra.RefreshHeldSounds();
            }
            else if (!extra.IsReleased)
            {
                // Its own Step follows its sounds, but a world that wakes lets them go without waiting for it.
                extra.RefreshHeldSoundPause();
            }
        }

        CameraShakes.Update(frameTime.DeltaTime);
    }

    /// <summary>
    /// Gives the held sounds of every director the pause of the moment (ADR-0419), for a world that falls asleep and is not
    /// updated any more. A world that wakes does it at the end of its next update, which knows the time scale.
    /// </summary>
    internal void RefreshHeldSoundPauses()
    {
        CutsceneDirector.RefreshHeldSoundPause();
        for (int index = 0; index < _extraCutsceneDirectors.Count; index++)
        {
            _extraCutsceneDirectors[index].RefreshHeldSoundPause();
        }
    }

    /// <summary>A group camera registers while it is active in the world.</summary>
    internal void RegisterTargetGroupCamera(TargetGroupCameraComponent camera) => _targetGroupCameras.Add(camera);

    internal void UnregisterTargetGroupCamera(TargetGroupCameraComponent camera) => _targetGroupCameras.Remove(camera);

    /// <summary>
    /// Poses the cameras that frame a group of entities. The world calls it after its entities, so that the framing reads the
    /// place of every target in this update whatever their order. <paramref name="elapsedTime"/> is zero during a pause.
    /// </summary>
    internal void PoseTargetGroupCameras(float elapsedTime)
    {
        for (int index = 0; index < _targetGroupCameras.Count; index++)
        {
            _targetGroupCameras[index].PoseCamera(elapsedTime);
        }
    }

    /// <summary>
    /// True when a director on a game-driven clock holds the camera with a shot. It poses the shot in its own step, not after the
    /// group cameras as the directors the world advances do.
    /// </summary>
    internal bool IsHeldByManualCameraShot(PerspectiveCameraComponent camera)
    {
        for (int index = 0; index < _extraCutsceneDirectors.Count; index++)
        {
            CutsceneDirector extra = _extraCutsceneDirectors[index];
            if (!extra.IsReleased && extra.IsManualClock && extra.HasLiveCameraShot(camera))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Tells the cutscene directors that the root of an entity was translated with its group (ADR-0323).</summary>
    internal void ShiftTransformTracks(Entity entity, Vector3 offset)
    {
        CutsceneDirector.ShiftTransformTrack(entity, offset);
        for (int index = 0; index < _extraCutsceneDirectors.Count; index++)
        {
            _extraCutsceneDirectors[index].ShiftTransformTrack(entity, offset);
        }
    }

    public void Clear()
    {
        CharacterMotion.Clear();
        _walkDepth++;
        try
        {
            int extraCount = _extraCutsceneDirectors.Count;
            for (int index = 0; index < extraCount; index++)
            {
                CutsceneDirector extra = _extraCutsceneDirectors[index];
                if (!extra.IsReleased)
                {
                    extra.Stop();
                    extra.StopEffects();
                }
            }

            CutsceneDirector.Stop();
            CutsceneDirector.StopEffects();
        }
        finally
        {
            EndWalk();
        }

        CoroutineManager.StopAllCoroutines();
        CameraShakes.Clear();
        RenderGroups.Clear();
    }

    /// <summary>Ends a pass over the extra directors; the outermost one removes those released during it.</summary>
    private void EndWalk()
    {
        _walkDepth--;
        if (_walkDepth > 0)
        {
            return;
        }

        for (int index = _extraCutsceneDirectors.Count - 1; index >= 0; index--)
        {
            if (_extraCutsceneDirectors[index].IsReleased)
            {
                _extraCutsceneDirectors.RemoveAt(index);
            }
        }
    }
}