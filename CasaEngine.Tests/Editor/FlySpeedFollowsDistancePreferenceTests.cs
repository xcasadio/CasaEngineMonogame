using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The editor preference that lets the fly speed follow the pivot distance (ai-agent/tasks/editor-camera-scale-tasks.md,
/// P2): on by default, tolerant reading, round trip, and the reference distance the controller gives the navigation.
/// </summary>
public sealed class FlySpeedFollowsDistancePreferenceTests
{
    private const string Key = "fly_speed_follows_distance";

    [Fact]
    public void ThePreference_IsOnByDefault()
    {
        Assert.True(EditorPreferences.Default.Camera3d.FlySpeedFollowsDistance);
        Assert.True(new Camera3dPreferences().FlySpeedFollowsDistance);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"version\": 1 }")]
    [InlineData("{ \"camera_3d\": { \"fly_speed\": 20 } }")]
    public void AFileWithoutTheKey_GivesTrue_AndNoWarning(string json)
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead(json, warnings.Add, out var read));

        Assert.True(read.Camera3d.FlySpeedFollowsDistance);
        Assert.Empty(warnings);
    }

    [Fact]
    public void ANonBooleanValue_GivesTheDefault_WithAWarning()
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead("{ \"camera_3d\": { \"fly_speed_follows_distance\": \"no\" } }", warnings.Add, out var read));

        Assert.True(read.Camera3d.FlySpeedFollowsDistance);
        Assert.Single(warnings);
        Assert.Contains(Key, warnings[0]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThePreference_RoundTrips(bool value)
    {
        var preferences = new EditorPreferences { Camera3d = new Camera3dPreferences { FlySpeedFollowsDistance = value } };

        string json = EditorPreferencesSerializer.Write(preferences);

        Assert.Contains("\"" + Key + "\": " + (value ? "true" : "false"), json);
        Assert.True(EditorPreferencesSerializer.TryRead(json, null, out var read));
        Assert.Equal(value, read.Camera3d.FlySpeedFollowsDistance);
        Assert.Equal(preferences, read);
        Assert.Equal(value, read.Clamp().Camera3d.FlySpeedFollowsDistance);
    }

    [Fact]
    public void TheController_ReceivesTheStartDistanceOrZero()
    {
        var controller = new EditorViewportCameraController();
        Assert.Equal(0f, controller.FlySpeedReferenceDistance);

        controller.ApplyPreferences(new Camera3dPreferences());
        Assert.Equal(10f, controller.FlySpeedReferenceDistance);

        controller.ApplyPreferences(new Camera3dPreferences { FlySpeedFollowsDistance = false });
        Assert.Equal(0f, controller.FlySpeedReferenceDistance);

        controller.ApplyPreferences(new Camera3dPreferences { FlySpeedFollowsDistance = true });
        Assert.Equal(10f, controller.FlySpeedReferenceDistance);
    }

    [Theory]
    [InlineData(true, 10f, 10f)]     // at the start distance the fly keeps its speed
    [InlineData(true, 3000f, 3000f)] // x300 at 3000: 10 units per second at 10 -> 3000
    [InlineData(false, 3000f, 10f)]  // the preference off: the fixed speed
    public void TheFlyOfTheController_FollowsThePreference(bool followsDistance, float distance, float expectedUnitsPerSecond)
    {
        var controller = new EditorViewportCameraController();
        controller.ApplyPreferences(new Camera3dPreferences { FlySpeed = 10f, FlySpeedFollowsDistance = followsDistance });
        controller.SetState(0f, 0f, distance, Vector3.Zero);
        var camera = controller.CreateCameraComponent();
        var orbit = controller.CreateOrbitComponent();
        Vector3 start = controller.Target;

        controller.Update(
            new GameTime(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1)),
            orbit,
            camera,
            CreateContext(new KeyboardState(Keys.W), new MouseState(20, 20, 0, ButtonState.Released, ButtonState.Released, ButtonState.Pressed, ButtonState.Released, ButtonState.Released, 0)),
            receivesInput: true,
            isKeyboardFocused: true,
            allowFreeCameraMovement: true,
            canHandleKeyboardInput: true,
            activateView: _ => { },
            releaseInput: () => { });

        Assert.Equal(distance, controller.Distance);
        Assert.Equal(expectedUnitsPerSecond, Vector3.Distance(start, controller.Target), expectedUnitsPerSecond * 1e-3f);
    }

    private static ViewInputContext CreateContext(KeyboardState keyboardState, MouseState mouseState)
        => new(
            ViewId.Next(),
            1,
            keyboardState,
            mouseState,
            new Rectangle(0, 0, 640, 480),
            mouseState.Position,
            mouseState.Position,
            0,
            0,
            InputRoutingState.Empty);
}
