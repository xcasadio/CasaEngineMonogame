using System.Reflection;
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a character controller (ADR-0402): its modes and all its settings are properties, a write is one entry of the
/// history, and a value the settings refuse changes nothing. The editor history is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CharacterControllerComponentEditorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "character-controller-editor-tests");

    private readonly CharacterControllerComponent _component = new();

    public CharacterControllerComponentEditorTests() => EditorHistoryService.Current.Remove(Context);

    public void Dispose()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    [Fact]
    public void Every_setting_has_one_row()
    {
        var names = new List<string>();
        void Collect(IEnumerable<InspectorNode> nodes)
        {
            foreach (var node in nodes)
            {
                if (node.Property != null)
                {
                    names.Add(node.Name);
                }

                Collect(node.Children);
            }
        }

        Collect(Tree().Roots);
        foreach (var property in typeof(CharacterControllerSettings).GetProperties(BindingFlags.Instance | BindingFlags.Public).Where(p => p.SetMethod is { IsPublic: true }))
        {
            Assert.Single(names, property.Name);
        }

        Assert.Single(names, nameof(CharacterControllerComponent.MovementMode));
        Assert.Single(names, nameof(CharacterControllerComponent.ControlMode));
    }

    [Fact]
    public void A_flying_speed_is_written_and_undone()
    {
        var speed = Property<float>("Flying/MaxFlyingSpeed");
        Assert.Equal(5f, speed.GetValue());

        Assert.True(speed.TrySetValue(746f));
        Assert.Equal(746f, _component.Settings.MaxFlyingSpeed);
        Assert.True(speed.CanResetToDefault);

        Undo();
        Assert.Equal(5f, _component.Settings.MaxFlyingSpeed);
        Assert.Equal(5f, speed.GetValue());
    }

    [Theory]
    [InlineData("Collision/Radius", 0f)]
    [InlineData("Collision/Height", 0.1f)]
    [InlineData("Flying/FlyingAcceleration", -1f)]
    [InlineData("Flying/MaxFlyingSpeed", float.NaN)]
    [InlineData("Movement/MaxSlopeAngle", 90f)]
    [InlineData("Dash/DashSpeed", float.PositiveInfinity)]
    public void A_refused_value_changes_nothing_and_says_why(string id, float value)
    {
        var property = Property<float>(id);
        var before = property.GetValue();

        Assert.False(property.TrySetValue(value));
        Assert.Equal(before, property.GetValue());
        Assert.False(string.IsNullOrEmpty(property.ErrorMessage));
        _component.Settings.Validate();
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());

        Assert.True(property.TrySetValue(before + 0.01f));
        Assert.True(string.IsNullOrEmpty(property.ErrorMessage));
    }

    [Fact]
    public void An_unknown_collision_profile_is_refused()
    {
        var profile = Property<string>("Collision/ProfileName");

        Assert.False(profile.TrySetValue(" "));
        Assert.False(profile.TrySetValue("Pwan"));
        Assert.Equal("Pawn", _component.Settings.ProfileName);
        Assert.Contains("Pwan", profile.ErrorMessage);
        Assert.True(profile.TrySetValue("WorldStatic"));
        Assert.Equal("WorldStatic", _component.Settings.ProfileName);
    }

    [Fact]
    public void The_modes_are_written_and_undone()
    {
        var mode = Property<CharacterMovementMode>("Movement/MovementMode");
        Assert.True(mode.TrySetValue(CharacterMovementMode.Flying));
        Assert.Equal(CharacterMovementMode.Flying, _component.MovementMode);
        Undo();
        Assert.Equal(CharacterMovementMode.Walking, _component.MovementMode);

        Assert.True(Property<CharacterControlMode>("Movement/ControlMode").TrySetValue(CharacterControlMode.AI));
        Assert.Equal(CharacterControlMode.AI, _component.ControlMode);
    }

    [Fact]
    public void Nothing_is_written_during_a_play_session()
    {
        EditorHistoryService.Current.IsSuspended = true;
        Assert.False(Property<float>("Dash/DashSpeed").TrySetValue(4f));
        Assert.Equal(0f, _component.Settings.DashSpeed);
    }

    private InspectorTree Tree()
    {
        var editor = ComponentEditorRegistry.Create(null!, _component, historyContext: Context);
        Assert.IsType<CharacterControllerComponentEditor>(editor);
        return editor.BuildTree();
    }

    private IInspectorProperty<T> Property<T>(string id)
    {
        Assert.True(Tree().TryFind(id, out var node), id);
        return Assert.IsAssignableFrom<IInspectorProperty<T>>(node.Property);
    }

    private static void Undo()
    {
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
    }
}
