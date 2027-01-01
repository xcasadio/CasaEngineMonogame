using CasaEngine.Editor.Runtime;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0599: the gizmo block of the editor preferences.</summary>
public sealed class EditorPreferencesGizmoTests
{
    [Fact]
    public void AMissingBlock_GivesTheDefaults_WithoutAWarning()
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead("{ \"version\": 1 }", warnings.Add, out var read));

        Assert.Equal(new GizmoPreferences { Size = 100f, TranslationStep = 5f, RotationStep = 30f, ScaleStep = 0.5f }, read.Gizmo);
        Assert.Empty(warnings);
    }

    [Fact]
    public void ValuesOutOfBounds_AreClamped_WithOneWarningEach()
    {
        var warnings = new List<string>();
        const string json = "{ \"gizmo\": { \"size\": 10, \"translation_step\": 0, \"rotation_step\": 720, \"scale_step\": 9 } }";

        Assert.True(EditorPreferencesSerializer.TryRead(json, warnings.Add, out var read));

        Assert.Equal(new GizmoPreferences { Size = 50f, TranslationStep = 0.1f, RotationStep = 90f, ScaleStep = 0.5f }, read.Gizmo);
        Assert.Equal(4, warnings.Count);
    }

    [Fact]
    public void TheBlock_GoesThereAndBack()
    {
        var written = new EditorPreferences
        {
            Gizmo = new GizmoPreferences { Size = 150f, TranslationStep = 0.25f, RotationStep = 15f, ScaleStep = 0.1f },
        };

        string json = EditorPreferencesSerializer.Write(written);

        Assert.Contains("\"gizmo\"", json);
        Assert.True(EditorPreferencesSerializer.TryRead(json, null, out var read));
        Assert.Equal(written, read);
    }
}
