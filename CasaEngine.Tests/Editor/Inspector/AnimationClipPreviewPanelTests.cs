using CasaEngine.EditorServices.Animations;
using Newtonsoft.Json.Linq;
using CasaEngine.Framework.Assets;
using CasaEngine.Engine.Environment;
using CasaEngine.Core.Logging;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of an animation clip is one <see cref="MGInspector"/> (ADR-0315); the preview settings are in the toolbar
/// of the document (ADR-0558). The panel is built without a clip and without a runtime.
/// The editor history is global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AnimationClipPreviewPanelTests : IDisposable
{
    private const string HistoryId = "animation-clip-panel-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.AnimationClip, HistoryId);

    public AnimationClipPreviewPanelTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static (AnimationClipPreviewPanel Panel, MGElement Content) OpenPanel()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
        var panel = new AnimationClipPreviewPanel(window, null, runtime);
        panel.SetHistoryContextId(HistoryId);
        return (panel, panel.CreateInspectorContent());
    }

    [Fact]
    public void The_Inspector_Holds_No_Preview_Setting()
    {
        var (panel, content) = OpenPanel();

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        Assert.Same(panel.Inspector, inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content);
        Assert.True(inspector.IsSearchBoxVisible);
        Assert.Equal(new[] { "clip" }, InspectorAdoptionAssert.CategoryIds(inspector));
    }

    [Theory]
    [InlineData(MathHelper.Pi, 0f, 2f)]
    [InlineData(MathHelper.PiOver2, -2f, 0f)]
    public void The_Root_Motion_Follows_The_Way_The_Character_Faces(float yaw, float expectedX, float expectedZ)
    {
        var orientation = Quaternion.CreateFromAxisAngle(Vector3.Up, yaw);

        Vector3 translation = AnimationClipPreviewPanel.GetRootMotionTranslation(new Vector3(0f, 0f, -1f), new Vector3(2f), orientation);

        Assert.Equal(expectedX, translation.X, 5);
        Assert.Equal(0f, translation.Y, 5);
        Assert.Equal(expectedZ, translation.Z, 5);
    }

    [Theory]
    [InlineData(0.1f, 0.3f, "Step")]
    [InlineData(0.1f, 0.7f, "Hit")]
    [InlineData(0.2f, 0.3f, null)]
    [InlineData(0.3f, 0.3f, null)]
    [InlineData(0.9f, 0.1f, "Start")]
    [InlineData(0.5f, 0.01f, "Zero")]
    // The event at 0 s: at the start of the playback and after the loop starts again, not while it stays there.
    [InlineData(0f, 0.01f, "Zero")]
    [InlineData(0.9f, 0f, "Zero")]
    [InlineData(0f, 0f, null)]
    public void The_Last_Event_Crossed_By_The_Playback_Is_Found_Loop_Included(float previousTime, float currentTime, string? expected)
    {
        var events = new AnimationEventTrack(new[]
        {
            new AnimationEventKeyframe(0f, "Zero"),
            new AnimationEventKeyframe(0.05f, "Start"),
            new AnimationEventKeyframe(0.2f, "Step"),
            new AnimationEventKeyframe(0.6f, "Hit"),
        });

        Assert.Equal(expected, AnimationClipPreviewPanel.FindLastCrossedEvent(events, previousTime, currentTime));
    }

    [Fact]
    public void An_Unreadable_Model_Is_Named_Once_And_The_Next_One_Is_Chosen()
    {
        var (panel, _) = OpenPanel();
        string project = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(project);
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        var skeletonId = Guid.NewGuid();
        var logger = new WarningLogger();
        AssetCatalog.ClearInternal();
        try
        {
            EngineEnvironment.ProjectPath = project;
            File.WriteAllText(Path.Combine(project, "Broken.model"), "{ not json");
            var good = new SkinnedMeshAsset { Name = "Good", SkeletonAssetId = skeletonId };
            var document = new JObject();
            SkinnedMeshAssetJsonWriter.Save(good, document);
            File.WriteAllText(Path.Combine(project, "Good.model"), document.ToString());
            AssetCatalog.AddInternal(new AssetInfo(Guid.NewGuid()) { Name = "Broken", FileName = "Broken.model" });
            AssetCatalog.AddInternal(new AssetInfo(Guid.NewGuid()) { Name = "Good", FileName = "Good.model" });
            Logs.AddLogger(logger);

            AssetInfo? chosen = panel.ResolvePreviewMeshAsset(new AnimationClipAsset { SkeletonAssetId = skeletonId });

            Assert.Equal("Good", chosen!.Name);
            Assert.Contains("Broken.model", Assert.Single(logger.Warnings));
        }
        finally
        {
            Logs.RemoveLogger(logger);
            AssetCatalog.ClearInternal();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(project, recursive: true);
        }
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
