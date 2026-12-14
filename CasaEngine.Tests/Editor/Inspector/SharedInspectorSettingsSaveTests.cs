using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Inspector;
using CasaEngine.Engine.Environment;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The shared inspector settings are written by the editor, without any entity panel: a second after the last change, and at once
/// when the editor closes (ADR-0318, D4). The project path is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SharedInspectorSettingsSaveTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-inspector-settings-" + Guid.NewGuid().ToString("N"));

    public SharedInspectorSettingsSaveTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private string SettingsPath => EditorInspectorSettings.GetPath(_projectDirectory);

    [Fact]
    public void A_Change_Is_Written_A_Second_After_The_Last_One_Without_An_Entity_Panel()
    {
        EditorInspectorSettings settings = EntityDetailsPanel.GetSharedInspectorSettings();
        settings.SetLabelColumnWidth("test", 180);

        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(10_000);
        Assert.False(File.Exists(SettingsPath));

        // Another change restarts the delay.
        settings.SetLabelColumnWidth("test", 190);
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(10_500);
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(11_400);
        Assert.False(File.Exists(SettingsPath));

        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(11_600);
        Assert.True(File.Exists(SettingsPath));
        Assert.False(settings.IsDirty);
        Assert.True(EditorInspectorSettings.Load(_projectDirectory).TryGetLabelColumnWidth("test", out int width));
        Assert.Equal(190, width);
    }

    [Fact]
    public void Closing_The_Editor_Writes_A_Change_Before_The_Delay()
    {
        EditorInspectorSettings settings = EntityDetailsPanel.GetSharedInspectorSettings();
        settings.SetLabelColumnWidth("test", 210);
        EntityDetailsPanel.SaveSharedInspectorSettingsWhenDue(20_000);
        Assert.False(File.Exists(SettingsPath));

        EntityDetailsPanel.SaveSharedInspectorSettings();

        Assert.False(settings.IsDirty);
        Assert.True(EditorInspectorSettings.Load(_projectDirectory).TryGetLabelColumnWidth("test", out int width));
        Assert.Equal(210, width);
    }
}
