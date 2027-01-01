using System.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The camera occluder marker and the camera occlusion target (ADR-0394 D1, D2, D4, D14): defaults, persistence through the
/// marked properties, copy, invalid values.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraOccluderComponentTests : IDisposable
{
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private readonly CapturingLogger _logger = new();

    public CameraOccluderComponentTests()
    {
        Logs.AddLogger(_logger);
    }

    public void Dispose()
    {
        Logs.RemoveLogger(_logger);
    }

    [Fact]
    public void TheMarker_HasTheDefaultsOfTheDecision()
    {
        var occluder = new CameraOccluderComponent();

        Assert.Equal(CameraOccluderResponse.Hide, occluder.Response);
        Assert.Equal(CameraOccluderTest.Triangles, occluder.Test);
        Assert.True(occluder.BlockSegment);
        Assert.True(occluder.BlockCameraVolume);
        Assert.Equal(0f, occluder.CameraRadius);
        Assert.Equal(0.5f, occluder.TargetClearance);
        Assert.Equal(0f, occluder.ShowDelaySeconds);
        Assert.Equal(0.15f, occluder.FadeOutSeconds);
        Assert.Equal(0.3f, occluder.FadeInSeconds);
    }

    [Fact]
    public void TheTarget_HasNoPointByDefault()
    {
        var target = new CameraOcclusionTargetComponent();

        Assert.Equal(string.Empty, target.TargetEntityName);
        Assert.Equal(string.Empty, target.Bone);
        Assert.Equal(Vector3.Zero, target.Offset);
    }

    [Fact]
    public void TheSettings_RoundTripThroughTheEditorWriter()
    {
        var entity = new Entity { Name = "beam", RootComponent = new TransformComponent() };
        entity.AddComponent(new CameraOccluderComponent
        {
            Response = CameraOccluderResponse.Dither,
            Test = CameraOccluderTest.Bounds,
            BlockSegment = false,
            BlockCameraVolume = false,
            CameraRadius = 0.25f,
            TargetClearance = 1.5f,
            ShowDelaySeconds = 0.1f,
            FadeOutSeconds = 0.2f,
            FadeInSeconds = 0.4f,
        });
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        var occluderNode = (JObject)node["components"]![0]!;

        Assert.Equal(nameof(CameraOccluderComponent), (string)occluderNode["type"]!);
        Assert.Equal("Dither", (string)occluderNode["response"]!);
        Assert.Equal("Bounds", (string)occluderNode["test"]!);
        Assert.False((bool)occluderNode["block_segment"]!);
        Assert.Equal(1.5f, (float)occluderNode["target_clearance"]!);

        var loaded = new Entity();
        loaded.Load(node);
        var occluder = Assert.Single(loaded.Components.OfType<CameraOccluderComponent>());

        Assert.Equal(CameraOccluderResponse.Dither, occluder.Response);
        Assert.Equal(CameraOccluderTest.Bounds, occluder.Test);
        Assert.False(occluder.BlockSegment);
        Assert.False(occluder.BlockCameraVolume);
        Assert.Equal(0.25f, occluder.CameraRadius);
        Assert.Equal(1.5f, occluder.TargetClearance);
        Assert.Equal(0.1f, occluder.ShowDelaySeconds);
        Assert.Equal(0.2f, occluder.FadeOutSeconds);
        Assert.Equal(0.4f, occluder.FadeInSeconds);
    }

    [Fact]
    public void AMarkerSavedWithoutItsKeys_LoadsWithTheDefaults()
    {
        var entity = new Entity { Name = "beam", RootComponent = new TransformComponent() };
        entity.AddComponent(new CameraOccluderComponent { Response = CameraOccluderResponse.Dither, TargetClearance = 3f });
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        var occluderNode = (JObject)node["components"]![0]!;
        foreach (string key in new[] { "response", "test", "block_segment", "block_camera_volume", "camera_radius", "target_clearance", "show_delay_seconds", "fade_out_seconds", "fade_in_seconds" })
        {
            Assert.True(occluderNode.Remove(key), key);
        }

        var loaded = new Entity();
        loaded.Load(node);
        var occluder = Assert.Single(loaded.Components.OfType<CameraOccluderComponent>());

        Assert.Equal(CameraOccluderResponse.Hide, occluder.Response);
        Assert.Equal(CameraOccluderComponent.DefaultTargetClearance, occluder.TargetClearance);
        Assert.Empty(_logger.Warnings);
    }

    [Fact]
    public void TheTarget_RoundTripsThroughTheEditorWriter()
    {
        var camera = new Entity { Name = "camera", RootComponent = new PerspectiveCameraComponent() };
        camera.AddComponent(new CameraOcclusionTargetComponent { TargetEntityName = "hero", Bone = "chest", Offset = new Vector3(0f, 1.2f, 0f) });
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(camera, node);

        var loaded = new Entity();
        loaded.Load(node);
        var target = Assert.Single(loaded.Components.OfType<CameraOcclusionTargetComponent>());

        Assert.Equal("hero", target.TargetEntityName);
        Assert.Equal("chest", target.Bone);
        Assert.Equal(new Vector3(0f, 1.2f, 0f), target.Offset);
    }

    [Fact]
    public void Clone_KeepsTheSettings()
    {
        var occluder = new CameraOccluderComponent { Response = CameraOccluderResponse.Dither, Test = CameraOccluderTest.Bounds, ShowDelaySeconds = 0.5f, BlockSegment = false };
        var target = new CameraOcclusionTargetComponent { TargetEntityName = "hero", Bone = "head", Offset = Vector3.One };

        CameraOccluderComponent occluderClone = occluder.Clone();
        CameraOcclusionTargetComponent targetClone = target.Clone();

        Assert.Equal(CameraOccluderResponse.Dither, occluderClone.Response);
        Assert.Equal(CameraOccluderTest.Bounds, occluderClone.Test);
        Assert.Equal(0.5f, occluderClone.ShowDelaySeconds);
        Assert.False(occluderClone.BlockSegment);
        Assert.Equal("hero", targetClone.TargetEntityName);
        Assert.Equal("head", targetClone.Bone);
        Assert.Equal(Vector3.One, targetClone.Offset);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(-0.1f)]
    public void AnInvalidValue_GoesBackToItsDefault_WithOneWarningThatNamesTheEntity(float value)
    {
        var entity = new Entity { Name = "beam", RootComponent = new TransformComponent() };
        var occluder = new CameraOccluderComponent();
        entity.AddComponent(occluder);

        occluder.TargetClearance = value;
        occluder.TargetClearance = value;
        occluder.FadeInSeconds = value;

        Assert.Equal(CameraOccluderComponent.DefaultTargetClearance, occluder.TargetClearance);
        Assert.Equal(CameraOccluderComponent.DefaultFadeInSeconds, occluder.FadeInSeconds);
        Assert.Equal(2, _logger.Warnings.Count);
        Assert.Contains("'beam'", _logger.Warnings[0]);
        Assert.Contains("target_clearance", _logger.Warnings[0]);
        Assert.Contains("fade_in_seconds", _logger.Warnings[1]);
    }

    [Fact]
    public void AnUnknownEnumValue_GoesBackToItsDefault()
    {
        var entity = new Entity { Name = "beam", RootComponent = new TransformComponent() };
        var occluder = new CameraOccluderComponent();
        entity.AddComponent(occluder);

        occluder.Response = (CameraOccluderResponse)7;
        occluder.Test = (CameraOccluderTest)9;

        Assert.Equal(CameraOccluderResponse.Hide, occluder.Response);
        Assert.Equal(CameraOccluderTest.Triangles, occluder.Test);
        Assert.Equal(2, _logger.Warnings.Count);
    }

    [Fact]
    public void AnInvalidValueReadBeforeTheEntity_IsReportedWhenTheComponentJoinsAWorld()
    {
        // A saved entity whose file was edited by hand: the values are read before the components have their entity.
        var saved = new Entity { Name = "beam", RootComponent = new TransformComponent() };
        saved.AddComponent(new CameraOccluderComponent());
        saved.AddComponent(new CameraOcclusionTargetComponent());
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(saved, node);
        node["components"]![0]!["camera_radius"] = -2f;
        node["components"]![1]!["offset"]!["x"] = float.NaN;
        Assert.Empty(_logger.Warnings);
        var entity = new Entity();
        entity.Load(node);
        var occluder = Assert.Single(entity.Components.OfType<CameraOccluderComponent>());
        var target = Assert.Single(entity.Components.OfType<CameraOcclusionTargetComponent>());
        Assert.Equal(0f, occluder.CameraRadius);
        Assert.Equal(Vector3.Zero, target.Offset);

        var world = new World();
        occluder.InitializeWithWorld(world);
        target.InitializeWithWorld(world);
        occluder.InitializeWithWorld(world);

        Assert.Equal(2, _logger.Warnings.Count(warning => warning.Contains("'beam'")));
        Assert.Contains(_logger.Warnings, warning => warning.Contains("camera_radius"));
        Assert.Contains(_logger.Warnings, warning => warning.Contains("offset"));
    }
}
