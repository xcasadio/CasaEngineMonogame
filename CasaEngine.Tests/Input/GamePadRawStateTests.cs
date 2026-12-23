using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using GamePad = CasaEngine.Engine.Input.GamePad;

namespace CasaEngine.Tests.Input;

/// <summary>The raw state of a gamepad, read with no dead zone next to the filtered one (ADR-0342).</summary>
public sealed class GamePadRawStateTests
{
    /// <summary>Gives a different stick for each dead zone mode, and counts the reads of each.</summary>
    internal sealed class FakeGamePadStateProvider : IGamePadStateProvider
    {
        public Vector2 FilteredLeft { get; set; }
        public Vector2 RawLeft { get; set; }
        public float RawLeftTrigger { get; set; }
        public float RawRightTrigger { get; set; }
        public int FilteredReads { get; private set; }
        public int RawReads { get; private set; }

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
        {
            if (gamePadDeadZone == GamePadDeadZone.None)
            {
                RawReads++;
                return new GamePadState(
                    new GamePadThumbSticks(RawLeft, Vector2.Zero),
                    new GamePadTriggers(RawLeftTrigger, RawRightTrigger),
                    new GamePadButtons(),
                    new GamePadDPad());
            }

            FilteredReads++;
            return new GamePadState(new GamePadThumbSticks(FilteredLeft, Vector2.Zero), new GamePadTriggers(), new GamePadButtons(), new GamePadDPad());
        }
    }

    [Fact]
    public void TheRawStick_IsReadWithNoDeadZone_NextToTheFilteredOne()
    {
        var provider = new FakeGamePadStateProvider { FilteredLeft = Vector2.Zero, RawLeft = new Vector2(0.1f, -0.2f), RawLeftTrigger = 0.05f, RawRightTrigger = 0.3f };
        var pad = new GamePad(PlayerIndex.One);

        pad.Update(provider);

        Assert.Equal(0f, pad.LeftStickX);
        Assert.Equal(0.1f, pad.RawLeftStick.X, 5);
        Assert.Equal(-0.2f, pad.RawLeftStick.Y, 5);
        Assert.Equal(0.05f, pad.RawLeftTrigger, 5);
        Assert.Equal(0.3f, pad.RawRightTrigger, 5);
        Assert.Equal(Vector2.Zero, pad.RawRightStick);
    }

    [Fact]
    public void TheRawState_IsReadOnlyWhenAskedFor_AndOncePerUpdate()
    {
        var provider = new FakeGamePadStateProvider { RawLeft = new Vector2(0.5f, 0f) };
        var pad = new GamePad(PlayerIndex.One);

        pad.Update(provider);
        Assert.Equal(0, provider.RawReads);

        _ = pad.RawLeftStick;
        _ = pad.RawRightTrigger;
        Assert.Equal(1, provider.RawReads);

        provider.RawLeft = new Vector2(0.25f, 0f);
        Assert.Equal(0.5f, pad.RawLeftStick.X, 5);

        pad.Update(provider);
        Assert.Equal(0.25f, pad.RawLeftStick.X, 5);
        Assert.Equal(2, provider.RawReads);
        Assert.Equal(2, provider.FilteredReads);
    }

    [Fact]
    public void APadReadWithNoDeadZone_GivesItsStateAsTheRawState_WithoutASecondRead()
    {
        var provider = new FakeGamePadStateProvider { RawLeft = new Vector2(0.4f, 0f) };
        var pad = new GamePad(PlayerIndex.One) { DeadZoneMode = GamePadDeadZone.None };

        pad.Update(provider);

        Assert.Equal(0.4f, pad.RawLeftStick.X, 5);
        Assert.Equal(1, provider.RawReads);
    }

    [Fact]
    public void BeforeTheFirstUpdate_TheRawStateIsTheDefault()
    {
        var pad = new GamePad(PlayerIndex.One);

        Assert.Equal(Vector2.Zero, pad.RawLeftStick);
        Assert.Equal(0f, pad.RawRightTrigger);
    }

    [Fact]
    public void ReadingTheRawStick_DoesNotAllocate()
    {
        var provider = new FakeGamePadStateProvider { RawLeft = new Vector2(0.5f, 0f) };
        var pad = new GamePad(PlayerIndex.One);
        for (int i = 0; i < 20; i++)
        {
            pad.Update(provider);
            _ = pad.RawLeftStick;
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            pad.Update(provider);
            _ = pad.RawLeftStick;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
