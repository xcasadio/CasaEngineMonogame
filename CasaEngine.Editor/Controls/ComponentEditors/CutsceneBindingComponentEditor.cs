using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Editor.Inspector;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of a <see cref="CutsceneBindingComponent"/> (ADR-0313): the cutscene, picked among the cutscenes of the
/// catalog; one row per role the cutscene declares, with the entities of the world; one row per play parameter its actions
/// read. Each change is one history entry. Entries the cutscene no longer declares are listed and kept, as in the file. The cutscene and
/// the roles are properties shown by <see cref="CutsceneChoiceValueEditor"/> (ADR-0316, D8): "(none)", the choices, and a stored value
/// that is none of them marked "(missing)" and kept.
/// </summary>
public sealed class CutsceneBindingComponentEditor : ComponentEditorBase
{
    private const string CutsceneAssetType = "cutscene";
    private const string NoneLabel = "(none)";
    private const string MissingSuffix = " (missing)";

    private CutsceneBindingComponent Binding => (CutsceneBindingComponent)Component;

    public CutsceneBindingComponentEditor(MGWindow window, CutsceneBindingComponent component, Action refreshRequested = null)
        : base(window, component, refreshRequested)
    {
    }

    protected override void BuildInspector(InspectorBuilder builder)
    {
        var category = builder.Category("Cutscene Binding");
        AddCutsceneRow(category);

        if (Binding.CutsceneAssetId == Guid.Empty)
        {
            category.CustomRow("Message", CreateMessage("Pick the cutscene this entity binds roles and parameters for."), spansRow: true);
            return;
        }

        var assetInfo = AssetCatalog.Get(Binding.CutsceneAssetId);
        CutsceneAsset asset = null;
        string error = "The cutscene is not in the asset catalog.";
        if (assetInfo != null)
        {
            asset = CutsceneBindingSlots.TryRead(Path.Combine(EngineEnvironment.ProjectPath, assetInfo.FileName), out error);
        }

        if (asset == null)
        {
            category.CustomRow("Message", CreateMessage($"The roles and parameters cannot be listed: {error}"), spansRow: true);
            return;
        }

        IReadOnlyList<string> roles = CutsceneBindingSlots.GetRoles(asset);
        IReadOnlyList<string> parameters = CutsceneBindingSlots.GetParameters(asset);
        IReadOnlyList<string> entityNames = Component.Owner?.World == null
            ? Array.Empty<string>()
            : CutsceneBindingSlots.GetEntityNames(Component.Owner.World.Entities);

        if (roles.Count > 0)
        {
            var rolesCategory = builder.Category("Roles");
            foreach (string role in roles)
            {
                AddRoleRow(rolesCategory, role, entityNames);
            }
        }

        if (parameters.Count > 0)
        {
            var parametersCategory = builder.Category("Play parameters");
            foreach (string parameter in parameters)
            {
                AddParameterRow(parametersCategory, parameter);
            }
        }

        if (roles.Count == 0 && parameters.Count == 0)
        {
            category.CustomRow("Message", CreateMessage("The cutscene declares no role and its actions read no play parameter."), spansRow: true);
        }

        var leftovers = Binding.Roles.Keys.Where(role => !roles.Contains(role, StringComparer.Ordinal))
            .Select(role => $"role '{role}'")
            .Concat(Binding.Parameters.Keys.Where(name => !parameters.Contains(name, StringComparer.Ordinal))
                .Select(name => $"parameter '{name}'"))
            .ToList();
        if (leftovers.Count > 0)
        {
            category.CustomRow(
                "Leftovers",
                CreateMessage($"Kept in the file, not used by the cutscene: {string.Join(", ", leftovers)}."),
                spansRow: true);
        }
    }

    private void AddCutsceneRow(InspectorNodeBuilder category)
    {
        var cutscenes = AssetCatalog.AssetInfos
            .Where(info => string.Equals(info.AssetType, CutsceneAssetType, StringComparison.OrdinalIgnoreCase))
            .OrderBy(info => info.Name, StringComparer.Ordinal)
            .ToList();
        var choices = new List<CutsceneChoice> { new(NoneLabel, string.Empty) };
        var ids = new List<Guid> { Guid.Empty };
        foreach (var info in cutscenes)
        {
            choices.Add(new CutsceneChoice(info.Name, info.Id.ToString()));
            ids.Add(info.Id);
        }

        string description = BuildComponentCommandDescription("Cutscene");
        category.Property(
            "Cutscene",
            new BindingChoiceProperty<Guid>(
                choices,
                ids,
                () => Binding.CutsceneAssetId,
                id => new CutsceneChoice(FormatAssetReference(id) + MissingSuffix, id.ToString()),
                id =>
                {
                    if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                    {
                        return false;
                    }

                    ApplyValueChange(description, () => Binding.CutsceneAssetId, next => Binding.CutsceneAssetId = next, id, RefreshRequested);
                    return true;
                }),
            "Cutscene");
    }

    private void AddRoleRow(InspectorNodeBuilder category, string role, IReadOnlyList<string> entityNames)
    {
        var choices = new List<CutsceneChoice>(entityNames.Count + 1) { new(NoneLabel, string.Empty) };
        var names = new List<string>(entityNames.Count + 1) { null };
        foreach (string entityName in entityNames)
        {
            choices.Add(new CutsceneChoice(entityName, entityName));
            names.Add(entityName);
        }

        // A name the world lacks stays visible, marked: the preview reports it (ADR-0313 P5).
        string description = BuildComponentCommandDescription($"role {role}");
        category.Property(
            "role:" + role,
            new BindingChoiceProperty<string>(
                choices,
                names,
                () => Binding.Roles.TryGetValue(role, out string current) ? current : null,
                name => new CutsceneChoice(name + MissingSuffix, name),
                name =>
                {
                    if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                    {
                        return false;
                    }

                    ApplyValueChange(
                        description,
                        () => Binding.Roles.TryGetValue(role, out string current) ? current : null,
                        next =>
                        {
                            if (next == null)
                            {
                                Binding.RemoveRole(role);
                            }
                            else
                            {
                                Binding.SetRole(role, next);
                            }
                        },
                        name);
                    return true;
                }),
            role);
    }

    private void AddParameterRow(InspectorNodeBuilder category, string parameter)
    {
        category.Property("parameter:" + parameter, CreateParameterProperty(parameter), parameter);
    }

    /// <summary>
    /// The number of a play parameter, written through the history. The history compares a nullable value: a parameter the
    /// binding does not give yet is null, not 0, so typing 0 binds it, and undoing its first value removes it again.
    /// </summary>
    internal InspectorProperty<float> CreateParameterProperty(string parameter)
    {
        string description = BuildComponentCommandDescription($"parameter {parameter}");
        return new InspectorProperty<float>(
            () => Binding.Parameters.TryGetValue(parameter, out float value) ? value : 0f,
            value =>
            {
                if (EditorHistoryService.Current.RefuseWhileSuspended(description) || !float.IsFinite(value))
                {
                    return false;
                }

                ApplyValueChange<float?>(description, () => GetParameter(parameter), next => SetParameter(parameter, next), value);
                return true;
            });
    }

    private float? GetParameter(string parameter)
        => Binding.Parameters.TryGetValue(parameter, out float value) ? value : null;

    private void SetParameter(string parameter, float? value)
    {
        if (value.HasValue)
        {
            Binding.SetParameter(parameter, value.Value);
        }
        else
        {
            Binding.RemoveParameter(parameter);
        }
    }

    /// <summary>
    /// A choice of the binding (the cutscene, the entity of a role) for <see cref="CutsceneChoiceValueEditor"/>: one key per choice, "(none)"
    /// first. A stored key that no choice has is shown marked missing and kept; picking it again writes nothing. Reading the value
    /// allocates only when the stored key changes, since the component inspector reads its values every frame.
    /// </summary>
    private sealed class BindingChoiceProperty<TKey> : IInspectorProperty<CutsceneChoice>, ICutsceneChoiceSource
    {
        private readonly List<CutsceneChoice> _choices;
        private readonly List<TKey> _keys;
        private readonly Func<TKey> _read;
        private readonly Func<TKey, CutsceneChoice> _describeMissing;
        private readonly Func<TKey, bool> _write;
        private bool _hasMissing;
        private TKey _missingKey;
        private CutsceneChoice _missingChoice;

        public BindingChoiceProperty(List<CutsceneChoice> choices, List<TKey> keys, Func<TKey> read, Func<TKey, CutsceneChoice> describeMissing, Func<TKey, bool> write)
        {
            _choices = choices;
            _keys = keys;
            _read = read;
            _describeMissing = describeMissing;
            _write = write;
        }

        public IReadOnlyList<CutsceneChoice> Choices => _choices;

        public Type ValueType => typeof(CutsceneChoice);

        public string EditorKey => CutsceneChoiceValueEditor.EditorKey;

        public bool IsReadOnly => false;

        public bool IsEnabled => true;

        public bool HasMixedValues => false;

        public bool CanResetToDefault => false;

        public InspectorPropertyMetadata Metadata => InspectorPropertyMetadata.None;

        public void ResetToDefault()
        {
        }

        public object GetBoxedValue() => GetValue();

        public CutsceneChoice GetValue()
        {
            TKey key = _read();
            int index = IndexOf(key);
            if (index >= 0)
            {
                return _choices[index];
            }

            if (!_hasMissing || !EqualityComparer<TKey>.Default.Equals(_missingKey, key))
            {
                _missingKey = key;
                _missingChoice = _describeMissing(key);
                _hasMissing = true;
            }

            return _missingChoice;
        }

        public bool TrySetValue(CutsceneChoice value)
        {
            int index = _choices.IndexOf(value);
            // The missing entry is the value already stored: nothing to write.
            return index < 0 || _write(_keys[index]);
        }

        private int IndexOf(TKey key)
        {
            for (int index = 0; index < _keys.Count; index++)
            {
                if (EqualityComparer<TKey>.Default.Equals(_keys[index], key))
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
