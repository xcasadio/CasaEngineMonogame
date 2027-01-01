using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>A camera loaded from a file at fault: the value is corrected as before, and a warning names it (ADR-0500).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class CameraLoadWarningTests : IDisposable
{
    private readonly WarningCapture _warnings = WarningCapture.Start();

    public void Dispose() => _warnings.Dispose();
    private readonly string _name = "camera " + Guid.NewGuid().ToString("N");

    private JObject Node() => new()
    {
        ["id"] = Guid.NewGuid().ToString(),
        ["name"] = _name,
        ["local_transform"] = new JObject
        {
            ["position"] = new JObject { ["x"] = 0, ["y"] = 0, ["z"] = 0 },
            ["scale"] = new JObject { ["x"] = 1, ["y"] = 1, ["z"] = 1 },
            ["rotation"] = new JObject { ["x"] = 0, ["y"] = 0, ["z"] = 0, ["w"] = 1 }
        },
        ["children_component"] = new JArray(),
        ["viewport"] = new JObject
        {
            ["x"] = 0, ["y"] = 0, ["w"] = 800, ["h"] = 600, ["min_depth"] = 0.1f, ["max_depth"] = 1000f
        }
    };

    private JObject Camera2d(float zoom)
    {
        var node = Node();
        node["zoom"] = zoom;
        node["pixel_snap"] = false;
        return node;
    }

    private JObject Perspective(float fieldOfView)
    {
        var node = Node();
        node["fieldOfView"] = fieldOfView;
        return node;
    }

    private JObject Orbit()
    {
        var node = Node();
        node["target"] = new JObject { ["x"] = 1, ["y"] = 2, ["z"] = 3 };
        node["distance"] = 4f;
        node["yaw"] = 0.5f;
        node["pitch"] = -0.5f;
        return node;
    }

    private string AssertOneWarning(string key)
    {
        string warning = Assert.Single(_warnings.Containing(_name));
        Assert.Contains(key, warning);
        return warning;
    }

    [Fact]
    public void ValidCameras_WarnNothing()
    {
        new Camera2dComponent().Load(Camera2d(2f));
        new PerspectiveCameraComponent().Load(Perspective(1f));
        new OrbitCameraComponent().Load(Orbit());

        Assert.Empty(_warnings.Containing(_name));
    }

    // The key is no longer written nor read (ADR-0529): the distance is the depth range of the viewport.
    [Theory]
    [InlineData(null)]
    [InlineData(999.9f)]
    public void TheOldViewDistanceKey_PresentOrNot_WarnsNothing_AndTheViewportGivesTheDistance(float? oldValue)
    {
        var node = Camera2d(2f);
        if (oldValue != null)
        {
            node["view_distance"] = oldValue.Value;
        }

        var camera = new Camera2dComponent();
        camera.Load(node);

        Assert.Equal(999.9f, camera.ViewDistance);
        Assert.Empty(_warnings.Containing(_name));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-3f)]
    public void Camera2d_AZoomBelowTheMinimum_TakesIt_AndWarns(float zoom)
    {
        var camera = new Camera2dComponent();

        camera.Load(Camera2d(zoom));

        Assert.Equal(Camera2dComponent.MinimumZoom, camera.Zoom);
        AssertOneWarning("'zoom'");
    }

    [Theory]
    [InlineData("zoom")]
    [InlineData("pixel_snap")]
    [InlineData("viewport")]
    public void Camera2d_AMissingKey_TakesTheDefault_AndWarns(string key)
    {
        var node = Camera2d(2f);
        node.Remove(key);

        new Camera2dComponent().Load(node);

        AssertOneWarning($"'{key}'");
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-1f, -1f)]
    public void Perspective_AFieldOfViewNotAboveZero_WarnsNow_AndTakesTheDefaultInTheWorld(float fieldOfView, float stored)
    {
        var camera = new PerspectiveCameraComponent();

        camera.Load(Perspective(fieldOfView));

        Assert.Equal(stored, camera.FieldOfView);
        AssertOneWarning("'fieldOfView'");
    }

    [Fact]
    public void Perspective_AFieldOfViewOfAHalfTurnOrMore_IsBrought_UnderIt_AndWarns()
    {
        var camera = new PerspectiveCameraComponent();

        camera.Load(Perspective(4f));

        Assert.Equal(MathHelper.Pi - 0.1f, camera.FieldOfView);
        AssertOneWarning("'fieldOfView'");
    }

    [Fact]
    public void Perspective_AMissingFieldOfView_TakesTheDefault_AndWarns()
    {
        var node = Node();
        var camera = new PerspectiveCameraComponent();

        camera.Load(node);

        Assert.Equal(PerspectiveCameraComponent.DefaultFieldOfView, camera.FieldOfView);
        AssertOneWarning("'fieldOfView'");
    }

    [Theory]
    [InlineData("target")]
    [InlineData("distance")]
    [InlineData("yaw")]
    [InlineData("pitch")]
    public void Orbit_AMissingKey_TakesTheDefault_AndWarns(string key)
    {
        var node = Orbit();
        node.Remove(key);

        new OrbitCameraComponent().Load(node);

        AssertOneWarning($"'{key}'");
    }
}
