using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace CasaEngine.Framework.Assets.Data;

/// <summary>
/// Lets go of the types of withdrawn typed data schemas when the editor unloads the assembly that declares them (ADR-0393).
/// <para/>
/// Even with its own options per schema, System.Text.Json keeps the property accessors of a type for about one second, and drops
/// them only at a later use of the serializer. This was measured on .NET 9.0.23; it is not documented. If it changes, the unload
/// only falls back to the "still alive" warning.
/// </summary>
internal static class TypedDataTypeRelease
{
    private static readonly TimeSpan AccessorLifetime = TimeSpan.FromMilliseconds(1300);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

    private static bool _isPending;

    /// <summary>Called for each withdrawn schema: only a type of an unloadable assembly needs a release.</summary>
    internal static void NotifyWithdrawn(Type dataType)
    {
        _isPending |= dataType.IsCollectible;
    }

    /// <summary>
    /// Waits, less than two seconds in all, for a context that the normal collection left alive. Returns at once when no schema
    /// of an unloadable assembly was withdrawn since the last call.
    /// </summary>
    /// <returns>True when the context is collected.</returns>
    internal static bool TryCollect(WeakReference context)
    {
        if (!_isPending)
        {
            return !context.IsAlive;
        }

        _isPending = false;
        var elapsed = Stopwatch.StartNew();
        while (context.IsAlive && elapsed.Elapsed < AccessorLifetime)
        {
            Thread.Sleep(PollInterval);
            Collect();
        }

        if (context.IsAlive)
        {
            UseSerializer();
            for (var i = 0; context.IsAlive && i < 3; i++)
            {
                Collect();
            }
        }

        return !context.IsAlive;
    }

    private static void Collect()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
    }

    // New options, so that the metadata of the probe are built again and the accessor cache is really visited.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UseSerializer()
        => JsonSerializer.Serialize(new Probe(), new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() });

    private sealed class Probe
    {
        public int Value { get; set; }
    }
}
