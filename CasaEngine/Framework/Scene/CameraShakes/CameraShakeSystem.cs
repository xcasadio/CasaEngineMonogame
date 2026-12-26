using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;

namespace CasaEngine.Framework.Scene.CameraShakes;

/// <summary>
/// The camera shakes of a world (ADR-0417). A shake offsets the view of its camera and never its transform, so a track, a shot or
/// a behaviour poses the camera as if nothing shook, and the end of the shake gives back exactly its view. The shakes of a camera
/// add up. Nothing is saved.
/// </summary>
/// <remarks>Nothing is allocated once the pool of shakes is warm.</remarks>
public sealed class CameraShakeSystem
{
    private readonly World.World _world;
    private readonly List<CameraShake> _shakes = [];
    private readonly Stack<CameraShake> _pool = new();

    internal CameraShakeSystem(World.World world)
    {
        _world = world;
    }

    /// <summary>The number of shakes on the cameras of the world.</summary>
    public int Count => _shakes.Count;

    /// <summary>
    /// Shakes a camera of the world, on the time of the world: a stopped time holds the offset. The shake leaves the camera at its
    /// end, with <see cref="Stop"/>, when the camera leaves the world or when the world is cleared.
    /// </summary>
    /// <exception cref="ArgumentException">The camera is not in this world, or the settings are not valid (the message says why).</exception>
    public CameraShakeHandle Start(PerspectiveCameraComponent camera, in CameraShakeSettings settings)
        => Start(camera, in settings, advancesWithWorld: true, clock: null);

    /// <summary>Removes a shake at once. False, without effect, for a stale handle.</summary>
    public bool Stop(CameraShakeHandle handle)
    {
        if (!Holds(handle))
        {
            return false;
        }

        _shakes.Remove(handle.Shake);
        GiveBack(handle.Shake);
        return true;
    }

    /// <summary>Starts a shake whose time a cutscene gives with <see cref="SetTime"/>, drawn on the render clock of its director.</summary>
    internal CameraShakeHandle StartDriven(PerspectiveCameraComponent camera, in CameraShakeSettings settings, RenderInterpolationClock clock)
        => Start(camera, in settings, advancesWithWorld: false, clock);

    /// <summary>Gives its time to a shake of <see cref="StartDriven"/>. False, without effect, for a stale handle.</summary>
    internal bool SetTime(CameraShakeHandle handle, double seconds)
    {
        if (!Holds(handle))
        {
            return false;
        }

        handle.Shake.SetTime(seconds);
        if (handle.Shake.IsDone)
        {
            Stop(handle);
        }

        return true;
    }

    /// <summary>Ends a shake: at once without a render clock, after the drawing of its last step with one.</summary>
    internal void End(CameraShakeHandle handle)
    {
        if (!Holds(handle))
        {
            return;
        }

        handle.Shake.End();
        if (handle.Shake.IsDone)
        {
            Stop(handle);
        }
    }

    /// <summary>
    /// Advances the shakes of the game and forgets those that are over or whose camera left the world. The world calls it at the
    /// end of its update.
    /// </summary>
    internal void Update(float elapsedSeconds)
    {
        int kept = 0;
        for (int index = 0; index < _shakes.Count; index++)
        {
            CameraShake shake = _shakes[index];
            if (shake.AdvancesWithWorld)
            {
                if (shake.HasStarted)
                {
                    shake.SetTime(shake.Time + elapsedSeconds);
                }

                shake.HasStarted = true;
            }

            if (shake.IsDone || !IsInWorld(shake.Camera))
            {
                GiveBack(shake);
                continue;
            }

            _shakes[kept++] = shake;
        }

        _shakes.RemoveRange(kept, _shakes.Count - kept);
    }

    /// <summary>Removes every shake, when the world is cleared.</summary>
    internal void Clear()
    {
        for (int index = 0; index < _shakes.Count; index++)
        {
            GiveBack(_shakes[index]);
        }

        _shakes.Clear();
    }

    private CameraShakeHandle Start(PerspectiveCameraComponent camera, in CameraShakeSettings settings, bool advancesWithWorld, RenderInterpolationClock clock)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (!IsInWorld(camera))
        {
            throw new ArgumentException("The camera is not in this world.", nameof(camera));
        }

        if (settings.GetError() is { } error)
        {
            throw new ArgumentException(error, nameof(settings));
        }

        if (!_pool.TryPop(out CameraShake shake))
        {
            shake = new CameraShake { System = this };

            // Every shake has its place in the pool, so removing one allocates nothing.
            _pool.EnsureCapacity(_shakes.Count + 1);
        }

        shake.Take(camera, in settings, advancesWithWorld, clock);
        _shakes.Add(shake);
        return new CameraShakeHandle(shake, shake.Generation);
    }

    private bool IsInWorld(CameraComponent camera)
        => camera.Owner is { } owner && CutsceneActionCoroutineFactory.IsEntityInWorld(_world, owner);

    private bool Holds(CameraShakeHandle handle) => handle.IsValid && ReferenceEquals(handle.Shake.System, this);

    private void GiveBack(CameraShake shake)
    {
        shake.GiveBack();
        _pool.Push(shake);
    }
}
