using System.ComponentModel;
using System.Diagnostics;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Plays a particle effect asset. The effect follows the activity of the component (ADR-0257): it is stopped, with its
/// particles cleared, in <see cref="EntityComponent.OnDisable"/> (the entity or a parent entity is disabled, the entity
/// leaves the world), and in <see cref="EntityComponent.OnEnable"/> it starts again from the beginning when
/// <see cref="PlayOnStart"/> is true; it stays stopped otherwise. The runtime and the asset hold are built in
/// <see cref="InitializeWithWorld"/> and given back in <see cref="Detach"/>, which do not play. An entity that enters the
/// world disabled plays nothing.
/// </summary>
[DisplayName("Particle System")]
public class ParticleSystemComponent : SceneComponent
{
    private ParticleEffectAsset _particleEffectAsset;

    // ADR-0037: the particle effect asset is shared, held through a counted handle for as long as this
    // component references it (loaded through ParticleEffectAssetId) and given back in
    // ReleaseParticleEffectAssetHandle. An asset handed directly to SetParticleEffectAsset is not
    // acquired here: the caller owns it.
    private AssetHandle<ParticleEffectAsset> _particleEffectAssetHandle;
    private ParticleRuntimeInstance _runtimeInstance;
    private ParticleRendererComponent _particleRendererComponent;
    private ParticleRendererComponent _reservedRenderer;
    private int _reservedPackets;
    private int _reservedQuads;
    private int _reservedExplicitQuads;
    private readonly List<ParticleRenderPacket> _renderPackets = new(64);
    private float _simulationSpeed = 1.0f;
    private float _emissionScale = 1.0f;
    private int _lastUpdateSequence = -1;

    public Guid ParticleEffectAssetId { get; set; } = Guid.Empty;

    public bool PlayOnStart { get; set; } = true;

    /// <summary>
    /// Null, the default, lets each emitter loop as its effect says; true or false imposes it on every emitter (ADR-0584).
    /// Read when the runtime is built.
    /// </summary>
    [DisplayName("Looping")]
    public bool? LoopingOverride { get; set; }

    public bool SimulateInEditor { get; set; } = true;

    /// <summary>
    /// When true, the world no longer advances the effect in <see cref="Update"/>: whoever owns the component advances it
    /// with <see cref="UpdateByOwner"/> (elapsed time) or <see cref="StepByOwner"/> (whole steps of a game-driven clock).
    /// Drawing, bounds and everything else are unchanged. A runtime value: it is neither saved nor copied.
    /// </summary>
    public bool OwnerDriven { get; set; }

    public float SimulationSpeed
    {
        get => _simulationSpeed;
        set
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Simulation speed must be finite and non-negative.");
            }

            _simulationSpeed = value;
            if (_runtimeInstance != null)
            {
                _runtimeInstance.SimulationSpeed = value;
            }
        }
    }

    public Color ColorTint { get; set; } = Color.White;

    // Which parameters the game has set, by their place in the runtime: they win over the values of the entity.
    private bool[] _setByGame = [];

    /// <summary>
    /// The values this entity gives to the parameters of its effect, by name (ADR-0657); they replace the defaults when the
    /// effect is loaded, and are saved with the entity. A name the effect does not declare is kept, and reported.
    /// </summary>
    public Dictionary<string, ParticleParameterValue> ParameterOverrides { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// The order of the whole effect among the translucent objects of the view (ADR-0590), compared before the distance: the
    /// smaller value is drawn first. 0 by default, as a mesh; an aura of 1 always stays over the translucent model it surrounds.
    /// </summary>
    public int DrawOrder { get; set; }

    /// <summary>
    /// The HDR factor of the colour of every particle, after <see cref="ColorTint"/>, components 0 or more, above 1 allowed
    /// (ADR-0397): set by the colour track of a particles element of a visual effect. Runtime only, not saved.
    /// </summary>
    internal Vector3 ColorScale { get; set; } = Vector3.One;

    public float EmissionScale
    {
        get => _emissionScale;
        set
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0.0f)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Emission scale must be finite and non-negative.");
            }

            _emissionScale = value;
            if (_runtimeInstance != null)
            {
                _runtimeInstance.EmissionScale = value;
            }
        }
    }

    public ParticleEffectAsset ParticleEffectAsset => _particleEffectAsset;

    public ParticleRuntimeInstance RuntimeInstance => _runtimeInstance;

    /// <summary>
    /// The drawn state of the effect element this component is the root of, when the element is drawn at the render time of a
    /// clock (ADR-0378); null otherwise.
    /// </summary>
    internal Effects.EffectElementRenderState EffectRenderState { get; set; }

    /// <summary>
    /// How each view places the particles of an effect element anchored in the frame of the camera (ADR-0412); null, the default,
    /// draws them where the component is. The simulation does not read it. Runtime only.
    /// </summary>
    internal ViewPlacement ViewPlacement { get; set; }

    public int LastEmittedCount { get; private set; }

    public int LastExtractedPacketCount { get; private set; }

    public double LastExtractionCpuMilliseconds { get; private set; }

    public bool AlwaysVisible
    {
        get
        {
            if (_runtimeInstance != null)
            {
                for (int emitterIndex = 0; emitterIndex < _runtimeInstance.Emitters.Length; emitterIndex++)
                {
                    if (_runtimeInstance.Emitters[emitterIndex].AlwaysVisible)
                    {
                        return true;
                    }
                }
            }

            if (_particleEffectAsset == null)
            {
                return false;
            }

            for (int emitterIndex = 0; emitterIndex < _particleEffectAsset.Emitters.Count; emitterIndex++)
            {
                if (_particleEffectAsset.Emitters[emitterIndex].Draw.AlwaysVisible)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private CasaEngine.Framework.Scene.World.World _alwaysVisibleWorld;

    //  Tells the world whether every view must draw the entity of this effect (ADR-0584). Read at each update, so that a
    //  setting changed while the game runs is followed.
    private void RefreshAlwaysVisible()
    {
        CasaEngine.Framework.Scene.World.World world = IsActiveInWorld && AlwaysVisible ? Owner.World : null;
        if (!ReferenceEquals(_alwaysVisibleWorld, world))
        {
            _alwaysVisibleWorld?.UnregisterAlwaysDrawn(this);
            _alwaysVisibleWorld = world;
        }

        // Each time, since a cleared world forgets its effects.
        world?.RegisterAlwaysDrawn(this);
    }

    public ParticleSystemComponent()
    {
    }

    public ParticleSystemComponent(ParticleSystemComponent other) : base(other)
    {
        ParticleEffectAssetId = other.ParticleEffectAssetId;
        PlayOnStart = other.PlayOnStart;
        LoopingOverride = other.LoopingOverride;
        SimulateInEditor = other.SimulateInEditor;
        SimulationSpeed = other.SimulationSpeed;
        ColorTint = other.ColorTint;
        ColorScale = other.ColorScale;
        EmissionScale = other.EmissionScale;
        DrawOrder = other.DrawOrder;
        foreach ((string name, ParticleParameterValue value) in other.ParameterOverrides)
        {
            ParameterOverrides.Add(name, value);
        }
    }

    /// <summary>
    /// Gives a parameter of the effect a value for this entity, read at the next step. False, without a log, when no effect is
    /// loaded or it declares no number of that name. A value that is not finite throws.
    /// </summary>
    public bool SetParameter(string name, float value) => SetParameter(name, ParticleParameterValue.From(value));

    /// <inheritdoc cref="SetParameter(string, float)"/>
    public bool SetParameter(string name, Vector3 value) => SetParameter(name, ParticleParameterValue.From(value));

    /// <inheritdoc cref="SetParameter(string, float)"/>
    public bool SetParameter(string name, Color value) => SetParameter(name, ParticleParameterValue.From(value));

    private bool SetParameter(string name, in ParticleParameterValue value)
    {
        if (_runtimeInstance is not { } instance || !instance.Parameters.TrySet(name, value))
        {
            return false;
        }

        _setByGame[instance.Parameters.IndexOf(name)] = true;
        return true;
    }

    /// <summary>Gives a parameter back the value of the entity, or the default of the effect. False for an unknown name.</summary>
    public bool ResetParameter(string name)
    {
        if (_runtimeInstance is not { } instance || instance.Parameters.IndexOf(name) is not (var index and >= 0))
        {
            return false;
        }

        _setByGame[index] = false;
        instance.Parameters.SetDefault(index);
        if (ParameterOverrides.TryGetValue(name, out ParticleParameterValue value))
        {
            instance.Parameters.TrySet(name, value);
        }

        return true;
    }

    public bool TryGetParameter(string name, out float value)
    {
        bool found = TryGetParameter(name, ParticleParameterType.Number, out ParticleParameterValue read);
        value = read.Number;
        return found;
    }

    public bool TryGetParameter(string name, out Vector3 value)
    {
        bool found = TryGetParameter(name, ParticleParameterType.Vector, out ParticleParameterValue read);
        value = read.Vector;
        return found;
    }

    public bool TryGetParameter(string name, out Color value)
    {
        bool found = TryGetParameter(name, ParticleParameterType.Color, out ParticleParameterValue read);
        value = read.Color;
        return found;
    }

    private bool TryGetParameter(string name, ParticleParameterType type, out ParticleParameterValue value)
    {
        value = default;
        return _runtimeInstance != null && _runtimeInstance.Parameters.TryGet(name, type, out value);
    }

    // The values of a new runtime: those of the entity, then those the game had set on the one it replaces.
    private void CarryParameters(ParticleRuntimeInstance next)
    {
        var setByGame = new bool[next.Parameters.Count];
        foreach ((string name, ParticleParameterValue value) in ParameterOverrides)
        {
            if (!next.Parameters.TrySet(name, value))
            {
                Logs.WriteWarning($"The particle parameter '{name}' of entity '{Owner?.Name}' is not a {value.Type.ToString().ToLowerInvariant()} parameter of the effect: its value is kept and not used.");
            }
        }

        // Only for the same effect read again: another effect that happens to use a name does not take the value.
        if (_runtimeInstance is { } previous && previous.Asset.Id == next.Asset.Id)
        {
            for (int index = 0; index < _setByGame.Length; index++)
            {
                string name = previous.Parameters.NameAt(index);
                if (_setByGame[index] && next.Parameters.TrySet(name, previous.Parameters[index]))
                {
                    setByGame[next.Parameters.IndexOf(name)] = true;
                }
            }
        }

        _setByGame = setByGame;
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        _particleRendererComponent = world.Game?.GetGameComponent<ParticleRendererComponent>();

        LoadParticleEffectAsset();
        if (_runtimeInstance != null && _particleEffectAssetHandle == null)
        {
            PrepareRendering(_runtimeInstance, world.Game?.AssetContentManager);
        }

        RefreshAlwaysVisible();
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        // ADR-0257: registered while the component is active, and only then.
        RefreshAlwaysVisible();

        // ADR-0257: the effect starts here, from the beginning, and not when the runtime is built. Without PlayOnStart it
        // stays stopped: what the game started by hand does not come back after a disable.
        if (PlayOnStart && _runtimeInstance != null)
        {
            _runtimeInstance.WorldMatrix = WorldMatrixWithScale;
            _runtimeInstance.Restart(clearParticles: true);
            IsBoundingBoxDirty = true;
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        _alwaysVisibleWorld?.UnregisterAlwaysDrawn(this);
        _alwaysVisibleWorld = null;

        // ADR-0257: no particle is left alive and nothing is submitted (an inactive component is not drawn).
        _runtimeInstance?.Stop(clearParticles: true);
        _renderPackets.Clear();
        LastEmittedCount = 0;
        LastExtractedPacketCount = 0;
        LastExtractionCpuMilliseconds = 0.0;
        IsBoundingBoxDirty = true;
    }

    public override void Detach()
    {
        ReleaseRendering(_runtimeInstance);
        ReleaseParticleEffectAssetHandle();
        _alwaysVisibleWorld?.UnregisterAlwaysDrawn(this);
        _alwaysVisibleWorld = null;
        base.Detach();
    }

    public override ParticleSystemComponent Clone()
        => new(this);

    public override BoundingBox GetBoundingBox()
    {
        if (_runtimeInstance != null)
        {
            _runtimeInstance.WorldMatrix = WorldMatrixWithScale;
            _runtimeInstance.UpdateBounds();
            if (_runtimeInstance.HasBounds)
            {
                return _runtimeInstance.Bounds;
            }
        }

        if (_particleEffectAsset == null)
        {
            return base.GetBoundingBox();
        }

        BoundingBox authoringBounds = CalculateAuthoringFallbackBounds(_particleEffectAsset);
        return authoringBounds.Valid() ? authoringBounds.Transform(WorldMatrixWithScale) : base.GetBoundingBox();
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);
        RefreshAlwaysVisible();

        if (OwnerDriven || !CanUpdateRuntime())
        {
            LastEmittedCount = 0;
            return;
        }

        _runtimeInstance!.WorldMatrix = WorldMatrixWithScale;
        LastEmittedCount = _runtimeInstance.Update(elapsedTime);
        _lastUpdateSequence = Owner!.World.UpdateSequence;
        IsBoundingBoxDirty = true;
    }

    /// <summary>
    /// Advances the effect by <paramref name="elapsedTime"/> seconds for its owner (<see cref="OwnerDriven"/>); does nothing while
    /// the component is not active in the world. Returns the number of particles born.
    /// </summary>
    public int UpdateByOwner(float elapsedTime)
    {
        RefreshAlwaysVisible();
        if (_runtimeInstance == null || !IsActiveInWorld)
        {
            LastEmittedCount = 0;
            return 0;
        }

        _runtimeInstance.WorldMatrix = WorldMatrixWithScale;
        LastEmittedCount = _runtimeInstance.Update(elapsedTime);
        IsBoundingBoxDirty = true;
        return LastEmittedCount;
    }

    /// <summary>
    /// Advances the effect by one whole step of a clock of <paramref name="stepsPerSecond"/> steps per second for its owner
    /// (<see cref="OwnerDriven"/>), with the exact step laws of <see cref="ParticleRuntimeInstance.Step"/>; does nothing while the
    /// component is not active in the world. Returns the number of particles born.
    /// </summary>
    public int StepByOwner(int stepsPerSecond)
    {
        RefreshAlwaysVisible();
        if (_runtimeInstance == null || !IsActiveInWorld)
        {
            LastEmittedCount = 0;
            return 0;
        }

        _runtimeInstance.WorldMatrix = WorldMatrixWithScale;
        LastEmittedCount = _runtimeInstance.Step(stepsPerSecond);
        IsBoundingBoxDirty = true;
        return LastEmittedCount;
    }

    public override void Draw(float elapsedTime)
    {
        base.Draw(elapsedTime);

        // A particles element of an effect drawn at the render time of a clock is shown by the drawn state of its element, not by
        // the visibility of its entity (ADR-0378).
        if (_runtimeInstance == null || Owner?.World?.CurrentRenderFrame is not { } frame || EffectRenderState is { IsDrawnVisible: false })
        {
            LastExtractedPacketCount = 0;
            LastExtractionCpuMilliseconds = 0.0;
            return;
        }

        if (_particleRendererComponent == null && Owner.World.Game != null)
        {
            _particleRendererComponent = Owner.World.Game.GetGameComponent<ParticleRendererComponent>();
        }

        if (_particleRendererComponent == null)
        {
            LastExtractedPacketCount = 0;
            LastExtractionCpuMilliseconds = 0.0;
            return;
        }

        ExtractPackets(in frame);
        using (_particleRendererComponent.OpenGroup(DrawOrder))
        {
            _particleRendererComponent.Submit(_renderPackets);
        }
    }

    /// <summary>Puts in <see cref="RenderPackets"/> the particles as the view of <paramref name="frame"/> draws them.</summary>
    internal void ExtractPackets(in RenderFrame frame)
    {
        // The matrix of this view goes to the extraction only: the one of the instance stays that of the logic (ADR-0412).
        Matrix world = WorldMatrixWithScale;
        Matrix drawnWorld = ViewPlacement != null ? ViewPlacement.Apply(world, world.Translation, in frame) : world;
        long extractionStartTimestamp;
        if (EffectRenderState != null && EffectRenderState.TryGetDrawnParticles(out ParticleRenderSnapshot snapshot, out Vector3 drawnColorScale))
        {
            // Inside the render scope of its clock: the particles of the drawn step, placed by the drawn root; the matrix of the
            // instance stays the logic one (ADR-0378).
            extractionStartTimestamp = Stopwatch.GetTimestamp();
            LastExtractedPacketCount = ParticleRenderPacketExtractor.Extract(_runtimeInstance, snapshot, drawnWorld, new ParticleView(in frame), ColorTint, drawnColorScale, _renderPackets, _particleRendererComponent?.ExplicitQuads);
        }
        else
        {
            _runtimeInstance.WorldMatrix = world;
            extractionStartTimestamp = Stopwatch.GetTimestamp();
            LastExtractedPacketCount = ParticleRenderPacketExtractor.Extract(_runtimeInstance, drawnWorld, new ParticleView(in frame), ColorTint, ColorScale, _renderPackets, _particleRendererComponent?.ExplicitQuads);
        }

        LastExtractionCpuMilliseconds = GetElapsedMilliseconds(extractionStartTimestamp);
    }

    /// <summary>The particles of the last extraction.</summary>
    internal IReadOnlyList<ParticleRenderPacket> RenderPackets => _renderPackets;

    public override void Load(JObject element)
    {
        base.Load(element);

        ParticleEffectAssetId = element["particle_effect_asset_id"]?.GetGuid() ?? ParticleEffectAssetId;
        PlayOnStart = element["play_on_start"]?.GetBoolean() ?? PlayOnStart;
        // The old key wrote true by default, so only its false is a choice; the effect decides otherwise.
        if (element["looping_override"] is { } loopingOverrideNode)
        {
            LoopingOverride = loopingOverrideNode.GetBoolean();
        }
        else if (element["looping"]?.GetBoolean() == false)
        {
            LoopingOverride = false;
        }

        SimulateInEditor = element["simulate_in_editor"]?.GetBoolean() ?? SimulateInEditor;
        SimulationSpeed = element["simulation_speed"]?.GetSingle() ?? SimulationSpeed;
        EmissionScale = element["emission_scale"]?.GetSingle() ?? EmissionScale;
        ColorTint = element["color_tint"] is { } colorTintNode ? colorTintNode.GetColor() : ColorTint;
        if (element["parameters"] is { } parametersNode)
        {
            LoadParameterOverrides(parametersNode);
        }

        DrawOrder = element.ContainsKey("draw_order")
            ? StaticSpriteComponent.ReadDrawOrder(element["draw_order"], nameof(ParticleSystemComponent))
            : DrawOrder;
    }

    private void LoadParameterOverrides(JToken token)
    {
        ParameterOverrides.Clear();
        if (token is not JObject node)
        {
            throw new InvalidOperationException($"{nameof(ParticleSystemComponent)}.parameters: expected an object.");
        }

        foreach (JProperty property in node.Properties())
        {
            try
            {
                ParameterOverrides[property.Name] = ReadParameterValue(property.Value);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                throw new InvalidOperationException($"{nameof(ParticleSystemComponent)}.parameters.{property.Name}: {exception.Message}", exception);
            }
        }
    }

    private static ParticleParameterValue ReadParameterValue(JToken token)
        => token switch
        {
            JValue { Type: JTokenType.Integer or JTokenType.Float } number => ParticleParameterValue.From(number.GetSingle()),
            JObject vector when vector.ContainsKey("x") => ParticleParameterValue.From(vector.GetVector3()),
            JObject color when color.ContainsKey("r") => ParticleParameterValue.From(color.GetColor()),
            _ => throw new InvalidOperationException("expected a number, a vector or a color."),
        };

    protected void RebuildRuntime(ParticleEffectAsset particleEffectAsset)
        => RebuildRuntime(particleEffectAsset, particleEffectAsset.Seed);

    private void RebuildRuntime(ParticleEffectAsset particleEffectAsset, uint randomSeed)
    {
        var next = new ParticleRuntimeInstance(particleEffectAsset, randomSeed)
        {
            SimulationSpeed = SimulationSpeed,
            EmissionScale = EmissionScale,
            WorldMatrix = WorldMatrixWithScale,
        };
        CarryParameters(next);
        ReleaseRendering(_runtimeInstance);
        _runtimeInstance = null;
        _particleEffectAsset = null;
        _renderPackets.Clear();
        LastEmittedCount = 0;
        LastExtractedPacketCount = 0;
        LastExtractionCpuMilliseconds = 0.0;
        _lastUpdateSequence = -1;
        IsBoundingBoxDirty = true;
        PrepareRendering(next, Owner?.World?.Game?.AssetContentManager);
        _particleEffectAsset = particleEffectAsset;
        _runtimeInstance = next;

        if (LoopingOverride is { } looping)
        {
            for (int emitterIndex = 0; emitterIndex < _runtimeInstance.Emitters.Length; emitterIndex++)
            {
                _runtimeInstance.Emitters[emitterIndex].Looping = looping;
            }
        }

        RefreshAlwaysVisible();

        // ADR-0257: a runtime built while the component is not active (InitializeWithWorld, an asset given before the
        // entity enters or while it is disabled) does not play: OnEnable starts it. A component that is already active (an
        // asset changed in play, an editor refresh, a game that initializes it again by hand) plays at once.
        if (PlayOnStart && IsActiveInWorld)
        {
            _runtimeInstance.Play();
        }
    }

    public void SetParticleEffectAsset(ParticleEffectAsset particleEffectAsset)
    {
        ArgumentNullException.ThrowIfNull(particleEffectAsset);
        ReleaseParticleEffectAssetHandle();
        RebuildRuntime(particleEffectAsset);
    }

    /// <summary>
    /// Plays <paramref name="particleEffectAsset"/> with <paramref name="randomSeed"/> instead of the seed of the asset, so that
    /// an effect that plays the same asset in several places (ADR-0351 P9) draws a different, reproducible sequence for each.
    /// The asset is not acquired here: the caller owns it.
    /// </summary>
    public void SetParticleEffectAsset(ParticleEffectAsset particleEffectAsset, uint randomSeed)
    {
        ArgumentNullException.ThrowIfNull(particleEffectAsset);
        ReleaseParticleEffectAssetHandle();
        RebuildRuntime(particleEffectAsset, randomSeed);
    }

    public void ClearParticleEffectAsset()
    {
        ReleaseRendering(_runtimeInstance);
        ReleaseParticleEffectAssetHandle();
        ParticleEffectAssetId = Guid.Empty;
        _particleEffectAsset = null;
        _runtimeInstance = null;
        _renderPackets.Clear();
        LastEmittedCount = 0;
        LastExtractedPacketCount = 0;
        LastExtractionCpuMilliseconds = 0.0;
        IsBoundingBoxDirty = true;
        RefreshAlwaysVisible();
    }

    /// <summary>
    /// The live particles of a world-space emitter keep their absolute position, so they are moved by the same vector as the
    /// entity (ADR-0323) and the effect does not stay behind. A local-space emitter follows the transform and needs nothing.
    /// </summary>
    internal override void OnEntityShifted(Vector3 offset)
    {
        base.OnEntityShifted(offset);

        if (_runtimeInstance == null)
        {
            return;
        }

        _runtimeInstance.TranslateWorldSpaceParticles(offset);
        IsBoundingBoxDirty = true;
    }

    public void Play()
        => _runtimeInstance?.Play();

    public void Pause()
        => _runtimeInstance?.Pause();

    public void Stop(bool clearParticles = true)
    {
        _runtimeInstance?.Stop(clearParticles);
        IsBoundingBoxDirty = true;
    }

    public void Restart(bool clearParticles = true)
    {
        _runtimeInstance?.Restart(clearParticles);
        IsBoundingBoxDirty = true;
    }

    public int Emit(int particleCount)
    {
        if (_runtimeInstance == null || particleCount <= 0)
        {
            return 0;
        }

        _runtimeInstance.WorldMatrix = WorldMatrixWithScale;
        int emittedCount = _runtimeInstance.Emit(particleCount);
        IsBoundingBoxDirty = emittedCount > 0 || IsBoundingBoxDirty;
        return emittedCount;
    }

    private void LoadParticleEffectAsset()
    {
        if (ParticleEffectAssetId == Guid.Empty || Owner?.World?.Game?.AssetContentManager == null)
        {
            return;
        }

        ReleaseParticleEffectAssetHandle();
        AssetHandle<ParticleEffectAsset> handle = null;
        try
        {
            handle = Owner.World.Game.AssetContentManager.Acquire<ParticleEffectAsset>(ParticleEffectAssetId);
            RebuildRuntime(handle.Asset);
            _particleEffectAssetHandle = handle;
        }
        catch (Exception exception)
        {
            // The content is at fault, not the world: the effect is not shown and the world goes on loading.
            Logs.WriteError($"The particle effect {ParticleEffectAssetId} of entity '{Owner.Name}' cannot be played: {exception.Message}");
            DropRuntime();
            handle?.Dispose();
        }
    }

    private void DropRuntime()
    {
        ReleaseRendering(_runtimeInstance);
        _runtimeInstance = null;
        _particleEffectAsset = null;
        _renderPackets.Clear();
        LastEmittedCount = 0;
        LastExtractedPacketCount = 0;
        LastExtractionCpuMilliseconds = 0.0;
        IsBoundingBoxDirty = true;
    }

    private void PrepareRendering(ParticleRuntimeInstance instance, AssetContentManager assets)
    {
        if (assets == null)
        {
            return; // A supplied asset is prepared when its component enters a world with a game.
        }

        int packets = 0;
        int quads = 0;
        int explicitQuads = 0;
        try
        {
            for (int i = 0; i < instance.Emitters.Length; i++)
            {
                var emitter = instance.Emitters[i];
                packets = checked(packets + emitter.Capacity);
                if (emitter.Draw.RenderMode == ParticleRenderMode.Mesh)
                {
                    emitter.MeshResources ??= new ParticleMeshResources(emitter.Definition, assets);
                }
                else
                {
                    quads = checked(quads + emitter.Capacity);
                    if (emitter.Draw.RenderMode == ParticleRenderMode.StretchedBillboard)
                    {
                        explicitQuads = checked(explicitQuads + emitter.Capacity);
                    }
                }
                if (emitter.Trails is { } trails)
                {
                    // One packet for each ribbon, one quad between two of its points (ADR-0409) or for each piece of its curve (ADR-0418).
                    int ribbonQuads = checked(trails.Capacity * trails.MaxQuads);
                    packets = checked(packets + trails.Capacity);
                    quads = checked(quads + ribbonQuads);
                    explicitQuads = checked(explicitQuads + ribbonQuads);
                }
            }

            _renderPackets.EnsureCapacity(packets);
            if (_reservedRenderer == null && _particleRendererComponent != null)
            {
                _particleRendererComponent.ReserveCapacity(packets, quads);
                _particleRendererComponent.ReserveExplicitQuads(explicitQuads);
                _reservedRenderer = _particleRendererComponent;
                _reservedPackets = packets;
                _reservedQuads = quads;
                _reservedExplicitQuads = explicitQuads;
            }
        }
        catch
        {
            ReleaseRendering(instance);
            throw;
        }
    }

    /// <summary>
    /// Builds the new mesh resources of the emitters that draw one of <paramref name="modelAssetIds"/> (ADR-0515), without
    /// swapping them: <paramref name="swaps"/> receives them for <see cref="ParticleMeshSwap.Apply"/>.
    /// </summary>
    internal void PrepareMeshModelReload(HashSet<Guid> modelAssetIds, AssetContentManager assets, List<ParticleMeshSwap> swaps)
    {
        if (RuntimeInstance is not { } instance)
        {
            return;
        }

        foreach (var emitter in instance.Emitters)
        {
            if (emitter.MeshResources != null && modelAssetIds.Contains(emitter.Draw.ModelAssetId))
            {
                swaps.Add(new ParticleMeshSwap(emitter, new ParticleMeshResources(emitter.Definition, assets)));
            }
        }
    }

    private void ReleaseRendering(ParticleRuntimeInstance instance)
    {
        if (instance != null)
        {
            foreach (var emitter in instance.Emitters)
            {
                emitter.MeshResources?.Dispose();
                emitter.MeshResources = null;
            }
        }

        _reservedRenderer?.ReleaseCapacity(_reservedPackets, _reservedQuads);
        _reservedRenderer?.ReleaseExplicitQuads(_reservedExplicitQuads);
        _reservedRenderer = null;
        _reservedPackets = 0;
        _reservedQuads = 0;
        _reservedExplicitQuads = 0;
    }

    /// <summary>Gives back the hold this component itself took on its particle effect asset (ADR-0037).</summary>
    private void ReleaseParticleEffectAssetHandle()
    {
        _particleEffectAssetHandle?.Dispose();
        _particleEffectAssetHandle = null;
    }

    private bool CanUpdateRuntime()
    {
        if (_runtimeInstance == null || Owner?.World == null || !IsActiveInWorld)
        {
            return false;
        }

        if (Owner.World.UpdateSequence == _lastUpdateSequence)
        {
            return false;
        }

        if (Owner.World.ExecutionPolicy?.IsEditorPreview == true && !SimulateInEditor)
        {
            return false;
        }

        return true;
    }

    private static BoundingBox CalculateAuthoringFallbackBounds(ParticleEffectAsset particleEffectAsset)
    {
        BoundingBox bounds = BoundingBoxHelper.Create();
        for (int emitterIndex = 0; emitterIndex < particleEffectAsset.Emitters.Count; emitterIndex++)
        {
            ParticleEmitterDefinition emitter = particleEffectAsset.Emitters[emitterIndex];
            ParticleModule born = emitter.FindModule<ParticleModule>();
            float shapeRadius = emitter.FindEnabled<ShapeModule>() is { } shape ? CalculateShapeRadius(shape) : 0.0f;
            // Code may remove a fixed module from a definition that is already playing; building a runtime says so.
            float particleRadius = born != null ? MathF.Max(born.Size.Max.X, born.Size.Max.Y) * 0.5f : 0.0f;
            float radius = MathF.Max(0.5f, shapeRadius + particleRadius);
            bounds.ExpandBy(new Vector3(-radius, -radius, -radius));
            bounds.ExpandBy(new Vector3(radius, radius, radius));
        }

        return bounds;
    }

    private static float CalculateShapeRadius(ShapeModule shape)
    {
        return shape.ShapeType switch
        {
            ParticleShapeType.Circle or ParticleShapeType.Sphere or ParticleShapeType.Cone => MathF.Max(0.0f, shape.Radius),
            ParticleShapeType.Box => MathF.Max(shape.Size.X, MathF.Max(shape.Size.Y, shape.Size.Z)) * 0.5f,
            _ => 0.0f,
        };
    }

    private static double GetElapsedMilliseconds(long startTimestamp)
        => (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
}