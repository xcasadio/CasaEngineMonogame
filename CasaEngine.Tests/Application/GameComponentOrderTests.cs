using CasaEngine.Framework.Application;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>The components of a frame are ordered into retained lists, without changing the order among equals.</summary>
public sealed class GameComponentOrderTests
{
    [Fact]
    public void Components_AreOrdered_AndEqualOrdersKeepTheirOrderOfRegistration()
    {
        var components = Components(out var first, out var second, out var third, out var fourth);
        var drawables = new List<IDrawable>();
        var updateables = new List<GameComponent>();

        CasaEngineGame.CollectDrawables(components, drawables);
        CasaEngineGame.CollectUpdateables(components, updateables);

        Assert.Equal(new IDrawable[] { second, first, third }, drawables);
        Assert.Equal(new GameComponent[] { second, first, third }, updateables);
    }

    [Fact]
    public void OrderingAgain_AllocatesNothing()
    {
        var components = Components(out _, out _, out _, out _);
        var drawables = new List<IDrawable>();
        var updateables = new List<GameComponent>();
        CasaEngineGame.CollectDrawables(components, drawables);
        CasaEngineGame.CollectUpdateables(components, updateables);

        long before = AllocationWindow.Start();
        CasaEngineGame.CollectDrawables(components, drawables);
        CasaEngineGame.CollectUpdateables(components, updateables);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    // first and third share an order; fourth is neither visible nor enabled.
    private static GameComponentCollection Components(out Part first, out Part second, out Part third, out Part fourth)
    {
        first = new Part(2);
        second = new Part(1);
        third = new Part(2);
        fourth = new Part(0) { Visible = false, Enabled = false };
        return new GameComponentCollection { first, second, third, fourth };
    }

    private sealed class Part : GameComponent, IDrawable
    {
        public Part(int order)
            : base(null)
        {
            DrawOrder = order;
            UpdateOrder = order;
        }

        public int DrawOrder { get; }
        public bool Visible { get; set; } = true;
        public event EventHandler<EventArgs>? DrawOrderChanged { add { } remove { } }
        public event EventHandler<EventArgs>? VisibleChanged { add { } remove { } }
        public void Draw(GameTime gameTime) { }
    }
}
