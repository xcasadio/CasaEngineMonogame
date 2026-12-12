using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Cutscenes;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// The bindings of one cutscene in a demo world (ADR-0310): the cutscene, the entity that plays each of its roles and the
/// value of each play parameter. The editor previews the cutscene with them; the game never reads them to play anything,
/// and the cutscene asset keeps no trace of them. A world may hold one component per bound cutscene.
/// <para/>
/// JSON: <c>cutscene_asset_id</c>; <c>roles</c>, an object from role name to entity name; <c>parameters</c>, an object
/// from parameter name to number. A role or parameter whose name is not valid (<see cref="CutsceneRoles.IsValidName"/>),
/// an empty entity name or a value that is not a finite number is reported at load with its context and left out. Names
/// are written in ordinal order.
/// </summary>
[DisplayName("Cutscene Binding")]
public class CutsceneBindingComponent : EntityComponent
{
    public const string CutsceneAssetIdKey = "cutscene_asset_id";
    public const string RolesKey = "roles";
    public const string ParametersKey = "parameters";

    private readonly SortedDictionary<string, string> _roles = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, float> _parameters = new(StringComparer.Ordinal);

    public CutsceneBindingComponent()
    {
    }

    public CutsceneBindingComponent(CutsceneBindingComponent other) : base(other)
    {
        CutsceneAssetId = other.CutsceneAssetId;
        foreach (var pair in other._roles)
        {
            _roles.Add(pair.Key, pair.Value);
        }

        foreach (var pair in other._parameters)
        {
            _parameters.Add(pair.Key, pair.Value);
        }
    }

    /// <summary>Id of the bound cutscene asset, or <see cref="Guid.Empty"/> for none.</summary>
    public Guid CutsceneAssetId { get; set; }

    /// <summary>Role name to entity name, in ordinal order of the role names.</summary>
    public IReadOnlyDictionary<string, string> Roles => _roles;

    /// <summary>Parameter name to value, in ordinal order of the names.</summary>
    public IReadOnlyDictionary<string, float> Parameters => _parameters;

    /// <summary>Binds <paramref name="roleName"/> to the entity named <paramref name="entityName"/>, replacing any binding.</summary>
    /// <exception cref="ArgumentException">The role name is not valid, or the entity name is empty.</exception>
    public void SetRole(string roleName, string entityName)
    {
        if (!CutsceneRoles.IsValidName(roleName))
        {
            throw new ArgumentException($"'{roleName}' is not a valid role name.", nameof(roleName));
        }

        if (string.IsNullOrEmpty(entityName))
        {
            throw new ArgumentException("The entity name is empty.", nameof(entityName));
        }

        _roles[roleName] = entityName;
    }

    /// <summary>Removes the binding of <paramref name="roleName"/>; false when there was none.</summary>
    public bool RemoveRole(string roleName) => _roles.Remove(roleName);

    /// <summary>Sets the value of the play parameter <paramref name="parameterName"/>, replacing any value.</summary>
    /// <exception cref="ArgumentException">The name is not valid, or the value is not finite.</exception>
    public void SetParameter(string parameterName, float value)
    {
        if (!CutscenePlayParameters.IsValidName(parameterName))
        {
            throw new ArgumentException($"'{parameterName}' is not a valid parameter name.", nameof(parameterName));
        }

        if (!float.IsFinite(value))
        {
            throw new ArgumentException($"The value of '{parameterName}' is not finite.", nameof(value));
        }

        _parameters[parameterName] = value;
    }

    /// <summary>Removes the value of <paramref name="parameterName"/>; false when there was none.</summary>
    public bool RemoveParameter(string parameterName) => _parameters.Remove(parameterName);

    public override CutsceneBindingComponent Clone()
    {
        return new CutsceneBindingComponent(this);
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        CutsceneAssetId = element.ContainsKey(CutsceneAssetIdKey) ? element[CutsceneAssetIdKey].GetGuid() : Guid.Empty;

        _roles.Clear();
        if (element[RolesKey] is JObject roles)
        {
            foreach (var property in roles.Properties())
            {
                string entityName = property.Value.Type == JTokenType.String ? property.Value.Value<string>() : null;
                if (!CutsceneRoles.IsValidName(property.Name) || string.IsNullOrEmpty(entityName))
                {
                    Logs.WriteWarning(
                        $"Cutscene Binding '{Name}': the role '{property.Name}' bound to '{property.Value}' is not valid and is left out.");
                    continue;
                }

                _roles[property.Name] = entityName;
            }
        }

        _parameters.Clear();
        if (element[ParametersKey] is JObject parameters)
        {
            foreach (var property in parameters.Properties())
            {
                bool isNumber = property.Value.Type is JTokenType.Float or JTokenType.Integer;
                float value = isNumber ? property.Value.Value<float>() : float.NaN;
                if (!CutscenePlayParameters.IsValidName(property.Name) || !float.IsFinite(value))
                {
                    Logs.WriteWarning(
                        $"Cutscene Binding '{Name}': the parameter '{property.Name}' with the value '{property.Value}' is not valid and is left out.");
                    continue;
                }

                _parameters[property.Name] = value;
            }
        }
    }
}
