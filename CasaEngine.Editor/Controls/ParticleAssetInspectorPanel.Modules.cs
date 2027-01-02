using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls;

// The module stack of an emitter (ADR-0656): what the selection names, the rows of the selected module and the actions on the stack.
public partial class ParticleAssetInspectorPanel
{
    private const string EmitterPrefix = "emitters/emitter";
    private const string ModuleName = "module";
    private const string SubEmittersId = "subemitters";

    /// <summary>What the Inspector shows: the effect (-1, -1), an emitter (i, -1) or one of its modules (i, m).</summary>
    private (int Emitter, int Module) _shownView = (-1, -1);

    private static string EmitterTitle(ParticleEmitterDefinition emitter, int index) =>
        string.IsNullOrWhiteSpace(emitter.Name) ? $"{index + 1}. Emitter {index + 1}" : $"{index + 1}. {emitter.Name}";

    private static string EmitterPath(int emitterIndex) => EmitterPrefix + emitterIndex;

    private static string ModulePath(int emitterIndex, int moduleIndex) => $"{EmitterPrefix}{emitterIndex}/{ModuleName}{moduleIndex}";

    internal Guid GetEmitterId(int emitterIndex) => Selection.GetId(EmitterPath(emitterIndex));

    internal Guid GetModuleId(int emitterIndex, int moduleIndex) => Selection.GetId(ModulePath(emitterIndex, moduleIndex));

    /// <summary>The bursts of a bursts module, or, at -1, of an emitter that has none.</summary>
    internal Guid GetBurstTrackId(int emitterIndex, int moduleIndex)
        => Selection.GetId((moduleIndex < 0 ? EmitterPath(emitterIndex) : ModulePath(emitterIndex, moduleIndex)) + "/bursts");

    internal Guid GetBurstId(int emitterIndex, int moduleIndex, int burstIndex)
        => Selection.GetId($"{ModulePath(emitterIndex, moduleIndex)}/bursts/burst{burstIndex}");

    /// <summary>The curve of the first size-over-life module of an emitter, or none.</summary>
    internal Guid GetLifetimeCurveId(int emitterIndex)
    {
        int module = _particleAsset.Emitters[emitterIndex].Modules.FindIndex(static entry => entry is SizeOverLifeModule);
        return module < 0 ? Guid.Empty : Selection.GetId(ModulePath(emitterIndex, module) + "/curve");
    }

    private (int Emitter, int Module) GetSelectedView()
    {
        string path = Selection.SelectedPath;
        if (_particleAsset == null || path == null || !path.StartsWith(EmitterPrefix, StringComparison.Ordinal))
        {
            return (-1, -1);
        }

        string[] segments = path.Split('/');
        int emitter = int.Parse(segments[1].AsSpan("emitter".Length), CultureInfo.InvariantCulture);
        if (emitter >= _particleAsset.Emitters.Count)
        {
            return (-1, -1);
        }

        int module = segments.Length > 2 && segments[2].StartsWith(ModuleName, StringComparison.Ordinal)
            ? int.Parse(segments[2].AsSpan(ModuleName.Length), CultureInfo.InvariantCulture)
            : -1;
        return (emitter, module < _particleAsset.Emitters[emitter].Modules.Count ? module : -1);
    }

    /// <summary>Builds the rows again when the selection names another emitter or module.</summary>
    private void SyncInspectorView()
    {
        if (_inspector == null || _particleAsset == null || GetSelectedView() == _shownView)
        {
            return;
        }

        // Text typed but not committed yet belongs to the rows that are about to go.
        _inspector.CommitPendingEdit();
        if (GetSelectedView() != _shownView)
        {
            RefreshInspector();
        }
    }

    private void BuildSelectionProjection()
    {
        Selection.BeginProjection();
        Selection.Add("asset");
        for (int emitterIndex = 0; emitterIndex < _particleAsset.Emitters.Count; emitterIndex++)
        {
            ParticleEmitterDefinition emitter = _particleAsset.Emitters[emitterIndex];
            string path = EmitterPath(emitterIndex);
            Selection.AddEntry(path, EmitterTitle(emitter, emitterIndex));
            Selection.Add(path + "/" + SubEmittersId);
            bool hasBursts = false;
            for (int moduleIndex = 0; moduleIndex < emitter.Modules.Count; moduleIndex++)
            {
                EmitterModule module = emitter.Modules[moduleIndex];
                string modulePath = ModulePath(emitterIndex, moduleIndex);
                Selection.Add(modulePath);
                hasBursts |= module is BurstsModule;
                foreach (EmitterModuleSetting setting in module.Type.Settings)
                {
                    string settingPath = modulePath + "/" + setting.Key;
                    switch (setting.GetValue(module))
                    {
                        case FloatCurve curve:
                            AddKeyPaths(settingPath, "key", curve.Keys.Count);
                            break;
                        case ColorGradient gradient:
                            AddKeyPaths(settingPath, "color", gradient.ColorKeys.Count);
                            AddKeyPaths(settingPath, "alpha", gradient.AlphaKeys.Count);
                            break;
                        case List<ParticleBurst> bursts:
                            AddKeyPaths(settingPath, "burst", bursts.Count);
                            break;
                    }
                }
            }

            if (!hasBursts)
            {
                Selection.Add(path + "/bursts");
            }
        }

        Selection.EndProjection();
    }

    private void AddKeyPaths(string path, string kind, int count)
    {
        Selection.Add(path);
        for (int index = 0; index < count; index++)
        {
            Selection.Add($"{path}/{kind}{index}");
        }
    }

    private void BuildEmitterGroup(InspectorNodeBuilder emitters, ParticleEmitterDefinition emitter, int emitterIndex)
    {
        var group = emitters.Group($"emitter{emitterIndex}", EmitterTitle(emitter, emitterIndex));
        group.CustomRow("remove", CreateButton("Remove", () => RemoveEmitter(emitterIndex)), "Emitter", spansRow: false);
        var move = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        move.TryAddChild(CreateCompactButton("Move up", () => MoveEmitter(emitterIndex, -1)));
        move.TryAddChild(CreateCompactButton("Move down", () => MoveEmitter(emitterIndex, 1)));
        group.CustomRow("move", move, spansRow: true);

        group.Property("name", CreateProperty("Emitter Name", () => emitter.Name ?? string.Empty, value => emitter.Name = value, Defaults.Name, refreshInspector: true), "Emitter Name");
        group.Property("enabled", CreateProperty("Enabled", () => emitter.Enabled, value => emitter.Enabled = value, Defaults.Enabled), "Enabled");
        group.Property("duration", CreateFloat("Duration", () => emitter.Duration, 0.01f, 3600f, 0.1f, value => emitter.Duration = value, Defaults.Duration), "Duration");
        group.Property("startdelay", CreateFloat("Start Delay", () => emitter.StartDelay, 0f, float.MaxValue, 0.1f, value => emitter.StartDelay = value, Defaults.StartDelay),
            "Start Delay", "Seconds before this emitter starts emitting.");
        group.Property("looping", CreateProperty("Looping", () => emitter.Looping, value => emitter.Looping = value, Defaults.Looping), "Looping");
        group.Property("maxparticles", CreateInt("Max Particles", () => emitter.MaxParticles, 1, 100000, value => emitter.MaxParticles = value, Defaults.MaxParticles), "Max Particles");
        group.Property("space", CreateProperty("Simulation Space", () => emitter.SimulationSpace,
            value => emitter.SimulationSpace = value, Defaults.SimulationSpace, refreshInspector: true),
            "Simulation Space", "World is required for ground collision and for sub-emitter targets.");
        BuildSubEmitters(group.Group(SubEmittersId, "Sub Emitters"), emitter);
    }

    /// <summary>The rows of one module, under the group of its emitter.</summary>
    private void BuildModuleView(InspectorNodeBuilder emitters, ParticleEmitterDefinition emitter, int emitterIndex, int moduleIndex)
    {
        EmitterModule module = emitter.Modules[moduleIndex];
        var emitterGroup = emitters.Group($"emitter{emitterIndex}", EmitterTitle(emitter, emitterIndex));
        var group = emitterGroup.Group($"{ModuleName}{moduleIndex}", module.Type.Label);
        string path = ModulePath(emitterIndex, moduleIndex);

        if (module.Type.IsFixed)
        {
            group.Header("fixed", "Part of every emitter.");
        }
        else
        {
            var actions = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
            MGButton up = CreateCompactButton("Move up", () => MoveModule(emitterIndex, moduleIndex, -1));
            up.IsEnabled = EmitterModuleStackEditing.GetMoveTarget(emitter, moduleIndex, -1) >= 0;
            actions.TryAddChild(up);
            MGButton down = CreateCompactButton("Move down", () => MoveModule(emitterIndex, moduleIndex, 1));
            down.IsEnabled = EmitterModuleStackEditing.GetMoveTarget(emitter, moduleIndex, 1) >= 0;
            actions.TryAddChild(down);
            MGButton duplicate = CreateCompactButton("Duplicate", () => DuplicateModule(emitterIndex, moduleIndex));
            duplicate.IsEnabled = module.Type.AllowsMany;
            // Two lines: the four buttons of the mockup do not fit the width of the Inspector on one.
            var others = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
            others.TryAddChild(duplicate);
            others.TryAddChild(CreateCompactButton("Remove", () => RemoveModule(emitterIndex, moduleIndex)));
            var lines = new MGStackPanel(_window, Orientation.Vertical) { Spacing = 4 };
            lines.TryAddChild(actions);
            lines.TryAddChild(others);
            group.CustomRow("actions", lines, spansRow: true);
            group.Property("enabled", new InspectorProperty<bool>(() => module.Enabled, value =>
                {
                    SetModuleEnabled(emitterIndex, moduleIndex, value);
                    return true;
                }).WithDefaultValue(true), "Enabled", "Off: the module keeps its settings and does nothing.");
        }

        EmitterModule defaults = module.Type.Create();
        foreach (EmitterModuleSetting setting in module.Type.Settings)
        {
            if (IsRowShown(emitter, module, setting.Key))
            {
                AddSettingRows(group, emitter, emitterIndex, moduleIndex, path, module, defaults, setting);
                AddBindingRows(group, emitterIndex, moduleIndex, module, setting);
            }
        }
    }

    // A setting that the other settings of the module leave unread has no row until they make it read.
    private static bool IsRowShown(ParticleEmitterDefinition emitter, EmitterModule module, string key)
    {
        switch (module)
        {
            case DrawModule draw:
                return key switch
                {
                    "mesh_alignment" => draw.RenderMode == ParticleRenderMode.Mesh,
                    "length_scale" or "speed_scale" or "stretch_front_color" or "stretch_back_color"
                        => draw.RenderMode == ParticleRenderMode.StretchedBillboard,
                    _ => true,
                };
            case GroundModule:
                return key != "angular_retention" || emitter.FindModule<DrawModule>()?.RenderMode == ParticleRenderMode.Mesh;
            case RibbonModule ribbon:
                return key != "width_axis" || ribbon.Alignment == RibbonAlignment.Axis;
            case ForceModule force:
                return key != "axis" || !force.ReadsFrom || force.From == ParticleForceOrigin.Axis;
            default:
                return true;
        }
    }

    private readonly record struct Bounds(float Minimum, float Maximum, float Step);

    // The bounds the editor offers where they are tighter than those of the description of the setting.
    private static Bounds GetBounds(EmitterModule module, EmitterModuleSetting setting)
    {
        Bounds? bounds = (module.Type.Key, setting.Key) switch
        {
            ("rate", "rate") => new Bounds(0f, 100000f, 1f),
            ("particle", "lifetime") => new Bounds(0.001f, 3600f, 0.1f),
            ("particle", "speed") or ("particle", "size") => new Bounds(0f, 100000f, 0.1f),
            ("shape", "arc_degrees") => new Bounds(0.01f, 360f, 1f),
            ("shape", "rotation_degrees") or ("mesh_rotation", "rotation_degrees") => new Bounds(-3600f, 3600f, 1f),
            ("mesh_rotation", "angular_velocity") => new Bounds(-100000f, 100000f, 5f),
            ("mesh_rotation", "angular_damping") or ("damping", "damping") or ("drag", "drag") => new Bounds(0f, 100000f, 0.1f),
            ("add_velocity", "velocity") => new Bounds(-100000f, 100000f, 0.1f),
            ("flip", _) => new Bounds(0f, 1f, 0.05f),
            ("draw", "camera_offset") => new Bounds(-1000f, 1000f, 0.05f),
            ("draw", "length_scale") => new Bounds(0f, 100000f, 0.1f),
            ("draw", "speed_scale") => new Bounds(0f, 100000f, 0.01f),
            ("flipbook", "columns") or ("flipbook", "rows") => new Bounds(1f, 64f, 1f),
            ("flipbook", "frame_count") => new Bounds(1f, 4096f, 1f),
            ("flipbook", "frames_per_second") => new Bounds(0f, 240f, 1f),
            ("flipbook", "row") => new Bounds(0f, 63f, 1f),
            ("ground", "restitution") or ("ground", "tangential_retention") or ("ground", "angular_retention") => new Bounds(0f, 1f, 0.05f),
            ("ribbon", "lifetime_seconds") or ("ribbon", "width") => new Bounds(0.001f, 100000f, 0.05f),
            ("ribbon", "min_vertex_distance") or ("ribbon", "jitter") or ("ribbon", "jitter_interval_seconds") => new Bounds(0f, 100000f, 0.01f),
            _ => null,
        };

        return bounds ?? new Bounds(
            setting.Minimum is { } minimum ? (float)minimum : -float.MaxValue,
            setting.Maximum is { } maximum ? (float)maximum : float.MaxValue,
            0.1f);
    }

    // The label of a row, its unit included, and its help.
    private static (string Label, string Unit, string Tooltip) DescribeSetting(EmitterModule module, EmitterModuleSetting setting)
    {
        string label = setting.Label;
        return (module.Type.Key, setting.Key) switch
        {
            ("gravity", _) => (label, "m/s²", "Zero pushes nothing."),
            ("add_velocity", "velocity") => (label, "m/s", "Added to the velocity each particle is born with."),
            ("add_velocity", "x_grid") => (label, "m/s", "Off: use the continuous X range above."),
            ("add_velocity", "y_grid") => (label, "m/s", "Off: use the continuous Y range above."),
            ("add_velocity", "z_grid") => (label, "m/s", "Off: use the continuous Z range above."),
            ("mesh_rotation", "yaw_degrees") => (label, "degrees", "Off: no additional yaw about simulation Y."),
            ("mesh_rotation", "rotation_degrees") => (label, "degrees", "The X, Y and Z angles each particle draws at birth, on top of its yaw."),
            ("mesh_rotation", "angular_velocity") => (label, "degrees/s", "The direction of the drawn vector is the axis the model turns around, its length the speed."),
            ("mesh_rotation", "angular_damping") => (label, null, "Per second. Zero keeps the angular velocity."),
            ("attraction", "strength") => (label, "m/s²", "Positive: closer. Negative: away. Each particle draws its own strength at birth, between Min and Max."),
            ("vortex", "strength") => (label, "m/s²", "Around the axis. Positive: counterclockwise seen from the tip of the axis."),
            ("orbit", "strength") => (label, "°/s", "Around the axis. Positive: counterclockwise seen from the tip of the axis."),
            ("directional", "strength") => (label, "m/s²", "Along the direction. Negative: the other way."),
            ("radial", "strength") => (label, "m/s", "Positive: away. Negative: closer, and it stops at the center."),
            ("directional", "axis") => ("Direction", null, "The direction of the push, in the axes of Space. Its length is not used."),
            (_, "axis") => (label, null, "The direction of the axis through the center, in the axes of the emitter. Its length is not used."),
            ("directional", "space") => (label, null, "Local: the direction turns with the emitter, for the living particles too. World: it stays the same in the world."),
            (_, "center") => (label, "m", "In the axes of the emitter, which it follows in World space too."),
            (_, "from") => (label, null, "Point: measured from the center. Axis: measured from the line through the center."),
            ("ground", "ground_height") => (label, "world Y, m", null),
            ("ground", "restitution") => (label, null, "Unitless. Zero absorbs the normal velocity."),
            ("ground", "tangential_retention") => (label, null, "Unitless. One preserves tangential speed."),
            ("ground", "angular_retention") => (label, null, "Unitless. The share of its angular velocity a mesh keeps at each contact."),
            ("ground", "contact_limit") => (label, null, "Zero allows unlimited contacts. A positive limit ends the particle on that contact."),
            ("ground", "jitter_x") => ("Bounce X Jitter", "m/s", "Off: no X perturbation."),
            ("ground", "jitter_y") => ("Bounce Y Jitter", "m/s", "Off: no Y perturbation."),
            ("ground", "jitter_z") => ("Bounce Z Jitter", "m/s", "Off: no Z perturbation."),
            ("draw", "render_mode") => (label, null, "Mesh needs a static model and read-only depth with Alpha, Additive or Subtractive blending. Quad textures, flipbook and mirroring must be off. "
                + "StretchedBillboard draws each quad along the motion of its particle."),
            ("draw", "model_asset_id") => (label, null, "Mesh mode only. Textures come from the catalogued model."),
            ("draw", "mesh_alignment") => (label, null, "Emitter keeps the axes of the emitter. Velocity points the front of the model (-Z) along its motion. CameraPlane turns the model with each view."),
            ("draw", "billboard_pivot") => (label, "size fractions", "Anchored point from the center: +X right, +Y up; (0, -0.5) anchors the bottom edge. Follows the flipped image."),
            ("draw", "length_scale") => (label, null, "The length of the quad, in multiples of the size Y of the particle."),
            ("draw", "speed_scale") => (label, "s", "Seconds of motion added to the length: 0.05 adds 0.5 m at 10 m/s."),
            ("draw", "stretch_front_color") => (label, null, "Multiplies the color of the particle at the front of the quad."),
            ("draw", "stretch_back_color") => (label, null, "Multiplies the color of the particle at the back of the quad."),
            ("flipbook", "animation") => (label, null, "Whole Sheet: the cells of the sheet one after the other. Single Row: the cells of one row; Frame Count counts the cells of a row."),
            ("flipbook", "row_mode") => (label, null, "Single Row only. Fixed: every particle plays Row. Random: each particle draws its row at birth."),
            ("flipbook", "row") => (label, null, "Single Row with a fixed row only. From 0, the top row, to the rows minus one."),
            ("ribbon", "lifetime_seconds") => (label, "s", "How long the ribbon stays where its particle passed."),
            ("ribbon", "min_vertex_distance") => (label, "m", "How far the particle goes before the next point. Smaller follows a tight turn better and uses more points."),
            ("ribbon", "max_points") => (label, null, "At this number of points, a ribbon loses its oldest one and gets shorter: the preview says when it happens."),
            ("ribbon", "width") => (label, "m", null),
            ("ribbon", "texture_asset_id") => (label, null, "Without a texture, the ribbon is a plain color."),
            ("ribbon", "texture_mode") => (label, null, "Stretch: once from the head to the tail. Repeat Per Segment: once between two points."),
            ("ribbon", "alignment") => (label, null, "Camera: the ribbon faces each view. Axis: its width follows an axis of the emitter."),
            ("ribbon", "width_axis") => (label, null, "In the axes of the emitter. Its length is not used."),
            ("ribbon", "jitter") => (label, "m", "How far each point but the head can be moved sideways."),
            ("ribbon", "jitter_interval_seconds") => (label, "s", "The time between two draws of the jitter. Zero draws it once."),
            ("ribbon", "inherit_particle_color") => (label, null, "Multiplies the ribbon by the color, the alpha and the intensity of its particle."),
            ("ribbon", "die_with_particle") => (label, null, "Off: the ribbon stays behind and fades over its own lifetime, and the emitter keeps two ribbons per possible particle."),
            ("ribbon", "draw_particle") => (label, null, "Off: only the ribbon is drawn."),
            ("ribbon", "smoothing") => (label, null, "Draws a curve through the points instead of straight segments."),
            _ => (label, null, null),
        };
    }

    private void AddSettingRows(InspectorNodeBuilder group, ParticleEmitterDefinition emitter, int emitterIndex, int moduleIndex, string path,
        EmitterModule module, EmitterModule defaults, EmitterModuleSetting setting)
    {
        var (name, unit, tooltip) = DescribeSetting(module, setting);
        string label = unit == null ? name : $"{name} ({unit})";
        string history = $"{module.Type.Label} {name}";
        string id = setting.Key;
        Bounds bounds = GetBounds(module, setting);
        T Read<T>() => (T)setting.GetValue(module);
        T Default<T>() => (T)setting.GetValue(defaults);
        void Write<T>(T value) => setting.SetValue(module, value);
        void Row<T>(InspectorProperty<T> property) => group.Property(id, property, label, tooltip);

        if (AddSpecialRows(group, emitter, module, setting, label, history, tooltip))
        {
            return;
        }

        Type type = setting.ValueType;
        if (type == typeof(float))
        {
            Row(CreateFloat(history, Read<float>, bounds.Minimum, bounds.Maximum, bounds.Step, Write, Default<float>()));
        }
        else if (type == typeof(int))
        {
            Row(CreateInt(history, Read<int>, setting.Minimum is null && bounds.Minimum <= int.MinValue ? int.MinValue : (int)bounds.Minimum,
                bounds.Maximum >= int.MaxValue ? int.MaxValue : (int)bounds.Maximum, Write, Default<int>()));
        }
        else if (type == typeof(bool))
        {
            Row(CreateProperty(history, Read<bool>, Write, Default<bool>()));
        }
        else if (type == typeof(Guid))
        {
            Row(CreateProperty(history, Read<Guid>, Write, Guid.Empty)
                .WithEditorKey(id == "model_asset_id" ? ModelEditorKey : TextureEditorKey));
        }
        else if (type == typeof(Color))
        {
            Row(CreateProperty(history, Read<Color>, Write, Default<Color>()));
        }
        else if (type == typeof(Vector3))
        {
            Row(CreateVector3(history, Read<Vector3>, Write, Default<Vector3>(), bounds.Minimum, bounds.Maximum, bounds.Step));
        }
        else if (type == typeof(FloatRange))
        {
            group.Property(id + "_min", CreateFloat($"{history} Min", () => Read<FloatRange>().Min, bounds.Minimum, bounds.Maximum, bounds.Step,
                value => Write(new FloatRange(value, MathF.Max(value, Read<FloatRange>().Max))), Default<FloatRange>().Min), Ranged("Min"), tooltip);
            group.Property(id + "_max", CreateFloat($"{history} Max", () => Read<FloatRange>().Max, bounds.Minimum, bounds.Maximum, bounds.Step,
                value => Write(new FloatRange(MathF.Min(value, Read<FloatRange>().Min), value)), Default<FloatRange>().Max), Ranged("Max"), tooltip);
        }
        else if (type == typeof(Vector2Range))
        {
            group.Property(id + "_min", CreateVector2($"{history} Min", () => Read<Vector2Range>().Min,
                value => Write(new Vector2Range(value, Vector2.Max(value, Read<Vector2Range>().Max))), Default<Vector2Range>().Min), Ranged("Min"), tooltip);
            group.Property(id + "_max", CreateVector2($"{history} Max", () => Read<Vector2Range>().Max,
                value => Write(new Vector2Range(Vector2.Min(value, Read<Vector2Range>().Min), value)), Default<Vector2Range>().Max), Ranged("Max"), tooltip);
        }
        else if (type == typeof(Vector3Range))
        {
            group.Property(id + "_min", CreateVector3($"{history} Min", () => Read<Vector3Range>().Min,
                value => Write(new Vector3Range(value, Vector3.Max(value, Read<Vector3Range>().Max))), Default<Vector3Range>().Min,
                bounds.Minimum, bounds.Maximum, bounds.Step), Ranged("Min"), tooltip);
            group.Property(id + "_max", CreateVector3($"{history} Max", () => Read<Vector3Range>().Max,
                value => Write(new Vector3Range(Vector3.Min(value, Read<Vector3Range>().Min), value)), Default<Vector3Range>().Max,
                bounds.Minimum, bounds.Maximum, bounds.Step), Ranged("Max"), tooltip);
        }
        else if (type == typeof(DiscreteFloatRange))
        {
            BuildGrid(group, id, history, label, tooltip, Read<DiscreteFloatRange>, Write);
        }
        else if (type == typeof(FloatCurve))
        {
            AddCurveRow(group, path, id, label, Read<FloatCurve>(), Write);
        }
        else if (type == typeof(ColorGradient))
        {
            bool atBirth = module is ParticleModule;
            if (atBirth)
            {
                // One colour for the whole life at birth, without editing keys.
                string gradientPath = $"{path}/{id}";
                group.Property("color", CreateProperty("Color", () => GetGradientPreviewColor(Read<ColorGradient>()), value =>
                {
                    _keyEditors.ForgetGradientKeys(gradientPath, Read<ColorGradient>());
                    Write(ColorGradient.Constant(value));
                }, GetGradientPreviewColor(Default<ColorGradient>()), refreshInspector: true), "Color");
            }

            AddGradientRow(group, path, id, label, Read<ColorGradient>(), Write, atBirth);
        }
        else if (type == typeof(List<ParticleBurst>))
        {
            BuildBurstRows(group, emitter, emitterIndex, moduleIndex, Read<List<ParticleBurst>>());
        }
        else if (type == typeof(ParticleShapeType))
        {
            Row(Choice<ParticleShapeType>());
        }
        else if (type == typeof(ParticleBlendMode))
        {
            Row(Choice<ParticleBlendMode>());
        }
        else if (type == typeof(ParticleSortMode))
        {
            Row(Choice<ParticleSortMode>());
        }
        else if (type == typeof(ParticleMeshAlignment))
        {
            Row(Choice<ParticleMeshAlignment>());
        }
        else if (type == typeof(ParticleForceOrigin))
        {
            Row(Choice<ParticleForceOrigin>());
        }
        else if (type == typeof(ParticleSimulationSpace))
        {
            Row(Choice<ParticleSimulationSpace>());
        }
        else if (type == typeof(RibbonTextureMode))
        {
            Row(Choice<RibbonTextureMode>());
        }
        else if (type == typeof(RibbonAlignment))
        {
            Row(Choice<RibbonAlignment>());
        }
        else
        {
            throw new InvalidOperationException($"The Inspector has no row for the setting '{id}' of the {module.Type.Key} module.");
        }

        string Ranged(string bound) => unit == null ? $"{name} {bound}" : $"{name} {bound} ({unit})";

        // The rows shown may depend on a choice.
        InspectorProperty<T> Choice<T>() where T : struct, Enum => CreateProperty(history, Read<T>, Write, Default<T>(), refreshInspector: true);
    }

    // The settings whose row does more than write one value.
    private bool AddSpecialRows(InspectorNodeBuilder group, ParticleEmitterDefinition emitter, EmitterModule module, EmitterModuleSetting setting,
        string label, string history, string tooltip)
    {
        string id = setting.Key;
        switch (module)
        {
            case ForceModule force when id == "axis":
                group.Property(id, CreateAxis(history, () => force.Axis, value => force.Axis = value, Vector3.Up), label, tooltip);
                return true;
            case RibbonModule ribbon when id == "width_axis":
                group.Property(id, CreateAxis(history, () => ribbon.WidthAxis, value => ribbon.WidthAxis = value, DefaultTrail.WidthAxis), label, tooltip);
                return true;
            case DrawModule draw when id == "render_mode":
                group.Property(id, CreateProperty(history, () => draw.RenderMode, value => SetRenderMode(emitter, draw, value),
                    DrawDefaults.RenderMode, refreshInspector: true), label, tooltip);
                return true;
            case DrawModule draw when id == "model_asset_id":
                group.Property(id, CreateProperty(history, () => draw.ModelAssetId, value => draw.ModelAssetId = value, Guid.Empty)
                    .WithEditorKey(ModelEditorKey)
                    .WithIsEnabled(() => draw.RenderMode == ParticleRenderMode.Mesh), label, tooltip);
                return true;
            case DrawModule draw when id == "billboard_pivot":
                string pivotError = null;
                group.Property(id, new InspectorProperty<Vector2>(() => draw.BillboardPivot, value =>
                    {
                        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
                        {
                            pivotError = "Billboard Pivot components must be finite.";
                            SetStatus(pivotError);
                            return false;
                        }

                        pivotError = null;
                        ApplyChange(() => draw.BillboardPivot = value, history);
                        return true;
                    })
                    .WithDefaultValue(Vector2.Zero)
                    .WithMetadata(new InspectorPropertyMetadata { Step = 0.05d })
                    .WithIsEnabled(() => draw.RenderMode != ParticleRenderMode.Mesh)
                    .WithErrorMessage(() => pivotError), label, tooltip);
                return true;
            case FlipbookModule flipbook when id == "animation":
                string animationError = null;
                group.Property(id, new InspectorProperty<ParticleFlipbookAnimation>(() => flipbook.Animation, value =>
                    {
                        if (value == ParticleFlipbookAnimation.SingleRow && flipbook.FrameCount > Math.Max(1, flipbook.Columns))
                        {
                            animationError = $"Single Row plays the cells of one row: Frame Count ({flipbook.FrameCount}) must not exceed the columns ({flipbook.Columns}).";
                            SetStatus(animationError);
                            return false;
                        }

                        animationError = null;
                        ApplyChange(() => SetFlipbookAnimation(flipbook, value), history, refreshInspector: true);
                        return true;
                    })
                    .WithDefaultValue(FlipbookDefaults.Animation)
                    .WithErrorMessage(() => animationError), label, tooltip);
                return true;
            case FlipbookModule flipbook when id == "row_mode":
                group.Property(id, CreateProperty(history, () => flipbook.RowMode, value => SetFlipbookRowMode(flipbook, value),
                        FlipbookDefaults.RowMode, refreshInspector: true)
                    .WithIsEnabled(() => flipbook.Animation == ParticleFlipbookAnimation.SingleRow), label, tooltip);
                return true;
            case FlipbookModule flipbook when id == "row":
                group.Property(id, CreateInt(history, () => flipbook.Row, 0, 63,
                        value => flipbook.Row = Math.Min(value, Math.Max(1, flipbook.Rows) - 1), FlipbookDefaults.Row)
                    .WithIsEnabled(() => flipbook is { Animation: ParticleFlipbookAnimation.SingleRow, RowMode: ParticleFlipbookRowMode.Fixed }),
                    label, tooltip);
                return true;
            case GroundModule ground when id == "rest_speed":
                BuildRestSpeedRows(group, ground, history);
                return true;
            case RibbonModule ribbon when id == "max_points":
                group.Property(id, CreateInt(history, () => ribbon.MaxPoints, RibbonModule.MinPoints, RibbonModule.MaxPointsLimit,
                    value => ribbon.MaxPoints = value, DefaultTrail.MaxPoints), label, tooltip);
                group.Property("total_points", new InspectorProperty<int>(GetTotalPoints)
                        .WithErrorMessage(() => GetTotalPoints() > RibbonModule.PointBudget ? TrailBudgetError : null),
                    "Total Points", $"Ribbons times Max Points, and times Max Subdivisions with smoothing, {RibbonModule.PointBudget} at most. An emitter has one ribbon per possible particle, two when a ribbon outlives its particle.");
                return true;

                int GetTotalPoints() => (int)Math.Min(int.MaxValue, ribbon.GetPointCount(emitter.MaxParticles));
            case RibbonModule ribbon when id == "smoothing":
                BuildSmoothingRows(group, emitter, ribbon, label, history, tooltip);
                return true;
            default:
                return false;
        }
    }

    // What a mode does not read is cleared with it, in the same edit.
    private static void SetRenderMode(ParticleEmitterDefinition emitter, DrawModule draw, ParticleRenderMode mode)
    {
        draw.RenderMode = mode;
        if (mode != ParticleRenderMode.Mesh)
        {
            draw.ModelAssetId = Guid.Empty;
            emitter.ClearMeshRotation();
        }
        else
        {
            draw.BillboardPivot = Vector2.Zero;
        }

        if (mode != ParticleRenderMode.StretchedBillboard)
        {
            draw.ClearStretch();
        }
    }

    private static void SetFlipbookAnimation(FlipbookModule flipbook, ParticleFlipbookAnimation animation)
    {
        flipbook.Animation = animation;
        if (animation == ParticleFlipbookAnimation.WholeSheet)
        {
            flipbook.RowMode = ParticleFlipbookRowMode.Fixed;
            flipbook.Row = 0;
        }
    }

    private static void SetFlipbookRowMode(FlipbookModule flipbook, ParticleFlipbookRowMode mode)
    {
        flipbook.RowMode = mode;
        if (mode == ParticleFlipbookRowMode.Random)
        {
            flipbook.Row = 0;
        }
    }

    private void BuildRestSpeedRows(InspectorNodeBuilder group, GroundModule ground, string history)
    {
        group.Property("override_rest_speed", CreateProperty(history, () => ground.RestSpeed.HasValue,
                value => ground.RestSpeed = value ? ground.RestSpeed ?? 0f : null, false, refreshInspector: true),
            "Override Rest Speed", "Off (automatic): use the speed gained from vertical gravity over a full simulation step.");
        if (!ground.RestSpeed.HasValue)
        {
            return;
        }

        string error = null;
        group.Property("rest_speed", new InspectorProperty<float>(() => ground.RestSpeed.GetValueOrDefault(), value =>
                {
                    if (!float.IsFinite(value) || value < 0f)
                    {
                        error = "Rest Speed must be finite and non-negative.";
                        SetStatus(error);
                        return false;
                    }

                    error = null;
                    ApplyChange(() => ground.RestSpeed = value, history);
                    return true;
                })
                .WithDefaultValue(0f)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0, Maximum = float.MaxValue, Step = 0.05 })
                .WithErrorMessage(() => error),
            "Rest Speed (m/s)", "Settle at or below this outgoing normal speed. Zero keeps all positive rebounds.");
    }

    private void BuildSmoothingRows(InspectorNodeBuilder group, ParticleEmitterDefinition emitter, RibbonModule ribbon, string label, string history, string tooltip)
    {
        group.Property("smoothing", CreateProperty(history, () => ribbon.Smoothing != null,
            value => ribbon.Smoothing = value ? ribbon.Smoothing ?? CreateSmoothing(emitter, ribbon) : null, false, refreshInspector: true), label, tooltip);
        if (ribbon.Smoothing is not { } smoothing)
        {
            return;
        }

        group.Property("smoothing_length", CreateFloat("Ribbon Max Segment Length", () => smoothing.MaxSegmentLength, 0.001f, 100000f, 0.01f,
            value => smoothing.MaxSegmentLength = value, DefaultSmoothing.MaxSegmentLength), "Max Segment Length (m)", "The length a piece of the curve should not exceed. Smaller is rounder and draws more quads.");
        group.Property("smoothing_subdivisions", CreateInt("Ribbon Max Subdivisions", () => smoothing.MaxSubdivisions, RibbonSmoothing.MinSubdivisions, RibbonSmoothing.MaxSubdivisionsLimit,
            value => smoothing.MaxSubdivisions = value, DefaultSmoothing.MaxSubdivisions), "Max Subdivisions", "The pieces between two points at most. They count in Total Points.");
    }

    private void BuildGrid(InspectorNodeBuilder parent, string id, string history, string label, string disabled, Func<DiscreteFloatRange> read, Action<DiscreteFloatRange> write)
    {
        var grid = parent.Group(id, label, isExpandedByDefault: read() != null);
        grid.Property("enabled", CreateProperty($"{history} Enabled", () => read() != null,
            value => write(value ? read() ?? new DiscreteFloatRange(0f, 1f, 1) : null), false), "Enabled", disabled);
        grid.Property("origin", GridValue("Origin", range => range.Origin, (range, value) => new DiscreteFloatRange(value, range.Step, range.Count), 0f), "Origin");
        grid.Property("step", GridValue("Step", range => range.Step, (range, value) => new DiscreteFloatRange(range.Origin, value, range.Count), 1f), "Step", "Positive spacing.");
        grid.Property("count", GridValue("Count", range => range.Count, (range, value) => new DiscreteFloatRange(range.Origin, range.Step, value), 1), "Count");

        InspectorProperty<T> GridValue<T>(string field, Func<DiscreteFloatRange, T> get, Func<DiscreteFloatRange, T, DiscreteFloatRange> change, T defaultValue)
        {
            string error = null;
            return new InspectorProperty<T>(
                () => read() is { } range ? get(range) : defaultValue,
                value =>
                {
                    if (read() is not { } range)
                    {
                        return false;
                    }

                    try
                    {
                        var updated = change(range, value);
                        error = null;
                        ApplyChange(() => write(updated), $"{history} {field}");
                        return true;
                    }
                    catch (ArgumentOutOfRangeException exception)
                    {
                        error = exception.Message;
                        SetStatus($"{history}: {error}");
                        return false;
                    }
                })
                .WithDefaultValue(defaultValue)
                .WithIsEnabled(() => read() != null)
                .WithErrorMessage(() => error);
        }
    }

    /// <summary>The bursts of a module: Add Burst, then one group per burst (time, counts, Remove).</summary>
    private void BuildBurstRows(InspectorNodeBuilder group, ParticleEmitterDefinition emitter, int emitterIndex, int moduleIndex, List<ParticleBurst> emitted)
    {
        var bursts = group.Group("bursts", $"Bursts ({emitted.Count})");
        bursts.CustomRow("add", CreateButton("Add Burst", () => AddBurst(emitterIndex, moduleIndex)), spansRow: true);
        for (int burstIndex = 0; burstIndex < emitted.Count; burstIndex++)
        {
            int capturedBurstIndex = burstIndex;
            ParticleBurst burst = emitted[burstIndex];
            string label = $"Burst {burstIndex + 1}";
            var burstGroup = bursts.Group($"burst{burstIndex}", label);
            // The time stays inside the duration the emitter has now, which another edit may have changed since the tree was built.
            burstGroup.Property(
                "time",
                CreateProperty(
                        $"{label} Time",
                        () => burst.Time,
                        value => burst.Time = Math.Clamp(value, 0f, MathF.Max(0f, emitter.Duration)),
                        0f)
                    .WithMetadata(new InspectorPropertyMetadata { Minimum = 0d, Step = 0.05d }),
                "Time");
            burstGroup.Property("min", CreateInt($"{label} Min", () => burst.CountMin, 0, 100000, value => burst.CountMin = value, DefaultBurst.CountMin), "Min");
            burstGroup.Property("max", CreateInt($"{label} Max", () => burst.CountMax, 0, 100000, value => burst.CountMax = value, DefaultBurst.CountMax), "Max");
            burstGroup.CustomRow("remove", CreateCompactButton("Remove", () => RemoveBurst(emitterIndex, moduleIndex, capturedBurstIndex)), spansRow: true);
        }
    }

    // A curve or gradient editor is a group of its own, across the whole row: its toolbar is wider than a value column.
    private void AddCurveRow(InspectorNodeBuilder group, string path, string name, string label, FloatCurve curve, Action<FloatCurve> set)
    {
        group.Group(name, label).CustomRow("editor", _keyEditors.CreateCurveEditor($"{path}/{name}", label, curve, set), spansRow: true);
    }

    private void AddGradientRow(InspectorNodeBuilder group, string path, string name, string label, ColorGradient gradient, Action<ColorGradient> set, bool atBirth)
    {
        group.Group(name, label).CustomRow("editor", _keyEditors.CreateGradientEditor($"{path}/{name}", label, gradient, set, atBirth), spansRow: true);
    }

    /// <summary>The force that is selected, or that holds the selected row; the preview marks it.</summary>
    internal ForceModule SelectedForce
    {
        get
        {
            var (emitter, module) = GetSelectedView();
            return module < 0 ? null : _particleAsset.Emitters[emitter].Modules[module] as ForceModule;
        }
    }

    // ----- Actions on the stack: each is one entry of the history. -----

    private bool TryGetModule(int emitterIndex, int moduleIndex, out ParticleEmitterDefinition emitter, out EmitterModule module)
    {
        emitter = _particleAsset != null && emitterIndex >= 0 && emitterIndex < _particleAsset.Emitters.Count
            ? _particleAsset.Emitters[emitterIndex]
            : null;
        module = emitter != null && moduleIndex >= 0 && moduleIndex < emitter.Modules.Count ? emitter.Modules[moduleIndex] : null;
        return module != null;
    }

    /// <summary>Adds a module of <paramref name="type"/> to an emitter and selects it. False when the emitter cannot take one.</summary>
    internal bool AddModule(int emitterIndex, EmitterModuleType type)
    {
        if (_particleAsset == null || emitterIndex < 0 || emitterIndex >= _particleAsset.Emitters.Count
            || EmitterModuleStackEditing.GetUnavailableReason(_particleAsset.Emitters[emitterIndex], type) != null)
        {
            return false;
        }

        ParticleEmitterDefinition emitter = _particleAsset.Emitters[emitterIndex];
        EmitterModule added = type.Create();
        if (added is RibbonModule ribbon)
        {
            ribbon.MaxPoints = CreateTrail(emitter).MaxPoints;
        }

        int index = -1;
        int count = emitter.Modules.Count;
        ApplyChange(() =>
        {
            index = EmitterModuleStackEditing.Add(emitter, added);
            Selection.Insert(EmitterPath(emitterIndex) + "/" + ModuleName, count, index);
        }, $"Add {type.Label}", refreshInspector: true);
        if (index < 0)
        {
            return false;
        }

        Selection.Select(GetModuleId(emitterIndex, index));
        return true;
    }

    internal void DuplicateModule(int emitterIndex, int moduleIndex)
    {
        if (!TryGetModule(emitterIndex, moduleIndex, out ParticleEmitterDefinition emitter, out EmitterModule module) || !module.Type.AllowsMany)
        {
            return;
        }

        int count = emitter.Modules.Count;
        ApplyChange(() =>
        {
            EmitterModuleStackEditing.Duplicate(_particleAsset, emitterIndex, moduleIndex);
            Selection.Insert(EmitterPath(emitterIndex) + "/" + ModuleName, count, moduleIndex + 1);
        }, $"Add {module.Type.Label} copy", refreshInspector: true);
        Selection.Select(GetModuleId(emitterIndex, moduleIndex + 1));
    }

    internal void RemoveModule(int emitterIndex, int moduleIndex)
    {
        if (!TryGetModule(emitterIndex, moduleIndex, out ParticleEmitterDefinition emitter, out EmitterModule module) || module.Type.IsFixed)
        {
            return;
        }

        string warning = GetRemovalWarning(emitter, module);
        int count = emitter.Modules.Count;
        _lastChangeFailure = null;
        ApplyChange(() =>
        {
            Selection.Remove(EmitterPath(emitterIndex) + "/" + ModuleName, count, moduleIndex);
            emitter.Modules.RemoveAt(moduleIndex);
        }, $"Remove {module.Type.Label}", refreshInspector: true);
        Warn(module, "removed", warning);
    }

    internal void SetModuleEnabled(int emitterIndex, int moduleIndex, bool enabled)
    {
        if (!TryGetModule(emitterIndex, moduleIndex, out ParticleEmitterDefinition emitter, out EmitterModule module)
            || module.Type.IsFixed || module.Enabled == enabled)
        {
            return;
        }

        string warning = enabled ? null : EmitterModuleStackEditing.GetDependencyWarning(emitter, module);
        _lastChangeFailure = null;
        ApplyChange(() => module.Enabled = enabled, $"{module.Type.Label} Enabled", refreshInspector: true);
        Warn(module, "switched off", warning);
    }

    // What no longer works without a module, its links to parameters included.
    private string GetRemovalWarning(ParticleEmitterDefinition emitter, EmitterModule module)
    {
        string dependency = EmitterModuleStackEditing.GetDependencyWarning(emitter, module);
        string parameters = GetParameterWarning(module);
        return dependency == null ? parameters : parameters == null ? dependency : $"{dependency}; {parameters}";
    }

    // A warning in the status line, which does not stop the change.
    private void Warn(EmitterModule module, string what, string warning)
    {
        if (warning != null && _lastChangeFailure == null)
        {
            SetStatus($"{module.Type.Label} {what}: {warning}.");
        }
    }

    internal void MoveModule(int emitterIndex, int moduleIndex, int delta)
    {
        if (!TryGetModule(emitterIndex, moduleIndex, out ParticleEmitterDefinition emitter, out EmitterModule module))
        {
            return;
        }

        int target = EmitterModuleStackEditing.GetMoveTarget(emitter, moduleIndex, delta);
        if (target < 0)
        {
            return;
        }

        ApplyChange(() =>
        {
            EmitterModuleStackEditing.Move(emitter, moduleIndex, target);
            Selection.Move(EmitterPath(emitterIndex) + "/" + ModuleName, moduleIndex, target);
        }, $"Move {module.Type.Label}", refreshInspector: true);
    }

    private static readonly RibbonModule DefaultTrail = new();
    private static readonly RibbonSmoothing DefaultSmoothing = new();
    private static readonly string TrailBudgetError = $"Above the limit of {RibbonModule.PointBudget}: lower Max Points, Max Subdivisions or Max Particles.";

    /// <summary>A new smoothing, with fewer pieces than the default when the ribbons have too many points for them.</summary>
    private static RibbonSmoothing CreateSmoothing(ParticleEmitterDefinition emitter, RibbonModule trail)
        => new() { MaxSubdivisions = (int)Math.Clamp(RibbonModule.PointBudget / Math.Max(1L, trail.GetPointCount(emitter.MaxParticles)), RibbonSmoothing.MinSubdivisions, DefaultSmoothing.MaxSubdivisions) };

    /// <summary>A new module, with fewer points than the default when the emitter has too many particles for them.</summary>
    private static RibbonModule CreateTrail(ParticleEmitterDefinition emitter)
        => new() { MaxPoints = Math.Clamp(RibbonModule.PointBudget / Math.Max(1, emitter.MaxParticles), RibbonModule.MinPoints, DefaultTrail.MaxPoints) };
}
