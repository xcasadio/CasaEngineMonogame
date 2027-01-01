#nullable enable
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Delete pressed on the very update where a gizmo handle is released: the move is recorded first.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoDeleteOnReleaseTests
{
    [GpuFact]
    public void Update_DeletePressedOnTheReleaseFrame_RecordsTheMoveBeforeTheDeletion()
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new GizmoParentChildGpuTests.Scene(GizmoMode.Translate, "0");
            scene.Controller.AllowDeleteSelection = true;
            bool? isMoveRecordedAtDeletion = null;
            scene.Controller.DeleteEntitiesRequested += _ =>
            {
                isMoveRecordedAtDeletion = scene.History.CanUndo;
                // The deletion empties the selection, as the editor does.
                scene.Controller.SetSelectedTransformable(null, null!);
            };
            scene.Drag();

            // Keyboard focus without the pointer: the release and the press of Delete arrive together.
            scene.Keys = [Keys.Delete];
            scene.ReceivesInput = false;
            scene.Release();

            Assert.True(isMoveRecordedAtDeletion);
        });
}
