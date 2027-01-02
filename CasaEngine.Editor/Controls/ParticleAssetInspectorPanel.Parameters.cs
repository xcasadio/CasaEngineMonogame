using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Particles.Authoring;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

// The parameters of the effect and the settings bound to them (ADR-0657). The trial values of the preview are a state of the
// view: they are not saved and have no history.
public sealed partial class ParticleAssetInspectorPanel
{
    private const string NoParameter = "(none)";
    private static readonly ParticleParameter DefaultParameter = new();

    private readonly Dictionary<string, ParticleParameterValue> _trialValues = new(StringComparer.Ordinal);

    /// <summary>The values the preview plays with in place of the defaults of the effect. For tests.</summary>
    internal IReadOnlyDictionary<string, ParticleParameterValue> TrialValues => _trialValues;

    private void BuildParameters(InspectorBuilder builder)
    {
        var category = builder.Category("parameters", $"Parameters ({_particleAsset.Parameters.Count})");
        category.CustomRow("add", CreateButton("Add Parameter", () => AddParameter(out _)), spansRow: true);
        for (int index = 0; index < _particleAsset.Parameters.Count; index++)
        {
            BuildParameterGroup(category, _particleAsset.Parameters[index], index);
        }
    }

    private void BuildParameterGroup(InspectorNodeBuilder category, ParticleParameter parameter, int index)
    {
        var group = category.Group($"parameter{index}", parameter.Name);
        string nameError = null;
        group.Property("name", new InspectorProperty<string>(() => parameter.Name, value =>
                {
                    nameError = RenameParameter(parameter.Name, value);
                    return nameError == null;
                })
                .WithErrorMessage(() => nameError),
            "Name", "Read by the game, the entities, the visual effects and the cutscenes: renaming breaks what names it outside this effect.");
        group.Property("type", new InspectorProperty<ParticleParameterType>(() => parameter.Type, value => SetParameterType(parameter.Name, value) == null)
            .WithDefaultValue(ParticleParameterType.Number), "Type");
        switch (parameter.Type)
        {
            case ParticleParameterType.Number:
                group.Property("default", CreateProperty($"Parameter {parameter.Name} Default", () => parameter.DefaultNumber,
                    value => parameter.DefaultNumber = value, DefaultParameter.DefaultNumber), "Default");
                BuildLimitRows(group, parameter, "min", "Minimum", () => parameter.Minimum, value => parameter.Minimum = value);
                BuildLimitRows(group, parameter, "max", "Maximum", () => parameter.Maximum, value => parameter.Maximum = value);
                group.Property("trial", TrialProperty(parameter.Name, () => parameter.DefaultNumber,
                    value => value.Number, ParticleParameterValue.From), "Preview Value", TrialHelp);
                break;
            case ParticleParameterType.Vector:
                group.Property("default", CreateProperty($"Parameter {parameter.Name} Default", () => parameter.DefaultVector,
                    value => parameter.DefaultVector = value, DefaultParameter.DefaultVector), "Default");
                group.Property("trial", TrialProperty(parameter.Name, () => parameter.DefaultVector,
                    value => value.Vector, ParticleParameterValue.From), "Preview Value", TrialHelp);
                break;
            default:
                group.Property("default", CreateProperty($"Parameter {parameter.Name} Default", () => parameter.DefaultColor,
                    value => parameter.DefaultColor = value, DefaultParameter.DefaultColor), "Default");
                group.Property("trial", TrialProperty(parameter.Name, () => parameter.DefaultColor,
                    value => value.Color, ParticleParameterValue.From), "Preview Value", TrialHelp);
                break;
        }

        List<string> users = GetParameterUsers(parameter.Name);
        group.Header("users", users.Count == 0 ? "Read by no setting." : $"Read by: {string.Join(", ", users)}.");
        group.CustomRow("remove", CreateCompactButton("Remove", () => RemoveParameter(parameter.Name)), spansRow: true);
    }

    private const string TrialHelp = "What the preview plays with. Not saved in the effect and not undone.";

    private void BuildLimitRows(InspectorNodeBuilder group, ParticleParameter parameter, string key, string label, Func<float?> read, Action<float?> write)
    {
        group.Property("has_" + key, new InspectorProperty<bool>(() => read() != null, value =>
        {
            ApplyChange(() => write(value ? parameter.Limit(parameter.DefaultNumber) : null), $"Parameter {parameter.Name} {label}", refreshInspector: true);
            return true;
        }).WithDefaultValue(false), "Has " + label, "Every value received is brought back to the limits.");
        if (read() == null)
        {
            return;
        }

        string error = null;
        group.Property(key, new InspectorProperty<float>(() => read() ?? 0f, value =>
            {
                float? low = key == "min" ? value : parameter.Minimum;
                float? high = key == "max" ? value : parameter.Maximum;
                if (!float.IsFinite(value) || low > high)
                {
                    error = "Minimum must not be above Maximum.";
                    SetStatus(error);
                    return false;
                }

                error = null;
                ApplyChange(() => write(value), $"Parameter {parameter.Name} {label}");
                return true;
            })
            .WithErrorMessage(() => error), label);
    }

    private InspectorProperty<T> TrialProperty<T>(string name, Func<T> declared, Func<ParticleParameterValue, T> read, Func<T, ParticleParameterValue> write)
        => new InspectorProperty<T>(
                () => _trialValues.TryGetValue(name, out ParticleParameterValue value) && value.Type == _particleAsset.FindParameter(name)?.Type
                    ? read(value)
                    : declared(),
                value =>
                {
                    if (EqualityComparer<T>.Default.Equals(value, declared()))
                    {
                        _trialValues.Remove(name);
                    }
                    else
                    {
                        _trialValues[name] = write(value);
                    }

                    _particlePreview?.SetParameterValues(_trialValues);
                    return true;
                })
            .WithDefaultValue(declared());

    /// <summary>The rows that bind one setting of a module; none when the effect has no parameter the setting can read.</summary>
    private void AddBindingRows(InspectorNodeBuilder group, int emitterIndex, int moduleIndex, EmitterModule module, EmitterModuleSetting setting)
    {
        if (!setting.IsBindable)
        {
            return;
        }

        bool bound = module.Bindings.TryGetValue(setting.Key, out ParticleParameterBinding binding);
        var choices = new List<string> { NoParameter };
        choices.AddRange(_particleAsset.Parameters.Where(parameter => setting.Accepts(parameter.Type, ParticleBindingMode.Multiply))
            .Select(static parameter => parameter.Name));
        if (choices.Count == 1 && !bound)
        {
            return;
        }

        var combo = new MGComboBox<string>(_window) { HorizontalAlignment = HorizontalAlignment.Stretch };
        combo.DropdownItemTemplate = choice =>
        {
            var button = combo.CreateDefaultDropdownButton();
            button.SetContent(new MGTextBlock(_window, choice, null, null, false));
            return button;
        };
        combo.SelectedItemTemplate = choice => new MGTextBlock(_window, choice, null, null, false);
        combo.SetItemsSource(choices);
        combo.SelectedItem = bound ? binding.Parameter : NoParameter;
        combo.SelectedItemChanged += (_, args) =>
        {
            bool linked = module.Bindings.TryGetValue(setting.Key, out ParticleParameterBinding present);
            string current = linked ? present.Parameter : NoParameter;
            if (args.NewValue == current)
            {
                return;
            }

            ParticleBindingMode mode = linked ? present.Mode : ParticleBindingMode.Multiply;
            if (SetBinding(emitterIndex, moduleIndex, setting.Key, args.NewValue == NoParameter ? null : args.NewValue, mode) != null)
            {
                combo.SelectedItem = current;
            }
        };
        group.CustomRow(setting.Key + "_parameter", combo, "Multiply by parameter", spansRow: false);

        ParticleParameter used = bound ? _particleAsset.FindParameter(binding.Parameter) : null;
        if (used != null && setting.Accepts(used.Type, ParticleBindingMode.Replace))
        {
            group.Property(setting.Key + "_mode", new InspectorProperty<ParticleBindingMode>(
                    () => module.Bindings.TryGetValue(setting.Key, out ParticleParameterBinding present) ? present.Mode : ParticleBindingMode.Multiply,
                    value => SetBinding(emitterIndex, moduleIndex, setting.Key, binding.Parameter, value) == null)
                .WithDefaultValue(ParticleBindingMode.Multiply), "Binding Mode", "Replace: the setting takes the value of the parameter.");
        }
    }

    // ----- The actions: each is one entry of the history. Each gives why it was refused, or null. -----

    internal string AddParameter(out string name, ParticleParameterType type = ParticleParameterType.Number, string requested = null)
    {
        name = requested;
        if (_particleAsset == null)
        {
            return Refused("No particle asset loaded.");
        }

        if (name == null)
        {
            int number = 1;
            while (_particleAsset.FindParameter($"param{number}") != null)
            {
                number++;
            }

            name = $"param{number}";
        }

        if (GetNameError(name) is { } error)
        {
            return Refused(error);
        }

        var added = new ParticleParameter { Name = name, Type = type };
        string failure = Apply(() => _particleAsset.Parameters.Add(added), "Add Parameter");
        if (failure == null)
        {
            // A trial value kept for the undo of a parameter that had this name is not the one of the new parameter.
            _trialValues.Remove(name);
            _particlePreview?.SetParameterValues(_trialValues);
        }

        return failure;
    }

    internal string RenameParameter(string name, string newName)
    {
        ParticleParameter parameter = _particleAsset?.FindParameter(name);
        if (parameter == null)
        {
            return Refused($"The effect has no parameter '{name}'.");
        }

        if (name == newName)
        {
            return null;
        }

        if (GetNameError(newName) is { } error)
        {
            return Refused(error);
        }

        string failure = Apply(() =>
        {
            parameter.Name = newName;
            foreach (EmitterModule module in AllModules())
            {
                foreach (string key in module.Bindings.Keys.ToList())
                {
                    if (module.Bindings[key].Parameter == name)
                    {
                        module.Bindings[key] = module.Bindings[key] with { Parameter = newName };
                    }
                }
            }
        }, "Rename Parameter");
        if (failure == null)
        {
            // The old name keeps its value, which an undo of the rename finds again.
            if (_trialValues.TryGetValue(name, out ParticleParameterValue trial))
            {
                _trialValues[newName] = trial;
            }
            else
            {
                _trialValues.Remove(newName);
            }

            _particlePreview?.SetParameterValues(_trialValues);
        }

        return failure;
    }

    internal string SetParameterType(string name, ParticleParameterType type)
    {
        ParticleParameter parameter = _particleAsset?.FindParameter(name);
        if (parameter == null)
        {
            return Refused($"The effect has no parameter '{name}'.");
        }

        if (parameter.Type == type)
        {
            return null;
        }

        var refusing = new List<string>();
        ForEachBinding(name, (label, module, setting, binding) =>
        {
            if (!setting.Accepts(type, binding.Mode))
            {
                refusing.Add(label);
            }
        });
        if (refusing.Count > 0)
        {
            return Refused($"'{name}' cannot become a {type.ToString().ToLowerInvariant()}: {string.Join(", ", refusing)} could not read it. Unbind them first.");
        }

        return Apply(() =>
        {
            parameter.Type = type;
            parameter.Minimum = null;
            parameter.Maximum = null;
        }, "Parameter Type");
    }

    internal string RemoveParameter(string name)
    {
        ParticleParameter parameter = _particleAsset?.FindParameter(name);
        if (parameter == null)
        {
            return Refused($"The effect has no parameter '{name}'.");
        }

        List<string> users = GetParameterUsers(name);
        if (users.Count > 0)
        {
            return Refused($"'{name}' is read by {string.Join(", ", users)}: unbind them before removing it.");
        }

        return Apply(() => _particleAsset.Parameters.Remove(parameter), "Remove Parameter");
    }

    /// <summary>Binds a setting of a module to a parameter, or unbinds it with a null name.</summary>
    internal string SetBinding(int emitterIndex, int moduleIndex, string key, string parameterName, ParticleBindingMode mode)
    {
        if (!TryGetModule(emitterIndex, moduleIndex, out _, out EmitterModule module))
        {
            return Refused($"Emitter {emitterIndex} has no module {moduleIndex}.");
        }

        EmitterModuleSetting setting = module.Type.Settings.FirstOrDefault(candidate => candidate.Key == key);
        if (setting == null || !setting.IsBindable)
        {
            return Refused($"'{key}' of a {module.Type.Key} module cannot be bound to a parameter.");
        }

        string label = $"{module.Type.Label} {DescribeSetting(module, setting).Label} Parameter";
        if (parameterName == null)
        {
            return Apply(() => module.Bindings.Remove(key), label);
        }

        if (_particleAsset.FindParameter(parameterName) is not { } parameter)
        {
            return Refused($"The effect has no parameter '{parameterName}'.");
        }

        if (!setting.Accepts(parameter.Type, mode))
        {
            return Refused($"{module.Type.Label} {setting.Label} cannot {mode.ToString().ToLowerInvariant()} by a {parameter.Type.ToString().ToLowerInvariant()}.");
        }

        return Apply(() => module.Bindings[key] = new ParticleParameterBinding(parameterName, mode), label);
    }

    // The settings that read a parameter, as "2. Smoke / Rate / Rate".
    internal List<string> GetParameterUsers(string name)
    {
        var users = new List<string>();
        ForEachBinding(name, (label, _, _, _) => users.Add(label));
        return users;
    }

    // What removing a module takes from the parameters, for the status line, or null.
    private string GetParameterWarning(EmitterModule removed)
    {
        string[] names = removed.Bindings.Values.Select(static binding => binding.Parameter).Distinct().ToArray();
        if (names.Length == 0)
        {
            return null;
        }

        string[] unread = names.Where(name => !AllModules().Any(module => module != removed && module.Bindings.Values.Any(binding => binding.Parameter == name))).ToArray();
        string warning = $"its link to parameter {string.Join(", ", names.Select(static name => $"'{name}'"))} goes with it";
        return unread.Length == 0 ? warning : $"{warning}; {string.Join(", ", unread.Select(static name => $"'{name}'"))} is then read by no setting";
    }

    private IEnumerable<EmitterModule> AllModules() => _particleAsset.Emitters.SelectMany(static emitter => emitter.Modules);

    private void ForEachBinding(string name, Action<string, EmitterModule, EmitterModuleSetting, ParticleParameterBinding> visit)
    {
        for (int emitterIndex = 0; emitterIndex < _particleAsset.Emitters.Count; emitterIndex++)
        {
            ParticleEmitterDefinition emitter = _particleAsset.Emitters[emitterIndex];
            foreach (EmitterModule module in emitter.Modules)
            {
                foreach (EmitterModuleSetting setting in module.Type.Settings)
                {
                    if (module.Bindings.TryGetValue(setting.Key, out ParticleParameterBinding binding) && binding.Parameter == name)
                    {
                        visit($"{EmitterTitle(emitter, emitterIndex)} / {module.Type.Label} / {setting.Label}", module, setting, binding);
                    }
                }
            }
        }
    }

    private string GetNameError(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length > MaxNameLength || !name.All(static c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
        {
            return $"'{name}' is not a parameter name: use ASCII letters, digits, '-' and '_'.";
        }

        return _particleAsset.FindParameter(name) != null ? $"The effect already has a parameter '{name}'." : null;
    }

    private string Refused(string message)
    {
        SetStatus(message);
        return message;
    }

    private string Apply(Action change, string label)
    {
        _lastChangeFailure = null;
        ApplyChange(change, label, refreshInspector: true);
        return _lastChangeFailure;
    }

    // ----- The same actions named by an address, for particle.set_property. -----

    private string SetParameterValue(string address, int index, string key, string rawValue)
    {
        if (index >= _particleAsset.Parameters.Count)
        {
            return $"'{address}': the effect has no parameter {index}.";
        }

        ParticleParameter parameter = _particleAsset.Parameters[index];
        string text = rawValue.Trim();
        switch (key)
        {
            case "name":
                return RenameParameter(parameter.Name, text);
            case "type":
                return Enum.TryParse(text, ignoreCase: true, out ParticleParameterType type) && Enum.IsDefined(type) && !char.IsAsciiDigit(text[0])
                    ? SetParameterType(parameter.Name, type)
                    : $"'{address}' expects number, vector or color.";
        }

        JToken token;
        try
        {
            token = ReadValueText(text);
        }
        catch (JsonReaderException)
        {
            return $"'{address}': '{rawValue}' is not a value as a particle file writes it.";
        }

        bool number = parameter.Type == ParticleParameterType.Number;
        if (key is "min" or "max")
        {
            if (!number)
            {
                return $"'{address}': only a number has limits.";
            }

            float? limit = null;
            if (token.Type != JTokenType.Null)
            {
                if (!TryReadNumber(token, out float read))
                {
                    return $"'{address}' expects a finite number or null.";
                }

                limit = read;
            }

            if ((key == "min" ? limit : parameter.Minimum) > (key == "max" ? limit : parameter.Maximum))
            {
                return $"'{address}': min must not be above max.";
            }

            return Apply(() =>
            {
                if (key == "min")
                {
                    parameter.Minimum = limit;
                }
                else
                {
                    parameter.Maximum = limit;
                }
            }, $"Parameter {parameter.Name} {(key == "min" ? "Minimum" : "Maximum")}");
        }

        if (key != "default")
        {
            return $"'{address}' is not a key of a parameter: name, type, default, min or max.";
        }

        string history = $"Parameter {parameter.Name} Default";
        try
        {
            if (number)
            {
                return TryReadNumber(token, out float value)
                    ? Apply(() => parameter.DefaultNumber = value, history)
                    : $"'{address}' expects a finite number.";
            }

            if (token is not JObject node)
            {
                return $"'{address}' expects an object.";
            }

            if (parameter.Type == ParticleParameterType.Vector)
            {
                Vector3 vector = node.GetVector3();
                return float.IsFinite(vector.X) && float.IsFinite(vector.Y) && float.IsFinite(vector.Z)
                    ? Apply(() => parameter.DefaultVector = vector, history)
                    : $"'{address}' expects finite numbers.";
            }

            Color color = node.GetColor();
            return Apply(() => parameter.DefaultColor = color, history);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return $"'{address}': {exception.Message}";
        }
    }

    private static bool TryReadNumber(JToken token, out float value)
    {
        value = token.Type is JTokenType.Integer or JTokenType.Float ? token.GetSingle() : float.NaN;
        return float.IsFinite(value);
    }

    // {"parameter":"density","mode":"multiply"}, or null to unbind; mode is multiply when left out.
    private string SetBindingValue(string address, int emitterIndex, int moduleIndex, string key, string rawValue)
    {
        JToken token;
        try
        {
            token = ReadValueText(rawValue.Trim());
        }
        catch (JsonReaderException)
        {
            return $"'{address}': '{rawValue}' is not an object or null.";
        }

        if (token.Type == JTokenType.Null)
        {
            return SetBinding(emitterIndex, moduleIndex, key, null, ParticleBindingMode.Multiply);
        }

        if (token is not JObject node || node["parameter"] is not { Type: JTokenType.String } name)
        {
            return $"'{address}' expects {{\"parameter\": \"name\", \"mode\": \"multiply\"}} or null.";
        }

        var mode = ParticleBindingMode.Multiply;
        if (node["mode"] is { } modeToken)
        {
            switch (modeToken.Type == JTokenType.String ? modeToken.GetString() : null)
            {
                case "multiply":
                    break;
                case "replace":
                    mode = ParticleBindingMode.Replace;
                    break;
                default:
                    return $"'{address}': mode is multiply or replace.";
            }
        }

        return SetBinding(emitterIndex, moduleIndex, key, name.GetString(), mode);
    }

    public bool TryAddParameterByName(string name, string type, out string error)
    {
        if (!Enum.TryParse(type, ignoreCase: true, out ParticleParameterType parsed) || !Enum.IsDefined(parsed) || type.Any(char.IsAsciiDigit))
        {
            error = $"'{type}' is not a parameter type: number, vector or color.";
            return false;
        }

        error = AddParameter(out _, parsed, name);
        return error == null;
    }

    public bool TryRemoveParameterByName(string name, out string error)
    {
        error = RemoveParameter(name);
        return error == null;
    }
}
