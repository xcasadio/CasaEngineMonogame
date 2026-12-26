using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Controls.Timeline;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.Effects;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The version 12 settings of a mesh element in the Inspector of a <c>.vfx</c>: each one edited, undone and redone as one entry of
/// the history, saved and opened again (ADR-0415, ADR-0414, ADR-0410, ADR-0412, ADR-0411).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectMeshViewInspectorTests : IDisposable
{
    private const string HistoryId = "visual-effect-mesh-view-inspector-tests";
    private const string Resources = "elements/element0/resources";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.VisualEffect, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-vfx-view-" + Guid.NewGuid().ToString("N"));

    public VisualEffectMeshViewInspectorTests()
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

    private string FilePath => Path.Combine(_projectDirectory, "view.vfx");

    private VisualEffectAssetInspectorPanel Open(VisualEffectAsset asset = null)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 900);
        desktop.Windows.Add(window);

        if (asset == null)
        {
            asset = new VisualEffectAsset { Name = "view", DurationSeconds = 1.0 };
            asset.Elements.Add(new VisualEffectMeshElement
            {
                Name = "sky",
                ModelAssetId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Anchor = new EffectAnchorData { Position = Vector3.Zero },
            });
        }

        var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        _ = panel.CreateInspectorContent();
        panel.LoadAsset(asset, FilePath);
        return panel;
    }

    private static VisualEffectMeshElement Mesh(VisualEffectAssetInspectorPanel panel)
        => Assert.IsType<VisualEffectMeshElement>(panel.Asset!.Elements[0]);

    private static IInspectorProperty<T> Row<T>(VisualEffectAssetInspectorPanel panel, string path)
        => InspectorAdoptionAssert.Property<T>(panel.Inspector!, path);

    [Fact]
    public void ThePriority_ShowsInTheBackgroundOnly_AndLeavesWithTheLayerInOneEntry()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, Resources + "/background_priority"));

        Assert.True(Row<MeshRenderLayer>(panel, Resources + "/render_layer").TrySetValue(MeshRenderLayer.Background));
        panel.FlushPendingRefresh();
        Assert.True(Row<int>(panel, Resources + "/background_priority").TrySetValue(4));
        Assert.Equal((MeshRenderLayer.Background, 4), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));

        Assert.True(Row<MeshRenderLayer>(panel, Resources + "/render_layer").TrySetValue(MeshRenderLayer.Default));
        panel.FlushPendingRefresh();
        Assert.Equal((MeshRenderLayer.Default, 0), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, Resources + "/background_priority"));
        Assert.True(panel.Asset!.Validate().IsValid, string.Join("; ", panel.Asset.Validate().Errors));

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal((MeshRenderLayer.Background, 4), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal((MeshRenderLayer.Background, 0), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal((MeshRenderLayer.Default, 0), (Mesh(panel).RenderLayer, Mesh(panel).BackgroundPriority));
    }

    [Fact]
    public void TheLayer_IsSavedAndOpenedAgain()
    {
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            Assert.True(Row<MeshRenderLayer>(panel, Resources + "/render_layer").TrySetValue(MeshRenderLayer.Background));
            panel.FlushPendingRefresh();
            Assert.True(Row<int>(panel, Resources + "/background_priority").TrySetValue(-2));
            Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        }

        Assert.Contains("\"version\": 12", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
        using VisualEffectAssetInspectorPanel again = Open(reopened);
        Assert.Equal(-2, Row<int>(again, Resources + "/background_priority").GetValue());
    }

    [Fact]
    public void ATextureOffset_IsAnimatedInTheInspectorAndOnTheTimeline_UndoneSavedAndOpenedAgain()
    {
        const string track = "elements/element0/tracks/track_uv_offset";
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            Assert.True(panel.AddTrack(0, VisualEffectProperty.UvOffset));
            panel.FlushPendingRefresh();
            Assert.True(panel.AddTimelineKey(0, VisualEffectProperty.UvOffset, 0.5));
            panel.FlushPendingRefresh();
            Assert.True(Row<Vector2>(panel, track + "/key1/value").TrySetValue(new Vector2(1.5f, -2f)));
            Assert.True(Row<double>(panel, track + "/key1/time").TrySetValue(1.0));
            panel.FlushPendingRefresh();
            Assert.Equal(new EffectTrackKey(1.0, new Vector4(1.5f, -2f, 0f, 0f)), Mesh(panel).FindTrack(VisualEffectProperty.UvOffset)!.Keys[1]);

            // The timeline shows the track and its two keys.
            TimelineModel timeline = VisualEffectTimelineProjection.Build(panel);
            Guid trackId = panel.GetTimelineTrackId(0, VisualEffectProperty.UvOffset);
            Assert.Contains(timeline.Tracks, candidate => candidate.Id == trackId && candidate.Label.Contains("uv_offset", StringComparison.Ordinal));
            Assert.Equal(2, timeline.Items.Count(item => item.TrackId == trackId));

            // A flipbook owns the coordinates of the texture: refused while the track is there.
            Assert.False(Row<bool>(panel, "elements/element0/flipbook/enabled").TrySetValue(true) && Mesh(panel).Flipbook != null);
            Assert.Null(Mesh(panel).Flipbook);

            EditorHistoryService.Current.SetActiveContext(Context);
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.Equal(0.5, Mesh(panel).FindTrack(VisualEffectProperty.UvOffset)!.Keys[1].Time);
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.Equal(Vector4.Zero, Mesh(panel).FindTrack(VisualEffectProperty.UvOffset)!.Keys[1].Value);
            Assert.True(EditorHistoryService.Current.Redo());
            Assert.True(EditorHistoryService.Current.Redo());
            Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        }

        Assert.Contains("\"version\": 12", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
        using VisualEffectAssetInspectorPanel again = Open(reopened);
        Assert.Equal(new Vector2(1.5f, -2f), Row<Vector2>(again, track + "/key1/value").GetValue());
    }

    [Fact]
    public void AMorph_IsChosenAmongTheClipsOfTheModel_EditedUndoneSavedAndOpenedAgain()
    {
        const string morph = "elements/element0/morph";
        AssetCatalog.ClearInternal();
        try
        {
            Guid modelId = SaveModel("Slider", MorphModels.Create());
            Guid plainId = SaveModel("Plain", StaticModel.CreateFromPrimitive(new BoxPrimitive(1f, 1f, 1f), "Plain"));
            using (VisualEffectAssetInspectorPanel panel = Open())
            {
                // A model that is not chosen yet has nothing to offer.
                Assert.Equal(new[] { "(none)" }, ClipLabels(panel, morph));
                Assert.True(Row<Guid>(panel, Resources + "/model").TrySetValue(modelId));
                panel.FlushPendingRefresh();
                Assert.Equal(new[] { "(none)", MorphModels.Slide, MorphModels.Jump }, ClipLabels(panel, morph));
                Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, morph + "/speed"));

                Assert.True(Row<CutsceneChoice>(panel, morph + "/clip").TrySetValue(new CutsceneChoice(MorphModels.Slide, MorphModels.Slide)));
                panel.FlushPendingRefresh();
                Assert.True(Row<double>(panel, morph + "/speed").TrySetValue(2.5));
                Assert.False(Row<double>(panel, morph + "/speed").TrySetValue(0.0));
                Assert.True(Row<bool>(panel, morph + "/loop").TrySetValue(true));
                Assert.True(Row<double>(panel, morph + "/start_seconds").TrySetValue(0.25));
                Assert.Equal((MorphModels.Slide, 2.5, true, 0.25), Morph(panel));

                EditorHistoryService.Current.SetActiveContext(Context);
                Assert.True(EditorHistoryService.Current.Undo());
                Assert.True(EditorHistoryService.Current.Undo());
                Assert.Equal((MorphModels.Slide, 2.5, false, 0.0), Morph(panel));
                Assert.True(EditorHistoryService.Current.Undo());
                Assert.True(EditorHistoryService.Current.Undo());
                Assert.Null(Mesh(panel).Morph);
                for (int redo = 0; redo < 4; redo++)
                {
                    Assert.True(EditorHistoryService.Current.Redo());
                }

                Assert.Equal((MorphModels.Slide, 2.5, true, 0.25), Morph(panel));
                panel.FlushPendingRefresh();

                // Another model keeps the clip and marks it; picking the marked entry again changes nothing.
                Assert.True(Row<Guid>(panel, Resources + "/model").TrySetValue(plainId));
                panel.FlushPendingRefresh();
                Assert.Equal(new[] { "(none)" }, ClipLabels(panel, morph));
                Assert.Equal(MorphModels.Slide + " (missing)", Row<CutsceneChoice>(panel, morph + "/clip").GetValue().Label);
                Assert.Equal((MorphModels.Slide, 2.5, true, 0.25), Morph(panel));
                Assert.True(EditorHistoryService.Current.Undo());
                Assert.True(panel.TrySaveLoadedAsset(out string error), error);
            }

            Assert.Contains("\"version\": 12", File.ReadAllText(FilePath), StringComparison.Ordinal);
            Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
            using VisualEffectAssetInspectorPanel again = Open(reopened);
            Assert.Equal((MorphModels.Slide, 2.5, true, 0.25), Morph(again));
            Row<CutsceneChoice>(again, morph + "/clip").ResetToDefault();
            Assert.Null(Mesh(again).Morph);
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    [Fact]
    public void TheClipsOfAModel_AreReadAgainWhenItsFileChanges()
    {
        AssetCatalog.ClearInternal();
        try
        {
            Guid modelId = SaveModel("Slider", MorphModels.Create());
            Assert.Equal(new[] { MorphModels.Slide, MorphModels.Jump }, VisualEffectMorphClips.Read(modelId));

            string path = Path.Combine(_projectDirectory, "Slider.staticModel");
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"" + MorphModels.Jump + "\"", "\"burst out\"", StringComparison.Ordinal));
            Assert.Equal(new[] { MorphModels.Slide, "burst out" }, VisualEffectMorphClips.Read(modelId));

            File.WriteAllText(path, "{ \"morph_clips\": [");
            Assert.Empty(VisualEffectMorphClips.Read(modelId));
            File.Delete(path);
            Assert.Empty(VisualEffectMorphClips.Read(modelId));
            Assert.Empty(VisualEffectMorphClips.Read(Guid.NewGuid()));
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    private Guid SaveModel(string name, StaticModel model)
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(model, out JObject content));
        File.WriteAllText(Path.Combine(_projectDirectory, name + ".staticModel"), content.ToString());
        var id = Guid.NewGuid();
        AssetCatalog.AddInternal(new AssetInfo(id) { Name = name, FileName = name + ".staticModel", AssetType = "staticmodel" });
        return id;
    }

    private static (string Clip, double Speed, bool Loop, double Start) Morph(VisualEffectAssetInspectorPanel panel)
        => Mesh(panel).Morph is { } morph ? (morph.Clip, morph.Speed, morph.Loop, morph.StartSeconds) : default;

    private static string[] ClipLabels(VisualEffectAssetInspectorPanel panel, string group)
        => ((ICutsceneChoiceSource)Row<CutsceneChoice>(panel, group + "/clip")).Choices.Select(choice => choice.Label).ToArray();

    [Fact]
    public void AFacing_IsEditedUndoneSavedAndOpenedAgain_AndRefusedWithAnInheritedRotation()
    {
        const string anchor = "elements/element0/anchor";
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            Assert.True(Row<CameraFacingMode>(panel, Resources + "/facing").TrySetValue(CameraFacingMode.CameraYaw));
            EditorHistoryService.Current.SetActiveContext(Context);
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.Equal(CameraFacingMode.None, Mesh(panel).Facing);
            Assert.True(EditorHistoryService.Current.Redo());
            Assert.Equal(CameraFacingMode.CameraYaw, Mesh(panel).Facing);
            Assert.True(panel.TrySaveLoadedAsset(out string error), error);

            Assert.True(Row<CameraFacingMode>(panel, Resources + "/facing").TrySetValue(CameraFacingMode.None));
            Assert.True(Row<VisualEffectAnchorSource>(panel, anchor + "/source").TrySetValue(VisualEffectAnchorSource.Target));
            panel.FlushPendingRefresh();
            Assert.True(Row<bool>(panel, anchor + "/inherit_bone_rotation").TrySetValue(true));
            panel.FlushPendingRefresh();
            Assert.False(Row<CameraFacingMode>(panel, Resources + "/facing").TrySetValue(CameraFacingMode.CameraPlane));
            Assert.Equal(CameraFacingMode.None, Mesh(panel).Facing);
        }

        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
        using VisualEffectAssetInspectorPanel again = Open(reopened);
        Assert.Equal(CameraFacingMode.CameraYaw, Mesh(again).Facing);
    }

    [Fact]
    public void TheCameraSource_IsOneEditThatClearsWhatDoesNotGoWithIt()
    {
        const string anchor = "elements/element0/anchor";
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            Assert.True(Row<VisualEffectAnchorSource>(panel, anchor + "/source").TrySetValue(VisualEffectAnchorSource.Target));
            panel.FlushPendingRefresh();
            Assert.True(Row<bool>(panel, anchor + "/project_to_height").TrySetValue(true));
            Assert.True(Row<bool>(panel, anchor + "/follow").TrySetValue(false));
            Assert.True(Row<Vector3>(panel, anchor + "/offset").TrySetValue(Vector3.UnitY));
            Assert.True(Row<CameraFacingMode>(panel, Resources + "/facing").TrySetValue(CameraFacingMode.CameraPlane));
            Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, anchor + "/camera_distance"));

            Assert.True(Row<VisualEffectAnchorSource>(panel, anchor + "/source").TrySetValue(VisualEffectAnchorSource.Camera));
            panel.FlushPendingRefresh();
            EffectAnchorData placed = Mesh(panel).Anchor;
            Assert.Equal((5f, EffectCameraUnit.Meters), (placed.Camera.Distance, placed.Camera.Unit));
            Assert.Equal((true, (float?)null, (string)null, Vector3.UnitY), (placed.Follow, placed.GroundHeight, placed.Target, placed.Offset));
            Assert.Equal(CameraFacingMode.None, Mesh(panel).Facing);
            Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, anchor + "/follow"));
            Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, anchor + "/inherit_bone_rotation"));
            Assert.False(Row<CameraFacingMode>(panel, Resources + "/facing").TrySetValue(CameraFacingMode.CameraPlane));

            Assert.True(Row<float>(panel, anchor + "/camera_distance").TrySetValue(2.5f));
            Assert.False(Row<float>(panel, anchor + "/camera_distance").TrySetValue(0f));
            Assert.True(Row<EffectCameraUnit>(panel, anchor + "/camera_unit").TrySetValue(EffectCameraUnit.View));
            Assert.Equal((2.5f, EffectCameraUnit.View), (Mesh(panel).Anchor.Camera.Distance, Mesh(panel).Anchor.Camera.Unit));

            EditorHistoryService.Current.SetActiveContext(Context);
            for (int undo = 0; undo < 3; undo++)
            {
                Assert.True(EditorHistoryService.Current.Undo());
            }

            // The change of source was one entry: everything it cleared is back.
            Assert.Null(Mesh(panel).Anchor.Camera);
            Assert.Equal(("$target", (float?)0f, false), (Mesh(panel).Anchor.Target, Mesh(panel).Anchor.GroundHeight, Mesh(panel).Anchor.Follow));
            Assert.Equal(CameraFacingMode.CameraPlane, Mesh(panel).Facing);
            for (int redo = 0; redo < 3; redo++)
            {
                Assert.True(EditorHistoryService.Current.Redo());
            }

            Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        }

        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
        using VisualEffectAssetInspectorPanel again = Open(reopened);
        Assert.Equal((2.5f, EffectCameraUnit.View), (Mesh(again).Anchor.Camera.Distance, Mesh(again).Anchor.Camera.Unit));
        Assert.Equal(VisualEffectAnchorSource.Camera, Row<VisualEffectAnchorSource>(again, anchor + "/source").GetValue());
        Assert.True(Row<VisualEffectAnchorSource>(again, anchor + "/source").TrySetValue(VisualEffectAnchorSource.Position));
        Assert.Null(Mesh(again).Anchor.Camera);
    }

    [Fact]
    public void ACameraAnchorOfParticles_HasNoUnit_AndRefusesAVelocityFrame()
    {
        const string anchor = "elements/element0/anchor";
        var asset = new VisualEffectAsset { Name = "view", DurationSeconds = 1.0, FileName = "view.vfx" };
        asset.Elements.Add(new VisualEffectParticlesElement
        {
            ParticleAssetId = Guid.NewGuid(),
            Anchor = new EffectAnchorData { Position = Vector3.Zero },
            VelocityFrame = new EffectVelocityFrameData { Target = "$target" },
        });
        using VisualEffectAssetInspectorPanel panel = Open(asset);

        Row<VisualEffectAnchorSource>(panel, anchor + "/source").TrySetValue(VisualEffectAnchorSource.Camera);
        Assert.Null(((VisualEffectParticlesElement)panel.Asset!.Elements[0]).Anchor!.Camera);

        ((VisualEffectParticlesElement)panel.Asset!.Elements[0]).VelocityFrame = null;
        Row<VisualEffectAnchorSource>(panel, anchor + "/source").TrySetValue(VisualEffectAnchorSource.Camera);
        panel.FlushPendingRefresh();
        Assert.True(InspectorAdoptionAssert.HasNode(panel.Inspector!, anchor + "/camera_distance"));
        Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, anchor + "/camera_unit"));
    }

    private const string EndAnchor = "elements/element0/end_anchor";
    private const string Way = "elements/element0/path";

    [Fact]
    public void AnEndAnchorAndItsPath_AreEditedUndoneSavedAndOpenedAgain()
    {
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, Way + "/orient"));
            Assert.True(Row<VisualEffectEndAnchorSource>(panel, EndAnchor + "/source").TrySetValue(VisualEffectEndAnchorSource.Target));
            panel.FlushPendingRefresh();
            Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, EndAnchor + "/inherit_bone_rotation"));
            Assert.False(InspectorAdoptionAssert.HasNode(panel.Inspector!, EndAnchor + "/bone_source"));
            Assert.True(Row<Vector3>(panel, EndAnchor + "/offset").TrySetValue(Vector3.UnitY));
            Assert.True(Row<bool>(panel, EndAnchor + "/follow").TrySetValue(false));

            Assert.True(Row<EffectPathOrientation>(panel, Way + "/orient").TrySetValue(EffectPathOrientation.Along));
            Assert.True(Row<EffectPathArrival>(panel, Way + "/at_arrival").TrySetValue(EffectPathArrival.End));
            Assert.True(Row<bool>(panel, Way + "/has_speed").TrySetValue(true));
            Assert.True(Row<bool>(panel, Way + "/has_arc").TrySetValue(true));
            Assert.True(Row<bool>(panel, Way + "/has_wave").TrySetValue(true));
            panel.FlushPendingRefresh();
            Assert.True(Row<float>(panel, Way + "/speed").TrySetValue(12f));
            Assert.True(Row<float>(panel, Way + "/arc_side").TrySetValue(-0.5f));
            Assert.True(Row<float>(panel, Way + "/wave_frequency").TrySetValue(3f));
            Assert.True(Row<bool>(panel, Way + "/wave_taper").TrySetValue(true));
            AssertWay(Mesh(panel));

            // The anchor itself was not touched, and one entry gives the last value back.
            Assert.Equal((Vector3.Zero, true), (Mesh(panel).Anchor.Offset, Mesh(panel).Anchor.Follow));
            EditorHistoryService.Current.SetActiveContext(Context);
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.False(Mesh(panel).Path.Wave.Taper);
            Assert.True(EditorHistoryService.Current.Redo());
            Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        }

        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
        using VisualEffectAssetInspectorPanel again = Open(reopened);
        AssertWay(Mesh(again));
        Assert.Equal(VisualEffectEndAnchorSource.Target, Row<VisualEffectEndAnchorSource>(again, EndAnchor + "/source").GetValue());

        static void AssertWay(VisualEffectMeshElement mesh)
        {
            Assert.Equal(("$target", Vector3.UnitY, false), (mesh.EndAnchor.Target, mesh.EndAnchor.Offset, mesh.EndAnchor.Follow));
            Assert.Equal((12f, EffectPathArrival.End, EffectPathOrientation.Along), (mesh.Path.Speed, mesh.Path.AtArrival, mesh.Path.Orient));
            Assert.Equal((-0.5f, 1f), (mesh.Path.Arc.Side, mesh.Path.Arc.Up));
            Assert.Equal((0.25f, 3f, true), (mesh.Path.Wave.Side, mesh.Path.Wave.FrequencyHz, mesh.Path.Wave.Taper));
        }
    }

    [Fact]
    public void RemovingTheEndAnchor_RemovesItsPathAndItsTrack_InOneEntry()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.DoesNotContain(VisualEffectProperty.PathProgress, VisualEffectAssetEditing.GetAddableProperties(Mesh(panel)));
        Row<VisualEffectEndAnchorSource>(panel, EndAnchor + "/source").TrySetValue(VisualEffectEndAnchorSource.Position);
        panel.FlushPendingRefresh();
        Assert.Contains(VisualEffectProperty.PathProgress, VisualEffectAssetEditing.GetAddableProperties(Mesh(panel)));
        Assert.True(panel.TryEdit("Add track", () => VisualEffectAssetEditing.TryAddTrack(Mesh(panel), VisualEffectProperty.PathProgress) ? null : "no"));
        Assert.True(Row<bool>(panel, Way + "/has_arc").TrySetValue(true));
        panel.FlushPendingRefresh();

        Assert.True(Row<VisualEffectEndAnchorSource>(panel, EndAnchor + "/source").TrySetValue(VisualEffectEndAnchorSource.None));
        Assert.Null(Mesh(panel).EndAnchor);
        Assert.Null(Mesh(panel).Path);
        Assert.Null(Mesh(panel).FindTrack(VisualEffectProperty.PathProgress));
        Assert.True(panel.Asset!.Validate().IsValid);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(Vector3.Zero, Mesh(panel).EndAnchor.Position);
        Assert.Equal(1f, Mesh(panel).Path.Arc.Up);
        Assert.NotNull(Mesh(panel).FindTrack(VisualEffectProperty.PathProgress));
    }

    [Fact]
    public void WhatAPathRefuses_IsRefusedInItsRows_AndTheElementKeepsItsValues()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Row<VisualEffectEndAnchorSource>(panel, EndAnchor + "/source").TrySetValue(VisualEffectEndAnchorSource.Targets);
        panel.FlushPendingRefresh();
        Assert.Equal(["$target"], Mesh(panel).EndAnchor.Targets);

        Row<CameraFacingMode>(panel, Resources + "/facing").TrySetValue(CameraFacingMode.CameraPlane);
        Assert.False(Row<EffectPathOrientation>(panel, Way + "/orient").TrySetValue(EffectPathOrientation.Along));
        Assert.Null(Mesh(panel).Path);
        Row<CameraFacingMode>(panel, Resources + "/facing").TrySetValue(CameraFacingMode.None);

        Assert.True(Row<bool>(panel, Way + "/has_speed").TrySetValue(true));
        panel.FlushPendingRefresh();
        Assert.False(Row<float>(panel, Way + "/speed").TrySetValue(0f));
        Assert.Equal(5f, Mesh(panel).Path.Speed);
        Assert.False(VisualEffectAssetEditing.TryAddTrack(Mesh(panel), VisualEffectProperty.PathProgress));

        Row<VisualEffectAnchorSource>(panel, "elements/element0/anchor/source").TrySetValue(VisualEffectAnchorSource.Camera);
        Assert.Null(Mesh(panel).Anchor.Camera);

        // Back to a straight line over the life: no path is kept in the file.
        Assert.True(Row<bool>(panel, Way + "/has_speed").TrySetValue(false));
        Assert.Null(Mesh(panel).Path);
    }

    [Fact]
    public void TheRolesOfAnEndAnchor_ComeAfterTheOthers_AndThoseItAloneCitesAreKnown()
    {
        var asset = new VisualEffectAsset { Name = "roles", DurationSeconds = 1.0 };
        asset.Elements.Add(new VisualEffectMeshElement { Anchor = new EffectAnchorData { Target = "$caster" }, EndAnchor = new EffectAnchorData { Targets = { "$foe", "$caster" } } });
        asset.Elements.Add(new VisualEffectMeshElement { Anchor = new EffectAnchorData { Target = "$ally" }, EndAnchor = new EffectAnchorData { Target = "$foe" } });
        Assert.Equal(["caster", "ally", "foe"], VisualEffectAssetEditing.CollectRoles(asset));
        Assert.Equal(["foe"], VisualEffectAssetEditing.CollectEndRoles(asset));
    }
}
