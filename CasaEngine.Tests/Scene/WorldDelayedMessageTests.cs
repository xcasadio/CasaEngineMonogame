using CasaEngine.Framework.AI.Messaging;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>The world delivers the delayed messages of its bus, on its scaled time.</summary>
public sealed class WorldDelayedMessageTests
{
    private const float Step = 0.25f;

    private readonly World _world = new();
    private readonly Guid _receiverId = Guid.NewGuid();
    private readonly Receiver _receiver = new();

    public WorldDelayedMessageTests()
    {
        _world.MessageBus.RegisterEndpoint(_receiverId, _receiver);
    }

    private void Send(double delay) => _world.MessageBus.SendMessage(Guid.NewGuid(), _receiverId, delay, 1, null);

    private void Advance(int steps)
    {
        for (int index = 0; index < steps; index++)
        {
            _world.Update(Step);
        }
    }

    [Fact]
    public void ADelayedMessage_IsDeliveredOnce_WhenItsDelayHasRun_NotBefore()
    {
        _world.Update(Step);
        Send(1.0);

        Advance(3);
        Assert.Equal(0, _receiver.Count);

        Advance(1);
        Assert.Equal(1, _receiver.Count);

        Advance(4);
        Assert.Equal(1, _receiver.Count);
    }

    [Fact]
    public void WhileTheTimeOfTheWorldStands_TheMessageWaits()
    {
        Send(0.5);

        for (int index = 0; index < 10; index++)
        {
            _world.Update(0f);
        }

        Assert.Equal(0, _receiver.Count);
    }

    [Fact]
    public void ADelayAskedAfterAClear_CountsFromThatSend()
    {
        Advance(8);
        _world.Clear();
        _world.MessageBus.RegisterEndpoint(_receiverId, _receiver);

        Send(1.0);
        Advance(2);
        Assert.Equal(0, _receiver.Count);

        Advance(3);
        Assert.Equal(1, _receiver.Count);
    }

    [Fact]
    public void AReceiverThatSendsADelayedMessageAgain_WaitsForALaterUpdate()
    {
        _receiver.OnHandle = () => Send(Step);
        Send(Step);

        Advance(1);
        Assert.Equal(1, _receiver.Count);

        Advance(1);
        Assert.Equal(2, _receiver.Count);
    }

    private sealed class Receiver : IMessageable
    {
        public int Count { get; private set; }

        public Action OnHandle { get; set; }

        public bool HandleMessage(Message message)
        {
            Count++;
            OnHandle?.Invoke();
            return true;
        }
    }
}
