using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0599: the gizmo settings of the toolbar show what the controller holds and write what is chosen.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GizmoToolbarTests : IDisposable
{
    private readonly World _world = new() { Name = "Level" };
    private readonly ViewportSelectionRig _rig;
    private readonly GizmoSettingsToolbar _toolbar;
    private GizmoPreferences _kept = new();

    public GizmoToolbarTests()
    {
        _rig = new ViewportSelectionRig(_world);
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(800, 600);
        var window = new MGWindow(desktop, 0, 0, 800, 100);
        _toolbar = new GizmoSettingsToolbar(
            window,
            _rig.Controller,
            (_, _, toggled) =>
            {
                var button = new MGToggleButton(window);
                button.OnCheckStateChanged += (_, args) => toggled(args.NewValue);
                return button;
            },
            null!,
            change =>
            {
                _kept = change(_kept);
                _rig.Controller.ApplyPreferences(_kept);
            });
        _rig.Controller.SettingsChanged += _toolbar.Synchronize;
        _toolbar.Synchronize();
    }

    public void Dispose() => _rig.Dispose();

    private void Press(params Keys[] keys)
    {
        Frame();
        Frame(keys);
        Frame();
    }

    private void Frame(params Keys[] keys)
        => _rig.Controller.Update(
            new GameTime(),
            default(ViewInputContext) with { KeyboardState = new KeyboardState(keys) },
            receivesInput: true,
            isKeyboardFocused: true,
            _rig.Camera,
            _rig.Surface,
            _world);

    [Fact]
    public void TheToolbar_ShowsTheStartingSettings()
    {
        Assert.False(_toolbar.SnapButton.IsChecked);
        Assert.False(_toolbar.GridButton.IsChecked);
        Assert.Equal("5", _toolbar.MoveStep.SelectedItem);
        Assert.Equal("30", _toolbar.RotateStep.SelectedItem);
        Assert.Equal("0.5", _toolbar.ScaleStep.SelectedItem);
        Assert.Equal("Selection", _toolbar.Pivot.SelectedItem);
    }

    [Fact]
    public void TheKeysIAndP_ChangeTheToolbar()
    {
        Press(Keys.I);
        Assert.True(_toolbar.SnapButton.IsChecked);

        Press(Keys.P);
        Assert.Equal("Origin", _toolbar.Pivot.SelectedItem);
    }

    [Fact]
    public void ChoosingInTheToolbar_ReachesTheGizmo()
    {
        _toolbar.SnapButton.IsChecked = true;
        _toolbar.GridButton.IsChecked = true;
        _toolbar.Pivot.SelectedItem = "Object";
        _toolbar.MoveStep.SelectedItem = "0.25";
        _toolbar.RotateStep.SelectedItem = "45";
        _toolbar.ScaleStep.SelectedItem = "0.1";

        var gizmo = _rig.Controller.Gizmo;
        Assert.True(gizmo.SnapEnabled);
        Assert.True(gizmo.SnapToGrid);
        Assert.Equal(PivotType.ObjectCenter, gizmo.Pivot);
        Assert.Equal(0.25f, gizmo.TranslationStep);
        Assert.Equal(45f, gizmo.RotationStep);
        Assert.Equal(0.1f, gizmo.ScaleStep);
        Assert.Equal(0.25f, _kept.TranslationStep);
    }

    [Fact]
    public void AStepTypedInThePreferences_IsListedWithTheOfferedOnes()
    {
        _rig.Controller.ApplyPreferences(new GizmoPreferences { TranslationStep = 2.5f });

        Assert.Equal("2.5", _toolbar.MoveStep.SelectedItem);
        Assert.Equal(new GizmoPreferences(), _kept);
    }

    [Fact]
    public void InLocalSpace_TheGridButtonIsDisabled()
    {
        _rig.Controller.ActiveMode = GizmoMode.Translate;
        _rig.Controller.SnapEnabled = true;
        _rig.Controller.ActiveSpace = TransformSpace.Local;
        _toolbar.Synchronize();

        Assert.False(_toolbar.GridButton.IsEnabled);

        _rig.Controller.ActiveSpace = TransformSpace.World;
        _toolbar.Synchronize();

        Assert.True(_toolbar.GridButton.IsEnabled);
    }

    [Fact]
    public void WithoutSnap_TheGridButtonIsDisabled()
    {
        _rig.Controller.ActiveMode = GizmoMode.Translate;
        _toolbar.Synchronize();
        Assert.False(_toolbar.GridButton.IsEnabled);

        _rig.Controller.SnapEnabled = true;

        Assert.True(_toolbar.GridButton.IsEnabled);
    }

    [Theory]
    [InlineData(GizmoMode.Rotate)]
    [InlineData(GizmoMode.NonUniformScale)]
    [InlineData(GizmoMode.UniformScale)]
    public void OutsideAMove_TheGridButtonIsDisabled(GizmoMode mode)
    {
        _rig.Controller.SnapEnabled = true;
        _rig.Controller.ActiveMode = mode;
        _toolbar.Synchronize();

        Assert.False(_toolbar.GridButton.IsEnabled);
    }

    [Fact]
    public void TheSizeOfThePreferences_ChangesTheLengthOfTheGizmo()
    {
        _rig.Controller.ApplyPreferences(new GizmoPreferences { Size = 150f });

        Assert.Equal(150f, _rig.Controller.Gizmo.Size);
    }
}
