using CasaEngine.Editor.Inspector;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The inspector settings of a project (ADR-0308): expanded groups and label column width per inspector, in <c>.casaeditor</c>.</summary>
public sealed class EditorInspectorSettingsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-inspector-settings-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void The_Settings_Are_Saved_And_Loaded_Per_Inspector()
    {
        var settings = new EditorInspectorSettings();
        IInspectorExpansionStore entity = settings.GetExpansionStore("entity");
        entity.SetIsExpanded("LightComponent", false);
        entity.SetIsExpanded("LightComponent/Advanced", true);
        settings.SetLabelColumnWidth("entity", 210);
        settings.GetExpansionStore("material").SetIsExpanded("Surface", false);
        Assert.True(settings.IsDirty);

        settings.Save(_directory);
        Assert.False(settings.IsDirty);
        Assert.True(File.Exists(EditorInspectorSettings.GetPath(_directory)));

        EditorInspectorSettings loaded = EditorInspectorSettings.Load(_directory);
        Assert.False(loaded.IsDirty);
        Assert.True(loaded.GetExpansionStore("entity").TryGetIsExpanded("LightComponent", out bool light));
        Assert.False(light);
        Assert.True(loaded.GetExpansionStore("entity").TryGetIsExpanded("LightComponent/Advanced", out bool advanced));
        Assert.True(advanced);
        Assert.False(loaded.GetExpansionStore("entity").TryGetIsExpanded("Surface", out _));
        Assert.True(loaded.TryGetLabelColumnWidth("entity", out int width));
        Assert.Equal(210, width);
        Assert.False(loaded.TryGetLabelColumnWidth("material", out _));
    }

    [Fact]
    public void Setting_The_Same_Value_Does_Not_Make_The_Settings_Dirty()
    {
        var settings = new EditorInspectorSettings();
        settings.GetExpansionStore("entity").SetIsExpanded("Transform", true);
        settings.SetLabelColumnWidth("entity", 180);
        settings.Save(_directory);

        settings.GetExpansionStore("entity").SetIsExpanded("Transform", true);
        settings.SetLabelColumnWidth("entity", 180);

        Assert.False(settings.IsDirty);
    }

    [Fact]
    public void A_Missing_Or_Unreadable_File_Gives_Empty_Settings()
    {
        Assert.False(EditorInspectorSettings.Load(_directory).TryGetLabelColumnWidth("entity", out _));

        Directory.CreateDirectory(Path.GetDirectoryName(EditorInspectorSettings.GetPath(_directory))!);
        File.WriteAllText(EditorInspectorSettings.GetPath(_directory), "{ not json");

        EditorInspectorSettings settings = EditorInspectorSettings.Load(_directory);
        Assert.False(settings.TryGetLabelColumnWidth("entity", out _));
        Assert.False(settings.GetExpansionStore("entity").TryGetIsExpanded("Transform", out _));
    }

    [Fact]
    public void Invalid_Entries_Are_Skipped()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(EditorInspectorSettings.GetPath(_directory))!);
        File.WriteAllText(
            EditorInspectorSettings.GetPath(_directory),
            """{ "inspectors": { "entity": { "label_column_width": -4, "expanded": { "A": "yes", "B": false } }, "material": 3 } }""");

        EditorInspectorSettings settings = EditorInspectorSettings.Load(_directory);

        Assert.False(settings.TryGetLabelColumnWidth("entity", out _));
        Assert.False(settings.GetExpansionStore("entity").TryGetIsExpanded("A", out _));
        Assert.True(settings.GetExpansionStore("entity").TryGetIsExpanded("B", out bool b));
        Assert.False(b);
    }

    [Fact]
    public void A_Width_Beyond_The_Integers_Is_Skipped()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(EditorInspectorSettings.GetPath(_directory))!);
        File.WriteAllText(
            EditorInspectorSettings.GetPath(_directory),
            """{ "inspectors": { "entity": { "label_column_width": 99999999999999999999999 }, "other": { "label_column_width": 3000000000 } } }""");

        EditorInspectorSettings settings = EditorInspectorSettings.Load(_directory);

        Assert.False(settings.TryGetLabelColumnWidth("entity", out _));
        Assert.False(settings.TryGetLabelColumnWidth("other", out _));
    }

    [Fact]
    public void Saving_Without_A_Project_Folder_Does_Nothing()
    {
        var settings = new EditorInspectorSettings();
        settings.SetLabelColumnWidth("entity", 200);

        settings.SaveIfDirty(string.Empty);

        Assert.True(settings.IsDirty);
    }

    [Fact]
    public void A_Width_Must_Be_Positive()
        => Assert.Throws<ArgumentOutOfRangeException>(() => new EditorInspectorSettings().SetLabelColumnWidth("entity", 0));
}
