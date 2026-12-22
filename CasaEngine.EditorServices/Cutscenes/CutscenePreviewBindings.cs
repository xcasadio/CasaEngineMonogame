using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// What the preview plays a cutscene with in its world (ADR-0313): the roles and parameters of the first
/// <see cref="CutsceneBindingComponent"/> of the world that binds the cutscene, entities first, then their children, in the
/// order of the world.
/// </summary>
/// <param name="IsBound">True when a binding of the cutscene was found.</param>
/// <param name="Roles">Role name to entity of the world; empty when the cutscene is not bound.</param>
/// <param name="Parameters">Parameter name to value; empty when the cutscene is not bound.</param>
/// <param name="BindingEntityName">Name of the entity that holds the binding used, or empty.</param>
/// <param name="BindingCount">How many bindings of the cutscene the world holds.</param>
/// <param name="Error">Why the bound cutscene cannot be played (an entity name the world lacks), or empty.</param>
public sealed record CutscenePreviewBinding(
    bool IsBound,
    IReadOnlyDictionary<string, Entity> Roles,
    IReadOnlyDictionary<string, float> Parameters,
    string BindingEntityName,
    int BindingCount,
    string Error)
{
    /// <summary>
    /// The companions of the binding used (ADR-0356), in their order, each with its own binding in the same world; empty when the
    /// cutscene is not bound or its binding lists none. The companions of a companion's binding are not followed.
    /// </summary>
    public IReadOnlyList<CutscenePreviewCompanionBinding> Companions { get; init; } = [];

    /// <summary>No binding: the cutscene plays without roles or parameters, as before.</summary>
    public static CutscenePreviewBinding None { get; } = new(
        false,
        new Dictionary<string, Entity>(),
        new Dictionary<string, float>(),
        string.Empty,
        0,
        string.Empty);

    /// <summary>
    /// The line the preview shows about the binding: which entity holds it, and that the first is used when the world holds
    /// several. Empty when the cutscene is not bound.
    /// </summary>
    public string Note => !IsBound
        ? string.Empty
        : BindingCount > 1
            ? $"Bindings: '{BindingEntityName}' ({BindingCount} bindings of this cutscene in the world; the first is used)."
            : $"Bindings: '{BindingEntityName}'.";

    /// <summary>
    /// The entity name bound to each role, by role name (ADR-0314): what a role row of the timeline shows. Empty when the
    /// cutscene is not bound; a role whose entity the world lacks is not in it.
    /// </summary>
    public IReadOnlyDictionary<string, string> EntityNames
    {
        get
        {
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in Roles)
            {
                names[pair.Key] = pair.Value.Name ?? string.Empty;
            }

            return names;
        }
    }

    /// <summary>
    /// The entity name a clip length is looked up on (ADR-0314, P3): for a role reference ('$self'), the name of the entity bound
    /// to the role; any other entity name as it is. A role that this binding does not resolve stays a role reference, which no
    /// entity of the world is named, so its bar keeps its measured or estimated duration.
    /// </summary>
    public string ResolveEntityName(string entityName)
    {
        if (CutsceneRoles.IsRoleReference(entityName)
            && Roles.TryGetValue(CutsceneRoles.GetRoleName(entityName), out var entity)
            && !string.IsNullOrEmpty(entity.Name))
        {
            return entity.Name;
        }

        return entityName;
    }
}

/// <summary>
/// A companion of a preview binding (ADR-0356): the cutscene the preview plays with the bound one, its start on the clock of the
/// bound cutscene, and its own binding in the same world (<see cref="CutscenePreviewBinding.None"/> when the world does not bind
/// it, an <see cref="CutscenePreviewBinding.Error"/> when an entity name of its binding is not in the world).
/// </summary>
/// <param name="CutsceneAssetId">Id of the companion cutscene asset.</param>
/// <param name="StartSeconds">Start on the clock of the bound cutscene, in seconds; negative when it starts before it.</param>
/// <param name="Binding">The binding of the companion; its own companions are never resolved.</param>
/// <param name="IgnoredCompanionCount">How many companions the binding of the companion lists: they are not played (one level only).</param>
public sealed record CutscenePreviewCompanionBinding(
    Guid CutsceneAssetId,
    float StartSeconds,
    CutscenePreviewBinding Binding,
    int IgnoredCompanionCount);

/// <summary>Finds and resolves the binding of a cutscene in a preview world (ADR-0313). Called when the world is loaded and at each launch (ADR-0314), never per frame.</summary>
public static class CutscenePreviewBindings
{
    /// <summary>
    /// The binding of <paramref name="cutsceneAssetId"/> among <paramref name="entities"/> and their children. Each entity name
    /// of the binding is looked up in the same order (the first entity of that name); a name the world lacks gives an
    /// <see cref="CutscenePreviewBinding.Error"/> that names the role and the entity. The companions of the binding
    /// (ADR-0356) are resolved the same way, each with its own binding; their own companions are not followed.
    /// </summary>
    public static CutscenePreviewBinding Resolve(IEnumerable<Entity> entities, Guid cutsceneAssetId)
    {
        ArgumentNullException.ThrowIfNull(entities);

        CutscenePreviewBinding binding = ResolveCore(entities, cutsceneAssetId, out CutsceneBindingComponent component);
        if (component == null || component.Companions.Count == 0)
        {
            return binding;
        }

        var companions = new List<CutscenePreviewCompanionBinding>(component.Companions.Count);
        for (int index = 0; index < component.Companions.Count; index++)
        {
            CutscenePreviewCompanion companion = component.Companions[index];
            if (companion.CutsceneAssetId == cutsceneAssetId)
            {
                // The binding was given a companion first and was then bound to it: a cutscene is not its own companion.
                continue;
            }

            CutscenePreviewBinding companionBinding = ResolveCore(entities, companion.CutsceneAssetId, out CutsceneBindingComponent companionComponent);
            companions.Add(new CutscenePreviewCompanionBinding(
                companion.CutsceneAssetId,
                companion.StartSeconds,
                companionBinding,
                companionComponent?.Companions.Count ?? 0));
        }

        return binding with { Companions = companions };
    }

    private static CutscenePreviewBinding ResolveCore(IEnumerable<Entity> entities, Guid cutsceneAssetId, out CutsceneBindingComponent component)
    {
        component = null;
        if (cutsceneAssetId == Guid.Empty)
        {
            return CutscenePreviewBinding.None;
        }

        CutsceneBindingComponent first = null;
        Entity holder = null;
        int count = 0;
        Visit(entities, entity =>
        {
            foreach (var component in entity.Components)
            {
                if (component is CutsceneBindingComponent binding && binding.CutsceneAssetId == cutsceneAssetId)
                {
                    count++;
                    if (first == null)
                    {
                        first = binding;
                        holder = entity;
                    }
                }
            }
        });

        if (first == null)
        {
            return CutscenePreviewBinding.None;
        }

        var roles = new Dictionary<string, Entity>(StringComparer.Ordinal);
        var missing = new List<string>();
        foreach (var pair in first.Roles)
        {
            Entity found = Find(entities, pair.Value);
            if (found == null)
            {
                missing.Add($"the role '{pair.Key}' is bound to '{pair.Value}', which is not an entity of the world");
                continue;
            }

            roles.Add(pair.Key, found);
        }

        var parameters = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var pair in first.Parameters)
        {
            parameters.Add(pair.Key, pair.Value);
        }

        string error = missing.Count == 0
            ? string.Empty
            : $"Cutscene Binding on '{holder.Name}': {string.Join("; ", missing)}.";
        component = first;
        return new CutscenePreviewBinding(true, roles, parameters, holder.Name ?? string.Empty, count, error);
    }

    private static void Visit(IEnumerable<Entity> entities, Action<Entity> visit)
    {
        foreach (var entity in entities)
        {
            visit(entity);
            Visit(entity.Children, visit);
        }
    }

    private static Entity Find(IEnumerable<Entity> entities, string name)
    {
        foreach (var entity in entities)
        {
            if (string.Equals(entity.Name, name, StringComparison.Ordinal))
            {
                return entity;
            }

            Entity child = Find(entity.Children, name);
            if (child != null)
            {
                return child;
            }
        }

        return null;
    }
}
