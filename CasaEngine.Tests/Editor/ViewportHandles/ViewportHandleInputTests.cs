#nullable enable
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0398: the keyboard rules of the handles and what follows a cancelled drag.</summary>
public sealed class ViewportHandleInputTests
{
    private static readonly KeyboardState None = new();
    private static readonly KeyboardState Escape = new(Keys.Escape);
    private static readonly KeyboardState Delete = new(Keys.Delete);
    private static readonly KeyboardState Insert = new(Keys.Insert);

    private static MouseState Mouse(ButtonState left, int x = 5)
        => new(x, 7, 120, left, ButtonState.Pressed, ButtonState.Released, ButtonState.Released, ButtonState.Released);

    private static ViewportEscapeStep ReadEscape(bool dragging, bool selected, bool focused = true, bool picking = true)
        => EditorViewportGizmoInput.ReadEscape(Escape, None, focused, dragging, selected, picking);

    [Fact]
    public void Escape_GoesStepByStep()
    {
        Assert.Equal(ViewportEscapeStep.CancelGesture, ReadEscape(dragging: true, selected: true));
        Assert.Equal(ViewportEscapeStep.DeselectHandle, ReadEscape(dragging: false, selected: true));
        Assert.Equal(ViewportEscapeStep.ClearSelection, ReadEscape(dragging: false, selected: false));
    }

    [Fact]
    public void Escape_WithoutFocusOrHeld_DoesNothing()
    {
        Assert.Equal(ViewportEscapeStep.None, ReadEscape(true, true, focused: false));
        Assert.Equal(ViewportEscapeStep.None, ReadEscape(false, false, picking: false));
        Assert.Equal(ViewportEscapeStep.None, EditorViewportGizmoInput.ReadEscape(Escape, Escape, true, true, true, true));
    }

    [Fact]
    public void DeleteAndInsert_ActOncePerPress()
    {
        Assert.Equal(ViewportHandleAction.DeleteId, EditorViewportGizmoInput.ReadHandleAction(Delete, None, true, true, false));
        Assert.Equal(ViewportHandleAction.InsertAfterId, EditorViewportGizmoInput.ReadHandleAction(Insert, None, true, true, false));
        Assert.Null(EditorViewportGizmoInput.ReadHandleAction(Delete, Delete, true, true, false));
        Assert.Null(EditorViewportGizmoInput.ReadHandleAction(Insert, Insert, true, true, false));
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void DeleteAndInsert_NeedTheFocusAHandleAndNoDrag(bool focused, bool selected, bool dragging)
    {
        Assert.Null(EditorViewportGizmoInput.ReadHandleAction(Delete, None, focused, selected, dragging));
        Assert.Null(EditorViewportGizmoInput.ReadHandleAction(Insert, None, focused, selected, dragging));
    }

    [Fact]
    public void AHeldDelete_StaysToTheHandles_AfterTheHandleIsGone_UntilItsRelease()
    {
        bool kept = EditorViewportGizmoInput.KeepsDeleteForHandles(Delete, false, isHandleSelected: true);
        Assert.True(kept);
        kept = EditorViewportGizmoInput.KeepsDeleteForHandles(Delete, kept, isHandleSelected: false);
        Assert.True(kept);
        kept = EditorViewportGizmoInput.KeepsDeleteForHandles(None, kept, isHandleSelected: false);
        Assert.False(kept);
        Assert.False(EditorViewportGizmoInput.KeepsDeleteForHandles(Delete, kept, isHandleSelected: false));
    }

    [Theory]
    [InlineData(GizmoMode.Rotate)]
    [InlineData(GizmoMode.NonUniformScale)]
    [InlineData(GizmoMode.UniformScale)]
    public void WithAHandle_TheOtherModesAreIgnored(GizmoMode mode)
    {
        Assert.Null(EditorViewportGizmoInput.KeepHandleMode(mode, isHandleSelected: true));
        Assert.Equal(mode, EditorViewportGizmoInput.KeepHandleMode(mode, isHandleSelected: false));
        Assert.Equal(GizmoMode.Translate, EditorViewportGizmoInput.KeepHandleMode(GizmoMode.Translate, isHandleSelected: true));
    }

    [Fact]
    public void AfterACancellation_TheButtonCountsAsReleased_UntilItReallyIs()
    {
        var gate = new ViewportLeftButtonGate();
        Assert.Equal(ButtonState.Pressed, gate.Filter(Mouse(ButtonState.Pressed), out bool blocked).LeftButton);
        Assert.False(blocked);

        gate.Close();
        for (int frame = 0; frame < 3; frame++)
        {
            MouseState held = gate.Filter(Mouse(ButtonState.Pressed, frame), out blocked);
            Assert.True(blocked);
            Assert.Equal(ButtonState.Released, held.LeftButton);
            Assert.Equal(ButtonState.Pressed, held.MiddleButton);
            Assert.Equal((frame, 7, 120), (held.X, held.Y, held.ScrollWheelValue));
        }

        // The release that ends the wait is not a click.
        gate.Filter(Mouse(ButtonState.Released), out blocked);
        Assert.True(blocked);

        Assert.Equal(ButtonState.Pressed, gate.Filter(Mouse(ButtonState.Pressed), out blocked).LeftButton);
        Assert.False(blocked);
    }

    [Fact]
    public void TheStandInOfAHandle_FollowsItsPosition_AndTheOrientationOfItsComponent()
    {
        var component = new FakeHandleComponent { Asset = new FakeHandleAsset() };
        component.Asset!.Points.Add(new Vector3(1f, 2f, 3f));
        component.Orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        var target = new FakeHandleTarget(component, component.Asset, sharesAsset: true);
        Assert.True(target.TryGetHandle(FakeHandleTarget.Point(0), out ViewportHandle handle));

        var transformable = new ViewportHandleTransformable();
        transformable.Follow(target, in handle);
        transformable.Scale = new Vector3(9f);
        transformable.Orientation = Quaternion.Identity;

        Assert.Equal(new Vector3(1f, 2f, 3f), transformable.Position);
        Assert.Equal(component.Orientation, transformable.Orientation);
        Assert.Equal(component.Forward, transformable.Forward);
        Assert.Equal(Vector3.One, transformable.Scale);
    }
}
