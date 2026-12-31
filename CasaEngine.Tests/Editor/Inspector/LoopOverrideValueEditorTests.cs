using CasaEngine.Editor.Inspector;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The Looping row of a particle component: From effect, Loop or Once (ADR-0584).</summary>
public sealed class LoopOverrideValueEditorTests
{
    [Fact]
    public void The_Three_Choices_Show_And_Write_The_Override()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 480);
        desktop.Windows.Add(window);
        var component = new ParticleSystemComponent();
        var property = typeof(ParticleSystemComponent).GetProperty(nameof(ParticleSystemComponent.LoopingOverride))!;
        var row = new InspectorProperty<bool?>(() => component.LoopingOverride, value =>
        {
            component.LoopingOverride = value;
            return true;
        }).WithEditorKey(EditorInspectorOptions.LoopOverrideEditorKey);
        var editor = Assert.IsType<LoopOverrideValueEditor>(
            EditorInspectorOptions.CreateEditorRegistry().Resolve(row)(window));
        editor.Bind(row);
        editor.Refresh(force: true);

        Assert.Equal(LoopOverrideValueEditor.FromEffect, editor.Combo.SelectedItem);
        editor.Combo.SelectedItem = LoopOverrideValueEditor.Once;
        Assert.False(component.LoopingOverride);
        editor.Combo.SelectedItem = LoopOverrideValueEditor.Loop;
        Assert.True(component.LoopingOverride);
        editor.Combo.SelectedItem = LoopOverrideValueEditor.FromEffect;
        Assert.Null(component.LoopingOverride);
        Assert.Equal(EditorInspectorOptions.LoopOverrideEditorKey, EditorInspectorOptions.GetEditorKey(property));
    }
}
