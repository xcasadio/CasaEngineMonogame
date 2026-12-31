using System.Globalization;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>ADR-0091: per-user editor preferences, tolerant Json and a single delayed write.</summary>
public sealed class EditorPreferencesTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-editor-preferences-" + Guid.NewGuid().ToString("N"));
    private double _now;

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_directory, "sub", "editor.preferences.json");

    private EditorPreferencesStore CreateStore(List<string> warnings = null)
        => new(FilePath, () => _now, message => warnings?.Add(message));

    private static EditorPreferences Sample() => new()
    {
        Camera3d = new Camera3dPreferences
        {
            RotationSensitivity = 0.007f,
            PanSensitivity = 0.02f,
            WheelStepRatio = 0.2f,
            FlySpeed = 42f,
            FlySpeedWheelFactor = 1.5f,
            FieldOfViewRateDegrees = 90f,
            DragThresholdPixels = 6f,
            NearPlane = 0.5f,
            InvertY = true,
        },
        Camera2d = new Camera2dPreferences { PanSpeed = 2f, ZoomStepsPerNotch = 3, InvertY = true },
    };

    [Fact]
    public void Serializer_RoundTrips()
    {
        string json = EditorPreferencesSerializer.Write(Sample());

        Assert.True(EditorPreferencesSerializer.TryRead(json, null, out var read));
        Assert.Equal(Sample(), read);
    }

    [Fact]
    public void Serializer_OutputIsStableAndSnakeCase()
    {
        string first = EditorPreferencesSerializer.Write(Sample());
        string second = EditorPreferencesSerializer.Write(Sample());

        Assert.Equal(first, second);
        Assert.Contains("\"version\": 1", first);
        Assert.Contains("\"camera_3d\"", first);
        Assert.Contains("\"rotation_sensitivity\"", first);
        Assert.Contains("\"zoom_steps_per_notch\": 3", first);
        Assert.True(first.IndexOf("\"camera_3d\"", StringComparison.Ordinal) < first.IndexOf("\"camera_2d\"", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("{ \"version\": 1 }")]
    public void Serializer_MissingKeys_GiveTheDefaults(string json)
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead(json, warnings.Add, out var read));

        Assert.Equal(EditorPreferences.Default, read);
        Assert.Empty(warnings);
    }

    [Fact]
    public void Serializer_ClampsOutOfRangeValues_AndWarnsPerKey()
    {
        var warnings = new List<string>();
        const string json = "{ \"camera_3d\": { \"rotation_sensitivity\": 5, \"fly_speed\": -1 }, \"camera_2d\": { \"zoom_steps_per_notch\": 99 } }";

        Assert.True(EditorPreferencesSerializer.TryRead(json, warnings.Add, out var read));

        Assert.Equal(0.05f, read.Camera3d.RotationSensitivity);
        Assert.Equal(0.1f, read.Camera3d.FlySpeed);
        Assert.Equal(5, read.Camera2d.ZoomStepsPerNotch);
        Assert.Equal(3, warnings.Count);
        Assert.Contains(warnings, w => w.Contains("rotation_sensitivity"));
        Assert.Contains(warnings, w => w.Contains("fly_speed"));
        Assert.Contains(warnings, w => w.Contains("zoom_steps_per_notch"));
    }

    [Theory]
    [InlineData("0", 0.01f)]
    [InlineData("50", 10f)]
    public void Serializer_ClampsTheNearPlane(string literal, float expected)
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead("{\"camera_3d\":{\"near_plane\":" + literal + "}}", warnings.Add, out var read));

        Assert.Equal(expected, read.Camera3d.NearPlane);
        Assert.Contains("near_plane", Assert.Single(warnings));
    }

    [Fact]
    public void Serializer_MistypedValues_GiveTheDefaults_WithAWarning()
    {
        var warnings = new List<string>();
        const string json = "{ \"camera_3d\": { \"pan_sensitivity\": \"fast\", \"invert_y\": 1 }, \"camera_2d\": 3 }";

        Assert.True(EditorPreferencesSerializer.TryRead(json, warnings.Add, out var read));

        Assert.Equal(new Camera3dPreferences().PanSensitivity, read.Camera3d.PanSensitivity);
        Assert.False(read.Camera3d.InvertY);
        Assert.Equal(new Camera2dPreferences(), read.Camera2d);
        Assert.Equal(3, warnings.Count);
    }

    /// <summary>Verifier finding F2: infinite literals are clamped like any out-of-range value, with a range warning.</summary>
    [Theory]
    [InlineData("1e400", 1000f)]
    [InlineData("-1e400", 0.1f)]
    [InlineData("Infinity", 1000f)]
    [InlineData("-Infinity", 0.1f)]
    [InlineData("NaN", 0.1f)]
    public void Serializer_InfiniteLiterals_AreClamped(string literal, float expected)
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead("{\"camera_3d\":{\"fly_speed\":" + literal + "}}", warnings.Add, out var read));

        Assert.Equal(expected, read.Camera3d.FlySpeed);
        Assert.Contains("outside", Assert.Single(warnings));
    }

    [Fact]
    public void Serializer_InfiniteZoomSteps_AreClampedToTheMaximum()
    {
        Assert.True(EditorPreferencesSerializer.TryRead("{\"camera_2d\":{\"zoom_steps_per_notch\":1e400}}", null, out var read));

        Assert.Equal(5, read.Camera2d.ZoomStepsPerNotch);
    }

    /// <summary>Verifier finding F1: integer literals beyond Int64 / Int32 used to throw instead of being clamped.</summary>
    [Fact]
    public void Serializer_HugeIntegerLiterals_AreClampedOrReported_NotThrown()
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead("{\"camera_3d\":{\"fly_speed\":100000000000000000000000}}", warnings.Add, out var read));
        Assert.Equal(1000f, read.Camera3d.FlySpeed);
        Assert.Contains(warnings, w => w.Contains("fly_speed"));

        warnings.Clear();
        Assert.True(EditorPreferencesSerializer.TryRead("{\"version\":3000000000}", warnings.Add, out read));
        Assert.Equal(EditorPreferences.Default, read);
        Assert.Contains(warnings, w => w.Contains("3000000000"));
    }

    [Fact]
    public void Store_FileWithAHugeInteger_LoadsWithoutThrowing()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        File.WriteAllText(FilePath, "{\"version\":3000000000,\"camera_3d\":{\"fly_speed\":100000000000000000000000}}");
        var warnings = new List<string>();
        var store = CreateStore(warnings);

        store.Load();

        Assert.Equal(1000f, store.Current.Camera3d.FlySpeed);
        Assert.Equal(2, warnings.Count);
    }

    [Fact]
    public void Serializer_Warnings_UseTheInvariantCulture()
    {
        var warnings = new List<string>();
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
        try
        {
            EditorPreferencesSerializer.TryRead("{\"camera_3d\":{\"wheel_step_ratio\":0.001}}", warnings.Add, out _);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Contains("0.001", Assert.Single(warnings));
    }

    [Fact]
    public void Serializer_InvalidJson_ReturnsFalseWithTheDefaults()
    {
        var warnings = new List<string>();

        Assert.False(EditorPreferencesSerializer.TryRead("{ not json", warnings.Add, out var read));

        Assert.Equal(EditorPreferences.Default, read);
        Assert.Single(warnings);
    }

    [Fact]
    public void Store_MissingFile_LoadsTheDefaults_AndWritesNothing()
    {
        var store = CreateStore();

        store.Load();
        _now = 10;

        Assert.Equal(EditorPreferences.Default, store.Current);
        Assert.False(store.FlushIfDue());
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Store_UnreadableFile_IsNotOverwrittenUntilAChange()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        File.WriteAllText(FilePath, "{ broken");
        var warnings = new List<string>();
        var store = CreateStore(warnings);

        store.Load();
        _now = 10;
        store.FlushIfDue();

        Assert.Equal("{ broken", File.ReadAllText(FilePath));
        Assert.Single(warnings);

        store.Update(Sample());
        _now = 20;
        Assert.True(store.FlushIfDue());
        Assert.True(EditorPreferencesSerializer.TryRead(File.ReadAllText(FilePath), null, out var saved));
        Assert.Equal(Sample(), saved);
    }

    [Fact]
    public void Store_ValueTypedCharacterByCharacter_IsWrittenExactlyOnce()
    {
        var store = CreateStore();
        store.Load();
        float[] typed = { 0f, 0f, 0.0f, 0.00f, 0.007f };

        for (int i = 0; i < typed.Length; i++)
        {
            _now += 0.2;
            store.Update(store.Current with { Camera3d = store.Current.Camera3d with { RotationSensitivity = typed[i] } });
            Assert.False(store.FlushIfDue());
        }

        _now += 0.5;
        Assert.False(store.FlushIfDue());
        _now += 0.6;
        Assert.True(store.FlushIfDue());
        _now += 5;
        Assert.False(store.FlushIfDue());

        Assert.Equal(1, store.WriteCount);
        Assert.Equal(0.007f, store.Current.Camera3d.RotationSensitivity);
    }

    [Fact]
    public void Store_Update_ClampsAppliesAtOnceAndNotifiesEverySubscriber()
    {
        var store = CreateStore();
        EditorPreferences first = null;
        EditorPreferences second = null;
        Action<EditorPreferences> firstHandler = p => first = p;
        store.Changed += firstHandler;
        store.Changed += p => second = p;

        store.Update(EditorPreferences.Default with { Camera3d = new Camera3dPreferences { FlySpeed = 5000f } });

        Assert.Equal(1000f, store.Current.Camera3d.FlySpeed);
        Assert.Same(store.Current, first);
        Assert.Same(store.Current, second);
        Assert.Equal(2, store.ChangedSubscriberCount);

        store.Changed -= firstHandler;
        Assert.Equal(1, store.ChangedSubscriberCount);
    }

    [Fact]
    public void Scrolling_Over_A_Preference_Scrolls_The_Panel_Without_Editing()
    {
        var store = CreateStore();
        var harness = ContentBrowserViewTestHarness.Create(550, 170);
        var panel = new EditorPreferencesPanel(harness.Window, store);
        var scrollViewer = Assert.IsType<MGScrollViewer>(panel.CreateContent());
        harness.Window.SetContent(scrollViewer);
        harness.AdvanceFrame(0);
        harness.AdvanceFrame(16);

        var field = scrollViewer.TraverseVisualTree().OfType<NumericField>()
            .Single(field => field.Label == "Rotation (rad/px)");
        var textBox = Assert.Single(field.TraverseVisualTree().OfType<MGTextBox>());
        var mouse = textBox.ActualLayoutBounds.Center;
        Assert.True(scrollViewer.ActualLayoutBounds.Contains(mouse), $"{mouse} is outside {scrollViewer.ActualLayoutBounds}");
        float initialOffset = scrollViewer.VerticalOffset;
        harness.AdvanceFrame(32, mouse);
        harness.AdvanceFrame(48, mouse, scrollWheelValue: -120);
        harness.AdvanceFrame(64, mouse, scrollWheelValue: -120);

        Assert.Equal(EditorPreferences.Default, store.Current);
        Assert.False(store.HasPendingWrite);
        Assert.True(scrollViewer.VerticalOffset > initialOffset);
    }

    [Fact]
    public void Store_EqualValues_DoNotScheduleAWrite()
    {
        var store = CreateStore();

        store.Update(EditorPreferences.Default with { });

        Assert.False(store.HasPendingWrite);
    }

    [Fact]
    public void Store_Flush_WritesAPendingChangeAtOnce()
    {
        var store = CreateStore();
        store.Update(Sample());

        Assert.True(store.Flush());
        Assert.False(store.Flush());
        Assert.Equal(1, store.WriteCount);
        Assert.True(File.Exists(FilePath));
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[1, 2]")]
    public void Store_UnreadableFile_IsCopiedAside_AndTheWarningNamesBothFiles(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);
        File.WriteAllText(FilePath + ".invalid", "an older copy");
        var warnings = new List<string>();
        var store = CreateStore(warnings);

        store.Load();

        Assert.Equal(content, File.ReadAllText(FilePath + ".invalid"));
        Assert.Equal(content, File.ReadAllText(FilePath));
        Assert.Contains(warnings, warning => warning.Contains($"'{FilePath}'") && warning.Contains($"'{FilePath}.invalid'"));
    }

    [Fact]
    public void Store_FileOfANewerVersion_IsCopiedAside_AndTheWarningNamesBothFiles()
    {
        const string content = "{ \"version\": 99, \"added_later\": true }";
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, content);
        var warnings = new List<string>();
        var store = CreateStore(warnings);

        store.Load();

        Assert.Equal(content, File.ReadAllText(FilePath + ".invalid"));
        Assert.Contains(warnings, warning => warning.Contains($"'{FilePath}'") && warning.Contains($"'{FilePath}.invalid'"));
    }

    /// <summary>A write that cannot complete (here: another program holds the file) leaves the old content whole: the new
    /// content is staged beside it and exchanged, never written over it.</summary>
    [Fact]
    public void Store_Flush_ThatCannotComplete_LeavesTheOldContentWhole()
    {
        var warnings = new List<string>();
        var store = CreateStore(warnings);
        store.Update(Sample());
        store.Flush();
        string before = File.ReadAllText(FilePath);

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            store.Update(Sample() with { Camera2d = new Camera2dPreferences { PanSpeed = 3f } });
            Assert.False(store.Flush());
        }

        Assert.Equal(before, File.ReadAllText(FilePath));
        Assert.Contains(warnings, warning => warning.Contains("cannot be saved"));
        Assert.Equal(new[] { FilePath }, Directory.GetFiles(Path.GetDirectoryName(FilePath)!));
    }
}
