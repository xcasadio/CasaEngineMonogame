using CasaEngine.Core.Logging;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.PlayMode;

/// <summary>
/// What the editor does to its worlds around a play session and when it closes (ADR-0168). The engine keeps the sleeping
/// state of a world and the clearing sequence internal; this service sees them (<c>InternalsVisibleTo</c>) and gives the
/// editor, which does not, a public way to use them, next to <see cref="EditorWorldPlaySnapshot"/>.
/// </summary>
public static class EditorWorldSleepService
{
    /// <summary>Start of the text written for each world <see cref="CloseWorlds"/> clears, followed by the role and the name of the world.</summary>
    public const string ClosedWorldTracePrefix = "CloseWorlds: cleared the ";

    /// <summary>
    /// Puts <paramref name="world"/> to sleep: its active components get <c>OnDisable</c> (children before their parent), so
    /// their listeners, voices and registrations are given back, and none of its entities is updated or drawn. Nothing is
    /// detached or changed in the entities, and this is not an end of play. Used when the play copy of the edit world starts.
    /// Does nothing for a world that already sleeps.
    /// </summary>
    public static void Sleep(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Sleep();
    }

    /// <summary>
    /// Wakes <paramref name="world"/>: its entities are evaluated again, and those that are enabled give <c>OnEnable</c> to
    /// their components, the parent before its children. An entity disabled while the world slept gets nothing. Used when the
    /// play session ends. Does nothing for a world that is not asleep.
    /// </summary>
    public static void Wake(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Wake();
    }

    /// <summary>
    /// Clears the worlds of the editor when it closes: the play world first when it runs, then the edit world, each by
    /// <c>World.Clear()</c>, which sends the end of the proxy of the world and of its entities, then <c>Detach</c> to the
    /// components that are still attached. A sleeping edit world gives no second <c>OnDisable</c>. One line of the log
    /// (<see cref="ClosedWorldTracePrefix"/>, the role and the name of the world) is written for each world cleared. A
    /// null world is skipped, the same world given twice is cleared once, and a world that fails to clear is logged and
    /// does not stop the other one (it gets no line).
    /// </summary>
    public static void CloseWorlds(World? editWorld, World? playWorld)
    {
        ClearForClose(playWorld, "play");

        if (!ReferenceEquals(editWorld, playWorld))
        {
            ClearForClose(editWorld, "edit");
        }
    }

    private static void ClearForClose(World? world, string role)
    {
        if (world == null)
        {
            return;
        }

        try
        {
            world.Clear();
            Logs.WriteInfo($"{ClosedWorldTracePrefix}{role} world '{world.Name}'.");
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
        }
    }
}
