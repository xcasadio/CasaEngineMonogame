using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Graphics;

/// <summary>The time of a morph clip, the keys of its channels and the blend of the shapes (ADR-0410), as pure functions.</summary>
public sealed class StaticMorphBlendTests
{
    private static StaticMorphWeights One(int target, float weight = 1f) => new([target], [weight]);

    // One shape a key, at 0, 1 and 2 seconds.
    private static StaticMorphClip Suite(AnimationInterpolationMode interpolation = AnimationInterpolationMode.Linear, double duration = 2.0)
        => new("suite", duration,
        [
            new StaticMorphChannel(["Root"], interpolation,
                [new StaticMorphKey(0.0, One(0)), new StaticMorphKey(1.0, One(1)), new StaticMorphKey(2.0, One(2))]),
        ]);

    [Theory]
    [InlineData(-1.0, false, 0.0)]
    [InlineData(1.25, false, 1.25)]
    [InlineData(7.0, false, 2.0)]
    [InlineData(1.25, true, 1.25)]
    [InlineData(2.0, true, 0.0)]
    [InlineData(1.9999999, true, 0.0)]
    [InlineData(5.5, true, 1.5)]
    [InlineData(-0.5, true, 1.5)]
    public void TheTimeOfAClip_IsHeldAtItsEnd_OrLoops(double time, bool loop, double expected)
        => Assert.Equal(expected, StaticMorphSampler.GetClipTime(Suite(), time, loop), 9);

    [Fact]
    public void AClipWithoutDuration_StaysOnItsFirstInstant()
    {
        Assert.Equal(0.0, StaticMorphSampler.GetClipTime(Suite(duration: 0.0), 3.0, loop: true));
        Assert.Equal(0.0, StaticMorphSampler.GetClipTime(Suite(duration: 0.0), 3.0, loop: false));
    }

    [Fact]
    public void ALinearChannel_GoesFromKeyToKey()
    {
        StaticMorphChannel channel = Suite().Channels[0];

        Assert.Equal(new StaticMorphSample(0, 0, 0f), StaticMorphSampler.Sample(channel, 0.0));
        Assert.Equal(new StaticMorphSample(0, 1, 0.25f), StaticMorphSampler.Sample(channel, 0.25));
        Assert.Equal(new StaticMorphSample(1, 1, 0f), StaticMorphSampler.Sample(channel, 1.0));
        Assert.Equal(new StaticMorphSample(1, 1, 0f), StaticMorphSampler.Sample(channel, 0.9999999));
        Assert.Equal(new StaticMorphSample(1, 2, 0.5f), StaticMorphSampler.Sample(channel, 1.5));
        Assert.Equal(new StaticMorphSample(2, 2, 0f), StaticMorphSampler.Sample(channel, 9.0));
    }

    [Fact]
    public void AStepChannel_ChangesWhenTheKeyIsReached()
    {
        StaticMorphChannel channel = Suite(AnimationInterpolationMode.Step).Channels[0];

        Assert.Equal(new StaticMorphSample(0, 0, 0f), StaticMorphSampler.Sample(channel, 0.999));
        Assert.Equal(new StaticMorphSample(1, 1, 0f), StaticMorphSampler.Sample(channel, 1.0));

        // Steps summed in floating point reach the key as an exact time does.
        double summed = 0.0;
        for (int step = 0; step < 30; step++)
        {
            summed += 1.0 / 30.0;
        }

        Assert.Equal(new StaticMorphSample(1, 1, 0f), StaticMorphSampler.Sample(channel, summed));
    }

    [Fact]
    public void BeforeTheFirstKey_TheFirstShapeIsShown()
    {
        var channel = new StaticMorphChannel(["Root"], AnimationInterpolationMode.Linear, [new StaticMorphKey(0.5, One(0)), new StaticMorphKey(1.0, One(1))]);

        Assert.Equal(new StaticMorphSample(0, 0, 0f), StaticMorphSampler.Sample(channel, 0.0));
        Assert.Equal(new StaticMorphSample(0, 1, 0.5f), StaticMorphSampler.Sample(channel, 0.75));
    }

    [Fact]
    public void HalfwayBetweenTwoShapes_EveryVertexIsHalfway()
    {
        StaticModelMesh mesh = CreateMesh();
        StaticMorphChannel channel = Suite().Channels[0];
        StaticMorphShape shape = StaticMorphSampler.GetShape(channel, StaticMorphSampler.Sample(channel, 0.5));

        Vector3[] positions = Positions(mesh, shape);

        Assert.Equal(new Vector3(0f, 1f, 0f), positions[0]);
        Assert.Equal(new Vector3(3f, 1f, 0f), positions[1]);
        Assert.Equal(new Vector3(0f, 1f, 1f), positions[2]);
    }

    [Fact]
    public void WeightsOutsideZeroToOne_AreNotLimited()
    {
        StaticModelMesh mesh = CreateMesh();

        Vector3[] positions = Positions(mesh, new StaticMorphShape(new StaticMorphWeights([0, 1], [-1f, 1.5f])));

        Assert.Equal(new Vector3(0f, -2f, 0f), positions[0]);
        Assert.Equal(new Vector3(1f + 1.5f * 4f, -2f, 0f), positions[1]);
    }

    [Fact]
    public void AKeyWithOneShape_GivesItsExactColours_AndABlendIsBroughtToTheLimits()
    {
        StaticModelMesh mesh = CreateMesh();

        // The base is (200, 10, 0, 255), the shape (255, 0, 100, 155).
        Assert.Equal(new Color(255, 0, 100, 155), Colors(mesh, new StaticMorphShape(One(2)))[1]);
        Assert.Equal(new Color(228, 5, 50, 205), Colors(mesh, new StaticMorphShape(default, One(2), 0.5f))[1]);
        Assert.Equal(new Color(255, 0, 200, 55), Colors(mesh, new StaticMorphShape(One(2, 2f)))[1]);
        Assert.Equal(new Color(145, 20, 0, 255), Colors(mesh, new StaticMorphShape(One(2, -1f)))[1]);
        Assert.Equal(new Color(200, 10, 0, 255), Colors(mesh, new StaticMorphShape(One(2)))[0]);
    }

    [Fact]
    public void TheBoundsOfAChannel_HoldEveryShapeOfItsKeys()
    {
        StaticModelMesh mesh = CreateMesh();
        var channel = new StaticMorphChannel(["Root"], AnimationInterpolationMode.Linear,
            [new StaticMorphKey(0.0, One(1, 10f)), new StaticMorphKey(1.0, One(0, -3f))]);

        BoundingBox bounds = mesh.GetMorphBounds(channel);

        Assert.Equal(new Vector3(0f, -6f, 0f), bounds.Min);
        Assert.Equal(new Vector3(41f, 0f, 1f), bounds.Max);
        Assert.Equal(new BoundingBox(Vector3.Zero, new Vector3(1f, 0f, 1f)), mesh.GetMorphBounds(new StaticMorphWeights()));
    }

    [Fact]
    public void EvaluatingAndBlending_AllocatesNothing()
    {
        StaticModelMesh mesh = CreateMesh();
        StaticMorphClip clip = Suite();
        StaticMorphTarget[] targets = mesh.MorphTargets.ToArray();
        VertexPositionNormalTexture[] vertices = mesh.GetVertices().ToArray();
        Color[] baseColors = mesh.GetColors().ToArray();
        var positions = new Vector3[vertices.Length];
        var work = new Vector4[vertices.Length];
        var colors = new Color[vertices.Length];
        Run(0.1);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int step = 0; step < 200; step++)
        {
            Run(step * 0.05);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Run(double time)
        {
            StaticMorphChannel channel = clip.Channels[0];
            StaticMorphShape shape = StaticMorphSampler.GetShape(channel, StaticMorphSampler.Sample(channel, StaticMorphSampler.GetClipTime(clip, time, loop: true)));
            StaticMorphBlender.BlendPositions(vertices, targets, shape, positions);
            StaticMorphBlender.BlendColors(baseColors, targets, shape, work, colors);
        }
    }

    // Three vertices; shape 0 raises them all by 2, shape 1 moves the second one by 4 along X, shape 2 changes its colour.
    private static StaticModelMesh CreateMesh()
    {
        var mesh = new StaticModelMesh { Name = "Blob" };
        mesh.SetData(
            [
                new VertexPositionNormalTexture(Vector3.Zero, Vector3.UnitY, Vector2.Zero),
                new VertexPositionNormalTexture(Vector3.UnitX, Vector3.UnitY, Vector2.UnitX),
                new VertexPositionNormalTexture(Vector3.UnitZ, Vector3.UnitY, Vector2.UnitY),
            ],
            [0u, 1u, 2u]);
        var color = new Color(200, 10, 0, 255);
        mesh.SetColors([color, color, color]);
        mesh.SetMorphTargets(
        [
            new StaticMorphTarget("rise", null, [Vector3.UnitY * 2f, Vector3.UnitY * 2f, Vector3.UnitY * 2f], null),
            new StaticMorphTarget("tip", [1], [Vector3.UnitX * 4f], null),
            new StaticMorphTarget("paint", [1], null, [new StaticMorphColorDelta(55, -10, 100, -100)]),
        ]);
        return mesh;
    }

    private static Vector3[] Positions(StaticModelMesh mesh, in StaticMorphShape shape)
    {
        var positions = new Vector3[mesh.GetVertices().Count];
        StaticMorphBlender.BlendPositions(mesh.GetVertices().ToArray(), mesh.MorphTargets.ToArray(), shape, positions);
        return positions;
    }

    private static Color[] Colors(StaticModelMesh mesh, in StaticMorphShape shape)
    {
        var colors = new Color[mesh.GetVertices().Count];
        StaticMorphBlender.BlendColors(mesh.GetColors().ToArray(), mesh.MorphTargets.ToArray(), shape, new Vector4[colors.Length], colors);
        return colors;
    }
}
