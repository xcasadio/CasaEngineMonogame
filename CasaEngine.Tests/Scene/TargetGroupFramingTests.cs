using System;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>The framing of a group of spheres by its size on screen, checked through the real projection of the camera.</summary>
public sealed class TargetGroupFramingTests
{
    private const int Height = 720;

    private sealed class View
    {
        public float Aspect = 16f / 9f;
        public float FieldOfView = MathHelper.PiOver4;
        public Vector2 PictureOffset = Vector2.Zero;
        public Vector2 PictureScale = Vector2.One;
        public Vector2 Size = new(0.8f, 0.6f);
        public Vector2 Position = Vector2.Zero;
        public Quaternion Orientation = Quaternion.Identity;
        public float Min = 0.1f;
        public float Max = 100000f;

        public (Vector3 Target, float Distance) Solve(params FramedSphere[] spheres)
        {
            var window = FramingWindow.Create(FieldOfView, Aspect, PictureOffset, PictureScale, Size, Position);
            TargetGroupFraming.Solve(spheres, Orientation, window, Min, Max, out Vector3 target, out float distance);
            return (target, distance);
        }

        /// <summary>The box the spheres cover on the picture, in fractions, y down, measured on many points of their surface.</summary>
        public (float Left, float Top, float Right, float Bottom) Measure(Vector3 target, float distance, params FramedSphere[] spheres)
        {
            var camera = new PerspectiveCameraComponent
            {
                FieldOfView = FieldOfView,
                PictureOffset = PictureOffset,
                PictureScale = PictureScale,
                FarPlane = 200000f,
                NearPlane = 0.01f,
                LocalOrientation = Orientation,
                LocalPosition = target - Vector3.Transform(Vector3.Forward, Orientation) * distance
            };
            camera.OnScreenResized((int)MathF.Round(Height * Aspect), Height);
            Matrix viewProjection = camera.ViewMatrix * camera.ProjectionMatrix;
            float left = float.MaxValue, top = float.MaxValue, right = float.MinValue, bottom = float.MinValue;
            foreach (FramedSphere sphere in spheres)
            {
                for (int turn = 0; turn < 360; turn++)
                {
                    for (int tilt = -90; tilt <= 90; tilt++)
                    {
                        (float sinTurn, float cosTurn) = MathF.SinCos(MathHelper.ToRadians(turn));
                        (float sinTilt, float cosTilt) = MathF.SinCos(MathHelper.ToRadians(tilt));
                        var point = sphere.Center + sphere.Radius * new Vector3(cosTurn * cosTilt, sinTilt, sinTurn * cosTilt);
                        Vector4 clip = Vector4.Transform(new Vector4(point, 1f), viewProjection);
                        float x = 0.5f + clip.X / clip.W * 0.5f;
                        float y = 0.5f - clip.Y / clip.W * 0.5f;
                        left = MathF.Min(left, x);
                        right = MathF.Max(right, x);
                        top = MathF.Min(top, y);
                        bottom = MathF.Max(bottom, y);
                    }
                }
            }

            return (left, top, right, bottom);
        }
    }

    [Fact]
    public void TwoTargetsAtTheSameDepth_TouchTheOppositeEdgesOfTheWindow()
    {
        var view = new View();
        FramedSphere[] group = [new(new Vector3(-10f, 0f, 0f), 1f), new(new Vector3(10f, 0f, 0f), 1f)];

        var (target, distance) = view.Solve(group);
        var box = view.Measure(target, distance, group);

        Assert.Equal(0.1f, box.Left, 1e-3f);
        Assert.Equal(0.9f, box.Right, 1e-3f);
        Assert.Equal(0f, target.X, 1e-3f);
        Assert.Equal(0f, target.Y, 1e-3f);
    }

    [Fact]
    public void TargetsApartInHeight_TouchTheTopAndTheBottomOfTheWindow()
    {
        var view = new View();
        FramedSphere[] group = [new(new Vector3(0f, -10f, 0f), 1f), new(new Vector3(1f, 10f, 0f), 2f)];

        var (target, distance) = view.Solve(group);
        var box = view.Measure(target, distance, group);

        Assert.Equal(0.2f, box.Top, 1e-3f);
        Assert.Equal(0.8f, box.Bottom, 1e-3f);
    }

    [Theory]
    [InlineData(4f / 3f, 0f, 0f, 1f, 1f, 0f, 0f)]
    [InlineData(16f / 9f, 0f, 0f, 1f, 1f, 0f, 0f)]
    [InlineData(4f / 3f, 0f, 0.4958f, 1f, 1f, 0f, 0.012f)]
    [InlineData(16f / 9f, 0.1f, -0.2f, 1f, 0.8f, 0.05f, -0.1f)]
    [InlineData(1f, 0f, 0f, 1.3f, 1f, -0.05f, 0.1f)]
    public void TargetsAtDifferentDepths_StayInTheWindow_AndTouchTwoOppositeEdges(
        float aspect, float offsetX, float offsetY, float scaleX, float scaleY, float positionX, float positionY)
    {
        var view = new View
        {
            Aspect = aspect,
            PictureOffset = new Vector2(offsetX, offsetY),
            PictureScale = new Vector2(scaleX, scaleY),
            Position = new Vector2(positionX, positionY),
            Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, 0.7f) * Quaternion.CreateFromAxisAngle(Vector3.Right, -0.3f)
        };
        FramedSphere[] group =
        [
            new(new Vector3(-12f, 0f, 9f), 1f),
            new(new Vector3(14f, 3f, -6f), 1.5f),
            new(new Vector3(2f, 6f, 1f), 0.5f)
        ];

        var (target, distance) = view.Solve(group);
        var box = view.Measure(target, distance, group);

        float left = 0.5f + positionX - 0.4f, right = left + 0.8f, top = 0.5f + positionY - 0.3f, bottom = top + 0.6f;
        const float tolerance = 2e-3f;
        Assert.InRange(box.Left, left - tolerance, right);
        Assert.InRange(box.Right, left, right + tolerance);
        Assert.InRange(box.Top, top - tolerance, bottom);
        Assert.InRange(box.Bottom, top, bottom + tolerance);
        bool touchesTheSides = MathF.Abs(box.Left - left) < tolerance && MathF.Abs(box.Right - right) < tolerance;
        bool touchesTopAndBottom = MathF.Abs(box.Top - top) < tolerance && MathF.Abs(box.Bottom - bottom) < tolerance;
        Assert.True(touchesTheSides || touchesTopAndBottom, box.ToString());
    }

    [Fact]
    public void AGroupSeenWithZUp_IsFramedAsTheSameGroupSeenWithYUp()
    {
        Quaternion quarterTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2);
        var orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, 0.5f) * Quaternion.CreateFromAxisAngle(Vector3.Right, -0.4f);
        FramedSphere[] group = [new(new Vector3(-5f, 1f, 2f), 1f), new(new Vector3(6f, 4f, -3f), 1f)];
        FramedSphere[] turned = [new(Vector3.Transform(group[0].Center, quarterTurn), 1f), new(Vector3.Transform(group[1].Center, quarterTurn), 1f)];

        var yUp = new View { Orientation = orientation }.Solve(group);
        var zUp = new View { Orientation = quarterTurn * orientation }.Solve(turned);

        Assert.Equal(yUp.Distance, zUp.Distance, 1e-3f);
        Assert.True(Vector3.Distance(Vector3.Transform(yUp.Target, quarterTurn), zUp.Target) < 1e-3f);
    }

    [Fact]
    public void OneTarget_IsFramedByItsRadius_AndWithoutRadiusStandsAtTheMinimum()
    {
        var view = new View { Min = 3f };
        var sphere = new FramedSphere(new Vector3(4f, 5f, 6f), 2f);

        var (target, distance) = view.Solve(sphere);
        var box = view.Measure(target, distance, sphere);
        var point = view.Solve(sphere with { Radius = 0f });

        Assert.Equal(0.2f, box.Top, 1e-3f);
        Assert.Equal(0.8f, box.Bottom, 1e-3f);
        Assert.Equal(3f, point.Distance);
        Assert.True(Vector3.Distance(sphere.Center, point.Target) < 1e-4f);
    }

    [Fact]
    public void BeyondTheMaximum_TheDistanceIsTheMaximum_AndTheGroupStaysCentred()
    {
        var view = new View { Max = 20f };
        FramedSphere[] group = [new(new Vector3(0f, 0f, 0f), 1f), new(new Vector3(100f, 0f, 0f), 1f)];

        var (target, distance) = view.Solve(group);

        Assert.Equal(20f, distance);
        Assert.Equal(50f, target.X, 1e-3f);
    }

    //  The framings of the design (decision 2): one setting for a fight seen with a vertical field of view of 26.4 degrees,
    //  16.875 degrees above the horizon, with the picture moved down by 0.4958 of its height.
    [Theory]
    [InlineData(-50f, 0f, 0f, 50f, 0f, 0f, 738f)]
    [InlineData(-200f, 0f, 0f, 200f, 0f, 0f, 1138f)]
    [InlineData(-400f, 0f, 0f, 400f, 0f, 0f, 1946f)]
    [InlineData(-480f, 0f, -480f, 480f, 0f, 480f, 2270f)]
    [InlineData(-50f, 0f, 0f, 50f, 300f, 0f, 2128f)]
    [InlineData(-200f, 0f, 0f, 200f, 768f, 0f, 3840f)]
    public void TheFramingsOfTheDesign_AreFound(float ax, float ay, float az, float bx, float by, float bz, float expected)
    {
        var view = new View
        {
            Aspect = 4f / 3f,
            FieldOfView = 2f * MathF.Atan(0.234375f),
            PictureOffset = new Vector2(0f, 0.4958f),
            Size = new Vector2(0.791f, 0.471f),
            Position = new Vector2(0f, 0.012f),
            Orientation = Quaternion.CreateFromAxisAngle(Vector3.Right, -MathHelper.ToRadians(16.875f)),
            Min = 728f,
            Max = 3840f
        };
        var lift = new Vector3(0f, 93.4f, 0f);

        var (_, distance) = view.Solve(
            new FramedSphere(new Vector3(ax, ay, az) + lift, 79f),
            new FramedSphere(new Vector3(bx, by, bz) + lift, 79f));

        Assert.InRange(distance, expected * 0.995f, expected * 1.005f);
    }

    [Fact]
    public void Solve_AllocatesNothing()
    {
        FramedSphere[] group = [new(new Vector3(-5f, 1f, 2f), 1f), new(new Vector3(6f, 4f, -3f), 1f)];
        float sum = 0f;
        for (int pass = 0; pass < 2; pass++)
        {
            long before = AllocationWindow.Start();
            for (int index = 0; index < 200; index++)
            {
                var window = FramingWindow.Create(0.8f, 1.5f, Vector2.Zero, Vector2.One, new Vector2(0.8f), Vector2.Zero);
                TargetGroupFraming.Solve(group, Quaternion.Identity, window, 1f, 100f, out _, out float distance);
                sum += distance;
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            if (pass == 1)
            {
                Assert.Equal(0, allocated);
            }
        }

        Assert.True(sum > 0f);
    }
}
