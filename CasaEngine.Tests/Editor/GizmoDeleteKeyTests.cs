using System.Reflection;
using System.Runtime.CompilerServices;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The host of the gizmo decides when a deletion is asked: the gizmo update does not read the Delete key.</summary>
public sealed class GizmoDeleteKeyTests
{
    [Fact]
    public void Update_WithTheDeleteKeyDown_RaisesNoDeletion()
    {
        // The constructor needs a graphics device; the update of a gizmo with no selection does not.
        var gizmo = (Gizmo)RuntimeHelpers.GetUninitializedObject(typeof(Gizmo));
        SetField(gizmo, "_isActive", true);
        SetField(gizmo, "_selection", new List<ITransformable>());

        int deletions = 0;
        gizmo.DeleteSelectionEvent += (_, _) => deletions++;

        gizmo.Update(new GameTime(), new KeyboardState(Keys.Delete), new MouseState());

        Assert.Equal(0, deletions);
    }

    private static void SetField(Gizmo gizmo, string name, object value)
    {
        FieldInfo? field = typeof(Gizmo).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(gizmo, value);
    }
}
