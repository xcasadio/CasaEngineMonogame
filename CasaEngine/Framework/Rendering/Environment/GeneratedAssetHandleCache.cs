using System.Runtime.CompilerServices;
using CasaEngine.Framework.Assets;

namespace CasaEngine.Framework.Rendering.Environment;

/// <summary>
/// One held <see cref="AssetHandle{T}"/> per generated-asset id, scoped to the
/// <see cref="AssetContentManager"/> that produced it (P8, P11): a generator's first build of an id goes
/// through <see cref="AssetContentManager.Register{T}"/> and keeps the hold until <see cref="Trim"/> frees it; a later
/// call whose cached instance <paramref name="isStale"/> reports stale rebuilds it, swaps it in with
/// <see cref="AssetContentManager.Replace{T}"/> and moves the single hold onto the new instance, instead of
/// leaking one per rebuild. The stale instance is not disposed here, as <see cref="AssetContentManager.Replace{T}"/>
/// does not dispose it either: the generators' <paramref name="isStale"/> is <c>IsDisposed</c>, so it is
/// already disposed.
/// Scoping by <see cref="ConditionalWeakTable{TKey,TValue}"/> gives each <see cref="AssetContentManager"/>
/// — one per game, several coexist in tests and in the editor — its own generated ids, collected together
/// with it instead of leaking across instances.
/// An id whose build failed is remembered too, per manager, next to the handles, so that a generator called every frame does not
/// retry and log it again; the failure lasts as long as the manager. A source fixed on disk is therefore taken up only when the
/// game or the editor restarts: each creates its manager once, and loading another project empties the catalog, not the manager.
/// </summary>
internal static class GeneratedAssetHandleCache<T> where T : class
{
    private static readonly ConditionalWeakTable<AssetContentManager, Holds> HandlesByManager = new();
    private static readonly ConditionalWeakTable<AssetContentManager, HashSet<Guid>> FailedIdsByManager = new();

    private sealed class Held
    {
        public AssetHandle<T> Handle;
        public long LastUsed;
        public bool Kept;
    }

    private sealed class Holds
    {
        public readonly Dictionary<Guid, Held> ById = new();
        public long Uses;
        public long UsesAtLastTrim;
        public int KeptCount;

        public void Use(Held held) => held.LastUsed = ++Uses;
    }

    public static bool HasFailed(AssetContentManager assetContentManager, Guid id)
        => FailedIdsByManager.TryGetValue(assetContentManager, out var failedIds) && failedIds.Contains(id);

    public static void RememberFailure(AssetContentManager assetContentManager, Guid id)
        => FailedIdsByManager.GetOrCreateValue(assetContentManager).Add(id);

    /// <summary>Returns the cached instance for <paramref name="id"/> without rebuilding it, skipping any
    /// work the caller would otherwise do to decide whether a rebuild is needed.</summary>
    public static bool TryGetCached(AssetContentManager assetContentManager, Guid id, Func<T, bool> isStale, out T asset)
    {
        var holds = HandlesByManager.GetOrCreateValue(assetContentManager);
        if (holds.ById.TryGetValue(id, out var held) && !isStale(held.Handle.Asset))
        {
            holds.Use(held);
            asset = held.Handle.Asset;
            return true;
        }

        asset = null;
        return false;
    }

    /// <summary>Returns the cached instance for <paramref name="id"/>, or builds one with
    /// <paramref name="create"/> and registers or replaces it, keeping one hold on <paramref name="id"/>
    /// until <see cref="Trim"/> frees it or the manager goes. A <paramref name="kept"/> asset is never trimmed and does not count
    /// in the limit.</summary>
    public static T Acquire(AssetContentManager assetContentManager, Guid id, Func<T> create, Func<T, bool> isStale, bool kept = false)
    {
        var holds = HandlesByManager.GetOrCreateValue(assetContentManager);

        if (holds.ById.TryGetValue(id, out var held))
        {
            holds.Use(held);
            var existingHandle = held.Handle;
            if (!isStale(existingHandle.Asset))
            {
                return existingHandle.Asset;
            }

            var replacement = create();
            assetContentManager.Replace(id, replacement);

            // Replace does not retarget existing handles: the old one keeps returning the stale instance.
            // Hold the new instance before giving the old hold back, so the id keeps exactly one hold.
            held.Handle = assetContentManager.Acquire<T>(id);
            existingHandle.Dispose();
            return replacement;
        }

        var asset = create();
        var added = new Held { Handle = assetContentManager.Register(id, asset), Kept = kept };
        holds.Use(added);
        holds.ById.Add(id, added);
        if (kept)
        {
            holds.KeptCount++;
        }
        return asset;
    }

    /// <summary>Records a use of <paramref name="asset"/> by a holder that got it from a cache of its own.</summary>
    public static void MarkUsed(AssetContentManager assetContentManager, T asset)
    {
        if (asset is null || !HandlesByManager.TryGetValue(assetContentManager, out var holds))
        {
            return;
        }

        foreach (var held in holds.ById.Values)
        {
            if (ReferenceEquals(held.Handle.Asset, asset))
            {
                holds.Use(held);
                return;
            }
        }
    }

    /// <summary>
    /// While more than <paramref name="keep"/> trimmable assets are held, frees the least recently used one among those not used
    /// since the previous trim. Allocates nothing while there is nothing to free.
    /// </summary>
    public static int Trim(AssetContentManager assetContentManager, int keep)
    {
        if (!HandlesByManager.TryGetValue(assetContentManager, out var holds))
        {
            return 0;
        }

        var freed = 0;
        while (holds.ById.Count - holds.KeptCount > keep)
        {
            var oldestId = Guid.Empty;
            Held oldest = null;
            foreach (var pair in holds.ById)
            {
                if (!pair.Value.Kept && pair.Value.LastUsed <= holds.UsesAtLastTrim && (oldest is null || pair.Value.LastUsed < oldest.LastUsed))
                {
                    oldestId = pair.Key;
                    oldest = pair.Value;
                }
            }

            if (oldest is null)
            {
                break;
            }

            holds.ById.Remove(oldestId);
            Free(assetContentManager, oldestId, oldest.Handle);
            freed++;
        }

        holds.UsesAtLastTrim = holds.Uses;
        return freed;
    }

    private static void Free(AssetContentManager assetContentManager, Guid id, AssetHandle<T> handle)
    {
        handle.Dispose();
        var evicted = assetContentManager.Evict(id);
        if (evicted is null)
        {
            return;
        }

        // Someone else took a hold on the generated id: the manager frees it when that hold is given back.
        if (evicted.Lease.HandleCount > 0)
        {
            assetContentManager.Retire(evicted);
        }
        else
        {
            (evicted.Asset as IDisposable)?.Dispose();
        }
    }
}
