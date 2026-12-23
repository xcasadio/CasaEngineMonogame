using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>ADR-0418: the movement mode and the flying settings of <see cref="CharacterControllerComponent"/>, and their loading.</summary>
public sealed class CharacterFlyingSettingsTests
{
    [Fact]
    public void Without_flying_keys_the_character_walks_and_the_settings_keep_their_defaults()
    {
        var component = Load(new JObject(), null);

        Assert.Equal(CharacterMovementMode.Walking, component.MovementMode);
        Assert.Equal(5f, component.Settings.MaxFlyingSpeed);
        Assert.Equal(30f, component.Settings.FlyingAcceleration);
        Assert.Equal(35f, component.Settings.FlyingDeceleration);
        Assert.Equal(0f, component.Settings.FlyingDashExitSpeed);
    }

    [Fact]
    public void The_keys_are_read_and_copied()
    {
        var component = Load(
            new JObject
            {
                ["max_flying_speed"] = 746f,
                ["flying_acceleration"] = 3200f,
                ["flying_deceleration"] = 1600f,
                ["flying_dash_exit_speed"] = 12f,
            },
            "flying");

        foreach (var read in new[] { component, component.Clone() })
        {
            Assert.Equal(CharacterMovementMode.Flying, read.MovementMode);
            Assert.Equal(746f, read.Settings.MaxFlyingSpeed);
            Assert.Equal(3200f, read.Settings.FlyingAcceleration);
            Assert.Equal(1600f, read.Settings.FlyingDeceleration);
            Assert.Equal(12f, read.Settings.FlyingDashExitSpeed);
        }
    }

    [Theory]
    [InlineData("max_flying_speed")]
    [InlineData("flying_acceleration")]
    [InlineData("flying_deceleration")]
    [InlineData("flying_dash_exit_speed")]
    public void A_negative_or_non_finite_value_is_refused(string key)
    {
        foreach (var value in new[] { -1f, float.NaN, float.PositiveInfinity })
        {
            var exception = Assert.Throws<InvalidOperationException>(() => new CharacterControllerSettings().Load(new JObject { [key] = value }));
            Assert.Contains("flying", exception.Message, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("Swimming")]
    [InlineData("1")]
    public void An_unknown_mode_is_refused(string mode)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Load(new JObject(), mode));
        Assert.Contains(mode, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_undefined_mode_is_refused_by_code()
    {
        var component = new CharacterControllerComponent();
        Assert.Throws<ArgumentOutOfRangeException>(() => component.SetMovementMode((CharacterMovementMode)7));
        Assert.Equal(CharacterMovementMode.Walking, component.MovementMode);
    }

    private static CharacterControllerComponent Load(JObject settings, string? mode)
    {
        var node = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "controller",
            ["settings"] = settings,
        };
        if (mode != null)
        {
            node["movement_mode"] = mode;
        }

        var component = new CharacterControllerComponent();
        component.Load(node);
        return component;
    }
}
