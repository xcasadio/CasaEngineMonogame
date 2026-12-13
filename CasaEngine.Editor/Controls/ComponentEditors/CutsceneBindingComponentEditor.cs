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
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of a <see cref="CutsceneBindingComponent"/> (ADR-0313): the cutscene, picked among the cutscenes of the
/// catalog; one row per role the cutscene declares, with the entities of the world; one row per play parameter its actions
/// read. Each change is one history entry. Entries the cutscene no longer declares are listed and kept, as in the file.
/// </summary>
public sealed class CutsceneBindingComponentEditor : ComponentEditorBase
{
    private const string CutsceneAssetType = "cutscene";
    private const string NoneItem = "<none>";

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
        var items = new List<string> { NoneItem };
        items.AddRange(cutscenes.Select(info => info.Name));

        string selected = cutscenes.FirstOrDefault(info => info.Id == Binding.CutsceneAssetId)?.Name
            ?? (Binding.CutsceneAssetId == Guid.Empty ? NoneItem : FormatAssetReference(Binding.CutsceneAssetId));
        if (!items.Contains(selected, StringComparer.Ordinal))
        {
            items.Add(selected);
        }

        var combo = CreateStringCombo(items, selected, value =>
        {
            Guid id = value == NoneItem
                ? Guid.Empty
                : cutscenes.FirstOrDefault(info => info.Name == value)?.Id ?? Binding.CutsceneAssetId;
            ApplyValueChange(
                BuildComponentCommandDescription("Cutscene"),
                () => Binding.CutsceneAssetId,
                next => Binding.CutsceneAssetId = next,
                id,
                RefreshRequested);
        });
        category.CustomRow("Cutscene", combo, "Cutscene", spansRow: false);
    }

    private void AddRoleRow(InspectorNodeBuilder category, string role, IReadOnlyList<string> entityNames)
    {
        var items = new List<string> { NoneItem };
        items.AddRange(entityNames);
        string selected = Binding.Roles.TryGetValue(role, out string entityName) ? entityName : NoneItem;
        if (!items.Contains(selected, StringComparer.Ordinal))
        {
            // A name the world lacks stays visible: the preview reports it (ADR-0313 P5).
            items.Add(selected);
        }

        var combo = CreateStringCombo(items, selected, value => ApplyValueChange(
            BuildComponentCommandDescription($"role {role}"),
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
            value == NoneItem ? null : value));
        category.CustomRow("role:" + role, combo, role, spansRow: false);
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
}
