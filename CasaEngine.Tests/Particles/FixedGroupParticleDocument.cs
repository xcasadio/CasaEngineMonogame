using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// The documents of particle versions 2 to 10, as the editor wrote them before the module stack (ADR-0656): the inputs of the
/// tests of the reader of those versions. Test code only; the editor writes version 11.
/// </summary>
internal static class FixedGroupParticleDocument
{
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
        if (asset.Emitters.Exists(static emitter => emitter.Modules.OfType<DirectionalModule>().Any()))
        {
            version = ParticleEffectAsset.DirectionalForceVersion;
        }
        else if (asset.Emitters.Exists(UsesMotionModules))
        {
            version = ParticleEffectAsset.MotionModulesVersion;
        }
        else if (asset.Emitters.Exists(static emitter => emitter.FindModule<ParticleModule>()?.StartColor.HasIntensity == true || emitter.Modules.OfType<ColorOverLifeModule>().Any(static color => color.Gradient.HasIntensity)))
        {
            version = ParticleEffectAsset.HdrColorVersion;
        }
        else if (asset.Emitters.Exists(static emitter => emitter.FindModule<FlipbookModule>() is { UsesRowKeys: true }))
        {
            version = ParticleEffectAssetJsonSerializer.FlipbookRowVersion;
        }
        else if (asset.Emitters.Exists(static emitter => emitter.FindModule<DrawModule>()?.BillboardPivot != Vector2.Zero))
        {
            version = ParticleEffectAssetJsonSerializer.BillboardPivotVersion;
        }
        else if (asset.Emitters.Exists(static emitter => emitter.FindModule<GroundModule>()?.RestSpeed is not null))
        {
            version = ParticleEffectAssetJsonSerializer.RestSpeedVersion;
        }
        else if (subEmitterTargets != null || preserveEditorIds || asset.Emitters.Exists(static emitter => emitter.FindModule<MeshRotationModule>()?.YawDegrees != null
            || emitter.FindModule<AddVelocityModule>()?.HasGrid == true || emitter.FindModule<DrawModule>()?.RenderMode == ParticleRenderMode.Mesh
            || emitter.FindModule<DrawModule>()?.ModelAssetId != Guid.Empty || emitter.FindModule<GroundModule>() != null))
        {
            version = ParticleEffectAssetJsonSerializer.ExtendedModulesVersion;
        }
        ParticleEffectAssetJsonSerializer.WriteVersion(node, version);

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

    /// <summary>True when the emitter uses a value that only version 8 reads.</summary>
    private static bool UsesMotionModules(ParticleEmitterDefinition emitter)
        => emitter.FindModule<DrawModule>()?.BlendMode == ParticleBlendMode.Subtractive || emitter.Modules.OfType<ForceModule>().Any()
            || emitter.FirstMeshRotationKey != null
            || emitter.FindModule<DrawModule>()?.RenderMode == ParticleRenderMode.StretchedBillboard || emitter.FindModule<DrawModule>()?.FirstStretchKey != null
            || emitter.FindModule<RibbonModule>() != null;

    private static void SaveEmitter(ParticleEmitterDefinition emitter, JObject node)
    {
        node["name"] = emitter.Name;
        node["enabled"] = emitter.Enabled;
        node["duration"] = emitter.Duration;
        node["looping"] = emitter.Looping;
        node["start_delay"] = emitter.StartDelay;
        node["max_particles"] = emitter.MaxParticles;

        RequireWritableStack(emitter);
        node["emission"] = SaveEmission(emitter);
        node["shape"] = SaveShape(emitter.FindModule<ShapeModule>() ?? new ShapeModule());
        node["initial"] = SaveInitial(emitter);
        if (emitter.FindModule<FlipModule>() is { IsDefault: false } flip)
        {
            node["flip"] = new JObject
            {
                ["x_probability"] = flip.XProbability,
                ["y_probability"] = flip.YProbability,
            };
        }

        node["simulation"] = SaveSimulation(emitter);
        if (emitter.FindModule<GroundModule>() is { } collision)
        {
            node["collision"] = SaveCollision(collision);
        }
        node["renderer"] = SaveRenderer(emitter.FindModule<DrawModule>(), emitter.FindModule<FlipbookModule>() ?? new FlipbookModule());
        if (emitter.FindModule<RibbonModule>() is { } trail)
        {
            node["trail"] = SaveTrail(trail);
        }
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

    private static JObject SaveEmission(ParticleEmitterDefinition emitter)
    {
        var node = new JObject
        {
            ["rate_over_time"] = emitter.FindModule<RateModule>()?.Rate ?? 0.0f,
        };

        var burstsNode = new JArray();
        List<ParticleBurst> bursts = emitter.FindModule<BurstsModule>()?.Bursts;
        for (int burstIndex = 0; burstIndex < bursts?.Count; burstIndex++)
        {
            ParticleBurst burst = bursts[burstIndex];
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

    private static JObject SaveShape(ShapeModule shape)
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

    private static JObject SaveInitial(ParticleEmitterDefinition emitter)
    {
        ParticleModule initial = emitter.FindModule<ParticleModule>();
        AddVelocityModule added = emitter.FindModule<AddVelocityModule>();
        MeshRotationModule mesh = emitter.FindModule<MeshRotationModule>();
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
        if (added != null && !added.Velocity.IsZero)
        {
            node["velocity_add"] = SaveVector3Range(added.Velocity);
        }

        if (initial.UniformSize)
        {
            node["uniform_size"] = true;
        }

        if (mesh?.YawDegrees is { } yaw)
        {
            node["mesh_yaw_degrees"] = SaveDiscreteRange(yaw);
        }

        // ADR-0408.
        if (mesh != null && !mesh.RotationDegrees.IsZero)
        {
            node["mesh_rotation_degrees"] = SaveVector3Range(mesh.RotationDegrees);
        }

        if (mesh != null && !mesh.AngularVelocity.IsZero)
        {
            node["mesh_angular_velocity"] = SaveVector3Range(mesh.AngularVelocity);
        }

        if (added is { HasGrid: true })
        {
            var velocity = new JObject();
            if (added.XGrid is { } x)
            {
                velocity["x"] = SaveDiscreteRange(x);
            }

            if (added.YGrid is { } y)
            {
                velocity["y"] = SaveDiscreteRange(y);
            }

            if (added.ZGrid is { } z)
            {
                velocity["z"] = SaveDiscreteRange(z);
            }

            node["velocity_add_grid"] = velocity;
        }

        return node;
    }

    private static JObject SaveDiscreteRange(DiscreteFloatRange grid)
        => new()
        {
            ["origin"] = grid.Origin,
            ["step"] = grid.Step,
            ["count"] = grid.Count,
        };

    // The current format holds one value of each setting and no switched-off module: a stack it cannot hold is not written.
    private static void RequireWritableStack(ParticleEmitterDefinition emitter)
    {
        var types = new HashSet<EmitterModuleType>();
        foreach (EmitterModule module in emitter.Modules)
        {
            if (!module.Enabled || (module is not ForceModule && !types.Add(module.Type)))
            {
                throw new InvalidOperationException(
                    $"Emitter '{emitter.Name}': the particle format cannot hold a switched-off or repeated {module.Type.Key} module.");
            }
        }

        if (emitter.FindModule<DrawModule>() == null)
        {
            throw new InvalidOperationException($"Emitter '{emitter.Name}': the draw module is missing.");
        }

        if (emitter.FindModule<ParticleModule>() == null)
        {
            throw new InvalidOperationException($"Emitter '{emitter.Name}': the particle module is missing.");
        }
    }

    private static JObject SaveSimulation(ParticleEmitterDefinition emitter)
    {
        GravityModule gravity = emitter.FindModule<GravityModule>();
        var node = new JObject
        {
            ["simulation_space"] = emitter.SimulationSpace.ToString(),
            ["gravity"] = SaveVector3(gravity?.Acceleration ?? new Vector3(0.0f, -9.81f, 0.0f)),
            ["gravity_scale"] = gravity == null ? 0.0f : 1.0f,
            ["drag"] = emitter.FindModule<DragModule>()?.Drag ?? 0.0f,
            ["size_over_lifetime"] = SaveFloatCurve(emitter.FindModule<SizeOverLifeModule>()?.Curve ?? FloatCurve.Constant(1.0f)),
            ["alpha_over_lifetime"] = SaveFloatCurve(emitter.FindModule<AlphaOverLifeModule>()?.Curve ?? FloatCurve.Constant(1.0f)),
            ["velocity_over_lifetime"] = SaveFloatCurve(emitter.FindModule<SpeedOverLifeModule>()?.Curve ?? FloatCurve.Constant(1.0f)),
            ["color_over_lifetime"] = SaveColorGradient(emitter.FindModule<ColorOverLifeModule>()?.Gradient ?? ColorGradient.White),
        };

        // Additive key (ADR-0356): written only when it differs from its default.
        if (emitter.FindModule<DampingModule>() is { } damping && damping.Damping != Vector3.Zero)
        {
            node["damping"] = SaveVector3(damping.Damping);
        }

        // ADR-0408.
        MeshRotationModule rotation = emitter.FindModule<MeshRotationModule>();
        if (rotation != null && rotation.AngularDamping != 0f)
        {
            node["mesh_angular_damping"] = rotation.AngularDamping;
        }

        if (rotation != null && !rotation.AngularVelocityOverLife.IsOne)
        {
            node["mesh_angular_velocity_over_lifetime"] = SaveFloatCurve(rotation.AngularVelocityOverLife);
        }

        var forces = new JArray();
        foreach (ForceModule force in emitter.Modules.OfType<ForceModule>())
        {
            forces.Add(SaveForce(force));
        }

        if (forces.Count > 0)
        {
            node["forces"] = forces;
        }

        return node;
    }

    private static JObject SaveForce(ForceModule force)
    {
        var node = new JObject { ["type"] = force.ForceType.ToString().ToLowerInvariant() };
        bool isDirectional = force.ForceType == ParticleForceType.Directional;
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

    private static JObject SaveCollision(GroundModule collision)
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

    private static JObject SaveRenderer(DrawModule renderer, FlipbookModule flipbook)
    {
        var node = new JObject
        {
            ["render_mode"] = renderer.RenderMode.ToString(),
            ["texture_asset_id"] = renderer.TextureAssetId.ToString(),
            ["flipbook"] = SaveFlipbook(flipbook),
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
            node["mesh_alignment"] = Array.Find(ParticleEffectAssetJsonSerializer.MeshAlignmentNames, entry => entry.Value == renderer.MeshAlignment).Name;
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

    /// <summary>Writes the lifetime and the width, which have no default in a file, then what differs from its default.</summary>
    private static JObject SaveTrail(RibbonModule trail)
    {
        var defaults = new RibbonModule();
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
        WriteUnless(trail.TextureMode == defaults.TextureMode, "texture_mode", Array.Find(ParticleEffectAssetJsonSerializer.RibbonTextureModeNames, entry => entry.Value == trail.TextureMode).Name);
        WriteUnless(trail.Alignment == defaults.Alignment, "alignment", Array.Find(ParticleEffectAssetJsonSerializer.RibbonAlignmentNames, entry => entry.Value == trail.Alignment).Name);
        if (trail.WidthAxis != defaults.WidthAxis)
        {
            node["width_axis"] = SaveVector3(trail.WidthAxis);
        }
        WriteUnless(trail.Jitter == defaults.Jitter, "jitter", trail.Jitter);
        WriteUnless(trail.JitterIntervalSeconds == defaults.JitterIntervalSeconds, "jitter_interval_seconds", trail.JitterIntervalSeconds);
        WriteUnless(trail.InheritParticleColor, "inherit_particle_color", trail.InheritParticleColor);
        WriteUnless(trail.DieWithParticle, "die_with_particle", trail.DieWithParticle);
        WriteUnless(trail.DrawParticle, "draw_particle", trail.DrawParticle);
        if (trail.Smoothing is { } smoothing)
        {
            node["smoothing"] = new JObject { ["max_segment_length"] = smoothing.MaxSegmentLength, ["max_subdivisions"] = smoothing.MaxSubdivisions };
        }
        return node;

        void WriteUnless(bool isDefault, string key, JToken value)
        {
            if (!isDefault)
            {
                node[key] = value;
            }
        }
    }

    private static JObject SaveFlipbook(FlipbookModule flipbook)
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
            node["animation"] = ParticleEffectAssetJsonSerializer.GetFlipbookAnimationName(flipbook.Animation);
        }
        if (flipbook.RowMode != ParticleFlipbookRowMode.Fixed)
        {
            node["row_mode"] = ParticleEffectAssetJsonSerializer.GetFlipbookRowModeName(flipbook.RowMode);
        }
        if (flipbook.Row != 0)
        {
            node["row"] = flipbook.Row;
        }

        return node;
    }

    private static JObject SaveFloatRange(FloatRange range)
        => new()
        {
            ["min"] = range.Min,
            ["max"] = range.Max,
        };

    private static JObject SaveVector2Range(Vector2Range range)
        => new()
        {
            ["min"] = SaveVector2(range.Min),
            ["max"] = SaveVector2(range.Max),
        };

    private static JObject SaveVector3Range(Vector3Range range)
        => new()
        {
            ["min"] = SaveVector3(range.Min),
            ["max"] = SaveVector3(range.Max),
        };

    internal static JObject SaveFloatCurve(FloatCurve curve)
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

    internal static JObject SaveColorGradient(ColorGradient gradient)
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
