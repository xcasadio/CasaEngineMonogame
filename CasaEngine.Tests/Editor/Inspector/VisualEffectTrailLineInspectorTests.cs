using System;
using System.IO;
using System.Linq;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The line mode of a trail in the effect inspector (ADR-0409).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectTrailLineInspectorTests : IDisposable
{
    private const string HistoryId = "visual-effect-trail-line-inspector-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.VisualEffect, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-vfx-line-" + Guid.NewGuid().ToString("N"));

    public VisualEffectTrailLineInspectorTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private string FilePath => Path.Combine(_projectDirectory, "dart.vfx");

    // element0: a mesh 'ball'; element1: a band trail on the actor.
    private VisualEffectAssetInspectorPanel Open()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 900);
        desktop.Windows.Add(window);
        var effect = new VisualEffectAsset { Name = "dart", DurationSeconds = 1.0 };
        effect.Elements.Add(new VisualEffectMeshElement { Name = "ball", ModelAssetId = Guid.NewGuid(), Anchor = new EffectAnchorData { Position = Vector3.Zero } });
        effect.Elements.Add(new VisualEffectTrailElement
        {
            Name = "tail",
            Anchor = new EffectAnchorData { Target = "$actor" },
            Base = new Vector3(0f, 0.5f, 0f),
            Tip = new Vector3(0f, 2f, 0f),
            SegmentLifetimeSeconds = 0.1,
        });
        var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        _ = panel.CreateInspectorContent();
        panel.LoadAsset(effect, FilePath);
        EditorHistoryService.Current.SetActiveContext(Context);
        return panel;
    }

    private static VisualEffectTrailElement Trail(VisualEffectAssetInspectorPanel panel)
        => Assert.IsType<VisualEffectTrailElement>(panel.Asset!.Elements[1]);

    private static void Set<T>(VisualEffectAssetInspectorPanel panel, string path, T value)
    {
        Assert.True(InspectorAdoptionAssert.Property<T>(panel.Inspector!, path).TrySetValue(value), path);
        panel.FlushPendingRefresh();
    }

    private static bool Has(VisualEffectAssetInspectorPanel panel, string path) => InspectorAdoptionAssert.HasNode(panel.Inspector!, path);

    [Fact]
    public void TheModeRow_ShowsTheRowsOfALine_AndUndoPutsBaseAndTipBack()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(Has(panel, "elements/element1/ribbon/base"));

        Set(panel, "elements/element1/binding/mode", VisualEffectTrailMode.Line);

        Assert.Equal(VisualEffectTrailMode.Line, Trail(panel).Mode);
        Assert.False(Has(panel, "elements/element1/ribbon/base"));
        foreach (string row in new[] { "width", "width_over_trail", "min_vertex_distance", "alignment", "jitter", "jitter_interval", "lifetime", "max_samples" })
        {
            Assert.True(Has(panel, "elements/element1/ribbon/" + row), row);
        }

        Assert.False(Has(panel, "elements/element1/ribbon/width_axis"));
        Set(panel, "elements/element1/ribbon/alignment", RibbonAlignment.Axis);
        Assert.True(Has(panel, "elements/element1/ribbon/width_axis"));

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(VisualEffectTrailMode.Band, Trail(panel).Mode);
        Assert.Equal(new Vector3(0f, 0.5f, 0f), Trail(panel).Base);
        Assert.Equal(new Vector3(0f, 2f, 0f), Trail(panel).Tip);
    }

    [Theory]
    [InlineData(VisualEffectTrailMode.Band)]
    [InlineData(VisualEffectTrailMode.Line)]
    public void TheSmoothingRows_EditIt_UndoIt_AndSaveIt(VisualEffectTrailMode mode)
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Set(panel, "elements/element1/binding/mode", mode);
        Assert.False(Has(panel, "elements/element1/ribbon/smoothing_length"));

        Set(panel, "elements/element1/ribbon/smoothing", true);
        Set(panel, "elements/element1/ribbon/smoothing_length", 0.2f);
        Set(panel, "elements/element1/ribbon/smoothing_subdivisions", 4);

        Assert.Equal(0.2f, Trail(panel).Smoothing!.MaxSegmentLength);
        Assert.Equal(4, Trail(panel).Smoothing!.MaxSubdivisions);
        Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        var read = new VisualEffectAsset();
        read.Load(Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(FilePath)));
        Assert.Equal(4, Assert.IsType<VisualEffectTrailElement>(read.Elements[1]).Smoothing.MaxSubdivisions);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(8, Trail(panel).Smoothing!.MaxSubdivisions);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Null(Trail(panel).Smoothing);
    }

    [Fact]
    public void ALine_IsSavedAndReadBack()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Set(panel, "elements/element1/binding/mode", VisualEffectTrailMode.Line);
        Set(panel, "elements/element1/binding/source_element", "ball");
        Set(panel, "elements/element1/ribbon/width", 0.25f);

        Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        var read = new VisualEffectAsset();
        read.Load(Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(FilePath)));

        var line = Assert.IsType<VisualEffectTrailElement>(read.Elements[1]);
        Assert.Equal(VisualEffectTrailMode.Line, line.Mode);
        Assert.Equal("ball", line.SourceElement);
        Assert.Null(line.Anchor);
        Assert.Equal(0.25f, line.Width);
        Assert.Empty(read.Validate().Errors);
    }

    [Fact]
    public void RenamingTheFollowedElement_ChangesTheReference_InTheSameUndoEntry()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Set(panel, "elements/element1/binding/mode", VisualEffectTrailMode.Line);
        Set(panel, "elements/element1/binding/source_element", "ball");

        Set(panel, "elements/element0/name", "bolt");
        Assert.Equal("bolt", Trail(panel).SourceElement);
        Assert.Empty(panel.Asset!.Validate().Errors);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal("ball", panel.Asset!.Elements[0].Name);
        Assert.Equal("ball", Trail(panel).SourceElement);
    }

    [Fact]
    public void ANameTheLineCouldNotTellApart_IsRefused()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Set(panel, "elements/element1/binding/mode", VisualEffectTrailMode.Line);
        Set(panel, "elements/element1/binding/source_element", "ball");

        Assert.False(VisualEffectAssetEditing.TryRenameElement(panel.Asset!, 0, "tail", out string error));
        Assert.Contains("tail", error);
        Assert.False(VisualEffectAssetEditing.TryRenameElement(panel.Asset!, 0, string.Empty, out _));
        Assert.Equal("ball", panel.Asset!.Elements[0].Name);
    }

    // T-4: another element cannot take the name a line follows.
    [Fact]
    public void RenamingAnotherElementToTheFollowedName_IsRefused()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Set(panel, "elements/element1/binding/mode", VisualEffectTrailMode.Line);
        Set(panel, "elements/element1/binding/source_element", "ball");

        Assert.False(VisualEffectAssetEditing.TryRenameElement(panel.Asset!, 1, "ball", out string error));
        Assert.Contains("ball", error);
        Assert.Empty(panel.Asset!.Validate().Errors);
    }

    [Fact]
    public void RemovingTheFollowedElement_LeavesAReferenceTheInspectorReports()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Set(panel, "elements/element1/binding/mode", VisualEffectTrailMode.Line);
        Set(panel, "elements/element1/binding/source_element", "ball");

        Assert.True(panel.RemoveElement(0));

        Assert.Contains(panel.Asset!.Validate().Errors, problem => problem.Path == "elements[0].source_element");
    }

    [Fact]
    public void BackToABand_ALineThatFollowedAnElement_IsValidAgain()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Set(panel, "elements/element1/binding/mode", VisualEffectTrailMode.Line);
        Set(panel, "elements/element1/binding/source_element", "ball");

        Set(panel, "elements/element1/binding/mode", VisualEffectTrailMode.Band);

        Assert.Null(Trail(panel).SourceElement);
        Assert.Equal("$actor", Trail(panel).Anchor!.Target);
        Assert.Empty(panel.Asset!.Validate().Errors);
    }
}
