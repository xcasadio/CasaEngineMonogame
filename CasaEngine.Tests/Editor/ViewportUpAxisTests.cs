using CasaEngine.Editor.Runtime;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The world viewport follows the up axis of the render space of the space policy of the world: the resolution of the
/// axis, the 3d grid on its horizon, and the camera controller that gives the same axis to the navigation and the orbit.
/// </summary>
public sealed class ViewportUpAxisTests
{
    // ---- The resolution of the axis ----

    [Theory]
    [InlineData(SimulationSpacePolicyNames.Identity3d, ViewportUpAxis.Y)]
    [InlineData(SimulationSpacePolicyNames.Planar2d, ViewportUpAxis.Y)]
    [InlineData(SimulationSpacePolicyNames.TopDownElevation, ViewportUpAxis.Y)]
    [InlineData(SimulationSpacePolicyNames.Identity3dZUp, ViewportUpAxis.Z)]
    public void TheAxis_IsTheUpAxisOfTheRenderSpaceOfTheNamedPolicy(string policyName, ViewportUpAxis expected)
    {
        ViewportUpAxis axis = ViewportUpAxisResolver.Resolve(policyName, new Identity3dSimulationSpacePolicy(), out string warning);

        Assert.Equal(expected, axis);
        Assert.Null(warning);
    }

    [Fact]
    public void AnEmptyName_UsesThePolicyOfTheProject()
    {
        Assert.Equal(
            ViewportUpAxis.Y,
            ViewportUpAxisResolver.Resolve(string.Empty, new Identity3dSimulationSpacePolicy(), out string warning));
        Assert.Null(warning);

        Assert.Equal(
            ViewportUpAxis.Y,
            ViewportUpAxisResolver.Resolve(null, new Identity3dSimulationSpacePolicy(), out _));

        Assert.Equal(
            ViewportUpAxis.Z,
            ViewportUpAxisResolver.Resolve(string.Empty, new Identity3dZUpSimulationSpacePolicy(), out _));
    }

    [Fact]
    public void ANamedPolicy_WinsOverThePolicyOfTheProject()
    {
        Assert.Equal(
            ViewportUpAxis.Y,
            ViewportUpAxisResolver.Resolve(SimulationSpacePolicyNames.Identity3d, new Identity3dZUpSimulationSpacePolicy(), out _));
    }

    [Fact]
    public void AnUnknownPolicyName_KeepsYAndGivesAWarning()
    {
        ViewportUpAxis axis = ViewportUpAxisResolver.Resolve("no_such_policy", new Identity3dSimulationSpacePolicy(), out string warning);

        Assert.Equal(ViewportUpAxis.Y, axis);
        Assert.False(string.IsNullOrEmpty(warning));
        Assert.Contains("no_such_policy", warning);
    }

    [Fact]
    public void ARenderSpaceWithNeitherUpAxis_KeepsYAndGivesAWarning()
    {
        ViewportUpAxis axis = ViewportUpAxisResolver.FromRenderSpace(new SidewaysRenderSpacePolicy(), out string warning);

        Assert.Equal(ViewportUpAxis.Y, axis);
        Assert.False(string.IsNullOrEmpty(warning));
    }

    [Fact]
    public void NoPolicy_KeepsY()
    {
        Assert.Equal(ViewportUpAxis.Y, ViewportUpAxisResolver.FromRenderSpace(null, out string warning));
        Assert.Null(warning);
    }

    // ---- The grid on the horizon ----

    [Fact]
    public void TheYUpGrid_LiesOnTheXzPlaneAtYZero_WithTheSameLinesAsBefore()
    {
        VertexPositionColor[] lines = GridComponent.BuildLines(ViewportUpAxis.Y);

        Assert.Equal(50 * 8 + 4, lines.Length);
        foreach (VertexPositionColor vertex in lines)
        {
            Assert.Equal(0f, vertex.Position.Y);
        }

        // The first lines and the axes, as the grid always wrote them.
        Assert.Equal(new Vector3(50, 0, 50), lines[0].Position);
        Assert.Equal(new Vector3(50, 0, -50), lines[1].Position);
        Assert.Equal(new Vector3(-50, 0, 50), lines[2].Position);
        Assert.Equal(new Vector3(50, 0, 50), lines[4].Position);
        Assert.Equal(new Vector3(-50, 0, 50), lines[5].Position);
        Assert.Equal(new Vector3(-50, 0, 0), lines[lines.Length - 4].Position);
        Assert.Equal(new Vector3(50, 0, 0), lines[lines.Length - 3].Position);
        Assert.Equal(new Vector3(0, 0, 50), lines[lines.Length - 2].Position);
        Assert.Equal(new Vector3(0, 0, -50), lines[lines.Length - 1].Position);
        Assert.Equal(Color.DarkBlue, lines[0].Color);
    }

    [Fact]
    public void TheZUpGrid_LiesOnTheXyPlaneAtZZero()
    {
        VertexPositionColor[] lines = GridComponent.BuildLines(ViewportUpAxis.Z);

        Assert.Equal(50 * 8 + 4, lines.Length);
        foreach (VertexPositionColor vertex in lines)
        {
            Assert.Equal(0f, vertex.Position.Z);
        }
    }

    [Fact]
    public void TheZUpGrid_IsTheYUpGridWithTheYAndZCoordinatesExchanged()
    {
        VertexPositionColor[] yUp = GridComponent.BuildLines(ViewportUpAxis.Y);
        VertexPositionColor[] zUp = GridComponent.BuildLines(ViewportUpAxis.Z);

        Assert.Equal(yUp.Length, zUp.Length);
        for (int i = 0; i < yUp.Length; i++)
        {
            Assert.Equal(new Vector3(yUp[i].Position.X, yUp[i].Position.Z, yUp[i].Position.Y), zUp[i].Position);
            Assert.Equal(yUp[i].Color, zUp[i].Color);
        }
    }

    // ---- The controller gives the same axis to the navigation and to the orbit ----

    [Fact]
    public void TheController_IsYUpByDefault()
    {
        var controller = new EditorViewportCameraController();

        Assert.Equal(ViewportUpAxis.Y, controller.UpAxis);
        Assert.Equal(ViewportUpAxis.Y, controller.CreateNavigationState().UpAxis);
        Assert.Equal(ViewportUpAxis.Y, controller.CreateOrbitComponent().UpAxis);
    }

    [Theory]
    [InlineData(ViewportUpAxis.Y)]
    [InlineData(ViewportUpAxis.Z)]
    public void TheNavigationState_AndTheOrbit_ReceiveTheSameAxis(ViewportUpAxis axis)
    {
        var controller = new EditorViewportCameraController { UpAxis = axis };
        controller.SetState(0.7f, -0.4f, 12f, new Vector3(1f, 2f, 3f));

        ViewportCameraState state = controller.CreateNavigationState();
        OrbitCameraComponent orbit = controller.CreateOrbitComponent();

        Assert.Equal(axis, state.UpAxis);
        Assert.Equal(axis, orbit.UpAxis);
        Assert.Equal(controller.Target, state.Pivot);
        Assert.Equal(controller.Yaw, state.Yaw);
        Assert.Equal(controller.Pitch, state.Pitch);

        // The camera looks along the same direction in the gestures and in the pose.
        Assert.Equal(state.Forward.X, orbit.Direction.X, 4);
        Assert.Equal(state.Forward.Y, orbit.Direction.Y, 4);
        Assert.Equal(state.Forward.Z, orbit.Direction.Z, 4);
    }

    [Fact]
    public void ApplyingTheController_ToAnOrbit_SetsItsAxis()
    {
        var controller = new EditorViewportCameraController();
        var orbit = new OrbitCameraComponent();

        controller.UpAxis = ViewportUpAxis.Z;
        controller.ApplyTo(orbit);
        Assert.Equal(ViewportUpAxis.Z, orbit.UpAxis);

        controller.UpAxis = ViewportUpAxis.Y;
        controller.ApplyTo(orbit);
        Assert.Equal(ViewportUpAxis.Y, orbit.UpAxis);
    }

    [Fact]
    public void AZUpView_AtYawZeroAndPitchZero_LooksAlongPlusY()
    {
        var controller = new EditorViewportCameraController { UpAxis = ViewportUpAxis.Z };
        controller.SetState(0f, 0f, 5f, Vector3.Zero);

        Vector3 forward = controller.CreateNavigationState().Forward;

        Assert.Equal(0f, forward.X, 5);
        Assert.Equal(1f, forward.Y, 5);
        Assert.Equal(0f, forward.Z, 5);
    }

    /// <summary>A render space whose up vector leaves along +X: neither +Y nor +Z.</summary>
    private sealed class SidewaysRenderSpacePolicy : SimulationSpacePolicy
    {
        public override string Name => "sideways";

        public override Vector3 DeriveRenderPosition(Vector3 logicalPosition)
        {
            return new Vector3(logicalPosition.Y, 0f, 0f);
        }
    }
}
