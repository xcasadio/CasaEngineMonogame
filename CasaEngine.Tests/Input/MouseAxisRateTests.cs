using CasaEngine.Engine.Input;
using CasaEngine.Framework.Input;
using Microsoft.Xna.Framework.Input;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;
using Xunit;

namespace CasaEngine.Tests.Input;

/// <summary>A mouse axis is pressed by the speed of the hand, not by the distance of one update (ADR-0589).</summary>
public class MouseAxisRateTests
{
    // Pixels covered in one sixtieth of a second.
    private const float Threshold = 10f;

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(240)]
    public void AHandFasterThanTheThreshold_PressesTheAxisAtEveryRate(int updatesPerSecond)
    {
        // 720 pixels per second: 12 per sixtieth of a second.
        Assert.True(MoveForOneSecond(updatesPerSecond, 720).PressedEveryUpdate);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    [InlineData(240)]
    public void AHandSlowerThanTheThreshold_NeverPressesTheAxis(int updatesPerSecond)
    {
        // 480 pixels per second: 8 per sixtieth of a second.
        Assert.False(MoveForOneSecond(updatesPerSecond, 480).PressedOnce);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void TheValuesOfTheAxis_AddUpToTheDistanceMoved(int updatesPerSecond)
    {
        Assert.Equal(720f, MoveForOneSecond(updatesPerSecond, 720).Distance);
    }

    [Fact]
    public void ADistanceEqualToTheThreshold_PressesTheAxisAtSixtyUpdatesPerSecond()
    {
        var mouse = new MouseManager();
        var mapping = Mapping(AnalogAxis.MouseX, deadZone: 1f);

        mouse.Update(At(1));
        // 1/60 s as the game gives it, in whole ticks: slightly more than a sixtieth.
        mapping.Update(new KeyboardManager(), mouse, new GamePadManager(), TimeSpan.FromTicks(166667).Ticks / (float)TimeSpan.TicksPerSecond);

        Assert.True(mapping.Pressed);
    }

    [Fact]
    public void WithoutElapsedTime_AMouseAxisIsNotPressed()
    {
        var mouse = new MouseManager();
        var mapping = Mapping(AnalogAxis.MouseX, Threshold);

        mouse.Update(At(100));
        mapping.Update(new KeyboardManager(), mouse, new GamePadManager(), 0f);

        Assert.False(mapping.Pressed);
        Assert.Equal(100f, mapping.Value);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(240)]
    public void TheWheel_StaysInNotches(int updatesPerSecond)
    {
        var mouse = new MouseManager();
        var mapping = Mapping(AnalogAxis.MouseWheel, deadZone: 120f);

        mouse.Update(new MouseState(0, 0, 120, ButtonState.Released, ButtonState.Released, ButtonState.Released,
            ButtonState.Released, ButtonState.Released));
        mapping.Update(new KeyboardManager(), mouse, new GamePadManager(), 1f / updatesPerSecond);

        Assert.True(mapping.Pressed);
    }

    private static InputMapping Mapping(AnalogAxis axis, float deadZone)
        => new() { ButtonBehavior = ButtonBehaviors.AnalogInput, AnalogAxis = axis, DeadZone = deadZone };

    private static MouseState At(int x)
        => new(x, 0, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);

    private static (bool PressedEveryUpdate, bool PressedOnce, float Distance) MoveForOneSecond(int updatesPerSecond, int pixelsPerSecond)
    {
        var keyboard = new KeyboardManager();
        var mouse = new MouseManager();
        var pads = new GamePadManager();
        var mapping = Mapping(AnalogAxis.MouseX, Threshold);
        bool every = true;
        bool once = false;
        float distance = 0f;

        for (int update = 1; update <= updatesPerSecond; update++)
        {
            // Whole pixels, as a real pointer: the position reached at the end of this update.
            mouse.Update(At((int)((long)pixelsPerSecond * update / updatesPerSecond)));
            mapping.Update(keyboard, mouse, pads, 1f / updatesPerSecond);
            every &= mapping.Pressed;
            once |= mapping.Pressed;
            distance += mapping.Value;
        }

        return (every, once, distance);
    }
}
