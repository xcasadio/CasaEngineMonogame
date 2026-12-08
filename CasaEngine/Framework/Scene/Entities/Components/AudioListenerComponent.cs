using System.ComponentModel;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Spatial;
using Microsoft.Xna.Framework;
using NumericsVector3 = System.Numerics.Vector3;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// The listening point of the audio: it pushes its world pose to the <see cref="AudioService"/> (decisions D8, P35).
/// </summary>
/// <remarks>
/// With several listeners the last registered one is the active one. The listener registers in <see cref="EntityComponent.OnEnable"/>
/// and is removed in <see cref="EntityComponent.OnDisable"/> (ADR-0257): it is registered while it is active in its world
/// (<see cref="EntityComponent.IsActiveInWorld"/>), so not while its entity or an ancestor entity is disabled, nor before
/// its entity has entered a world, nor once it has left it. <see cref="Detach"/> removes it too, for a component that is
/// detached without having been active.
/// Without any listener the spatial sounds play neutral. The pose is read as described in <see cref="AudioScenePose"/>.
/// The component asks for a tick every frame (see <see cref="ApplyEntityPolicyDefaults"/>): the pose is pushed from
/// <see cref="Update"/>, and only when it changed (the Doppler velocity is derived from the poses pushed).
/// </remarks>
[DisplayName("Audio Listener")]
public class AudioListenerComponent : SceneComponent, IEntityPolicyDefaultsProvider
{
    private AudioService _audioService;
    private AudioService _boundService;
    private bool _isRegistered;
    private NumericsVector3 _lastPosition;
    private NumericsVector3 _lastForward;
    private NumericsVector3 _lastUp;

    public AudioListenerComponent()
    {
    }

    /// <summary>Additive constructor for callers assigning a deterministic id (see <see cref="ObjectBase(Guid)"/>).</summary>
    public AudioListenerComponent(Guid id) : base(id)
    {
    }

    public AudioListenerComponent(AudioListenerComponent other) : base(other)
    {
    }

    /// <summary>True while this component is registered as a listener of the audio service.</summary>
    public bool IsRegistered => _isRegistered;

    /// <summary>Draws nothing: its box only marks its place (ADR-0274).</summary>
    internal override bool DrawsContent => false;

    public override AudioListenerComponent Clone() => new(this);

    public override void InitializeWithWorld(World.World world)
    {
        base.InitializeWithWorld(world);

        // A listener left in the service of the previous entry would stay active there: it is removed before another
        // service is taken (audit L33). The same service keeps its listener, which Synchronize refreshes.
        var audioService = world?.Game?.AudioSystemComponent?.Service ?? _boundService;
        if (!ReferenceEquals(_audioService, audioService))
        {
            _audioService?.RemoveListener(this);
            _isRegistered = false;
        }

        _audioService = audioService;

        // The registration is OnEnable's (ADR-0257). A component that is already active when it is initialized again
        // (a game calling InitializeWithWorld on a live component) has no OnEnable coming, so it takes its place in the
        // service it has just resolved.
        if (IsActiveInWorld)
        {
            Synchronize();
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        Synchronize();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        Unregister();
    }

    public override void Update(float elapsedTime)
    {
        // The children and the world matrix first, then the pose of this frame.
        base.Update(elapsedTime);
        Synchronize();
    }

    /// <summary>
    /// The listener is shifted with the entity (ADR-0290): its pose and the position its velocity is measured from move by the
    /// same vector, so the jump is not heard as a speed (no Doppler spike on the sounds that are not shifted), and the pose the
    /// component compares with follows, so a still listener pushes nothing.
    /// </summary>
    internal override void OnEntityShifted(Vector3 offset)
    {
        base.OnEntityShifted(offset);

        if (!_isRegistered || _audioService == null)
        {
            return;
        }

        var shift = new NumericsVector3(offset.X, offset.Y, offset.Z);
        _audioService.ShiftListener(this, shift);
        _lastPosition += shift;
    }

    public override void Detach()
    {
        Unregister();
        base.Detach();
    }

    public override BoundingBox GetBoundingBox() => AudioScenePose.GetBoundingBox(this);

    /// <summary>Like an entity holding a render projection, an entity holding a listener ticks every frame.</summary>
    public void ApplyEntityPolicyDefaults(Entity owner, ref EntityPolicyDefaultsBuilder defaults)
    {
        defaults.Apply(EntityPolicySet.DynamicDefault);
    }

    /// <summary>Test seam: the service used when the world has none, registering at once when the component is already active.</summary>
    internal void BindServiceForTests(AudioService service)
    {
        _boundService = service;
        _audioService = service;
        Synchronize();
    }

    private void Unregister()
    {
        _audioService?.RemoveListener(this);
        _isRegistered = false;
    }

    /// <summary>
    /// Registers the listener, or pushes its pose when it is new or changed. Only an active component is registered
    /// (<see cref="EntityComponent.IsActiveInWorld"/>); leaving it is <see cref="OnDisable"/>'s.
    /// </summary>
    private void Synchronize()
    {
        if (_audioService == null || !IsActiveInWorld)
        {
            return;
        }

        AudioScenePose.GetWorldPose(this, out var position, out var forward, out var up);

        if (_isRegistered && position == _lastPosition && forward == _lastForward && up == _lastUp)
        {
            return;
        }

        _lastPosition = position;
        _lastForward = forward;
        _lastUp = up;
        _isRegistered = true;
        _audioService.SetListener(this, AudioListenerPose.Create(position, forward, up));
    }
}
