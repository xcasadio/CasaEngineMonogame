using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// A world with a perspective camera that looks down -Z from the origin, its picture follow and the entities it can follow. The field
/// of view is a quarter turn, so a point at a depth d is (x / 2d, -y / 2d) heights of the picture from the axis of the camera.
/// The asset catalogue is global state: the tests that use this rig run in <see cref="ProjectEnvironmentCollection"/>.
/// </summary>
internal sealed class PictureFollowTestRig : IDisposable
{
    public const float Depth = 10f;

    public PictureFollowTestRig(string trackJson = null, string targetName = "hero", int width = 160, int height = 90, string track = "")
    {
        Tracks = new CameraTrackTestRig(trackJson ?? CameraTrackTestRig.TrackJson([0, 1]));
        CameraEntity = new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() };
        CameraEntity.AddComponent(new CameraTrackComponent { Track = track });
        Follow = new PictureFollowCameraComponent { TargetEntityName = targetName };
        CameraEntity.AddComponent(Follow);
        World.AddEntityReferenceImmediate(new EntityReference { Entity = CameraEntity }, CameraEntity);
        Camera = (PerspectiveCameraComponent)CameraEntity.RootComponent;
        Camera.FieldOfView = MathHelper.PiOver2;
        Camera.OnScreenResized(width, height);
    }

    public CameraTrackTestRig Tracks { get; }

    public World World => Tracks.World;

    public Entity CameraEntity { get; }

    public PerspectiveCameraComponent Camera { get; }

    public CameraTrackComponent Track => CameraEntity.GetComponent<CameraTrackComponent>();

    public PictureFollowCameraComponent Follow { get; }

    public void Dispose() => Tracks.Dispose();

    /// <summary>An entity of the world that stands <paramref name="x"/> and <paramref name="y"/> heights of the picture from the axis, y down.</summary>
    public Entity AddEntity(string name, float x, float y = 0f)
    {
        var entity = new Entity { Name = name, RootComponent = new TransformComponent { LocalPosition = At(x, y) } };
        World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
        return entity;
    }

    /// <summary>The point at <see cref="Depth"/> that stands that many heights of the picture from the axis, y down.</summary>
    public static Vector3 At(float x, float y = 0f) => new(x * 2f * Depth, -y * 2f * Depth, -Depth);

    /// <summary>Where a point of the world is drawn, in heights of the window from its middle, y down.</summary>
    public Vector2 Place(Vector3 point)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1f), Camera.ViewMatrix * Camera.ProjectionMatrix);
        return new Vector2(clip.X / clip.W * 0.5f * Camera.Viewport.AspectRatio, clip.Y / clip.W * -0.5f);
    }

    public Vector2 Place(Entity entity) => Place(entity.RootComponent.Position);

    /// <summary>The point of the picture in the middle of the window, in heights from the axis, y down.</summary>
    public Vector2 Centre
        => -Camera.ShownPictureOffset * new Vector2(Camera.Viewport.AspectRatio / Camera.PictureScale.X, 1f / Camera.PictureScale.Y);

    /// <summary>What <paramref name="read"/> gives inside the render scope of <paramref name="clock"/>.</summary>
    public static T Drawn<T>(RenderInterpolationClock clock, Func<T> read)
    {
        clock.OpenRenderScope();
        try
        {
            return read();
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    public static void AssertNear(float expected, float actual, float tolerance = 1e-4f)
        => Xunit.Assert.True(MathF.Abs(expected - actual) <= tolerance, $"expected {expected}, got {actual}");

    public static void AssertNear(Vector2 expected, Vector2 actual, float tolerance = 1e-4f)
        => Xunit.Assert.True(Vector2.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");
}
