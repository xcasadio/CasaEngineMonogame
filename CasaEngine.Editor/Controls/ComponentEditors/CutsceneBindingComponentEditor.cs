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
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of a <see cref="CutsceneBindingComponent"/> (ADR-0313): the cutscene, picked among the cutscenes of the
/// catalog; one row per role the cutscene declares, with the entities of the world; one row per play parameter its actions
/// read. Each change is one history entry. Entries the cutscene no longer declares are listed and kept, as in the file. The cutscene and
/// the roles are properties shown by <see cref="CutsceneChoiceValueEditor"/> (ADR-0318, D8): "(none)", the choices, and a stored value
/// that is none of them marked "(missing)" and kept. The companions (ADR-0383) are listed last: one group per companion, its
/// cutscene, its start, and buttons to move it up, down or remove it, then "Add companion"; each gesture is one history entry.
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

        AddSlotCategories(builder, category);
        AddCompanionsCategory(builder);
    }

    /// <summary>The roles and play parameters the bound cutscene declares, or why they cannot be listed.</summary>
    private void AddSlotCategories(InspectorBuilder builder, InspectorNodeBuilder category)
    {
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

    /// <summary>
    /// The companion cutscenes the preview plays with the bound one (ADR-0383, P11). The buttons need a window; without one (the
    /// tests) only the properties are listed, and the gestures are driven by the internal methods.
    /// </summary>
    private void AddCompanionsCategory(InspectorBuilder builder)
    {
        var category = builder.Category("Companions");
        List<(string Label, Guid Id)> cutscenes = GetCatalogCutscenes();
        for (int index = 0; index < Binding.Companions.Count; index++)
        {
            int entry = index;
            var group = category.Group($"companion{entry}", $"Companion {entry + 1}");
            group.Property("cutscene", CreateCompanionCutsceneProperty(entry, cutscenes), "Cutscene");
            group.Property("start", CreateCompanionStartProperty(entry), "Start seconds");
            if (Window != null)
            {
                var buttons = new MGStackPanel(Window, Orientation.Horizontal) { Spacing = 4 };
                buttons.TryAddChild(CreateButton("Up", () => MoveCompanionEntry(entry, entry - 1)));
                buttons.TryAddChild(CreateButton("Down", () => MoveCompanionEntry(entry, entry + 1)));
                buttons.TryAddChild(CreateButton("Remove", () => RemoveCompanionEntry(entry)));
                group.CustomRow("buttons", buttons, spansRow: true);
            }
        }

        if (Window == null)
        {
            return;
        }

        if (FindCompanionCandidate() == Guid.Empty)
        {
            category.CustomRow("Message", CreateMessage("No other cutscene of the catalog can be added as a companion."), spansRow: true);
            return;
        }

        category.CustomRow("add", CreateButton("Add companion", () => AddCompanionEntry()), spansRow: true);
    }

    /// <summary>
    /// Adds the first cutscene of the catalog, by name, that is neither the bound cutscene nor a companion, with a start of 0: one
    /// history entry. False when no cutscene is left or the history is suspended.
    /// </summary>
    internal bool AddCompanionEntry()
    {
        string description = BuildComponentCommandDescription("add companion");
        Guid candidate = FindCompanionCandidate();
        if (candidate == Guid.Empty || EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        var next = Binding.Companions.ToList();
        next.Add(new CutscenePreviewCompanion(candidate, 0f));
        ApplyCompanions(description, next);
        return true;
    }

    /// <summary>Removes the companion at <paramref name="index"/>: one history entry. False for no such companion or a suspended history.</summary>
    internal bool RemoveCompanionEntry(int index)
    {
        string description = BuildComponentCommandDescription($"remove companion {index + 1}");
        if (index < 0 || index >= Binding.Companions.Count || EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        var next = Binding.Companions.ToList();
        next.RemoveAt(index);
        ApplyCompanions(description, next);
        return true;
    }

    /// <summary>
    /// Moves the companion at <paramref name="fromIndex"/> to <paramref name="toIndex"/>: one history entry. False when an index is
    /// not the one of a companion, they are equal, or the history is suspended.
    /// </summary>
    internal bool MoveCompanionEntry(int fromIndex, int toIndex)
    {
        string description = BuildComponentCommandDescription($"move companion {fromIndex + 1}");
        int count = Binding.Companions.Count;
        if (fromIndex < 0 || fromIndex >= count || toIndex < 0 || toIndex >= count || fromIndex == toIndex
            || EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        var next = Binding.Companions.ToList();
        CutscenePreviewCompanion moved = next[fromIndex];
        next.RemoveAt(fromIndex);
        next.Insert(toIndex, moved);
        ApplyCompanions(description, next);
        return true;
    }

    /// <summary>
    /// The cutscene of the companion at <paramref name="index"/>, among the cutscenes of the catalog. The bound cutscene and the
    /// cutscene of another companion are refused; an id the catalog lacks is shown marked missing and kept.
    /// </summary>
    internal IInspectorProperty<CutsceneChoice> CreateCompanionCutsceneProperty(int index)
        => CreateCompanionCutsceneProperty(index, GetCatalogCutscenes());

    private IInspectorProperty<CutsceneChoice> CreateCompanionCutsceneProperty(int index, List<(string Label, Guid Id)> cutscenes)
    {
        var choices = new List<CutsceneChoice>(cutscenes.Count);
        var ids = new List<Guid>(cutscenes.Count);
        foreach ((string label, Guid id) in cutscenes)
        {
            choices.Add(new CutsceneChoice(label, id.ToString()));
            ids.Add(id);
        }

        string description = BuildComponentCommandDescription($"companion {index + 1} cutscene");
        return new BindingChoiceProperty<Guid>(
            choices,
            ids,
            () => index < Binding.Companions.Count ? Binding.Companions[index].CutsceneAssetId : Guid.Empty,
            id => new CutsceneChoice(FormatAssetReference(id) + MissingSuffix, id.ToString()),
            id =>
            {
                if (index >= Binding.Companions.Count || !CanBeCompanion(id, index) || EditorHistoryService.Current.RefuseWhileSuspended(description))
                {
                    return false;
                }

                var next = Binding.Companions.ToList();
                next[index] = next[index] with { CutsceneAssetId = id };
                ApplyCompanions(description, next);
                return true;
            });
    }

    /// <summary>The start of the companion at <paramref name="index"/>, in seconds of the clock of the bound cutscene; a finite number.</summary>
    internal InspectorProperty<float> CreateCompanionStartProperty(int index)
    {
        string description = BuildComponentCommandDescription($"companion {index + 1} start");
        return new InspectorProperty<float>(
            () => index < Binding.Companions.Count ? Binding.Companions[index].StartSeconds : 0f,
            value =>
            {
                if (index >= Binding.Companions.Count || !float.IsFinite(value) || EditorHistoryService.Current.RefuseWhileSuspended(description))
                {
                    return false;
                }

                var next = Binding.Companions.ToList();
                next[index] = next[index] with { StartSeconds = value };
                ApplyCompanions(description, next);
                return true;
            });
    }

    private void ApplyCompanions(string description, List<CutscenePreviewCompanion> next)
    {
        ApplyValueChange(description, () => new CompanionList(Binding.Companions), ReplaceCompanions, new CompanionList(next), RefreshRequested);
    }

    private void ReplaceCompanions(CompanionList companions)
    {
        while (Binding.Companions.Count > 0)
        {
            Binding.RemoveCompanionAt(Binding.Companions.Count - 1);
        }

        foreach (CutscenePreviewCompanion companion in companions.Items)
        {
            Binding.AddCompanion(companion.CutsceneAssetId, companion.StartSeconds);
        }
    }

    private bool CanBeCompanion(Guid id, int ignoredIndex)
    {
        if (id == Guid.Empty || id == Binding.CutsceneAssetId)
        {
            return false;
        }

        for (int index = 0; index < Binding.Companions.Count; index++)
        {
            if (index != ignoredIndex && Binding.Companions[index].CutsceneAssetId == id)
            {
                return false;
            }
        }

        return true;
    }

    private Guid FindCompanionCandidate()
    {
        foreach ((_, Guid id) in GetCatalogCutscenes())
        {
            if (CanBeCompanion(id, -1))
            {
                return id;
            }
        }

        return Guid.Empty;
    }

    private static List<(string Label, Guid Id)> GetCatalogCutscenes()
        => AssetCatalog.AssetInfos
            .Where(info => string.Equals(info.AssetType, CutsceneAssetType, StringComparison.OrdinalIgnoreCase))
            .OrderBy(info => info.Name, StringComparer.Ordinal)
            .Select(info => (info.Name, info.Id))
            .ToList();

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(Window, _ => onClick());
        button.SetContent(new MGTextBlock(Window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    /// <summary>A copy of the companions, compared by value, so that a gesture that changes nothing adds no history entry.</summary>
    private sealed class CompanionList : IEquatable<CompanionList>
    {
        public CompanionList(IReadOnlyList<CutscenePreviewCompanion> items)
        {
            Items = items.ToArray();
        }

        public CutscenePreviewCompanion[] Items { get; }

        public bool Equals(CompanionList other) => other != null && Items.AsSpan().SequenceEqual(other.Items);

        public override bool Equals(object obj) => Equals(obj as CompanionList);

        public override int GetHashCode() => Items.Length;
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
    internal sealed class BindingChoiceProperty<TKey> : IInspectorProperty<CutsceneChoice>, ICutsceneChoiceSource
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
