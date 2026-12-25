using System.Globalization;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Particles.Serialization;

public static class ParticleEffectAssetJsonSerializer
{
    private const int DiscreteSamplingVersion = 3;
    private const int MeshRenderingVersion = 3;
    private const int GroundCollisionVersion = 3;
    private const int SubEmitterVersion = 3;
    private const int ExtendedModulesVersion = 3;
    private const int RestSpeedVersion = 4;
    private const int BillboardPivotVersion = 5;
    private const int FlipbookRowVersion = 6;

    public static void Save(ParticleEffectAsset asset, JObject node)
        => Save(asset, node, preserveEditorIds: false);

    internal static void Save(ParticleEffectAsset asset, JObject node, bool preserveEditorIds)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = asset.Id.ToString();
        node["name"] = asset.Name;
        node["type"] = nameof(ParticleEffectAsset);
        var subEmitterTargets = GetSubEmitterTargets(asset);
        int version = ParticleEffectAsset.LegacyWriteVersion;
        if (asset.Emitters.Exists(static emitter => emitter.Simulation.Forces.Exists(static force => force.Type == ParticleForceType.Directional)))
        {
            version = ParticleEffectAsset.DirectionalForceVersion;
        }
        else if (asset.Emitters.Exists(UsesMotionModules))
        {
            version = ParticleEffectAsset.MotionModulesVersion;
        }
        else if (asset.Emitters.Exists(static emitter => emitter.Initial.StartColor.HasIntensity || emitter.Simulation.ColorOverLifetime.HasIntensity))
        {
            version = ParticleEffectAsset.HdrColorVersion;
        }
        else if (asset.Emitters.Exists(static emitter => emitter.Renderer.Flipbook is { UsesRowKeys: true }))
        {
            version = FlipbookRowVersion;
        }
        else if (asset.Emitters.Exists(static emitter => emitter.Renderer.BillboardPivot != Vector2.Zero))
        {
            version = BillboardPivotVersion;
        }
        else if (asset.Emitters.Exists(static emitter => emitter.Collision?.RestSpeed is not null))
        {
            version = RestSpeedVersion;
        }
        else if (subEmitterTargets != null || preserveEditorIds || asset.Emitters.Exists(static emitter => emitter.Initial.MeshYawDegrees != null
            || emitter.Initial.HasVelocityAddGrid || emitter.Renderer.RenderMode == ParticleRenderMode.Mesh
            || emitter.Renderer.ModelAssetId != Guid.Empty || emitter.Collision != null))
        {
            version = ExtendedModulesVersion;
        }
        WriteVersion(node, version);

        // Additive keys (ADR-0351): written only when they differ from their default, so an effect that does not use them
        // is written exactly as before.
        if (asset.Seed != ParticleEffectAsset.DefaultSeed)
        {
            node["seed"] = asset.Seed;
        }

        var emittersNode = new JArray();
        for (int emitterIndex = 0; emitterIndex < asset.Emitters.Count; emitterIndex++)
        {
            var emitterNode = new JObject();
            ParticleEmitterDefinition emitter = asset.Emitters[emitterIndex];
            SaveEmitter(emitter, emitterNode);
            if (preserveEditorIds || (subEmitterTargets != null && (emitter.SubEmitters.Count > 0 || subEmitterTargets.Contains(emitter.EmitterId))))
            {
                SaveSubEmitters(emitter, emitterNode);
            }
            emittersNode.Add(emitterNode);
        }

        node["emitters"] = emittersNode;
    }

    public static void Load(ParticleEffectAsset asset, JObject node)
        => Load(asset, node, allowIncompleteConfiguration: false);

    internal static void Load(ParticleEffectAsset asset, JObject node, bool allowIncompleteConfiguration)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        int version = node["version"]?.GetInt32() ?? ParticleEffectAsset.LegacyWriteVersion;
        if (!CanMigrate(version))
        {
            throw new InvalidOperationException($"Particle effect asset version {version} is newer than supported version {ParticleEffectAsset.CurrentVersion}.");
        }

        WriteVersion(node, Math.Max(version, ParticleEffectAsset.LegacyWriteVersion));

        asset.Version = ParticleEffectAsset.CurrentVersion;
        asset.Seed = node["seed"]?.GetUInt32() ?? ParticleEffectAsset.DefaultSeed;
        asset.Emitters.Clear();

        if (node["emitters"] is not JArray emittersNode)
        {
            return;
        }

        for (int emitterIndex = 0; emitterIndex < emittersNode.Count; emitterIndex++)
        {
            if (emittersNode[emitterIndex] is not JObject emitterNode)
            {
                continue;
            }

            asset.Emitters.Add(LoadEmitter(emitterNode, version, emitterIndex, allowIncompleteConfiguration));
        }

        if (!allowIncompleteConfiguration && asset.ResolveSubEmitters(out _, out _) is { } subEmitterError)
        {
            throw new JsonSerializationException(subEmitterError);
        }
    }

    public static bool CanMigrate(int version)
        => version > 0 && version <= ParticleEffectAsset.CurrentVersion;

    public static void MigrateToCurrent(JObject node)
    {
        ArgumentNullException.ThrowIfNull(node);
        WriteVersion(node, ParticleEffectAsset.CurrentVersion);
    }

    /// <summary>True when the emitter uses a value that only version 8 reads.</summary>
    private static bool UsesMotionModules(ParticleEmitterDefinition emitter)
        => emitter.Renderer.BlendMode == ParticleBlendMode.Subtractive || emitter.Simulation.Forces.Count > 0
            || emitter.FirstMeshRotationKey != null
            || emitter.Renderer.RenderMode == ParticleRenderMode.StretchedBillboard || emitter.Renderer.FirstStretchKey != null
            || emitter.Trail != null;

    /// <summary>Refuses a key of version 8 in an older file, with its path.</summary>
    private static void RequireMotionModules(int version, string path)
    {
        if (version < ParticleEffectAsset.MotionModulesVersion)
        {
            throw new JsonSerializationException($"{path}: requires particle version {ParticleEffectAsset.MotionModulesVersion}.");
        }
    }

    private static void WriteVersion(JObject node, int version)
    {
        node["version"] = version;
        node["schema_version"] = version;
    }

    private static void SaveEmitter(ParticleEmitterDefinition emitter, JObject node)
    {
        node["name"] = emitter.Name;
        node["enabled"] = emitter.Enabled;
        node["duration"] = emitter.Duration;
        node["looping"] = emitter.Looping;
        node["start_delay"] = emitter.StartDelay;
        node["max_particles"] = emitter.MaxParticles;

        node["emission"] = SaveEmission(emitter.Emission);
        node["shape"] = SaveShape(emitter.Shape);
        node["initial"] = SaveInitial(emitter.Initial);
        if (emitter.Flip != null && !emitter.Flip.IsDefault)
        {
            node["flip"] = new JObject
            {
                ["x_probability"] = emitter.Flip.XProbability,
                ["y_probability"] = emitter.Flip.YProbability,
            };
        }

        node["simulation"] = SaveSimulation(emitter.Simulation);
        if (emitter.Collision is { } collision)
        {
            node["collision"] = SaveCollision(collision);
        }
        node["renderer"] = SaveRenderer(emitter.Renderer);
        if (emitter.Trail is { } trail)
        {
            node["trail"] = SaveTrail(trail);
        }
    }

    private static ParticleEmitterDefinition LoadEmitter(JObject node, int version, int emitterIndex, bool allowIncompleteConfiguration)
    {
        var emitter = new ParticleEmitterDefinition
        {
            Name = node["name"]?.GetString() ?? "Emitter",
            Enabled = node["enabled"]?.GetBoolean() ?? true,
            Duration = node["duration"]?.GetSingle() ?? 5.0f,
            Looping = node["looping"]?.GetBoolean() ?? true,
            StartDelay = node["start_delay"]?.GetSingle() ?? 0.0f,
            MaxParticles = node["max_particles"]?.GetInt32() ?? 1000,
            Emission = LoadEmission(node["emission"] as JObject),
            Shape = LoadShape(node["shape"] as JObject),
            Initial = LoadInitial(node["initial"] as JObject, version, emitterIndex),
            Flip = LoadFlip(node["flip"] as JObject),
            Simulation = LoadSimulation(node["simulation"] as JObject, version, emitterIndex),
            Collision = node["collision"] is { } collision ? LoadCollision(collision, version, emitterIndex) : null,
            Renderer = LoadRenderer(node["renderer"] as JObject, version, emitterIndex),
            Trail = node["trail"] is { } trail ? LoadTrail(trail, version, $"emitters[{emitterIndex}].trail") : null,
        };
        if (version < MeshRenderingVersion && (emitter.Renderer.RenderMode == ParticleRenderMode.Mesh
            || emitter.Renderer.ModelAssetId != Guid.Empty))
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].renderer: Mesh rendering requires particle version {MeshRenderingVersion}.");
        }
        if (!allowIncompleteConfiguration && emitter.GetRenderConfigurationError() is { } error)
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].renderer: {error}");
        }
        if (!allowIncompleteConfiguration && emitter.GetCollisionConfigurationError() is { } collisionError)
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].collision: {collisionError}");
        }
        if (!allowIncompleteConfiguration && ParticleForce.GetConfigurationError(emitter.Simulation.Forces) is { } forceError)
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].simulation.{forceError}");
        }
        if (!allowIncompleteConfiguration && emitter.Trail?.GetConfigurationError(emitter.MaxParticles) is { } trailError)
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].trail.{trailError}");
        }
        LoadSubEmitters(emitter, node, version, emitterIndex);
        return emitter;
    }

    private static HashSet<Guid> GetSubEmitterTargets(ParticleEffectAsset asset)
    {
        HashSet<Guid> targets = null;
        foreach (ParticleEmitterDefinition emitter in asset.Emitters)
        {
            foreach (ParticleSubEmitterRule rule in emitter.SubEmitters)
            {
                (targets ??= new HashSet<Guid>()).Add(rule.TargetEmitterId);
            }
        }
        return targets;
    }

    private static void SaveSubEmitters(ParticleEmitterDefinition emitter, JObject node)
    {
        if (emitter.EmitterId != Guid.Empty)
        {
            node["emitter_id"] = emitter.EmitterId.ToString();
        }
        if (emitter.SubEmitters.Count > 0)
        {
            var rules = new JArray();
            foreach (ParticleSubEmitterRule rule in emitter.SubEmitters)
            {
                rules.Add(new JObject
                {
                    ["event"] = rule.Event.ToString(),
                    ["target_emitter_id"] = rule.TargetEmitterId.ToString(),
                    ["count"] = rule.Count,
                });
            }
            node["subemitters"] = rules;
        }
    }

    private static void LoadSubEmitters(ParticleEmitterDefinition emitter, JObject node, int version, int emitterIndex)
    {
        JToken id = node["emitter_id"];
        JToken rules = node["subemitters"];
        if (id == null && rules == null)
        {
            return;
        }

        string path = $"emitters[{emitterIndex}]";
        if (version < SubEmitterVersion)
        {
            throw new JsonSerializationException($"{path}.subemitters: sub-emission requires particle version {SubEmitterVersion}.");
        }
        if (id != null)
        {
            emitter.EmitterId = ReadEmitterId(id, $"{path}.emitter_id");
        }
        if (rules == null)
        {
            return;
        }
        if (rules is not JArray entries)
        {
            throw new JsonSerializationException($"{path}.subemitters: expected an array of rules.");
        }
        for (int index = 0; index < entries.Count; index++)
        {
            string rulePath = $"{path}.subemitters[{index}]";
            if (entries[index] is not JObject rule)
            {
                throw new JsonSerializationException($"{rulePath}: expected an object.");
            }
            string eventName = rule["event"] is { Type: JTokenType.String } eventToken ? eventToken.Value<string>() : null;
            if (!Enum.TryParse(eventName, out ParticleEventKind kind) || !Enum.IsDefined(kind) || kind.ToString() != eventName)
            {
                throw new JsonSerializationException($"{rulePath}.event: expected Birth, Contact or Death.");
            }
            Guid target = ReadEmitterId(rule["target_emitter_id"], $"{rulePath}.target_emitter_id");
            if (rule["count"] is not { Type: JTokenType.Integer } countToken
                || !int.TryParse(countToken.ToString(Formatting.None), NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
                || count <= 0)
            {
                throw new JsonSerializationException($"{rulePath}.count: expected a positive 32-bit integer.");
            }
            emitter.SubEmitters.Add(new ParticleSubEmitterRule(kind, target, count));
        }
    }

    private static Guid ReadEmitterId(JToken token, string path)
        => token is { Type: JTokenType.String } && Guid.TryParse(token.Value<string>(), out Guid id) && id != Guid.Empty
            ? id
            : throw new JsonSerializationException($"{path}: expected a non-empty emitter GUID.");

    private static JObject SaveEmission(ParticleEmissionModule emission)
    {
        var node = new JObject
        {
            ["rate_over_time"] = emission.RateOverTime,
        };

        var burstsNode = new JArray();
        for (int burstIndex = 0; burstIndex < emission.Bursts.Count; burstIndex++)
        {
            ParticleBurst burst = emission.Bursts[burstIndex];
            burstsNode.Add(new JObject
            {
                ["time"] = burst.Time,
                ["count_min"] = burst.CountMin,
                ["count_max"] = burst.CountMax,
            });
        }

        node["bursts"] = burstsNode;
        return node;
    }

    private static ParticleEmissionModule LoadEmission(JObject node)
    {
        var emission = new ParticleEmissionModule();
        if (node == null)
        {
            return emission;
        }

        emission.RateOverTime = node["rate_over_time"]?.GetSingle() ?? emission.RateOverTime;
        emission.Bursts.Clear();
        if (node["bursts"] is not JArray burstsNode)
        {
            return emission;
        }

        for (int burstIndex = 0; burstIndex < burstsNode.Count; burstIndex++)
        {
            if (burstsNode[burstIndex] is not JObject burstNode)
            {
                continue;
            }

            emission.Bursts.Add(new ParticleBurst
            {
                Time = burstNode["time"]?.GetSingle() ?? 0.0f,
                CountMin = burstNode["count_min"]?.GetInt32() ?? 1,
                CountMax = burstNode["count_max"]?.GetInt32() ?? 1,
            });
        }

        return emission;
    }

    private static JObject SaveShape(ParticleShapeModule shape)
    {
        var node = new JObject
        {
            ["shape_type"] = shape.ShapeType.ToString(),
            ["size"] = SaveVector3(shape.Size),
            ["radius"] = shape.Radius,
            ["angle_degrees"] = shape.AngleDegrees,
            ["emit_from_shell"] = shape.EmitFromShell,
        };

        // Additive keys (ADR-0356): written only when they differ from their default.
        if (shape.ArcDegrees != 360.0f)
        {
            node["arc_degrees"] = shape.ArcDegrees;
        }

        if (shape.RotationDegrees != Vector3.Zero)
        {
            node["rotation_degrees"] = SaveVector3(shape.RotationDegrees);
        }

        if (shape.DirectionFromAngle)
        {
            node["direction_from_angle"] = true;
        }

        return node;
    }

    private static ParticleShapeModule LoadShape(JObject node)
    {
        var shape = new ParticleShapeModule();
        if (node == null)
        {
            return shape;
        }

        shape.ShapeType = node["shape_type"] is { } shapeTypeToken ? shapeTypeToken.GetEnum<ParticleShapeType>() : shape.ShapeType;
        shape.Size = node["size"] is { } sizeToken ? sizeToken.GetVector3() : shape.Size;
        shape.Radius = node["radius"]?.GetSingle() ?? shape.Radius;
        shape.AngleDegrees = node["angle_degrees"]?.GetSingle() ?? shape.AngleDegrees;
        shape.EmitFromShell = node["emit_from_shell"]?.GetBoolean() ?? shape.EmitFromShell;
        shape.ArcDegrees = node["arc_degrees"]?.GetSingle() ?? shape.ArcDegrees;
        shape.RotationDegrees = node["rotation_degrees"] is { } rotationToken ? rotationToken.GetVector3() : shape.RotationDegrees;
        shape.DirectionFromAngle = node["direction_from_angle"]?.GetBoolean() ?? shape.DirectionFromAngle;
        return shape;
    }

    private static JObject SaveInitial(ParticleInitialModule initial)
    {
        var node = new JObject
        {
            ["lifetime"] = SaveFloatRange(initial.Lifetime),
            ["speed"] = SaveFloatRange(initial.Speed),
            ["rotation"] = SaveFloatRange(initial.Rotation),
            ["angular_velocity"] = SaveFloatRange(initial.AngularVelocity),
            ["size"] = SaveVector2Range(initial.Size),
            ["start_color"] = SaveColorGradient(initial.StartColor),
        };

        // Additive keys (ADR-0356): written only when they differ from their default.
        if (!initial.VelocityAdd.IsZero)
        {
            node["velocity_add"] = SaveVector3Range(initial.VelocityAdd);
        }

        if (initial.UniformSize)
        {
            node["uniform_size"] = true;
        }

        if (initial.MeshYawDegrees is { } yaw)
        {
            node["mesh_yaw_degrees"] = SaveDiscreteRange(yaw);
        }

        // ADR-0408.
        if (!initial.MeshRotationDegrees.IsZero)
        {
            node["mesh_rotation_degrees"] = SaveVector3Range(initial.MeshRotationDegrees);
        }

        if (!initial.MeshAngularVelocity.IsZero)
        {
            node["mesh_angular_velocity"] = SaveVector3Range(initial.MeshAngularVelocity);
        }

        if (initial.HasVelocityAddGrid)
        {
            var velocity = new JObject();
            if (initial.VelocityAddXGrid is { } x)
            {
                velocity["x"] = SaveDiscreteRange(x);
            }

            if (initial.VelocityAddYGrid is { } y)
            {
                velocity["y"] = SaveDiscreteRange(y);
            }

            if (initial.VelocityAddZGrid is { } z)
            {
                velocity["z"] = SaveDiscreteRange(z);
            }

            node["velocity_add_grid"] = velocity;
        }

        return node;
    }

    private static ParticleInitialModule LoadInitial(JObject node, int version, int emitterIndex)
    {
        var initial = new ParticleInitialModule();
        if (node == null)
        {
            return initial;
        }

        initial.Lifetime = LoadFloatRange(node["lifetime"] as JObject, initial.Lifetime);
        initial.Speed = LoadFloatRange(node["speed"] as JObject, initial.Speed);
        initial.Rotation = LoadFloatRange(node["rotation"] as JObject, initial.Rotation);
        initial.AngularVelocity = LoadFloatRange(node["angular_velocity"] as JObject, initial.AngularVelocity);
        initial.Size = LoadVector2Range(node["size"] as JObject, initial.Size);
        initial.StartColor = LoadColorGradient(node["start_color"] as JObject, initial.StartColor, version, $"emitters[{emitterIndex}].initial.start_color");
        initial.VelocityAdd = LoadVector3Range(node["velocity_add"] as JObject, initial.VelocityAdd);
        initial.UniformSize = node["uniform_size"]?.GetBoolean() ?? initial.UniformSize;

        if (node["mesh_yaw_degrees"] is { } yaw)
        {
            initial.MeshYawDegrees = LoadDiscreteRange(yaw, $"emitters[{emitterIndex}].initial.mesh_yaw_degrees", version);
        }

        if (node["mesh_rotation_degrees"] is { } rotation)
        {
            initial.MeshRotationDegrees = ReadFiniteVector3Range(rotation, $"emitters[{emitterIndex}].initial.mesh_rotation_degrees", version);
        }

        if (node["mesh_angular_velocity"] is { } angularVelocity)
        {
            initial.MeshAngularVelocity = ReadFiniteVector3Range(angularVelocity, $"emitters[{emitterIndex}].initial.mesh_angular_velocity", version);
        }

        if (node["velocity_add_grid"] is { } velocity)
        {
            string path = $"emitters[{emitterIndex}].initial.velocity_add_grid";
            if (velocity is not JObject axes || (axes["x"] == null && axes["y"] == null && axes["z"] == null))
            {
                throw new JsonSerializationException($"{path}: expected an object with at least one of x, y or z.");
            }

            if (axes["x"] is { } x)
            {
                initial.VelocityAddXGrid = LoadDiscreteRange(x, $"{path}.x", version);
            }

            if (axes["y"] is { } y)
            {
                initial.VelocityAddYGrid = LoadDiscreteRange(y, $"{path}.y", version);
            }

            if (axes["z"] is { } z)
            {
                initial.VelocityAddZGrid = LoadDiscreteRange(z, $"{path}.z", version);
            }
        }

        return initial;
    }

    private static JObject SaveDiscreteRange(DiscreteFloatRange grid)
        => new()
        {
            ["origin"] = grid.Origin,
            ["step"] = grid.Step,
            ["count"] = grid.Count,
        };

    private static DiscreteFloatRange LoadDiscreteRange(JToken token, string path, int version)
    {
        if (version < DiscreteSamplingVersion)
        {
            throw new JsonSerializationException($"{path}: discrete sampling requires particle version {DiscreteSamplingVersion}.");
        }

        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected a discrete range object.");
        }

        float origin = ReadFiniteFloat(node["origin"], $"{path}.origin");
        float step = ReadFiniteFloat(node["step"], $"{path}.step");
        if (node["count"] is not { Type: JTokenType.Integer } countToken
            || !int.TryParse(countToken.ToString(Formatting.None), NumberStyles.Integer, CultureInfo.InvariantCulture, out int count))
        {
            throw new JsonSerializationException($"{path}.count: expected a positive 32-bit integer.");
        }

        try
        {
            return new DiscreteFloatRange(origin, step, count);
        }
        catch (ArgumentOutOfRangeException error)
        {
            throw new JsonSerializationException($"{path}: {error.Message}", error);
        }
    }

    private static float ReadFiniteFloat(JToken token, string path)
    {
        if (token is not { Type: JTokenType.Integer or JTokenType.Float }
            || !float.TryParse(token.ToString(Formatting.None), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
            || !float.IsFinite(value))
        {
            throw new JsonSerializationException($"{path}: expected a finite single-precision number.");
        }

        return value;
    }

    private static ParticleFlipModule LoadFlip(JObject node)
    {
        var flip = new ParticleFlipModule();
        if (node == null)
        {
            return flip;
        }

        flip.XProbability = node["x_probability"]?.GetSingle() ?? flip.XProbability;
        flip.YProbability = node["y_probability"]?.GetSingle() ?? flip.YProbability;
        return flip;
    }

    private static JObject SaveSimulation(ParticleSimulationModule simulation)
    {
        var node = new JObject
        {
            ["simulation_space"] = simulation.SimulationSpace.ToString(),
            ["gravity"] = SaveVector3(simulation.Gravity),
            ["gravity_scale"] = simulation.GravityScale,
            ["drag"] = simulation.Drag,
            ["size_over_lifetime"] = SaveFloatCurve(simulation.SizeOverLifetime),
            ["alpha_over_lifetime"] = SaveFloatCurve(simulation.AlphaOverLifetime),
            ["velocity_over_lifetime"] = SaveFloatCurve(simulation.VelocityOverLifetime),
            ["color_over_lifetime"] = SaveColorGradient(simulation.ColorOverLifetime),
        };

        // Additive key (ADR-0356): written only when it differs from its default.
        if (simulation.Damping != Vector3.Zero)
        {
            node["damping"] = SaveVector3(simulation.Damping);
        }

        // ADR-0408.
        if (simulation.MeshAngularDamping != 0f)
        {
            node["mesh_angular_damping"] = simulation.MeshAngularDamping;
        }

        if (!simulation.MeshAngularVelocityOverLifetime.IsOne)
        {
            node["mesh_angular_velocity_over_lifetime"] = SaveFloatCurve(simulation.MeshAngularVelocityOverLifetime);
        }

        if (simulation.Forces.Count > 0)
        {
            var forces = new JArray();
            foreach (ParticleForce force in simulation.Forces)
            {
                forces.Add(SaveForce(force));
            }
            node["forces"] = forces;
        }

        return node;
    }

    private static JObject SaveForce(ParticleForce force)
    {
        var node = new JObject { ["type"] = force.Type.ToString().ToLowerInvariant() };
        bool isDirectional = force.Type == ParticleForceType.Directional;
        if (!isDirectional && force.Center != Vector3.Zero)
        {
            node["center"] = SaveVector3(force.Center);
        }
        if (force.Axis != Vector3.Up)
        {
            node["axis"] = SaveVector3(force.Axis);
        }
        if (isDirectional && force.Space != ParticleSimulationSpace.Local)
        {
            node["space"] = force.Space.ToString().ToLowerInvariant();
        }
        if (force.ReadsFrom && force.From != ParticleForceOrigin.Point)
        {
            node["from"] = force.From.ToString().ToLowerInvariant();
        }
        node["strength"] = SaveFloatRange(force.Strength);
        if (!force.OverLifetime.IsOne)
        {
            node["over_lifetime"] = SaveFloatCurve(force.OverLifetime);
        }
        return node;
    }

    private static void LoadForces(List<ParticleForce> forces, JToken token, int version, string path)
    {
        RequireMotionModules(version, path);
        if (token is not JArray entries)
        {
            throw new JsonSerializationException($"{path}: expected an array of forces.");
        }

        for (int index = 0; index < entries.Count; index++)
        {
            string forcePath = $"{path}[{index}]";
            if (entries[index] is not JObject node)
            {
                throw new JsonSerializationException($"{forcePath}: expected an object.");
            }

            ParticleForceType type = ReadName(node["type"], $"{forcePath}.type", ForceTypeNames);
            bool isDirectional = type == ParticleForceType.Directional;
            if (isDirectional && version < ParticleEffectAsset.DirectionalForceVersion)
            {
                throw new JsonSerializationException($"{forcePath}.type directional: requires particle version {ParticleEffectAsset.DirectionalForceVersion}.");
            }
            if (isDirectional && node["center"] != null)
            {
                throw new JsonSerializationException($"{forcePath}.center: is not read by directional, which acts the same way everywhere.");
            }

            var force = new ParticleForce
            {
                Type = type,
                Center = node["center"] is { } center ? ReadFiniteVector3(center, $"{forcePath}.center") : Vector3.Zero,
                Axis = node["axis"] is { } axis ? ReadFiniteVector3(axis, $"{forcePath}.axis") : Vector3.Up,
                Strength = ReadFiniteRange(node["strength"], $"{forcePath}.strength"),
            };
            if (node["from"] is { } from)
            {
                if (!force.ReadsFrom)
                {
                    throw new JsonSerializationException($"{forcePath}.from: is only read by attraction and radial; {node["type"]} {(isDirectional ? "pushes along" : "turns around")} its axis.");
                }
                force.From = ReadName(from, $"{forcePath}.from", ForceOriginNames);
            }
            if (node["space"] is { } space)
            {
                if (!isDirectional)
                {
                    throw new JsonSerializationException($"{forcePath}.space: is only read by directional; {node["type"]} is in the axes of the emitter.");
                }
                force.Space = ReadName(space, $"{forcePath}.space", ForceSpaceNames);
            }
            if (node["over_lifetime"] is { } curve)
            {
                force.OverLifetime = ReadFiniteCurve(curve, $"{forcePath}.over_lifetime");
            }
            forces.Add(force);
        }
    }

    private static readonly (string Name, ParticleForceType Value)[] ForceTypeNames =
    {
        ("attraction", ParticleForceType.Attraction), ("vortex", ParticleForceType.Vortex),
        ("orbit", ParticleForceType.Orbit), ("radial", ParticleForceType.Radial),
        ("directional", ParticleForceType.Directional),
    };

    private static readonly (string Name, ParticleSimulationSpace Value)[] ForceSpaceNames =
    {
        ("local", ParticleSimulationSpace.Local), ("world", ParticleSimulationSpace.World),
    };

    private static readonly (string Name, ParticleForceOrigin Value)[] ForceOriginNames =
    {
        ("point", ParticleForceOrigin.Point), ("axis", ParticleForceOrigin.Axis),
    };

    private static readonly (string Name, ParticleMeshAlignment Value)[] MeshAlignmentNames =
    {
        ("emitter", ParticleMeshAlignment.Emitter), ("velocity", ParticleMeshAlignment.Velocity), ("camera_plane", ParticleMeshAlignment.CameraPlane),
    };

    /// <summary>Reads one of the names of a closed list; anything else is refused with the list.</summary>
    private static T ReadName<T>(JToken token, string path, (string Name, T Value)[] names)
    {
        if (token is { Type: JTokenType.String })
        {
            string read = token.Value<string>();
            foreach ((string name, T value) in names)
            {
                if (name == read)
                {
                    return value;
                }
            }
        }

        throw new JsonSerializationException($"{path}: must be {string.Join(", ", Array.ConvertAll(names, static entry => entry.Name))}, but is {token?.ToString(Formatting.None) ?? "missing"}.");
    }

    private static Vector3 ReadFiniteVector3(JToken token, string path)
    {
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object with x, y and z.");
        }
        return new Vector3(ReadFiniteFloat(node["x"], $"{path}.x"), ReadFiniteFloat(node["y"], $"{path}.y"), ReadFiniteFloat(node["z"], $"{path}.z"));
    }

    private static Vector3Range ReadFiniteVector3Range(JToken token, string path, int version)
    {
        RequireMotionModules(version, path);
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object with min and max.");
        }
        Vector3 min = ReadFiniteVector3(node["min"], $"{path}.min");
        Vector3 max = ReadFiniteVector3(node["max"], $"{path}.max");
        // Vector3Range would swap them silently, axis by axis.
        return min.X <= max.X && min.Y <= max.Y && min.Z <= max.Z
            ? new Vector3Range(min, max)
            : throw new JsonSerializationException($"{path}: min must not be above max on any axis.");
    }

    private static FloatRange ReadFiniteRange(JToken token, string path)
    {
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object with min and max.");
        }
        float min = ReadFiniteFloat(node["min"], $"{path}.min");
        float max = ReadFiniteFloat(node["max"], $"{path}.max");
        // FloatRange would swap them silently.
        return min <= max ? new FloatRange(min, max) : throw new JsonSerializationException($"{path}: min must not be above max.");
    }

    private static FloatCurve ReadFiniteCurve(JToken token, string path)
    {
        if (token is not JObject node || node["keys"] is not JArray { Count: > 0 } keys)
        {
            throw new JsonSerializationException($"{path}: expected an object with at least one key.");
        }
        var curve = new FloatCurve();
        for (int index = 0; index < keys.Count; index++)
        {
            curve.AddKey(ReadFiniteFloat(keys[index]["time"], $"{path}.keys[{index}].time"), ReadFiniteFloat(keys[index]["value"], $"{path}.keys[{index}].value"));
        }
        return curve;
    }

    private static Color ReadColor(JToken token, string path)
    {
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object with r, g, b and a.");
        }
        return new Color(ReadChannel("r"), ReadChannel("g"), ReadChannel("b"), ReadChannel("a"));

        byte ReadChannel(string channel)
            => node[channel] is { Type: JTokenType.Integer } value && byte.TryParse(value.ToString(Formatting.None), NumberStyles.None, CultureInfo.InvariantCulture, out byte result)
                ? result
                : throw new JsonSerializationException($"{path}.{channel}: expected an integer from 0 to 255.");
    }

    private static ParticleSimulationModule LoadSimulation(JObject node, int version, int emitterIndex)
    {
        var simulation = new ParticleSimulationModule();
        if (node == null)
        {
            return simulation;
        }

        simulation.SimulationSpace = node["simulation_space"] is { } spaceToken ? spaceToken.GetEnum<ParticleSimulationSpace>() : simulation.SimulationSpace;
        simulation.Gravity = node["gravity"] is { } gravityToken ? gravityToken.GetVector3() : simulation.Gravity;
        simulation.GravityScale = node["gravity_scale"]?.GetSingle() ?? simulation.GravityScale;
        simulation.Drag = node["drag"]?.GetSingle() ?? simulation.Drag;
        simulation.Damping = node["damping"] is { } dampingToken ? dampingToken.GetVector3() : simulation.Damping;
        simulation.SizeOverLifetime = LoadFloatCurve(node["size_over_lifetime"] as JObject, simulation.SizeOverLifetime);
        simulation.AlphaOverLifetime = LoadFloatCurve(node["alpha_over_lifetime"] as JObject, simulation.AlphaOverLifetime);
        simulation.VelocityOverLifetime = LoadFloatCurve(node["velocity_over_lifetime"] as JObject, simulation.VelocityOverLifetime);
        simulation.ColorOverLifetime = LoadColorGradient(node["color_over_lifetime"] as JObject, simulation.ColorOverLifetime, version, $"emitters[{emitterIndex}].simulation.color_over_lifetime");
        if (node["forces"] is { } forces)
        {
            LoadForces(simulation.Forces, forces, version, $"emitters[{emitterIndex}].simulation.forces");
        }
        if (node["mesh_angular_damping"] is { } damping)
        {
            string path = $"emitters[{emitterIndex}].simulation.mesh_angular_damping";
            RequireMotionModules(version, path);
            simulation.MeshAngularDamping = ReadFiniteFloat(damping, path);
        }
        if (node["mesh_angular_velocity_over_lifetime"] is { } curve)
        {
            string path = $"emitters[{emitterIndex}].simulation.mesh_angular_velocity_over_lifetime";
            RequireMotionModules(version, path);
            simulation.MeshAngularVelocityOverLifetime = ReadFiniteCurve(curve, path);
        }
        return simulation;
    }

    private static JObject SaveCollision(ParticleGroundCollisionModule collision)
    {
        var node = new JObject { ["ground_height"] = collision.GroundHeight };
        if (collision.Restitution != 0f)
        {
            node["restitution"] = collision.Restitution;
        }
        if (collision.TangentialRetention != 1f)
        {
            node["tangential_retention"] = collision.TangentialRetention;
        }
        if (collision.AngularRetention != 1f)
        {
            node["angular_retention"] = collision.AngularRetention;
        }
        if (collision.ContactLimit != 0)
        {
            node["contact_limit"] = collision.ContactLimit;
        }
        if (collision.RestSpeed is { } restSpeed)
        {
            node["rest_speed"] = restSpeed;
        }
        if (collision.JitterX != null || collision.JitterY != null || collision.JitterZ != null)
        {
            var jitter = new JObject();
            if (collision.JitterX is { } x)
            {
                jitter["x"] = SaveDiscreteRange(x);
            }
            if (collision.JitterY is { } y)
            {
                jitter["y"] = SaveDiscreteRange(y);
            }
            if (collision.JitterZ is { } z)
            {
                jitter["z"] = SaveDiscreteRange(z);
            }
            node["jitter"] = jitter;
        }
        return node;
    }

    private static ParticleGroundCollisionModule LoadCollision(JToken token, int version, int emitterIndex)
    {
        string path = $"emitters[{emitterIndex}].collision";
        var node = token as JObject;
        JToken restSpeedToken = node?["rest_speed"];
        if (restSpeedToken is not null && version < RestSpeedVersion)
        {
            throw new JsonSerializationException($"{path}.rest_speed: requires particle version {RestSpeedVersion}.");
        }
        if (version < GroundCollisionVersion)
        {
            throw new JsonSerializationException($"{path}: ground collision requires particle version {GroundCollisionVersion}.");
        }
        if (node is null)
        {
            throw new JsonSerializationException($"{path}: expected a ground collision object.");
        }

        var collision = new ParticleGroundCollisionModule
        {
            GroundHeight = ReadFiniteFloat(node["ground_height"], $"{path}.ground_height"),
            Restitution = node["restitution"] is { } restitution ? ReadFiniteFloat(restitution, $"{path}.restitution") : 0f,
            TangentialRetention = node["tangential_retention"] is { } retention ? ReadFiniteFloat(retention, $"{path}.tangential_retention") : 1f,
        };
        if (node["angular_retention"] is { } angularRetention)
        {
            RequireMotionModules(version, $"{path}.angular_retention");
            collision.AngularRetention = ReadFiniteFloat(angularRetention, $"{path}.angular_retention");
        }
        if (restSpeedToken is not null)
        {
            float restSpeed = ReadFiniteFloat(restSpeedToken, $"{path}.rest_speed");
            if (restSpeed < 0f)
            {
                throw new JsonSerializationException($"{path}.rest_speed: expected a non-negative speed.");
            }
            collision.RestSpeed = restSpeed;
        }
        if (node["contact_limit"] is { } limit)
        {
            if (limit.Type != JTokenType.Integer
                || !int.TryParse(limit.ToString(Formatting.None), NumberStyles.Integer, CultureInfo.InvariantCulture, out int count))
            {
                throw new JsonSerializationException($"{path}.contact_limit: expected a non-negative 32-bit integer.");
            }
            collision.ContactLimit = count;
        }
        if (node["jitter"] is { } jitterToken)
        {
            if (jitterToken is not JObject jitter)
            {
                throw new JsonSerializationException($"{path}.jitter: expected an object of axis grids.");
            }
            collision.JitterX = jitter["x"] is { } x ? LoadDiscreteRange(x, $"{path}.jitter.x", version) : null;
            collision.JitterY = jitter["y"] is { } y ? LoadDiscreteRange(y, $"{path}.jitter.y", version) : null;
            collision.JitterZ = jitter["z"] is { } z ? LoadDiscreteRange(z, $"{path}.jitter.z", version) : null;
        }
        return collision;
    }

    private static JObject SaveRenderer(ParticleRendererModule renderer)
    {
        var node = new JObject
        {
            ["render_mode"] = renderer.RenderMode.ToString(),
            ["texture_asset_id"] = renderer.TextureAssetId.ToString(),
            ["flipbook"] = SaveFlipbook(renderer.Flipbook ?? new ParticleFlipbookModule()),
            ["blend_mode"] = renderer.BlendMode.ToString(),
            ["sort_mode"] = renderer.SortMode.ToString(),
            ["depth_test"] = renderer.DepthTest,
            ["depth_write"] = renderer.DepthWrite,
            ["render_queue"] = renderer.RenderQueue,
            ["layer"] = renderer.Layer,
            ["always_visible"] = renderer.AlwaysVisible,
        };

        if (renderer.CameraOffset != 0.0f)
        {
            node["camera_offset"] = renderer.CameraOffset;
        }
        if (renderer.BillboardPivot != Vector2.Zero)
        {
            node["billboard_pivot"] = SaveVector2(renderer.BillboardPivot);
        }
        if (renderer.ModelAssetId != Guid.Empty)
        {
            node["model_asset_id"] = renderer.ModelAssetId.ToString();
        }
        if (renderer.MeshAlignment != ParticleMeshAlignment.Emitter)
        {
            node["mesh_alignment"] = Array.Find(MeshAlignmentNames, entry => entry.Value == renderer.MeshAlignment).Name;
        }
        if (renderer.LengthScale != 1f)
        {
            node["length_scale"] = renderer.LengthScale;
        }
        if (renderer.SpeedScale != 0f)
        {
            node["speed_scale"] = renderer.SpeedScale;
        }
        if (renderer.StretchFrontColor != Color.White)
        {
            node["stretch_front_color"] = SaveColor(renderer.StretchFrontColor);
        }
        if (renderer.StretchBackColor != Color.White)
        {
            node["stretch_back_color"] = SaveColor(renderer.StretchBackColor);
        }

        return node;
    }

    private static ParticleRendererModule LoadRenderer(JObject node, int version, int emitterIndex)
    {
        var renderer = new ParticleRendererModule();
        if (node == null)
        {
            return renderer;
        }

        renderer.RenderMode = node["render_mode"] is { } renderModeToken ? renderModeToken.GetEnum<ParticleRenderMode>() : renderer.RenderMode;
        if (renderer.RenderMode == ParticleRenderMode.StretchedBillboard)
        {
            RequireMotionModules(version, $"emitters[{emitterIndex}].renderer.render_mode StretchedBillboard");
        }
        renderer.TextureAssetId = node["texture_asset_id"]?.GetGuid() ?? renderer.TextureAssetId;
        renderer.ModelAssetId = node["model_asset_id"]?.GetGuid() ?? renderer.ModelAssetId;
        renderer.Flipbook = LoadFlipbook(node["flipbook"] as JObject, renderer.Flipbook, version, $"emitters[{emitterIndex}].renderer.flipbook");
        renderer.BlendMode = node["blend_mode"] is { } blendModeToken ? blendModeToken.GetEnum<ParticleBlendMode>() : renderer.BlendMode;
        if (renderer.BlendMode == ParticleBlendMode.Subtractive)
        {
            RequireMotionModules(version, $"emitters[{emitterIndex}].renderer.blend_mode Subtractive");
        }
        renderer.SortMode = node["sort_mode"] is { } sortModeToken ? sortModeToken.GetEnum<ParticleSortMode>() : renderer.SortMode;
        renderer.DepthTest = node["depth_test"]?.GetBoolean() ?? renderer.DepthTest;
        renderer.DepthWrite = node["depth_write"]?.GetBoolean() ?? renderer.DepthWrite;
        renderer.RenderQueue = node["render_queue"]?.GetInt32() ?? renderer.RenderQueue;
        renderer.Layer = node["layer"]?.GetInt32() ?? renderer.Layer;
        renderer.AlwaysVisible = node["always_visible"]?.GetBoolean() ?? renderer.AlwaysVisible;
        renderer.CameraOffset = node["camera_offset"]?.GetSingle() ?? renderer.CameraOffset;
        if (node["mesh_alignment"] is { } alignment)
        {
            string path = $"emitters[{emitterIndex}].renderer.mesh_alignment";
            RequireMotionModules(version, path);
            renderer.MeshAlignment = ReadName(alignment, path, MeshAlignmentNames);
        }
        if (ReadStretchKey("length_scale", out string lengthPath) is { } lengthScale)
        {
            renderer.LengthScale = ReadFiniteFloat(lengthScale, lengthPath);
        }
        if (ReadStretchKey("speed_scale", out string speedPath) is { } speedScale)
        {
            renderer.SpeedScale = ReadFiniteFloat(speedScale, speedPath);
        }
        if (ReadStretchKey("stretch_front_color", out string frontPath) is { } frontColor)
        {
            renderer.StretchFrontColor = ReadColor(frontColor, frontPath);
        }
        if (ReadStretchKey("stretch_back_color", out string backPath) is { } backColor)
        {
            renderer.StretchBackColor = ReadColor(backColor, backPath);
        }
        if (node["billboard_pivot"] is { } pivotToken)
        {
            string path = $"emitters[{emitterIndex}].renderer.billboard_pivot";
            if (version < BillboardPivotVersion)
            {
                throw new JsonSerializationException($"{path}: requires particle version {BillboardPivotVersion}.");
            }
            if (pivotToken is not JObject pivot
                || !TryReadFiniteComponent(pivot["x"], out float x)
                || !TryReadFiniteComponent(pivot["y"], out float y))
            {
                throw new JsonSerializationException($"{path}: expected an object with finite numeric x and y.");
            }
            renderer.BillboardPivot = new Vector2(x, y);
        }
        return renderer;

        JToken ReadStretchKey(string key, out string path)
        {
            path = $"emitters[{emitterIndex}].renderer.{key}";
            if (node[key] is not { } token)
            {
                return null;
            }

            RequireMotionModules(version, path);
            return token;
        }
    }

    private static readonly (string Name, RibbonTextureMode Value)[] RibbonTextureModeNames =
    {
        ("stretch", RibbonTextureMode.Stretch), ("repeat_per_segment", RibbonTextureMode.RepeatPerSegment),
    };

    private static readonly (string Name, RibbonAlignment Value)[] RibbonAlignmentNames =
    {
        ("camera", RibbonAlignment.Camera), ("axis", RibbonAlignment.Axis),
    };

    /// <summary>Writes the lifetime and the width, which have no default in a file, then what differs from its default.</summary>
    private static JObject SaveTrail(ParticleTrailModule trail)
    {
        var defaults = new ParticleTrailModule();
        var node = new JObject { ["lifetime_seconds"] = trail.LifetimeSeconds };
        WriteUnless(trail.MinVertexDistance == defaults.MinVertexDistance, "min_vertex_distance", trail.MinVertexDistance);
        WriteUnless(trail.MaxPoints == defaults.MaxPoints, "max_points", trail.MaxPoints);
        node["width"] = trail.Width;
        if (!trail.WidthOverTrail.IsOne)
        {
            node["width_over_trail"] = SaveFloatCurve(trail.WidthOverTrail);
        }
        if (!trail.ColorOverTrail.IsWhite)
        {
            node["color_over_trail"] = SaveColorGradient(trail.ColorOverTrail);
        }
        WriteUnless(trail.TextureAssetId == Guid.Empty, "texture_asset_id", trail.TextureAssetId.ToString());
        WriteUnless(trail.TextureMode == defaults.TextureMode, "texture_mode", Array.Find(RibbonTextureModeNames, entry => entry.Value == trail.TextureMode).Name);
        WriteUnless(trail.Alignment == defaults.Alignment, "alignment", Array.Find(RibbonAlignmentNames, entry => entry.Value == trail.Alignment).Name);
        if (trail.WidthAxis != defaults.WidthAxis)
        {
            node["width_axis"] = SaveVector3(trail.WidthAxis);
        }
        WriteUnless(trail.Jitter == defaults.Jitter, "jitter", trail.Jitter);
        WriteUnless(trail.JitterIntervalSeconds == defaults.JitterIntervalSeconds, "jitter_interval_seconds", trail.JitterIntervalSeconds);
        WriteUnless(trail.InheritParticleColor, "inherit_particle_color", trail.InheritParticleColor);
        WriteUnless(trail.DieWithParticle, "die_with_particle", trail.DieWithParticle);
        WriteUnless(trail.DrawParticle, "draw_particle", trail.DrawParticle);
        return node;

        void WriteUnless(bool isDefault, string key, JToken value)
        {
            if (!isDefault)
            {
                node[key] = value;
            }
        }
    }

    private static ParticleTrailModule LoadTrail(JToken token, int version, string path)
    {
        RequireMotionModules(version, path);
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object.");
        }

        var trail = new ParticleTrailModule
        {
            LifetimeSeconds = ReadFiniteFloat(node["lifetime_seconds"], $"{path}.lifetime_seconds"),
            Width = ReadFiniteFloat(node["width"], $"{path}.width"),
        };
        trail.MinVertexDistance = ReadFloat("min_vertex_distance", trail.MinVertexDistance);
        trail.Jitter = ReadFloat("jitter", trail.Jitter);
        trail.JitterIntervalSeconds = ReadFloat("jitter_interval_seconds", trail.JitterIntervalSeconds);
        trail.InheritParticleColor = ReadBool("inherit_particle_color", trail.InheritParticleColor);
        trail.DieWithParticle = ReadBool("die_with_particle", trail.DieWithParticle);
        trail.DrawParticle = ReadBool("draw_particle", trail.DrawParticle);
        if (node["max_points"] is { } points)
        {
            trail.MaxPoints = points.Type == JTokenType.Integer && int.TryParse(points.ToString(Formatting.None), NumberStyles.Integer, CultureInfo.InvariantCulture, out int count)
                ? count
                : throw new JsonSerializationException($"{path}.max_points: expected an integer.");
        }
        if (node["width_over_trail"] is { } width)
        {
            trail.WidthOverTrail = ReadFiniteCurve(width, $"{path}.width_over_trail");
        }
        if (node["color_over_trail"] is { } color)
        {
            trail.ColorOverTrail = LoadColorGradient(color as JObject ?? throw new JsonSerializationException($"{path}.color_over_trail: expected an object with color_keys and alpha_keys."),
                trail.ColorOverTrail, version, $"{path}.color_over_trail");
        }
        if (node["texture_asset_id"] is { } texture)
        {
            trail.TextureAssetId = texture.Type == JTokenType.String && Guid.TryParse(texture.Value<string>(), out Guid id)
                ? id
                : throw new JsonSerializationException($"{path}.texture_asset_id: expected the id of an asset.");
        }
        if (node["texture_mode"] is { } mode)
        {
            trail.TextureMode = ReadName(mode, $"{path}.texture_mode", RibbonTextureModeNames);
        }
        if (node["alignment"] is { } alignment)
        {
            trail.Alignment = ReadName(alignment, $"{path}.alignment", RibbonAlignmentNames);
        }
        if (node["width_axis"] is { } axis)
        {
            trail.WidthAxis = ReadFiniteVector3(axis, $"{path}.width_axis");
        }
        return trail;

        float ReadFloat(string key, float fallback)
            => node[key] is { } value ? ReadFiniteFloat(value, $"{path}.{key}") : fallback;

        bool ReadBool(string key, bool fallback)
            => node[key] is not { } value ? fallback
                : value.Type == JTokenType.Boolean ? value.Value<bool>()
                : throw new JsonSerializationException($"{path}.{key}: expected true or false.");
    }

    private static bool TryReadFiniteComponent(JToken token, out float value)
    {
        value = token?.Type is JTokenType.Integer or JTokenType.Float ? token.GetSingle() : float.NaN;
        return float.IsFinite(value);
    }

    private static JObject SaveFlipbook(ParticleFlipbookModule flipbook)
    {
        var node = new JObject
        {
            ["columns"] = flipbook.Columns,
            ["rows"] = flipbook.Rows,
            ["frame_count"] = flipbook.FrameCount,
            ["random_start_frame"] = flipbook.RandomStartFrame,
            ["frames_per_second"] = flipbook.FramesPerSecond,
            ["frame_over_lifetime"] = SaveFloatCurve(flipbook.FrameOverLifetime ?? FloatCurve.Constant(0.0f)),
        };

        // Version 6 keys (ADR-0384), written only when they differ from their default.
        if (flipbook.Animation != ParticleFlipbookAnimation.WholeSheet)
        {
            node["animation"] = GetFlipbookAnimationName(flipbook.Animation);
        }
        if (flipbook.RowMode != ParticleFlipbookRowMode.Fixed)
        {
            node["row_mode"] = GetFlipbookRowModeName(flipbook.RowMode);
        }
        if (flipbook.Row != 0)
        {
            node["row"] = flipbook.Row;
        }

        return node;
    }

    /// <summary>The name of a flipbook animation in a <c>.particle</c> file (ADR-0384).</summary>
    public static string GetFlipbookAnimationName(ParticleFlipbookAnimation animation)
        => animation switch
        {
            ParticleFlipbookAnimation.WholeSheet => "whole_sheet",
            ParticleFlipbookAnimation.SingleRow => "single_row",
            _ => throw new ArgumentOutOfRangeException(nameof(animation), animation, "Unknown flipbook animation."),
        };

    /// <summary>The name of a flipbook row mode in a <c>.particle</c> file (ADR-0384).</summary>
    public static string GetFlipbookRowModeName(ParticleFlipbookRowMode rowMode)
        => rowMode switch
        {
            ParticleFlipbookRowMode.Fixed => "fixed",
            ParticleFlipbookRowMode.Random => "random",
            _ => throw new ArgumentOutOfRangeException(nameof(rowMode), rowMode, "Unknown flipbook row mode."),
        };

    private static ParticleFlipbookModule LoadFlipbook(JObject node, ParticleFlipbookModule fallback, int version, string path)
    {
        if (node == null)
        {
            return fallback;
        }

        var flipbook = new ParticleFlipbookModule
        {
            Columns = node["columns"]?.GetInt32() ?? fallback.Columns,
            Rows = node["rows"]?.GetInt32() ?? fallback.Rows,
            FrameCount = node["frame_count"]?.GetInt32() ?? fallback.FrameCount,
            RandomStartFrame = node["random_start_frame"]?.GetBoolean() ?? fallback.RandomStartFrame,
            FramesPerSecond = node["frames_per_second"]?.GetSingle() ?? fallback.FramesPerSecond,
        };
        flipbook.FrameOverLifetime = LoadFloatCurve(node["frame_over_lifetime"] as JObject, fallback.FrameOverLifetime);

        foreach (string key in FlipbookRowKeys)
        {
            if (node[key] != null && version < FlipbookRowVersion)
            {
                throw new JsonSerializationException($"{path}.{key}: requires particle version {FlipbookRowVersion}.");
            }
        }

        if (node["animation"] is { } animationToken)
        {
            string name = animationToken.Type == JTokenType.String ? animationToken.GetString() : null;
            flipbook.Animation = name switch
            {
                "whole_sheet" => ParticleFlipbookAnimation.WholeSheet,
                "single_row" => ParticleFlipbookAnimation.SingleRow,
                _ => throw new JsonSerializationException($"{path}.animation: must be whole_sheet or single_row, but is {animationToken.ToString(Formatting.None)}."),
            };
        }
        if (node["row_mode"] is { } rowModeToken)
        {
            string name = rowModeToken.Type == JTokenType.String ? rowModeToken.GetString() : null;
            flipbook.RowMode = name switch
            {
                "fixed" => ParticleFlipbookRowMode.Fixed,
                "random" => ParticleFlipbookRowMode.Random,
                _ => throw new JsonSerializationException($"{path}.row_mode: must be fixed or random, but is {rowModeToken.ToString(Formatting.None)}."),
            };
        }
        if (node["row"] is { } rowToken)
        {
            if (rowToken is not JValue { Value: long row } || row is < int.MinValue or > int.MaxValue)
            {
                throw new JsonSerializationException($"{path}.row: must be an integer, but is {rowToken.ToString(Formatting.None)}.");
            }
            flipbook.Row = (int)row;
        }
        return flipbook;
    }

    private static readonly string[] FlipbookRowKeys = { "animation", "row_mode", "row" };

    private static JObject SaveFloatRange(FloatRange range)
        => new()
        {
            ["min"] = range.Min,
            ["max"] = range.Max,
        };

    private static FloatRange LoadFloatRange(JObject node, FloatRange fallback)
    {
        if (node == null)
        {
            return fallback;
        }

        return new FloatRange(node["min"]?.GetSingle() ?? fallback.Min, node["max"]?.GetSingle() ?? fallback.Max);
    }

    private static JObject SaveVector2Range(Vector2Range range)
        => new()
        {
            ["min"] = SaveVector2(range.Min),
            ["max"] = SaveVector2(range.Max),
        };

    private static Vector2Range LoadVector2Range(JObject node, Vector2Range fallback)
    {
        if (node == null)
        {
            return fallback;
        }

        Vector2 min = node["min"] is { } minToken ? minToken.GetVector2() : fallback.Min;
        Vector2 max = node["max"] is { } maxToken ? maxToken.GetVector2() : fallback.Max;
        return new Vector2Range(min, max);
    }

    private static JObject SaveVector3Range(Vector3Range range)
        => new()
        {
            ["min"] = SaveVector3(range.Min),
            ["max"] = SaveVector3(range.Max),
        };

    private static Vector3Range LoadVector3Range(JObject node, Vector3Range fallback)
    {
        if (node == null)
        {
            return fallback;
        }

        Vector3 min = node["min"] is { } minToken ? minToken.GetVector3() : fallback.Min;
        Vector3 max = node["max"] is { } maxToken ? maxToken.GetVector3() : fallback.Max;
        return new Vector3Range(min, max);
    }

    private static JObject SaveFloatCurve(FloatCurve curve)
    {
        var node = new JObject();
        var keysNode = new JArray();
        for (int keyIndex = 0; keyIndex < curve.Keys.Count; keyIndex++)
        {
            FloatCurveKey key = curve.Keys[keyIndex];
            keysNode.Add(new JObject
            {
                ["time"] = key.Time,
                ["value"] = key.Value,
            });
        }

        node["keys"] = keysNode;
        return node;
    }

    private static FloatCurve LoadFloatCurve(JObject node, FloatCurve fallback)
    {
        if (node == null || node["keys"] is not JArray keysNode)
        {
            return fallback;
        }

        var curve = new FloatCurve();
        for (int keyIndex = 0; keyIndex < keysNode.Count; keyIndex++)
        {
            if (keysNode[keyIndex] is not JObject keyNode)
            {
                continue;
            }

            curve.AddKey(keyNode["time"]?.GetSingle() ?? 0.0f, keyNode["value"]?.GetSingle() ?? 0.0f);
        }

        return curve;
    }

    private static JObject SaveColorGradient(ColorGradient gradient)
    {
        var node = new JObject();
        var colorKeysNode = new JArray();
        for (int keyIndex = 0; keyIndex < gradient.ColorKeys.Count; keyIndex++)
        {
            ColorGradientKey key = gradient.ColorKeys[keyIndex];
            var keyNode = new JObject
            {
                ["time"] = key.Time,
                ["color"] = SaveColor(key.Color),
            };

            // ADR-0397: written only when it differs from 1, so a gradient without intensity is written exactly as before.
            if (key.Intensity != 1.0f)
            {
                keyNode["intensity"] = key.Intensity;
            }

            colorKeysNode.Add(keyNode);
        }

        var alphaKeysNode = new JArray();
        for (int keyIndex = 0; keyIndex < gradient.AlphaKeys.Count; keyIndex++)
        {
            AlphaGradientKey key = gradient.AlphaKeys[keyIndex];
            alphaKeysNode.Add(new JObject
            {
                ["time"] = key.Time,
                ["alpha"] = key.Alpha,
            });
        }

        node["color_keys"] = colorKeysNode;
        node["alpha_keys"] = alphaKeysNode;
        return node;
    }

    private static ColorGradient LoadColorGradient(JObject node, ColorGradient fallback, int version, string path)
    {
        if (node == null)
        {
            return fallback;
        }

        var gradient = new ColorGradient();
        if (node["color_keys"] is JArray colorKeysNode)
        {
            for (int keyIndex = 0; keyIndex < colorKeysNode.Count; keyIndex++)
            {
                if (colorKeysNode[keyIndex] is not JObject keyNode)
                {
                    continue;
                }

                Color color = keyNode["color"] is { } colorToken ? colorToken.GetColor() : Color.White;
                float intensity = 1.0f;
                if (keyNode["intensity"] is { } intensityToken)
                {
                    string intensityPath = $"{path}.color_keys[{keyIndex}].intensity";
                    if (version < ParticleEffectAsset.HdrColorVersion)
                    {
                        throw new JsonSerializationException($"{intensityPath}: requires particle version {ParticleEffectAsset.HdrColorVersion}.");
                    }

                    if (!TryReadFiniteComponent(intensityToken, out intensity) || !ColorGradientKey.IsValidIntensity(intensity))
                    {
                        throw new JsonSerializationException($"{intensityPath}: must be a finite number, 0 or more.");
                    }
                }

                gradient.AddColorKey(keyNode["time"]?.GetSingle() ?? 0.0f, color, intensity);
            }
        }

        if (node["alpha_keys"] is JArray alphaKeysNode)
        {
            for (int keyIndex = 0; keyIndex < alphaKeysNode.Count; keyIndex++)
            {
                if (alphaKeysNode[keyIndex] is not JObject keyNode)
                {
                    continue;
                }

                gradient.AddAlphaKey(keyNode["time"]?.GetSingle() ?? 0.0f, keyNode["alpha"]?.GetSingle() ?? 1.0f);
            }
        }

        return gradient.ColorKeys.Count == 0 && gradient.AlphaKeys.Count == 0 ? fallback : gradient;
    }

    private static JObject SaveVector2(Vector2 value)
        => new()
        {
            ["x"] = value.X,
            ["y"] = value.Y,
        };

    private static JObject SaveVector3(Vector3 value)
        => new()
        {
            ["x"] = value.X,
            ["y"] = value.Y,
            ["z"] = value.Z,
        };

    private static JObject SaveColor(Color color)
        => new()
        {
            ["r"] = color.R,
            ["g"] = color.G,
            ["b"] = color.B,
            ["a"] = color.A,
        };
}