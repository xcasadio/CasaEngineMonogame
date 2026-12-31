using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The marks of the selected force in the particle preview (ADR-0439).</summary>
public sealed class ParticleForceOverlayTests
{
    private const int CrossVertices = 6;
    private const int AxisVertices = 6;
    private const int TurnVertices = 48 * 2 + 4 * 4;

    private static readonly Matrix World = Matrix.CreateScale(1, 5, 2) * Matrix.CreateRotationZ(-MathHelper.PiOver2) * Matrix.CreateTranslation(10, 0, 0);

    private static VertexPositionColor[] Fill(ParticleForce force, Matrix world)
    {
        var vertices = new VertexPositionColor[512];
        int count = EditorParticleWireOverlayRenderer.FillForce(force, world, 1f, vertices);
        Assert.All(vertices[..count], vertex => Assert.Equal(EditorParticleWireOverlayRenderer.ForceColor, vertex.Color));
        return vertices[..count];
    }

    [Theory]
    [InlineData(ParticleForceType.Attraction, ParticleForceOrigin.Point, CrossVertices)]
    [InlineData(ParticleForceType.Radial, ParticleForceOrigin.Point, CrossVertices)]
    [InlineData(ParticleForceType.Attraction, ParticleForceOrigin.Axis, CrossVertices + AxisVertices)]
    [InlineData(ParticleForceType.Radial, ParticleForceOrigin.Axis, CrossVertices + AxisVertices)]
    [InlineData(ParticleForceType.Vortex, ParticleForceOrigin.Point, CrossVertices + AxisVertices + TurnVertices)]
    [InlineData(ParticleForceType.Orbit, ParticleForceOrigin.Point, CrossVertices + AxisVertices + TurnVertices)]
    public void A_Force_Shows_Only_What_It_Reads(ParticleForceType type, ParticleForceOrigin from, int expected)
        => Assert.Equal(expected, Fill(new ParticleForce { Type = type, From = from }, Matrix.Identity).Length);

    [Fact]
    public void The_Center_And_The_Axis_Follow_The_Emitter_And_Its_Scale_Does_Not_Tilt_The_Axis()
    {
        var vertices = Fill(new ParticleForce { Type = ParticleForceType.Orbit, Center = Vector3.Up, Axis = new Vector3(0, 3, 0) }, World);
        // Up, 5 times longer, turned to +X, from an emitter at x = 10.
        Near(new Vector3(15, 0, 0), (vertices[0].Position + vertices[1].Position) / 2f);
        Near(new Vector3(14, 0, 0), vertices[CrossVertices].Position);
        Near(new Vector3(16, 0, 0), vertices[CrossVertices + 1].Position);
    }

    [Theory]
    [InlineData(90f, 1f)]
    [InlineData(-90f, -1f)]
    public void The_Arrows_Turn_As_The_Simulation_Does(float strength, float direction)
    {
        var vertices = Fill(new ParticleForce { Type = ParticleForceType.Orbit, Strength = FloatRange.Constant(strength) }, Matrix.Identity);
        for (int arrow = CrossVertices + AxisVertices + 96; arrow < vertices.Length; arrow += 4)
        {
            Vector3 tip = vertices[arrow].Position;
            Vector3 along = tip - (vertices[arrow + 1].Position + vertices[arrow + 3].Position) / 2f;
            Assert.Equal(direction, Vector3.Dot(Vector3.Normalize(along), Vector3.Normalize(Vector3.Cross(Vector3.Up, tip))), 1e-4f);
        }
    }

    [Fact]
    public void A_Force_Without_A_Turn_Or_An_Axis_Draws_No_False_Mark()
    {
        Assert.Equal(CrossVertices + AxisVertices, Fill(new ParticleForce { Type = ParticleForceType.Vortex, Strength = new FloatRange(-2f, 2f) }, Matrix.Identity).Length);
        Assert.Equal(CrossVertices, Fill(new ParticleForce { Type = ParticleForceType.Vortex, Axis = Vector3.Zero }, Matrix.Identity).Length);
    }

    [Theory]
    [InlineData(ParticleSimulationSpace.Local, 4f, -1f, 0f)]
    [InlineData(ParticleSimulationSpace.Local, -4f, 1f, 0f)]
    [InlineData(ParticleSimulationSpace.World, 4f, 0f, 1f)]
    public void A_Directional_Force_Is_An_Arrow_From_The_Emitter_The_Way_It_Pushes(ParticleSimulationSpace space, float strength, float x, float y)
    {
        // The emitter is turned from +Y to +X and mirrored along its Y, so its own up is -X of the world; the hidden centre is not read.
        Matrix mirrored = Matrix.CreateScale(1, -5, 2) * Matrix.CreateRotationZ(-MathHelper.PiOver2) * Matrix.CreateTranslation(10, 0, 0);
        var vertices = Fill(new ParticleForce { Type = ParticleForceType.Directional, Space = space, Center = Vector3.One, Strength = FloatRange.Constant(strength) }, mirrored);
        Assert.Equal(6, vertices.Length);
        Near(new Vector3(10, 0, 0), vertices[0].Position);
        Near(new Vector3(10 + x, y, 0), vertices[1].Position);
        Near(vertices[1].Position, vertices[2].Position);
        Assert.Empty(Fill(new ParticleForce { Type = ParticleForceType.Directional, Space = space, Strength = new FloatRange(-2f, 2f) }, mirrored));
        Assert.Empty(Fill(new ParticleForce { Type = ParticleForceType.Directional, Space = space, Axis = Vector3.Zero }, mirrored));
    }

    private static void Near(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");
}
