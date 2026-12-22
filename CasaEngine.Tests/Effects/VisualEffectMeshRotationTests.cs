using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The rotation track of a mesh element, read at each step of a game-driven clock (ADR-0357).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static readonly Vector3 BaseDegrees = new(10f, 20f, 30f);
    private static readonly Vector3 TurnDegrees = new(360f, 180f, 90f);

    /// <summary>
    /// O2: the angles are composed as the column-vector matrix M = Ry · Rx · Rz, Z applied first to a vertex, then X, then Y. The
    /// matrix is written out here from the three elementary rotations, in double precision, without the engine.
    /// </summary>
    [Theory]
    [InlineData(0f, 0f, 0f)]
    [InlineData(90f, 0f, 0f)]
    [InlineData(0f, 90f, 0f)]
    [InlineData(0f, 0f, 90f)]
    [InlineData(10f, 20f, 30f)]
    [InlineData(-45f, 135f, 60f)]
    [InlineData(337.5f, 168.75f, 84.375f)]
    [InlineData(200f, 270f, 359f)]
    [InlineData(400f, -190f, 725f)]
    public void Rotation_IsComposedAsRyRxRz_ZFirst(float x, float y, float z)
    {
        Quaternion composed = VisualEffectRuntime.ComposeRotation(new Vector3(x, y, z));
        double[,] m = Multiply(Multiply(RotationY(y), RotationX(x)), RotationZ(z));
        Vector3[] vertices = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, Vector3.Normalize(new Vector3(1f, -2f, 3f))];
        foreach (Vector3 vertex in vertices)
        {
            Vector3 actual = Vector3.Transform(vertex, composed);
            double ex = m[0, 0] * vertex.X + m[0, 1] * vertex.Y + m[0, 2] * vertex.Z;
            double ey = m[1, 0] * vertex.X + m[1, 1] * vertex.Y + m[1, 2] * vertex.Z;
            double ez = m[2, 0] * vertex.X + m[2, 1] * vertex.Y + m[2, 2] * vertex.Z;
            Assert.InRange(actual.X, ex - 1e-6, ex + 1e-6);
            Assert.InRange(actual.Y, ey - 1e-6, ey + 1e-6);
            Assert.InRange(actual.Z, ez - 1e-6, ez + 1e-6);
        }
    }

    [Theory]
    [InlineData(EffectTrackInterpolation.Linear)]
    [InlineData(EffectTrackInterpolation.Step)]
    [InlineData(EffectTrackInterpolation.Ease)]
    public void RotationTrack_IsReadAtEachStep_AndAddedToTheFixedRotation(EffectTrackInterpolation interpolation)
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.RotationDegrees = BaseDegrees;
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, Turn(interpolation)));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(3.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        for (int step = 0; step <= 6; step++)
        {
            double t = Math.Min(step / (double)Rate, 1.0);
            double weight = interpolation switch
            {
                EffectTrackInterpolation.Step => t >= 1.0 ? 1.0 : 0.0,
                EffectTrackInterpolation.Ease => EffectTrack.EaseWeight(t),
                _ => t,
            };
            AssertSameRotation(VisualEffectRuntime.ComposeRotation(BaseDegrees + TurnDegrees * (float)weight), element.RootComponent!.LocalOrientation);
            director.Step();
        }
    }

    [Fact]
    public void RotationTrack_IsMultipliedByItsParameter()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        EffectTrack track = Turn(EffectTrackInterpolation.Linear);
        track.ScaleByParameter = "turn";
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, track));
        VisualEffectAsset effect = Effect(3.0, mesh);
        effect.Parameters.Add(new VisualEffectParameter("turn", 1f));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(effect, parameters: new Dictionary<string, float> { ["turn"] = 0.5f }) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        director.Step();
        AssertSameRotation(VisualEffectRuntime.ComposeRotation(TurnDegrees * 0.125f), element.RootComponent!.LocalOrientation);
    }

    /// <summary>
    /// With <c>inherit_bone_rotation</c>, the rotation of the element is applied before that of the bone. A second mesh on the same
    /// anchor without rotation gives the rotation of the bone. With <c>follow: false</c> (R2) the anchor keeps the rotation it read at
    /// the start, and the track still turns the element at every step.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RotationTrack_IsAppliedBeforeTheRotationOfTheBone_AtEveryStep(bool follow)
    {
        var fixture = new Fixture();
        var actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        var pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHandPose(actor, pose, Vector3.UnitX, Vector3.UnitY);
        VisualEffectMeshElement turning = Mesh(fixture, 0.0, null);
        turning.RotationDegrees = BaseDegrees;
        turning.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", InheritBoneRotation = true, Follow = follow };
        turning.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, Turn(EffectTrackInterpolation.Linear)));
        VisualEffectMeshElement still = Mesh(fixture, 0.0, null);
        still.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", InheritBoneRotation = true, Follow = follow };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(3.0, turning, still)) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();
        Quaternion startBone = elements[1].RootComponent!.LocalOrientation;

        for (int step = 0; step <= 4; step++)
        {
            Quaternion bone = elements[1].RootComponent!.LocalOrientation;
            if (!follow)
            {
                AssertSameRotation(startBone, bone);
            }

            Quaternion element = VisualEffectRuntime.ComposeRotation(BaseDegrees + TurnDegrees * (step / (float)Rate));
            AssertSameRotation(Quaternion.Concatenate(element, bone), elements[0].RootComponent!.LocalOrientation);

            // The bone turns on: a followed anchor turns with it, a kept one does not.
            SetHandPose(actor, pose, Vector3.UnitX, step % 2 == 0 ? Vector3.UnitZ : Vector3.UnitX);
            director.Step();
        }

        Assert.Equal(!follow, QuaternionsMatch(startBone, elements[1].RootComponent!.LocalOrientation));
    }

    [Fact]
    public void RotationTrack_OnTheWorldTime_FollowsTheElapsedTime()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, Turn(EffectTrackInterpolation.Linear)));
        CutsceneDirector director = fixture.World.CutsceneDirector;
        Assert.True(director.PlayEffect(Effect(3.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        director.AdvanceEffects(0.3f);
        AssertSameRotation(VisualEffectRuntime.ComposeRotation(TurnDegrees * 0.3f), element.RootComponent!.LocalOrientation);
    }

    [Fact]
    public void RotationTrack_AllocatesNothingOver200Steps()
    {
        var fixture = new Fixture();
        var actor = fixture.AddActor("Actor");
        var pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHandPose(actor, pose, Vector3.UnitX, Vector3.UnitY);
        VisualEffectMeshElement onBone = Mesh(fixture, 0.0, null);
        onBone.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", InheritBoneRotation = true };
        onBone.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, Turn(EffectTrackInterpolation.Ease)));
        VisualEffectMeshElement free = Mesh(fixture, 0.0, null);
        free.RotationDegrees = BaseDegrees;
        free.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, Turn(EffectTrackInterpolation.Linear)));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, onBone, free)) > 0, director.LastEffectFailure);
        for (int step = 0; step < 4; step++)
        {
            director.Step();
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            director.Step();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static EffectTrack Turn(EffectTrackInterpolation interpolation)
    {
        var track = new EffectTrack(EffectTrackKind.Vector3, interpolation);
        track.AddVectorKey(0.0, Vector3.Zero);
        track.AddVectorKey(1.0, TurnDegrees);
        return track;
    }

    private static bool QuaternionsMatch(Quaternion expected, Quaternion actual)
        => Math.Abs(Quaternion.Dot(Quaternion.Normalize(expected), Quaternion.Normalize(actual))) >= 1f - 1e-6f;

    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
        => Assert.True(QuaternionsMatch(expected, actual), $"Expected {expected}, got {actual}.");

    private static double[,] RotationX(double degrees)
    {
        double a = degrees * Math.PI / 180.0;
        return new[,] { { 1.0, 0.0, 0.0 }, { 0.0, Math.Cos(a), -Math.Sin(a) }, { 0.0, Math.Sin(a), Math.Cos(a) } };
    }

    private static double[,] RotationY(double degrees)
    {
        double a = degrees * Math.PI / 180.0;
        return new[,] { { Math.Cos(a), 0.0, Math.Sin(a) }, { 0.0, 1.0, 0.0 }, { -Math.Sin(a), 0.0, Math.Cos(a) } };
    }

    private static double[,] RotationZ(double degrees)
    {
        double a = degrees * Math.PI / 180.0;
        return new[,] { { Math.Cos(a), -Math.Sin(a), 0.0 }, { Math.Sin(a), Math.Cos(a), 0.0 }, { 0.0, 0.0, 1.0 } };
    }

    private static double[,] Multiply(double[,] left, double[,] right)
    {
        var result = new double[3, 3];
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++)
            {
                for (int k = 0; k < 3; k++)
                {
                    result[row, column] += left[row, k] * right[k, column];
                }
            }
        }

        return result;
    }
}

/// <summary>The rotation track of a mesh drawn at the render time of a clock (ADR-0351, ADR-0357).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectMeshRotationRenderClockTests
{
    [Fact]
    public void RotationTrack_IsDrawnBySlerpBetweenTwoSteps()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, Vector3.Zero);
        track.AddVectorKey(1.0, new Vector3(0f, 150f, 0f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, track));
        Entity element = scene.PlayOne(mesh);
        Assert.Same(scene.Clock, element.RootComponent!.RenderInterpolationClock);

        scene.Frame();
        scene.Frame();
        Quaternion stepOne = VisualEffectRuntime.ComposeRotation(new Vector3(0f, 10f, 0f));
        Quaternion stepTwo = VisualEffectRuntime.ComposeRotation(new Vector3(0f, 20f, 0f));
        Assert.True(Quaternion.Dot(stepTwo, element.RootComponent.LocalOrientation) >= 1f - 1e-6f);

        // After the commit of step 2 the clock draws from step 1 (P) to step 2 (L): half way, the slerp of the two.
        scene.Clock.Advance(scene.Clock.IntervalSeconds / 2d);
        Assert.Equal(0.5f, scene.Clock.Alpha, 5);
        scene.Drawn(() =>
        {
            // The element has no scale: the rotation part of its drawn matrix is its orientation.
            Quaternion drawn = Quaternion.CreateFromRotationMatrix(element.RootComponent.WorldMatrixWithScale);
            Quaternion expected = Quaternion.Slerp(stepOne, stepTwo, (float)scene.Clock.Alpha);
            Assert.True(Math.Abs(Quaternion.Dot(expected, drawn)) >= 1f - 1e-5f, $"Expected {expected}, got {drawn}.");
            Assert.False(Math.Abs(Quaternion.Dot(stepTwo, drawn)) >= 1f - 1e-6f);
        });
    }
}
