using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The depth range of a camera when it joins a world: the camera keeps the near and far planes it carries when they
/// are valid, and gets the default 1..1000 otherwise.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraDepthRangeTests
{
    private const int ScreenWidth = 320;
    private const int ScreenHeight = 240;

    private static World CreateWorld()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, ScreenWidth);
        typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, ScreenHeight);
        var world = new World { Name = "CameraDepthRangeTests" };
        typeof(World).GetProperty(nameof(World.Game), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(world, game);
        return world;
    }

    // The path of a world: the entity is initialized, then joins the world.
    private static void Join(CameraComponent camera, string name, World world)
    {
        camera.Name = name;
        var entity = new Entity { Name = name + "-entity", RootComponent = camera };
        entity.Initialize();
        entity.InitializeWithWorld(world);
    }

    // The depth range a loaded file leaves on a camera, written straight into its viewport.
    private static void SetLoadedDepthRange(CameraComponent camera, float nearPlane, float farPlane)
    {
        FieldInfo field = typeof(CameraComponent).GetField("_viewport", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var viewport = (Microsoft.Xna.Framework.Graphics.Viewport)field.GetValue(camera)!;
        viewport.MinDepth = nearPlane;
        viewport.MaxDepth = farPlane;
        field.SetValue(camera, viewport);
    }

    public static TheoryData<bool> BothCameras => new() { true, false };

    private static CameraComponent CreateCamera(bool perspective)
    {
        return perspective ? new PerspectiveCameraComponent() : new Camera2dComponent();
    }

    [Theory]
    [MemberData(nameof(BothCameras))]
    public void ACamera_KeepsTheDepthRangeItCarries_WhenItJoinsAWorld(bool perspective)
    {
        CameraComponent camera = CreateCamera(perspective);
        SetLoadedDepthRange(camera, 50f, 40000f);

        Join(camera, "kept", CreateWorld());

        Assert.Equal(50f, camera.NearPlane);
        Assert.Equal(40000f, camera.FarPlane);
        Assert.Equal(39950f, camera.ViewDistance);
    }

    [Theory]
    [MemberData(nameof(BothCameras))]
    public void ACamera_KeepsTheDepthRangeSetByCode_WhenItJoinsAWorld(bool perspective)
    {
        CameraComponent camera = CreateCamera(perspective);
        // The far plane first: the near plane is clamped on it.
        camera.FarPlane = 25000f;
        camera.NearPlane = 10f;

        Join(camera, "set-by-code", CreateWorld());

        Assert.Equal(10f, camera.NearPlane);
        Assert.Equal(25000f, camera.FarPlane);
    }

    [Theory]
    [MemberData(nameof(BothCameras))]
    public void ACameraWithoutDepthRange_GetsTheDefault_WithoutAWarning(bool perspective)
    {
        CameraComponent camera = CreateCamera(perspective);
        var warnings = new List<string>();
        Logs.AddLogger(new WarningLogger(warnings));

        Join(camera, "no-depth-range-" + perspective, CreateWorld());

        Assert.Equal(CameraComponent.DefaultNearPlane, camera.NearPlane);
        Assert.Equal(CameraComponent.DefaultFarPlane, camera.FarPlane);
        Assert.Equal(1f, camera.NearPlane);
        Assert.Equal(1000f, camera.FarPlane);
        lock (warnings)
        {
            Assert.DoesNotContain(warnings, warning => warning.Contains("'no-depth-range-" + perspective + "'"));
        }
    }

    [Theory]
    [InlineData(0f, 500f)]
    [InlineData(-5f, 500f)]
    [InlineData(100f, 100f)]
    [InlineData(100f, 50f)]
    [InlineData(float.NaN, 500f)]
    [InlineData(1f, float.NaN)]
    public void AnInvalidDepthRange_GivesTheDefault_AndOneWarningThatNamesTheCamera(float nearPlane, float farPlane)
    {
        string name = $"invalid-{nearPlane}-{farPlane}";
        var camera = new PerspectiveCameraComponent();
        SetLoadedDepthRange(camera, nearPlane, farPlane);
        var warnings = new List<string>();
        Logs.AddLogger(new WarningLogger(warnings));

        Join(camera, name, CreateWorld());

        Assert.Equal(1f, camera.NearPlane);
        Assert.Equal(1000f, camera.FarPlane);
        lock (warnings)
        {
            Assert.Single(warnings, warning => warning.Contains("'" + name + "'"));
        }
    }

    [Fact]
    public void AnInfiniteFarPlaneSetByCode_IsKept()
    {
        var camera = new PerspectiveCameraComponent();
        camera.FarPlane = float.PositiveInfinity;
        camera.NearPlane = 2f;

        Join(camera, "infinite", CreateWorld());

        Assert.Equal(2f, camera.NearPlane);
        Assert.Equal(float.PositiveInfinity, camera.FarPlane);
    }

    [Fact]
    public void ACamera_KeepsItsDepthRange_WhenItJoinsAWorldAgain()
    {
        var camera = new PerspectiveCameraComponent();
        Join(camera, "again", CreateWorld());
        camera.FarPlane = 8000f;
        camera.NearPlane = 0.5f;

        camera.Owner.InitializeWithWorld(CreateWorld());

        Assert.Equal(0.5f, camera.NearPlane);
        Assert.Equal(8000f, camera.FarPlane);
    }

    [Fact]
    public void ACloneOfACamera_KeepsItsDepthRange_WhenItJoinsAWorld()
    {
        var camera = new PerspectiveCameraComponent();
        SetLoadedDepthRange(camera, 50f, 40000f);
        var clone = (PerspectiveCameraComponent)camera.Clone();

        Join(clone, "clone", CreateWorld());

        Assert.Equal(50f, clone.NearPlane);
        Assert.Equal(40000f, clone.FarPlane);
    }

    [Fact]
    public void TheWidthAndHeightOfTheViewport_StillComeFromTheScreen()
    {
        var camera = new PerspectiveCameraComponent();
        SetLoadedDepthRange(camera, 50f, 40000f);

        Join(camera, "screen", CreateWorld());

        Assert.Equal(ScreenWidth, camera.Viewport.Width);
        Assert.Equal(ScreenHeight, camera.Viewport.Height);
    }

    [Fact]
    public void TheProjection_UsesTheDepthRangeThatWasKept()
    {
        var camera = new PerspectiveCameraComponent();
        camera.FieldOfView = 0.6f;
        SetLoadedDepthRange(camera, 50f, 40000f);

        Join(camera, "projection", CreateWorld());

        Matrix expected = Matrix.CreatePerspectiveFieldOfView(0.6f, (float)ScreenWidth / ScreenHeight, 50f, 40000f);
        Matrix actual = camera.ProjectionMatrix;
        Assert.Equal(expected.M11, actual.M11, 5);
        Assert.Equal(expected.M22, actual.M22, 5);
        Assert.Equal(expected.M33, actual.M33, 5);
        Assert.Equal(expected.M43, actual.M43, 3);

        // A point 20 000 units in front of the camera is inside the depth range; with 1..1000 it would be clipped.
        Vector4 clip = Vector4.Transform(new Vector4(0f, 0f, -20000f, 1f), actual);
        float depth = clip.Z / clip.W;
        Assert.InRange(depth, 0f, 1f);
    }

    [Theory]
    [MemberData(nameof(BothCameras))]
    public void TheDepthRangeWrittenByTheEditorSerializer_ComesBack_AfterLoadingAndJoiningAWorld(bool perspective)
    {
        CameraComponent camera = CreateCamera(perspective);
        camera.FarPlane = 40000f;
        camera.NearPlane = 50f;

        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(new Entity { RootComponent = camera }, node);
        var root = (JObject)node["root_component"]!;

        // The keys are the ones the format already had: no new key.
        Assert.Equal(50f, (float)root["viewport"]!["min_depth"]!);
        Assert.Equal(40000f, (float)root["viewport"]!["max_depth"]!);

        var loaded = Assert.IsAssignableFrom<CameraComponent>(ElementFactory.LoadComponent<SceneComponent>(root));
        Assert.Equal(camera.GetType(), loaded.GetType());
        Join(loaded, "round-trip", CreateWorld());

        Assert.Equal(50f, loaded.NearPlane);
        Assert.Equal(40000f, loaded.FarPlane);
    }

    [Theory]
    [InlineData(1f, 1000f, true)]
    [InlineData(0.001f, float.PositiveInfinity, true)]
    [InlineData(0f, 0f, false)]
    [InlineData(0f, 1000f, false)]
    [InlineData(-1f, 1000f, false)]
    [InlineData(10f, 10f, false)]
    [InlineData(float.NaN, 1000f, false)]
    [InlineData(1f, float.NaN, false)]
    public void IsValidDepthRange_WantsANearPlaneAboveZero_AndAFarPlaneAboveIt(float nearPlane, float farPlane, bool expected)
    {
        Assert.Equal(expected, CameraComponent.IsValidDepthRange(nearPlane, farPlane));
    }

    // Loggers are never removed from Logs and tests run in parallel: each test filters on the name of its camera.
    private sealed class WarningLogger : ILogger
    {
        private readonly List<string> _warnings;

        public WarningLogger(List<string> warnings)
        {
            _warnings = warnings;
        }

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteError(string msg) { }

        public void WriteWarning(string msg)
        {
            lock (_warnings)
            {
                _warnings.Add(msg);
            }
        }
    }
}
