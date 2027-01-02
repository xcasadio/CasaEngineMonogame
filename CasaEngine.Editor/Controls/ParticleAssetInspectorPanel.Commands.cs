using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

// The edits a command makes (particle.set_property, add_module, remove_module, move_module): the actions and the bounds of
// the Inspector, named by an address, one history entry each.
public sealed partial class ParticleAssetInspectorPanel
{
    private const string AddressForms = "asset.name, asset.seed, parameters[N].<key>, emitterN.<setting>, emitterN.modules[M].<setting> or emitterN.modules[M].bindings.<setting>";
    private const float CurveValueLimit = 100000f;
    private const int MaxNameLength = 128;

    private static readonly System.Text.RegularExpressions.Regex Address = new(
        @"^(?:asset|parameters\[(?<parameter>\d{1,6})\]|emitter(?<emitter>\d{1,6})(?:\.modules\[(?<module>\d{1,6})\](?<binding>\.bindings)?)?)\.(?<key>[A-Za-z_]+)$",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// Sets the value an address names through this panel's undo history, without saving (ADR-0093 P5). The text is the
    /// value as a file writes it; a curve or a gradient also takes the name of a preset.
    /// </summary>
    public bool TryApplyPropertyValue(string address, string rawValue, out string error)
        => TryApplyPropertyValue(address, rawValue, out _, out error);

    /// <summary>The same; <paramref name="warning"/> names what no longer works after the change, or is null.</summary>
    public bool TryApplyPropertyValue(string address, string rawValue, out string warning, out string error)
    {
        warning = null;
        if (_particleAsset == null)
        {
            error = "No particle asset loaded.";
            return false;
        }

        address ??= string.Empty;
        rawValue ??= string.Empty;
        var match = Address.Match(address.Trim());
        if (!match.Success)
        {
            error = IsEmitterSetting(address.Trim())
                ? $"'{address}' is not an address of a particle effect: an emitter setting is named with its emitter, as in 'emitter0.{address.Trim()}' (see particle.get)."
                : $"'{address}' is not an address of a particle effect: use {AddressForms} (see particle.get).";
            return false;
        }

        _lastChangeFailure = null;
        string key = match.Groups["key"].Value;
        if (match.Groups["parameter"].Success)
        {
            error = SetParameterValue(address, int.Parse(match.Groups["parameter"].Value, CultureInfo.InvariantCulture), key, rawValue);
        }
        else if (!match.Groups["emitter"].Success)
        {
            error = SetEffectValue(address, key, rawValue);
        }
        else
        {
            int emitterIndex = int.Parse(match.Groups["emitter"].Value, CultureInfo.InvariantCulture);
            if (emitterIndex >= _particleAsset.Emitters.Count)
            {
                error = $"'{address}': the effect has no emitter {emitterIndex}.";
            }
            else if (!match.Groups["module"].Success)
            {
                error = SetEmitterValue(address, _particleAsset.Emitters[emitterIndex], key, rawValue);
            }
            else
            {
                int moduleIndex = int.Parse(match.Groups["module"].Value, CultureInfo.InvariantCulture);
                if (match.Groups["binding"].Success)
                {
                    error = SetBindingValue(address, emitterIndex, moduleIndex, key, rawValue);
                }
                else if (TryGetModule(emitterIndex, moduleIndex, out ParticleEmitterDefinition emitter, out EmitterModule module))
                {
                    // Asked before the change: the answer depends on the module still being on.
                    string dependency = key == "enabled" && module.Enabled && bool.TryParse(rawValue, out bool enabled) && !enabled
                        ? EmitterModuleStackEditing.GetDependencyWarning(emitter, module)
                        : null;
                    error = SetModuleValue(address, emitter, emitterIndex, moduleIndex, module, key, rawValue);
                    warning = error == null && _lastChangeFailure == null ? dependency : null;
                }
                else
                {
                    error = $"'{address}': emitter {emitterIndex} has no module {moduleIndex}.";
                }
            }
        }

        // A value that parses may still be refused while it is applied.
        error ??= _lastChangeFailure;
        return error == null;
    }

    /// <summary>Adds a module by the key of its type and gives its index.</summary>
    public bool TryAddModuleByKey(int emitterIndex, string typeKey, out int moduleIndex, out string error)
    {
        moduleIndex = -1;
        if (!TryGetCommandEmitter(emitterIndex, out ParticleEmitterDefinition emitter, out error))
        {
            return false;
        }

        EmitterModuleType type = null;
        var keys = new List<string>();
        foreach (EmitterModuleType candidate in EmitterModuleType.All)
        {
            keys.Add(candidate.Key);
            if (candidate.Key == typeKey)
            {
                type = candidate;
            }
        }

        if (type == null)
        {
            error = $"'{typeKey}' is not a module type: use {string.Join(", ", keys)}.";
            return false;
        }

        if (EmitterModuleStackEditing.GetUnavailableReason(emitter, type) is { } reason)
        {
            error = $"{type.Label} cannot be added to emitter {emitterIndex}: {reason}.";
            return false;
        }

        _lastChangeFailure = null;
        AddModule(emitterIndex, type);
        error = _lastChangeFailure;
        // A module goes after the last one of its group, so the new one is the last of its type.
        moduleIndex = error == null ? emitter.Modules.FindLastIndex(module => module.Type == type) : -1;
        return error == null;
    }

    /// <summary>Removes a module; <paramref name="warning"/> names what no longer works without it.</summary>
    public bool TryRemoveModuleAt(int emitterIndex, int moduleIndex, out string warning, out string error)
    {
        warning = null;
        if (!TryGetCommandModule(emitterIndex, moduleIndex, out ParticleEmitterDefinition emitter, out EmitterModule module, out error))
        {
            return false;
        }

        if (module.Type.IsFixed)
        {
            error = $"{module.Type.Label} is part of every emitter: it cannot be removed.";
            return false;
        }

        warning = GetRemovalWarning(emitter, module);
        _lastChangeFailure = null;
        RemoveModule(emitterIndex, moduleIndex);
        error = _lastChangeFailure;
        return error == null;
    }

    /// <summary>Moves a module one place up (-1) or down (1) within its group and gives its new index.</summary>
    public bool TryMoveModuleBy(int emitterIndex, int moduleIndex, int delta, out int newIndex, out string error)
    {
        newIndex = -1;
        if (!TryGetCommandModule(emitterIndex, moduleIndex, out ParticleEmitterDefinition emitter, out EmitterModule module, out error))
        {
            return false;
        }

        if (EmitterModuleStackEditing.GetMoveTarget(emitter, moduleIndex, delta) < 0)
        {
            error = $"{module.Type.Label} cannot move {(delta < 0 ? "up" : "down")}: a module stays within its group.";
            return false;
        }

        _lastChangeFailure = null;
        MoveModule(emitterIndex, moduleIndex, delta);
        error = _lastChangeFailure;
        newIndex = error == null ? emitter.Modules.IndexOf(module) : -1;
        // The history entry holds a copy of the asset, so the reference is still the module that moved.
        return error == null;
    }

    private bool TryGetCommandEmitter(int emitterIndex, out ParticleEmitterDefinition emitter, out string error)
    {
        emitter = _particleAsset != null && emitterIndex >= 0 && emitterIndex < _particleAsset.Emitters.Count
            ? _particleAsset.Emitters[emitterIndex]
            : null;
        error = emitter != null ? null : $"The effect has no emitter {emitterIndex}.";
        return emitter != null;
    }

    private bool TryGetCommandModule(int emitterIndex, int moduleIndex, out ParticleEmitterDefinition emitter, out EmitterModule module, out string error)
    {
        module = null;
        if (!TryGetCommandEmitter(emitterIndex, out emitter, out error))
        {
            return false;
        }

        if (!TryGetModule(emitterIndex, moduleIndex, out _, out module))
        {
            error = $"Emitter {emitterIndex} has no module {moduleIndex} (emitter{emitterIndex}.modules[{moduleIndex}]).";
        }

        return module != null;
    }

    private string SetEffectValue(string address, string key, string rawValue)
    {
        switch (key)
        {
            case "name":
                if (rawValue.Length > MaxNameLength)
                {
                    return $"'{address}' is limited to {MaxNameLength} characters.";
                }

                ApplyChange(() => _particleAsset.Name = rawValue, "Name", refreshInspector: true);
                return null;
            case "seed":
                if (!uint.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint seed))
                {
                    return $"'{address}' expects an integer, 0 or more.";
                }

                ApplyChange(() => _particleAsset.Seed = seed, "Seed", refreshInspector: true);
                return null;
            default:
                return $"'{address}' is not a setting of the effect: use asset.name or asset.seed.";
        }
    }

    private static bool IsEmitterSetting(string key)
        => key.Replace("_", string.Empty).ToLowerInvariant()
            is "name" or "enabled" or "looping" or "duration" or "startdelay" or "maxparticles" or "simulationspace";

    private string SetEmitterValue(string address, ParticleEmitterDefinition emitter, string key, string rawValue)
    {
        switch (key.Replace("_", string.Empty).ToLowerInvariant())
        {
            case "name":
                if (rawValue.Length > MaxNameLength)
                {
                    return $"'{address}' is limited to {MaxNameLength} characters.";
                }

                ApplyChange(() => emitter.Name = rawValue, "Emitter Name", refreshInspector: true);
                return null;
            case "enabled":
                return SetBoolean(value => emitter.Enabled = value, "Enabled");
            case "looping":
                return SetBoolean(value => emitter.Looping = value, "Looping");
            case "duration":
                return SetFloat(value => emitter.Duration = value, "Duration", 0.01f, 3600f);
            case "startdelay":
                return SetFloat(value => emitter.StartDelay = value, "Start Delay", 0f, float.MaxValue);
            case "maxparticles":
                if (!int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) || count is < 1 or > 100000)
                {
                    return $"'{address}' expects an integer within [1, 100000].";
                }

                ApplyChange(() => emitter.MaxParticles = count, "Max Particles");
                return null;
            case "simulationspace":
                foreach (ParticleSimulationSpace space in Enum.GetValues<ParticleSimulationSpace>())
                {
                    if (string.Equals(space.ToString(), rawValue.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        ApplyChange(() => emitter.SimulationSpace = space, "Simulation Space", refreshInspector: true);
                        return null;
                    }
                }

                return $"'{address}' expects one of {string.Join(", ", Enum.GetNames<ParticleSimulationSpace>())}.";
            default:
                return $"'{address}' is not a setting of an emitter: name, enabled, duration, start_delay, looping, max_particles or simulation_space. A setting of a module is named emitterN.modules[M].<setting> (see particle.get).";
        }

        string SetBoolean(Action<bool> set, string label)
        {
            if (!bool.TryParse(rawValue, out bool value))
            {
                return $"'{address}' expects true or false.";
            }

            ApplyChange(() => set(value), label);
            return null;
        }

        string SetFloat(Action<float> set, string label, float minimum, float maximum)
        {
            if (!float.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || !float.IsFinite(value))
            {
                return $"'{address}' expects a finite number.";
            }

            if (value < minimum || value > maximum)
            {
                return OutOfRange(address, minimum, maximum);
            }

            ApplyChange(() => set(value), label);
            return null;
        }
    }

    private static string OutOfRange(string address, float minimum, float maximum)
        => string.Create(CultureInfo.InvariantCulture, $"'{address}' must be within [{minimum}, {maximum}].");

    private string SetModuleValue(string address, ParticleEmitterDefinition emitter, int emitterIndex, int moduleIndex, EmitterModule module,
        string key, string rawValue)
    {
        if (key == "enabled")
        {
            if (module.Type.IsFixed)
            {
                return $"'{address}': {module.Type.Label} is part of every emitter: it cannot be switched off.";
            }

            if (!bool.TryParse(rawValue, out bool enabled))
            {
                return $"'{address}' expects true or false.";
            }

            SetModuleEnabled(emitterIndex, moduleIndex, enabled);
            return null;
        }

        string path = ModulePath(emitterIndex, moduleIndex);
        // The one colour of a particle at birth, as its row of the Inspector sets it.
        if (key == "color" && module is ParticleModule particle)
        {
            if (!TryParseColor(rawValue, out Color color, out string colorError))
            {
                return $"'{address}': {colorError}";
            }

            ApplyChange(() =>
            {
                _keyEditors.ForgetGradientKeys(path + "/start_color", particle.StartColor);
                particle.StartColor = ColorGradient.Constant(color);
            }, "Color", refreshInspector: true);
            return null;
        }

        EmitterModuleSetting setting = null;
        var keys = new List<string> { "enabled" };
        foreach (EmitterModuleSetting candidate in module.Type.Settings)
        {
            keys.Add(candidate.Key);
            if (candidate.Key == key)
            {
                setting = candidate;
            }
        }

        if (setting == null)
        {
            return $"'{address}' is not a setting of a {module.Type.Key} module: use {string.Join(", ", keys)}.";
        }

        if (!TryReadSetting(address, module, setting, rawValue, out object value, out string error)
            || (error = CheckSetting(address, emitter, module, setting, value)) != null)
        {
            return error;
        }

        string history = $"{module.Type.Label} {DescribeSetting(module, setting).Label}";
        ApplyChange(() =>
        {
            switch (setting.GetValue(module))
            {
                case FloatCurve curve:
                    _keyEditors.ForgetKeys($"{path}/{setting.Key}/key", curve.Keys.Count);
                    break;
                case ColorGradient gradient:
                    _keyEditors.ForgetGradientKeys($"{path}/{setting.Key}", gradient);
                    break;
            }

            switch (module)
            {
                case DrawModule draw when setting.Key == "render_mode":
                    SetRenderMode(emitter, draw, (ParticleRenderMode)value);
                    break;
                case FlipbookModule flipbook when setting.Key == "animation":
                    SetFlipbookAnimation(flipbook, (ParticleFlipbookAnimation)value);
                    break;
                case FlipbookModule flipbook when setting.Key == "row_mode":
                    SetFlipbookRowMode(flipbook, (ParticleFlipbookRowMode)value);
                    break;
                default:
                    setting.SetValue(module, value);
                    break;
            }
        }, history.StartsWith("Add ", StringComparison.Ordinal) ? $"Set {history}" : history, refreshInspector: ChangesTheRows(setting, value));
        return null;
    }

    // The rows read their values as they are drawn; only a change of the rows themselves rebuilds them.
    private static bool ChangesTheRows(EmitterModuleSetting setting, object value)
        => setting.Key is "render_mode" or "animation" or "row_mode" or "from" or "alignment" or "rest_speed"
            || value is null or FloatCurve or ColorGradient or DiscreteFloatRange or RibbonSmoothing or List<ParticleBurst>;

    private static bool TryReadSetting(string address, EmitterModule module, EmitterModuleSetting setting, string rawValue,
        out object value, out string error)
    {
        value = null;
        error = null;
        Type type = setting.ValueType;
        string text = rawValue.Trim();

        // A preset of the toolbar of the curve or of the gradient.
        if (type == typeof(FloatCurve) && !text.StartsWith('{'))
        {
            bool created = TryCreateFloatCurve(rawValue, out FloatCurve curve, out string curveError);
            value = curve;
            error = created ? null : $"'{address}': {curveError}";
            return created;
        }

        if (type == typeof(ColorGradient) && !text.StartsWith('{'))
        {
            if (module is ParticleModule && NormalizePropertyKey(text) is "fire" or "smoke" or "magic" or "magicblue")
            {
                error = $"'{address}': gradient preset '{rawValue}' is transparent at birth and cannot be a start gradient. Use a color_over_life module instead.";
                return false;
            }

            bool created = TryCreateGradient(rawValue, out ColorGradient gradient, out string gradientError);
            value = gradient;
            error = created ? null : $"'{address}': {gradientError}";
            return created;
        }

        try
        {
            JToken token = setting.Choices != null || type == typeof(Guid)
                ? new JValue(text)
                : ReadValueText(text);
            if (token.Type == JTokenType.Null && setting.IsOptional)
            {
                return true;
            }

            value = EmitterModuleStackEditing.ReadValue(setting, token, address);
            return true;
        }
        catch (JsonReaderException)
        {
            error = $"'{address}': '{rawValue}' is not a value as a particle file writes it.";
        }
        // The reader of the file names the part it refuses, the address first.
        catch (Exception exception) when (exception is JsonSerializationException or ArgumentException or FormatException or OverflowException or InvalidCastException)
        {
            error = exception.Message;
        }

        return false;
    }

    // Like JToken.Parse, but a text stays a text even when it looks like a date (ADR-0535).
    private static JToken ReadValueText(string text)
    {
        using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
        JToken token = JToken.Load(reader);
        while (reader.Read())
        {
            // Only comments may follow the value: anything else makes the reader throw.
        }

        return token;
    }

    // The bounds and the refusals of the rows of the Inspector.
    private string CheckSetting(string address, ParticleEmitterDefinition emitter, EmitterModule module, EmitterModuleSetting setting, object value)
    {
        Bounds bounds = GetBounds(module, setting);
        string Range(params float[] values)
        {
            foreach (float number in values)
            {
                if (!float.IsFinite(number))
                {
                    return $"'{address}' expects finite numbers.";
                }

                if (number < bounds.Minimum || number > bounds.Maximum)
                {
                    return OutOfRange(address, bounds.Minimum, bounds.Maximum);
                }
            }

            return null;
        }

        switch (module)
        {
            case ForceModule when setting.Key == "axis" && value is Vector3 axis && axis == Vector3.Zero:
            case RibbonModule when setting.Key == "width_axis" && value is Vector3 width && width == Vector3.Zero:
                return $"'{address}': Axis cannot be zero.";
            case DrawModule draw when setting.Key == "billboard_pivot" && draw.RenderMode == ParticleRenderMode.Mesh:
                return $"'{address}': a mesh has no billboard pivot.";
            case DrawModule draw when setting.Key == "model_asset_id" && draw.RenderMode != ParticleRenderMode.Mesh && (Guid)value != Guid.Empty:
                return $"'{address}': a model is drawn in Mesh mode only.";
            case FlipbookModule flipbook when setting.Key == "animation" && (ParticleFlipbookAnimation)value == ParticleFlipbookAnimation.SingleRow
                                              && flipbook.FrameCount > Math.Max(1, flipbook.Columns):
                return $"'{address}': Single Row plays the cells of one row: Frame Count ({flipbook.FrameCount}) must not exceed the columns ({flipbook.Columns}).";
            case FlipbookModule flipbook when setting.Key == "row_mode" && flipbook.Animation != ParticleFlipbookAnimation.SingleRow:
                return $"'{address}': Row Mode is read in Single Row only.";
            case FlipbookModule flipbook when setting.Key == "row" && (int)value > Math.Max(1, flipbook.Rows) - 1:
                return OutOfRange(address, 0, Math.Max(1, flipbook.Rows) - 1);
            case RibbonModule when setting.Key == "max_points" && (int)value is < RibbonModule.MinPoints or > RibbonModule.MaxPointsLimit:
                return OutOfRange(address, RibbonModule.MinPoints, RibbonModule.MaxPointsLimit);
        }

        switch (value)
        {
            case float number:
                return Range(number);
            case int number:
                return setting.Minimum is null && bounds.Minimum <= int.MinValue ? null : Range(number);
            case FloatRange range:
                return range.Min > range.Max ? $"'{address}': min must not exceed max." : Range(range.Min, range.Max);
            case Vector2Range range:
                return Range(range.Min.X, range.Min.Y, range.Max.X, range.Max.Y);
            case Vector3 vector:
                return Range(vector.X, vector.Y, vector.Z);
            case Vector3Range range:
                return Range(range.Min.X, range.Min.Y, range.Min.Z, range.Max.X, range.Max.Y, range.Max.Z);
            case RibbonSmoothing smoothing:
                return smoothing.MaxSegmentLength is < 0.001f or > 100000f || smoothing.MaxSubdivisions is < RibbonSmoothing.MinSubdivisions or > RibbonSmoothing.MaxSubdivisionsLimit
                    ? $"'{address}': smoothing is out of range."
                    : null;
            case FloatCurve curve:
                foreach (FloatCurveKey curveKey in curve.Keys)
                {
                    if (curveKey.Time is < 0f or > 1f || MathF.Abs(curveKey.Value) > CurveValueLimit)
                    {
                        return $"'{address}': a key has a time within [0, 1] and a value within [-100000, 100000].";
                    }
                }

                return null;
            case ColorGradient gradient:
                foreach (ColorGradientKey colorKey in gradient.ColorKeys)
                {
                    if (colorKey.Time is < 0f or > 1f)
                    {
                        return $"'{address}': a key has a time within [0, 1].";
                    }
                }

                foreach (AlphaGradientKey alphaKey in gradient.AlphaKeys)
                {
                    if (alphaKey.Time is < 0f or > 1f || alphaKey.Alpha is < 0f or > 1f)
                    {
                        return $"'{address}': an alpha key has a time and an alpha within [0, 1].";
                    }
                }

                return null;
            case List<ParticleBurst> bursts:
                foreach (ParticleBurst burst in bursts)
                {
                    if (burst.Time < 0f || burst.Time > emitter.Duration || burst.CountMin is < 0 or > 100000
                        || burst.CountMax is < 0 or > 100000 || burst.CountMin > burst.CountMax)
                    {
                        return string.Create(CultureInfo.InvariantCulture,
                            $"'{address}': a burst has a time within [0, {emitter.Duration}] and counts within [0, 100000], min first.");
                    }
                }

                return null;
            case Guid id when id != Guid.Empty:
                // The selectors of the Inspector offer these only.
                AssetInfo asset = AssetCatalog.Get(id);
                if (setting.Key == "model_asset_id")
                {
                    return string.Equals(asset?.AssetType, "staticmodel", StringComparison.OrdinalIgnoreCase)
                        ? null
                        : $"'{address}': {id} is not a static model of the catalog.";
                }

                return asset != null && IsTextureAsset(asset) ? null : $"'{address}': {id} is not a texture asset of the catalog.";
            default:
                return null;
        }
    }
}
