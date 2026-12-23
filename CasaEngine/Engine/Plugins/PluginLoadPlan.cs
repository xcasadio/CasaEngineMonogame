namespace CasaEngine.Engine.Plugins;

/// <summary>
/// The order plugins are loaded in (ADR-0393): a dependency before its users, and the order of the project otherwise. Plugins that
/// cannot be loaded are listed with their reason and left out, with everything that depends on them.
/// </summary>
public sealed class PluginLoadPlan
{
    private PluginLoadPlan(IReadOnlyList<PluginManifest> plugins, IReadOnlyList<PluginFailure> failures)
    {
        Plugins = plugins;
        Failures = failures;
    }

    /// <summary>The plugins to load, in order.</summary>
    public IReadOnlyList<PluginManifest> Plugins { get; }

    /// <summary>The plugins left out, in the order of the project.</summary>
    public IReadOnlyList<PluginFailure> Failures { get; }

    /// <param name="enabled">The manifests of the enabled plugins, in the order of the project.</param>
    /// <param name="disabledIds">The ids of the disabled plugins, only to explain a missing dependency.</param>
    public static PluginLoadPlan Create(IReadOnlyList<PluginManifest> enabled, IReadOnlyCollection<string> disabledIds = null)
    {
        ArgumentNullException.ThrowIfNull(enabled);

        var byId = new Dictionary<string, PluginManifest>(StringComparer.OrdinalIgnoreCase);
        var failures = new Dictionary<PluginManifest, PluginFailure>();
        foreach (var manifest in enabled)
        {
            if (!byId.TryAdd(manifest.Id, manifest))
            {
                failures.Add(manifest, new PluginFailure(manifest.Id, PluginStage.Manifest,
                    $"'{manifest.FilePath}' declares the same id as '{byId[manifest.Id].FilePath}', which is kept."));
            }
        }

        var candidates = enabled.Where(manifest => !failures.ContainsKey(manifest)).ToList();
        foreach (var manifest in candidates)
        {
            if (FindCycle(manifest, byId) is { } cycle)
            {
                failures.Add(manifest, new PluginFailure(manifest.Id, PluginStage.Dependency, $"dependency cycle {string.Join(" -> ", cycle)}."));
            }
        }

        FailUsersOfMissingPlugins(candidates, byId, disabledIds ?? Array.Empty<string>(), failures);

        return new PluginLoadPlan(
            Sort(candidates.Where(manifest => !failures.ContainsKey(manifest)).ToList()),
            enabled.Where(failures.ContainsKey).Select(manifest => failures[manifest]).ToList());
    }

    // The shortest way back to the plugin through its dependencies, or null when it is in no cycle.
    private static IReadOnlyList<string> FindCycle(PluginManifest start, Dictionary<string, PluginManifest> byId)
    {
        var previous = new Dictionary<PluginManifest, PluginManifest>();
        var queue = new Queue<PluginManifest>();
        queue.Enqueue(start);
        while (queue.TryDequeue(out var current))
        {
            foreach (var dependency in current.Dependencies)
            {
                if (!byId.TryGetValue(dependency, out var next))
                {
                    continue;
                }

                if (ReferenceEquals(next, start))
                {
                    var cycle = new List<string> { start.Id };
                    for (var step = current; !ReferenceEquals(step, start); step = previous[step])
                    {
                        cycle.Add(step.Id);
                    }

                    cycle.Add(start.Id);
                    cycle.Reverse();
                    return cycle;
                }

                if (previous.TryAdd(next, current))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return null;
    }

    private static void FailUsersOfMissingPlugins(
        List<PluginManifest> candidates,
        Dictionary<string, PluginManifest> byId,
        IReadOnlyCollection<string> disabledIds,
        Dictionary<PluginManifest, PluginFailure> failures)
    {
        bool changed;
        do
        {
            changed = false;
            foreach (var manifest in candidates)
            {
                if (failures.ContainsKey(manifest))
                {
                    continue;
                }

                foreach (var dependency in manifest.Dependencies)
                {
                    string problem;
                    if (byId.TryGetValue(dependency, out var target))
                    {
                        if (!failures.ContainsKey(target))
                        {
                            continue;
                        }

                        problem = "failed";
                    }
                    else
                    {
                        problem = disabledIds.Contains(dependency, StringComparer.OrdinalIgnoreCase) ? "is disabled in the project" : "is not in the project, or its manifest could not be read";
                    }

                    failures.Add(manifest, new PluginFailure(manifest.Id, PluginStage.Dependency, $"its dependency '{dependency}' {problem}."));
                    changed = true;
                    break;
                }
            }
        }
        while (changed);
    }

    // At each step, the first plugin of the project whose dependencies are all placed. The remaining graph has no cycle.
    private static IReadOnlyList<PluginManifest> Sort(List<PluginManifest> remaining)
    {
        var ordered = new List<PluginManifest>(remaining.Count);
        var placed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (remaining.Count > 0)
        {
            var index = remaining.FindIndex(manifest => manifest.Dependencies.All(placed.Contains));
            ordered.Add(remaining[index]);
            placed.Add(remaining[index].Id);
            remaining.RemoveAt(index);
        }

        return ordered;
    }
}
