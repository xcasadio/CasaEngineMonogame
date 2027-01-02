using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Particles.Serialization;

public static partial class ParticleEffectAssetJsonSerializer
{
    internal const int DiscreteSamplingVersion = 3;
    internal const int MeshRenderingVersion = 3;
    internal const int GroundCollisionVersion = 3;
    internal const int SubEmitterVersion = 3;
    internal const int ExtendedModulesVersion = 3;
    internal const int RestSpeedVersion = 4;
    internal const int BillboardPivotVersion = 5;
    internal const int FlipbookRowVersion = 6;

    public static void Load(ParticleEffectAsset asset, JObject node)
        => Load(asset, node, allowIncompleteConfiguration: false);

    internal static void Load(ParticleEffectAsset asset, JObject node, bool allowIncompleteConfiguration)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        int version = node["version"]?.GetInt32() ?? ParticleEffectAsset.LegacyWriteVersion;
        if (version <= 0)
        {
            throw new InvalidOperationException($"Particle effect asset version {version} is not valid: versions start at 1.");
        }

        if (!CanMigrate(version))
        {
            throw new InvalidOperationException($"Particle effect asset version {version} is newer than supported version {ParticleEffectAsset.CurrentVersion}.");
        }

        if (version >= ParticleEffectAsset.ModuleStackVersion)
        {
            RefuseOtherEffectKeys(node);
        }

        WriteVersion(node, Math.Max(version, ParticleEffectAsset.LegacyWriteVersion));

        asset.Version = ParticleEffectAsset.CurrentVersion;
        asset.Seed = node["seed"]?.GetUInt32() ?? ParticleEffectAsset.DefaultSeed;
        asset.Emitters.Clear();
        LoadParameters(asset, node, version);

        if (node["emitters"] is not JArray emittersNode)
        {
            return;
        }

        for (int emitterIndex = 0; emitterIndex < emittersNode.Count; emitterIndex++)
        {
            if (emittersNode[emitterIndex] is not JObject emitterNode)
            {
                // Skipping it would remove it from the file at the next save.
                throw new JsonSerializationException($"emitters[{emitterIndex}]: expected an object.");
            }

            asset.Emitters.Add(LoadEmitter(emitterNode, version, emitterIndex, allowIncompleteConfiguration));
        }

        if (!allowIncompleteConfiguration && asset.GetParameterError() is { } parameterError)
        {
            throw new JsonSerializationException(parameterError);
        }

        if (!allowIncompleteConfiguration && asset.ResolveSubEmitters(out _, out _) is { } subEmitterError)
        {
            throw new JsonSerializationException(subEmitterError);
        }
    }

    public static bool CanMigrate(int version)
        => version > 0 && version <= ParticleEffectAsset.CurrentVersion;

    /// <summary>Refuses a key of version 8 in an older file, with its path.</summary>
    private static void RequireMotionModules(int version, string path)
    {
        if (version < ParticleEffectAsset.MotionModulesVersion)
        {
            throw new JsonSerializationException($"{path}: requires particle version {ParticleEffectAsset.MotionModulesVersion}.");
        }
    }

    internal static void WriteVersion(JObject node, int version)
    {
        node["version"] = version;
        node["schema_version"] = version;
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
        };
        if (version >= ParticleEffectAsset.ModuleStackVersion)
        {
            LoadStack(emitter, node, version, emitterIndex);
            if (!allowIncompleteConfiguration)
            {
                RefuseStackConfiguration(emitter, emitterIndex);
            }
        }
        else
        {
            LoadFixedGroups(emitter, node, version, emitterIndex);
            if (!allowIncompleteConfiguration)
            {
                RefuseFixedGroupConfiguration(emitter, emitterIndex);
            }
        }
        LoadSubEmitters(emitter, node, version, emitterIndex);
        return emitter;
    }

    // The paths are the ones of the objects the older versions hold.
    private static void RefuseFixedGroupConfiguration(ParticleEmitterDefinition emitter, int emitterIndex)
    {
        if (emitter.GetRenderConfigurationError() is { } error)
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].renderer: {error}");
        }
        if (emitter.GetCollisionConfigurationError() is { } collisionError)
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].collision: {collisionError}");
        }
        if (ForceModule.GetConfigurationError(emitter.GetEnabled<ForceModule>()) is { } forceError)
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].simulation.{forceError}");
        }
        if (emitter.FindEnabled<RibbonModule>()?.GetConfigurationError(emitter.MaxParticles) is { } trailError)
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].trail.{trailError}");
        }
    }

    // The objects of the versions before the module stack, converted into modules.
    private static void LoadFixedGroups(ParticleEmitterDefinition emitter, JObject node, int version, int emitterIndex)
    {
        if (node["modules"] != null)
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].modules: requires particle version {ParticleEffectAsset.ModuleStackVersion}.");
        }
        LoadEmission(emitter, node["emission"] as JObject);
        LoadShape(emitter, node["shape"] as JObject);
        LoadInitial(emitter, node["initial"] as JObject, version, emitterIndex);
        LoadFlip(emitter, node["flip"] as JObject);
        LoadRenderer(emitter, node["renderer"] as JObject, version, emitterIndex);
        if (node["trail"] is { } trail)
        {
            emitter.Modules.Add(LoadTrail(trail, version, $"emitters[{emitterIndex}].trail"));
        }
        LoadSimulation(emitter, node["simulation"] as JObject, version, emitterIndex);
        if (node["collision"] is { } collision)
        {
            emitter.Modules.Add(LoadCollision(collision, version, emitterIndex));
        }
        if (version < MeshRenderingVersion && (emitter.Draw.RenderMode == ParticleRenderMode.Mesh
            || emitter.Draw.ModelAssetId != Guid.Empty))
        {
            throw new JsonSerializationException($"emitters[{emitterIndex}].renderer: Mesh rendering requires particle version {MeshRenderingVersion}.");
        }
        OrderConvertedStack(emitter.Modules);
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
            if (version >= ParticleEffectAsset.ModuleStackVersion)
            {
                RefuseOtherKeys(rule, rulePath, "event", "target_emitter_id", "count");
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

    // A module is added only for a value that differs from what the writer writes without it.
    private static void LoadEmission(ParticleEmitterDefinition emitter, JObject node)
    {
        var rate = new RateModule();
        rate.Rate = node?["rate_over_time"]?.GetSingle() ?? rate.Rate;
        if (!HasBits(rate.Rate, 0f))
        {
            emitter.Modules.Add(rate);
        }

        if (node?["bursts"] is not JArray burstsNode)
        {
            return;
        }

        var bursts = new BurstsModule();

        for (int burstIndex = 0; burstIndex < burstsNode.Count; burstIndex++)
        {
            if (burstsNode[burstIndex] is not JObject burstNode)
            {
                WarnIgnoredEntry($"bursts[{burstIndex}]");
                continue;
            }

            bursts.Bursts.Add(new ParticleBurst
            {
                Time = burstNode["time"]?.GetSingle() ?? 0.0f,
                CountMin = burstNode["count_min"]?.GetInt32() ?? 1,
                CountMax = burstNode["count_max"]?.GetInt32() ?? 1,
            });
        }

        if (bursts.Bursts.Count > 0)
        {
            emitter.Modules.Add(bursts);
        }
    }

    private static void LoadShape(ParticleEmitterDefinition emitter, JObject node)
    {
        if (node == null)
        {
            return;
        }

        var shape = new ShapeModule();

        shape.ShapeType = node["shape_type"] is { } shapeTypeToken ? shapeTypeToken.GetEnum<ParticleShapeType>() : shape.ShapeType;
        shape.Size = node["size"] is { } sizeToken ? sizeToken.GetVector3() : shape.Size;
        shape.Radius = node["radius"]?.GetSingle() ?? shape.Radius;
        shape.AngleDegrees = node["angle_degrees"]?.GetSingle() ?? shape.AngleDegrees;
        shape.EmitFromShell = node["emit_from_shell"]?.GetBoolean() ?? shape.EmitFromShell;
        shape.ArcDegrees = node["arc_degrees"]?.GetSingle() ?? shape.ArcDegrees;
        shape.RotationDegrees = node["rotation_degrees"] is { } rotationToken ? rotationToken.GetVector3() : shape.RotationDegrees;
        shape.DirectionFromAngle = node["direction_from_angle"]?.GetBoolean() ?? shape.DirectionFromAngle;
        if (!IsDefaultShape(shape))
        {
            emitter.Modules.Add(shape);
        }
    }

    private static bool IsDefaultShape(ShapeModule shape)
    {
        var absent = new ShapeModule();
        return shape.ShapeType == absent.ShapeType
            && HasBits(shape.Size, absent.Size)
            && HasBits(shape.Radius, absent.Radius)
            && HasBits(shape.AngleDegrees, absent.AngleDegrees)
            && shape.EmitFromShell == absent.EmitFromShell
            && HasBits(shape.ArcDegrees, absent.ArcDegrees)
            && HasBits(shape.RotationDegrees, absent.RotationDegrees)
            && shape.DirectionFromAngle == absent.DirectionFromAngle;
    }

    private static void LoadInitial(ParticleEmitterDefinition emitter, JObject node, int version, int emitterIndex)
    {
        if (node == null)
        {
            return;
        }

        ParticleModule initial = emitter.FindModule<ParticleModule>();
        var addVelocity = new AddVelocityModule();
        var meshRotation = new MeshRotationModule();

        initial.Lifetime = LoadFloatRange(node["lifetime"] as JObject, initial.Lifetime);
        initial.Speed = LoadFloatRange(node["speed"] as JObject, initial.Speed);
        initial.Rotation = LoadFloatRange(node["rotation"] as JObject, initial.Rotation);
        initial.AngularVelocity = LoadFloatRange(node["angular_velocity"] as JObject, initial.AngularVelocity);
        initial.Size = LoadVector2Range(node["size"] as JObject, initial.Size);
        initial.StartColor = LoadColorGradient(node["start_color"] as JObject, initial.StartColor, version, $"emitters[{emitterIndex}].initial.start_color");
        addVelocity.Velocity = LoadVector3Range(node["velocity_add"] as JObject, addVelocity.Velocity);
        initial.UniformSize = node["uniform_size"]?.GetBoolean() ?? initial.UniformSize;

        if (node["mesh_yaw_degrees"] is { } yaw)
        {
            meshRotation.YawDegrees = LoadDiscreteRange(yaw, $"emitters[{emitterIndex}].initial.mesh_yaw_degrees", version);
        }

        if (node["mesh_rotation_degrees"] is { } rotation)
        {
            meshRotation.RotationDegrees = ReadFiniteVector3Range(rotation, $"emitters[{emitterIndex}].initial.mesh_rotation_degrees", version);
        }

        if (node["mesh_angular_velocity"] is { } angularVelocity)
        {
            meshRotation.AngularVelocity = ReadFiniteVector3Range(angularVelocity, $"emitters[{emitterIndex}].initial.mesh_angular_velocity", version);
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
                addVelocity.XGrid = LoadDiscreteRange(x, $"{path}.x", version);
            }

            if (axes["y"] is { } y)
            {
                addVelocity.YGrid = LoadDiscreteRange(y, $"{path}.y", version);
            }

            if (axes["z"] is { } z)
            {
                addVelocity.ZGrid = LoadDiscreteRange(z, $"{path}.z", version);
            }
        }

        if (!addVelocity.Velocity.IsZero || addVelocity.HasGrid)
        {
            emitter.Modules.Add(addVelocity);
        }

        if (meshRotation.YawDegrees != null || !meshRotation.RotationDegrees.IsZero || !meshRotation.AngularVelocity.IsZero)
        {
            emitter.Modules.Add(meshRotation);
        }
    }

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

    private static void LoadFlip(ParticleEmitterDefinition emitter, JObject node)
    {
        if (node == null)
        {
            return;
        }

        var flip = new FlipModule();

        flip.XProbability = node["x_probability"]?.GetSingle() ?? flip.XProbability;
        flip.YProbability = node["y_probability"]?.GetSingle() ?? flip.YProbability;
        if (!HasBits(flip.XProbability, 0f) || !HasBits(flip.YProbability, 0f))
        {
            emitter.Modules.Add(flip);
        }
    }

    private static void LoadForces(List<EmitterModule> modules, JToken token, int version, string path)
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

            ForceModule force = ForceModule.Create(type);
            force.Center = node["center"] is { } center ? ReadFiniteVector3(center, $"{forcePath}.center") : Vector3.Zero;
            force.Axis = node["axis"] is { } axis ? ReadFiniteVector3(axis, $"{forcePath}.axis") : Vector3.Up;
            force.Strength = ReadFiniteRange(node["strength"], $"{forcePath}.strength");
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
            modules.Add(force);
        }
    }

    internal static readonly (string Name, ParticleForceType Value)[] ForceTypeNames =
    {
        ("attraction", ParticleForceType.Attraction), ("vortex", ParticleForceType.Vortex),
        ("orbit", ParticleForceType.Orbit), ("radial", ParticleForceType.Radial),
        ("directional", ParticleForceType.Directional),
    };

    internal static readonly (string Name, ParticleSimulationSpace Value)[] ForceSpaceNames =
    {
        ("local", ParticleSimulationSpace.Local), ("world", ParticleSimulationSpace.World),
    };

    internal static readonly (string Name, ParticleForceOrigin Value)[] ForceOriginNames =
    {
        ("point", ParticleForceOrigin.Point), ("axis", ParticleForceOrigin.Axis),
    };

    internal static readonly (string Name, ParticleMeshAlignment Value)[] MeshAlignmentNames =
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

    // Turns the simulation object of the current format into modules. A module is added only for a value the writer would not
    // write for its absence, so that a saved file keeps its bytes.
    private static void LoadSimulation(ParticleEmitterDefinition emitter, JObject node, int version, int emitterIndex)
    {
        if (node == null)
        {
            return;
        }

        emitter.SimulationSpace = node["simulation_space"] is { } spaceToken ? spaceToken.GetEnum<ParticleSimulationSpace>() : emitter.SimulationSpace;
        // A file holds a vector and a factor: the module holds their product. A product of zero is kept as a module too, since
        // adding +0 to a velocity turns a -0 into +0.
        Vector3 gravity = node["gravity"] is { } gravityToken ? gravityToken.GetVector3() : new Vector3(0f, -9.81f, 0f);
        float factor = node["gravity_scale"]?.GetSingle() ?? 0f;
        if (!HasBits(gravity, 0f, -9.81f, 0f) || !HasBits(factor, 0f))
        {
            emitter.Modules.Add(new GravityModule { Acceleration = gravity * factor });
        }

        float drag = node["drag"]?.GetSingle() ?? 0f;
        if (!HasBits(drag, 0f))
        {
            emitter.Modules.Add(new DragModule { Drag = drag });
        }

        Vector3 damping = node["damping"] is { } dampingToken ? dampingToken.GetVector3() : Vector3.Zero;
        if (damping != Vector3.Zero)
        {
            emitter.Modules.Add(new DampingModule { Damping = damping });
        }

        FloatCurve size = LoadFloatCurve(node["size_over_lifetime"] as JObject, null);
        if (size != null && !IsDefaultCurve(size))
        {
            emitter.Modules.Add(new SizeOverLifeModule { Curve = size });
        }

        FloatCurve alpha = LoadFloatCurve(node["alpha_over_lifetime"] as JObject, null);
        if (alpha != null && !IsDefaultCurve(alpha))
        {
            emitter.Modules.Add(new AlphaOverLifeModule { Curve = alpha });
        }

        FloatCurve speed = LoadFloatCurve(node["velocity_over_lifetime"] as JObject, null);
        if (speed != null && !IsDefaultCurve(speed))
        {
            emitter.Modules.Add(new SpeedOverLifeModule { Curve = speed });
        }

        ColorGradient color = LoadColorGradient(node["color_over_lifetime"] as JObject, null, version, $"emitters[{emitterIndex}].simulation.color_over_lifetime");
        if (color != null && !IsDefaultGradient(color))
        {
            emitter.Modules.Add(new ColorOverLifeModule { Gradient = color });
        }

        if (node["forces"] is { } forces)
        {
            LoadForces(emitter.Modules, forces, version, $"emitters[{emitterIndex}].simulation.forces");
        }

        MeshRotationModule rotation = emitter.FindModule<MeshRotationModule>() ?? new MeshRotationModule();
        if (node["mesh_angular_damping"] is { } angularDamping)
        {
            string path = $"emitters[{emitterIndex}].simulation.mesh_angular_damping";
            RequireMotionModules(version, path);
            rotation.AngularDamping = ReadFiniteFloat(angularDamping, path);
        }
        if (node["mesh_angular_velocity_over_lifetime"] is { } curve)
        {
            string path = $"emitters[{emitterIndex}].simulation.mesh_angular_velocity_over_lifetime";
            RequireMotionModules(version, path);
            rotation.AngularVelocityOverLife = ReadFiniteCurve(curve, path);
        }
        if ((rotation.AngularDamping != 0f || !rotation.AngularVelocityOverLife.IsOne) && !emitter.Modules.Contains(rotation))
        {
            emitter.Modules.Add(rotation);
        }
    }

    private static bool HasBits(float value, float expected)
        => BitConverter.SingleToInt32Bits(value) == BitConverter.SingleToInt32Bits(expected);

    private static bool HasBits(Vector3 value, Vector3 expected)
        => HasBits(value, expected.X, expected.Y, expected.Z);

    private static bool HasBits(Vector3 value, float x, float y, float z)
        => HasBits(value.X, x) && HasBits(value.Y, y) && HasBits(value.Z, z);

    // The writer writes the flipbook of a new module for an emitter without one: any other value keeps its module.
    private static bool IsDefaultFlipbook(FlipbookModule flipbook)
        => flipbook.Columns == 1 && flipbook.Rows == 1 && flipbook.FrameCount == 1 && !flipbook.RandomStartFrame
            && HasBits(flipbook.FramesPerSecond, 0f) && !flipbook.UsesRowKeys
            && flipbook.FrameOverLifetime.Keys.SequenceEqual(FloatCurve.Constant(0f).Keys);

    private static bool IsDefaultCurve(FloatCurve curve)
        => curve.Keys.SequenceEqual(FloatCurve.Constant(1f).Keys);

    private static bool IsDefaultGradient(ColorGradient gradient)
        => gradient.ColorKeys.SequenceEqual(ColorGradient.White.ColorKeys) && gradient.AlphaKeys.SequenceEqual(ColorGradient.White.AlphaKeys);

    private static GroundModule LoadCollision(JToken token, int version, int emitterIndex)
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

        var collision = new GroundModule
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

    private static void LoadRenderer(ParticleEmitterDefinition emitter, JObject node, int version, int emitterIndex)
    {
        if (node == null)
        {
            return;
        }

        DrawModule renderer = emitter.Draw;

        renderer.RenderMode = node["render_mode"] is { } renderModeToken ? renderModeToken.GetEnum<ParticleRenderMode>() : renderer.RenderMode;
        if (renderer.RenderMode == ParticleRenderMode.StretchedBillboard)
        {
            RequireMotionModules(version, $"emitters[{emitterIndex}].renderer.render_mode StretchedBillboard");
        }
        renderer.TextureAssetId = node["texture_asset_id"]?.GetGuid() ?? renderer.TextureAssetId;
        renderer.ModelAssetId = node["model_asset_id"]?.GetGuid() ?? renderer.ModelAssetId;
        FlipbookModule flipbook = LoadFlipbook(node["flipbook"] as JObject, new FlipbookModule(), version, $"emitters[{emitterIndex}].renderer.flipbook");
        if (!IsDefaultFlipbook(flipbook))
        {
            emitter.Modules.Add(flipbook);
        }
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
        return;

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

    internal static readonly (string Name, RibbonTextureMode Value)[] RibbonTextureModeNames =
    {
        ("stretch", RibbonTextureMode.Stretch), ("repeat_per_segment", RibbonTextureMode.RepeatPerSegment),
    };

    internal static readonly (string Name, RibbonAlignment Value)[] RibbonAlignmentNames =
    {
        ("camera", RibbonAlignment.Camera), ("axis", RibbonAlignment.Axis),
    };

    private static RibbonModule LoadTrail(JToken token, int version, string path)
    {
        RequireMotionModules(version, path);
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object.");
        }

        var trail = new RibbonModule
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
            trail.MaxPoints = ReadInteger(points, $"{path}.max_points");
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
        if (node["smoothing"] is { } smoothing)
        {
            trail.Smoothing = LoadRibbonSmoothing(smoothing, $"{path}.smoothing");
        }
        return trail;

        float ReadFloat(string key, float fallback)
            => node[key] is { } value ? ReadFiniteFloat(value, $"{path}.{key}") : fallback;

        bool ReadBool(string key, bool fallback)
            => node[key] is not { } value ? fallback
                : value.Type == JTokenType.Boolean ? value.Value<bool>()
                : throw new JsonSerializationException($"{path}.{key}: expected true or false.");
    }

    private static RibbonSmoothing LoadRibbonSmoothing(JToken token, string path)
    {
        if (token is not JObject node)
        {
            throw new JsonSerializationException($"{path}: expected an object.");
        }

        var smoothing = new RibbonSmoothing();
        if (node["max_segment_length"] is { } length)
        {
            smoothing.MaxSegmentLength = ReadFiniteFloat(length, $"{path}.max_segment_length");
        }
        if (node["max_subdivisions"] is { } subdivisions)
        {
            smoothing.MaxSubdivisions = ReadInteger(subdivisions, $"{path}.max_subdivisions");
        }
        return smoothing;
    }

    private static int ReadInteger(JToken token, string path)
        => token.Type == JTokenType.Integer && int.TryParse(token.ToString(Formatting.None), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value
            : throw new JsonSerializationException($"{path}: expected an integer.");

    private static bool TryReadFiniteComponent(JToken token, out float value)
    {
        value = token?.Type is JTokenType.Integer or JTokenType.Float ? token.GetSingle() : float.NaN;
        return float.IsFinite(value);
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

    private static FlipbookModule LoadFlipbook(JObject node, FlipbookModule fallback, int version, string path)
    {
        if (node == null)
        {
            return fallback;
        }

        var flipbook = new FlipbookModule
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

    private static FloatRange LoadFloatRange(JObject node, FloatRange fallback)
    {
        if (node == null)
        {
            return fallback;
        }

        return new FloatRange(node["min"]?.GetSingle() ?? fallback.Min, node["max"]?.GetSingle() ?? fallback.Max);
    }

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

    // Such a file was always read, so it still is; the entry is gone at the next save, and the log says so.
    private static void WarnIgnoredEntry(string entry)
        => Logs.WriteWarning($"Particle effect: '{entry}' is not an object. It is ignored and will not be saved.");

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
                WarnIgnoredEntry($"{node.Path}.keys[{keyIndex}]");
                continue;
            }

            curve.AddKey(keyNode["time"]?.GetSingle() ?? 0.0f, keyNode["value"]?.GetSingle() ?? 0.0f);
        }

        // A curve without a key is 0 everywhere. The stack format needs a key, so it is converted into one that says so.
        return curve.Count > 0 ? curve : FloatCurve.Constant(0.0f);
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
                    WarnIgnoredEntry($"{path}.color_keys[{keyIndex}]");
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
                    WarnIgnoredEntry($"{path}.alpha_keys[{keyIndex}]");
                    continue;
                }

                gradient.AddAlphaKey(keyNode["time"]?.GetSingle() ?? 0.0f, keyNode["alpha"]?.GetSingle() ?? 1.0f);
            }
        }

        return gradient.ColorKeys.Count == 0 && gradient.AlphaKeys.Count == 0 ? fallback : gradient;
    }
}