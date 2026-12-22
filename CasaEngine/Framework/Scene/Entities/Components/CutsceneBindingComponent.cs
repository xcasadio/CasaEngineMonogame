using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Cutscenes;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// The bindings of one cutscene in a demo world (ADR-0313): the cutscene, the entity that plays each of its roles and the
/// value of each play parameter. The editor previews the cutscene with them; the game never reads them to play anything,
/// and the cutscene asset keeps no trace of them. A world may hold one component per bound cutscene.
/// <para/>
/// JSON: <c>cutscene_asset_id</c>; <c>roles</c>, an object from role name to entity name; <c>parameters</c>, an object
/// from parameter name to number. A role or parameter whose name is not valid (<see cref="CutsceneRoles.IsValidName"/>),
/// an empty entity name or a value that is not a finite number is reported at load with its context and left out. Names
/// are written in ordinal order.
/// <para/>
/// <c>companions</c> (ADR-0356), written only when not empty: an ordered array of
/// <c>{ "cutscene_asset_id": "&lt;guid&gt;", "start_seconds": &lt;number&gt; }</c>, the other cutscenes the preview of the bound
/// cutscene plays with it, each with its own binding; <c>start_seconds</c> is written only when it is not 0. An entry with an
/// empty id, the id of the bound cutscene, an id already listed or a start that is not a finite number is reported at load with
/// its context and left out.
/// </summary>
[DisplayName("Cutscene Binding")]
public class CutsceneBindingComponent : EntityComponent
{
    public const string CutsceneAssetIdKey = "cutscene_asset_id";
    public const string RolesKey = "roles";
    public const string ParametersKey = "parameters";
    public const string CompanionsKey = "companions";
    public const string CompanionStartSecondsKey = "start_seconds";

    private readonly SortedDictionary<string, string> _roles = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, float> _parameters = new(StringComparer.Ordinal);
    private readonly List<CutscenePreviewCompanion> _companions = [];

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

        _companions.AddRange(other._companions);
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

    /// <summary>
    /// The cutscenes the preview plays with the bound one (ADR-0356), in their order: each on its own director, with its own
    /// binding in the same world, from its start on the clock of the bound cutscene. Editor data: the game never reads it.
    /// </summary>
    public IReadOnlyList<CutscenePreviewCompanion> Companions => _companions;

    /// <summary>Adds a companion at the end of <see cref="Companions"/>.</summary>
    /// <exception cref="ArgumentException">
    /// The id is empty, is the bound cutscene or is already listed, or the start is not a finite number.
    /// </exception>
    public void AddCompanion(Guid cutsceneAssetId, float startSeconds = 0f)
    {
        ThrowIfInvalidCompanion(cutsceneAssetId, -1);
        ThrowIfInvalidStart(startSeconds);
        _companions.Add(new CutscenePreviewCompanion(cutsceneAssetId, startSeconds));
    }

    /// <summary>Replaces the cutscene of the companion at <paramref name="index"/>, keeping its start.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No companion has this index.</exception>
    /// <exception cref="ArgumentException">The id is empty, is the bound cutscene or is another companion.</exception>
    public void SetCompanionCutscene(int index, Guid cutsceneAssetId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _companions.Count);
        ThrowIfInvalidCompanion(cutsceneAssetId, index);
        _companions[index] = _companions[index] with { CutsceneAssetId = cutsceneAssetId };
    }

    /// <summary>Sets the start of the companion at <paramref name="index"/>, in seconds of the clock of the bound cutscene.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No companion has this index.</exception>
    /// <exception cref="ArgumentException">The start is not a finite number.</exception>
    public void SetCompanionStart(int index, float startSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _companions.Count);
        ThrowIfInvalidStart(startSeconds);
        _companions[index] = _companions[index] with { StartSeconds = startSeconds };
    }

    /// <summary>Removes the companion at <paramref name="index"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">No companion has this index.</exception>
    public void RemoveCompanionAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _companions.Count);
        _companions.RemoveAt(index);
    }

    /// <summary>Moves the companion at <paramref name="fromIndex"/> to <paramref name="toIndex"/>; the others keep their order.</summary>
    /// <exception cref="ArgumentOutOfRangeException">One of the indices is not the index of a companion.</exception>
    public void MoveCompanion(int fromIndex, int toIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(fromIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(fromIndex, _companions.Count);
        ArgumentOutOfRangeException.ThrowIfNegative(toIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(toIndex, _companions.Count);
        if (fromIndex == toIndex)
        {
            return;
        }

        CutscenePreviewCompanion moved = _companions[fromIndex];
        _companions.RemoveAt(fromIndex);
        _companions.Insert(toIndex, moved);
    }

    /// <summary>Why <paramref name="cutsceneAssetId"/> cannot be a companion, ignoring the entry at <paramref name="ignoredIndex"/>; null when it can.</summary>
    private string GetCompanionProblem(Guid cutsceneAssetId, int ignoredIndex)
    {
        if (cutsceneAssetId == Guid.Empty)
        {
            return "the cutscene id is empty";
        }

        if (cutsceneAssetId == CutsceneAssetId)
        {
            return "it is the bound cutscene itself";
        }

        for (int index = 0; index < _companions.Count; index++)
        {
            if (index != ignoredIndex && _companions[index].CutsceneAssetId == cutsceneAssetId)
            {
                return "it is already a companion";
            }
        }

        return null;
    }

    private void ThrowIfInvalidCompanion(Guid cutsceneAssetId, int ignoredIndex)
    {
        string problem = GetCompanionProblem(cutsceneAssetId, ignoredIndex);
        if (problem != null)
        {
            throw new ArgumentException($"The cutscene '{cutsceneAssetId}' cannot be a companion: {problem}.", nameof(cutsceneAssetId));
        }
    }

    private static void ThrowIfInvalidStart(float startSeconds)
    {
        if (!float.IsFinite(startSeconds))
        {
            throw new ArgumentException("The start of a companion is not a finite number.", nameof(startSeconds));
        }
    }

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

        _companions.Clear();
        if (element[CompanionsKey] is JArray companions)
        {
            for (int index = 0; index < companions.Count; index++)
            {
                LoadCompanion(companions[index], index);
            }
        }
    }

    private void LoadCompanion(JToken token, int index)
    {
        if (token is not JObject entry)
        {
            Logs.WriteWarning($"Cutscene Binding '{Name}': companion {index} is not an object and is left out.");
            return;
        }

        JToken idToken = entry[CutsceneAssetIdKey];
        string problem = TryReadGuid(idToken, out Guid id)
            ? GetCompanionProblem(id, -1)
            : "the cutscene id is missing or is not a GUID";

        float start = 0f;
        JToken startToken = entry[CompanionStartSecondsKey];
        if (problem == null && startToken != null)
        {
            bool isNumber = startToken.Type is JTokenType.Float or JTokenType.Integer;
            start = isNumber ? startToken.Value<float>() : float.NaN;
            if (!float.IsFinite(start))
            {
                problem = $"the start '{startToken}' is not a finite number";
            }
        }

        if (problem != null)
        {
            Logs.WriteWarning($"Cutscene Binding '{Name}': companion {index} ({idToken}) is not valid, {problem}, and is left out.");
            return;
        }

        _companions.Add(new CutscenePreviewCompanion(id, start));
    }

    private static bool TryReadGuid(JToken token, out Guid id)
    {
        id = Guid.Empty;
        if (token == null)
        {
            return false;
        }

        if (token.Type == JTokenType.Guid)
        {
            id = token.Value<Guid>();
            return true;
        }

        return token.Type == JTokenType.String && Guid.TryParse(token.Value<string>(), out id);
    }
}
