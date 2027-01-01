using CasaEngine.Core.Logging;
using CasaEngine.Framework.AI.Messaging;
using CasaEngine.Framework.AI.Navigation;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.AI;

/// <summary>A lost delayed message is logged, and a grid path is the cheapest one.</summary>
public sealed class LostMessageAndCheapPathTests
{
    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    [Fact]
    public void ADelayedMessageWhoseReceiverIsGone_IsLogged()
    {
        var bus = new WorldMessageBus();
        Guid receiver = Guid.NewGuid();
        var logger = new WarningLogger();
        bus.SendMessage(Guid.NewGuid(), receiver, 1.0, 42, null);
        Logs.AddLogger(logger);
        try
        {
            bus.DispatchDueMessages(2.0);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Contains(logger.Warnings, warning => warning.Contains(receiver.ToString()) && warning.Contains("42"));
    }

    [Fact]
    public void AMessageWithoutASender_IsRefusedInWordsAboutItsId()
    {
        var exception = Assert.ThrowsAny<Exception>(() => new Message(Guid.Empty, Guid.NewGuid(), 1, 0.0, null));

        Assert.DoesNotContain("-1", exception.Message);
        Assert.Contains("empty", exception.Message);
    }

    [Fact]
    public void ACheaperDetour_IsTaken_WithCostsBelowOne()
    {
        var grid = new NavigationGrid2D(5, 2, 1f);
        for (int x = 0; x < 5; x++)
        {
            grid.SetCell(x, 0, new NavigationGridCell(true, 0.5f, NavigationLayerMask.All));
            grid.SetCell(x, 1, new NavigationGridCell(true, 1f, NavigationLayerMask.All));
        }

        Assert.True(GridPathfinder2D.Shared.TryFindPath(grid, new Point(0, 1), new Point(4, 1), new NavigationQuery(), out NavigationPath path));

        // Up, four cheap cells and down cost 3.5; the straight line costs 4.
        Assert.Equal(7, path.Points.Count);
    }
}
