#nullable enable
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Tests.Editor;

/// <summary>A click in <see cref="ViewportSelectionRig"/>, through the pick of the real controller.</summary>
internal static class ViewportClickRig
{
    public static readonly ViewportPickView PickView = new(
        new Microsoft.Xna.Framework.Graphics.Viewport(0, 0, 800, 600),
        Matrix.CreateLookAt(new Vector3(0, 0, 50), Vector3.Zero, Vector3.Up),
        Matrix.CreatePerspectiveFieldOfView(1f, 800f / 600f, 0.1f, 10000f),
        new Vector3(0, 0, 50));

    public static void Click(this ViewportSelectionRig rig, bool add = false, bool remove = false, Vector2? at = null,
        ViewportPickView? view = null)
    {
        var pointer = at ?? ViewportSelectionRig.Middle;
        var mouse = new MouseState(
            (int)pointer.X, (int)pointer.Y, 0,
            ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        ViewportSelectionRig.Call(
            rig.Controller, "PickSelection",
            default(KeyboardState), mouse, new ViewportSelectionRequest(ViewportSelectionPick.OnPress, add, remove), view ?? PickView);
    }

    public static void AssertSelection(this ViewportSelectionRig rig, params Entity[] expected)
        => Xunit.Assert.Equal(expected.Select(entity => (object)entity.RootComponent!), rig.Selection);
}
