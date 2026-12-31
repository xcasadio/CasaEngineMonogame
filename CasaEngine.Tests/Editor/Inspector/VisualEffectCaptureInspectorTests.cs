using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The images of an effect in the Inspector of a <c>.vfx</c>, and the rows of a mesh that shows one (ADR-0568): each edit is one entry of
/// the history, undone and redone, and what is saved is opened again.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectCaptureInspectorTests : IDisposable
{
    private const string HistoryId = "visual-effect-capture-inspector-tests";
    private const string First = "captures/capture0";
    private const string Resources = "elements/element0/resources";
    private const string Anchor = "elements/element0/anchor";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.VisualEffect, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-vfx-capture-" + Guid.NewGuid().ToString("N"));

    public VisualEffectCaptureInspectorTests()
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

    private string FilePath => Path.Combine(_projectDirectory, "capture.vfx");

    private VisualEffectAssetInspectorPanel Open(VisualEffectAsset asset = null)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 900);
        desktop.Windows.Add(window);
        if (asset == null)
        {
            asset = new VisualEffectAsset { Name = "capture", DurationSeconds = 1.0 };
            for (int index = 0; index < 2; index++)
            {
                asset.Elements.Add(new VisualEffectMeshElement
                {
                    ModelAssetId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    Anchor = new EffectAnchorData { Position = Vector3.Zero },
                });
            }
        }

        var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        _ = panel.CreateInspectorContent();
        panel.LoadAsset(asset, FilePath);
        EditorHistoryService.Current.SetActiveContext(Context);
        return panel;
    }

    private static VisualEffectMeshElement Mesh(VisualEffectAssetInspectorPanel panel, int index = 0)
        => Assert.IsType<VisualEffectMeshElement>(panel.Asset!.Elements[index]);

    private static IInspectorProperty<T> Row<T>(VisualEffectAssetInspectorPanel panel, string path)
        => InspectorAdoptionAssert.Property<T>(panel.Inspector!, path);

    private static bool Has(VisualEffectAssetInspectorPanel panel, string path) => InspectorAdoptionAssert.HasNode(panel.Inspector!, path);

    // Writes a row, then shows the change of the shape of the Inspector as the next frame does.
    private static bool Set<T>(VisualEffectAssetInspectorPanel panel, string path, T value)
    {
        bool isSet = Row<T>(panel, path).TrySetValue(value);
        panel.FlushPendingRefresh();
        return isSet;
    }

    private static bool Choose(VisualEffectAssetInspectorPanel panel, string path, string name) => Set(panel, path, new CutsceneChoice(name, name));

    private static string[] Choices(VisualEffectAssetInspectorPanel panel, string path)
        => ((ICutsceneChoiceSource)Row<CutsceneChoice>(panel, path)).Choices.Select(choice => choice.Label).ToArray();

    private static void Undo(VisualEffectAssetInspectorPanel panel)
    {
        Assert.True(EditorHistoryService.Current.Undo());
        panel.FlushPendingRefresh();
    }

    private static void Redo(VisualEffectAssetInspectorPanel panel)
    {
        Assert.True(EditorHistoryService.Current.Redo());
        panel.FlushPendingRefresh();
    }

    private static void AssertValid(VisualEffectAsset asset) => Assert.True(asset.Validate().IsValid, string.Join("; ", asset.Validate().Errors));

    [Fact]
    public void ANewImage_IsValid_AndAMeshShowsItOpaque_ThenAllIsSavedAndOpenedAgain()
    {
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            Assert.True(Has(panel, "captures/none"));
            Assert.Equal(new[] { "(none)" }, Choices(panel, Resources + "/texture_capture"));

            Assert.True(panel.AddCapture());
            panel.FlushPendingRefresh();
            AssertValid(panel.Asset!);
            Assert.Equal(new[] { "(none)", "capture1" }, Choices(panel, Resources + "/texture_capture"));

            Assert.True(Choose(panel, Resources + "/texture_capture", "capture1"));
            Assert.True(Set(panel, Resources + "/surface", VisualEffectMeshSurface.Opaque));
            Assert.Equal(("capture1", VisualEffectMeshSurface.Opaque), (Mesh(panel).TextureCapture, Mesh(panel).Surface));

            Assert.True(Set(panel, First + "/start", 0.25));
            Assert.Contains(panel.Asset!.Validate().Errors, error => error.Path == "elements[0].texture_capture");
            Assert.True(Set(panel, "elements/element0/start", 0.25));
            Assert.True(Set(panel, First + "/targets", "$ground, Rocks"));
            Assert.True(Set(panel, First + "/background", new Vector3(0.5f, 0.25f, 1f)));
            Assert.True(Set(panel, First + "/pixel_width", 1024));
            Assert.True(Set(panel, First + "/camera/width", 8f));
            Assert.True(Set(panel, First + "/camera/height", 4f));
            Assert.True(Set(panel, First + "/camera/far", 30f));
            Assert.True(Set(panel, First + "/camera/anchor/target", "$ground"));
            Assert.True(Set(panel, First + "/camera/anchor/offset", new Vector3(0f, 9f, 0f)));
            Assert.True(Set(panel, First + "/camera/anchor/inherit_bone_rotation", true));
            Assert.True(Set(panel, First + "/camera/anchor/axes", EffectAnchorAxes.RootYaw));
            Assert.False(Has(panel, First + "/camera/anchor/follow"));
            Assert.False(Has(panel, First + "/camera/anchor/bone_source"));
            AssertValid(panel.Asset!);
            Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        }

        Assert.Contains("\"version\": 14", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
        using VisualEffectAssetInspectorPanel again = Open(reopened);
        VisualEffectCapture capture = Assert.Single(again.Asset!.Captures);
        Assert.Equal(new[] { "$ground", "Rocks" }, capture.Targets);
        Assert.Equal((0.25, new Vector3(0.5f, 0.25f, 1f), 1024, 512), (capture.StartSeconds, capture.Background!.Value, capture.PixelWidth, capture.PixelHeight));
        Assert.Equal((8f, 4f, 0.1f, 30f), (capture.Camera.Width, capture.Camera.Height, capture.Camera.Near!.Value, capture.Camera.Far!.Value));
        Assert.Equal(("$ground", new Vector3(0f, 9f, 0f), true, EffectAnchorAxes.RootYaw),
            (capture.Camera.Anchor!.Target, capture.Camera.Anchor.Offset, capture.Camera.Anchor.InheritBoneRotation, capture.Camera.Anchor.Axes));
        Assert.Equal("capture1", Row<CutsceneChoice>(again, Resources + "/texture_capture").GetValue().Value);
    }

    [Fact]
    public void RenamingAnImage_RenamesItsCitations_InOneEntry()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(panel.AddCapture());
        panel.FlushPendingRefresh();
        Assert.True(panel.AddCapture());
        panel.FlushPendingRefresh();
        Assert.True(Set(panel, First + "/camera/type", VisualEffectCaptureCameraType.View));
        Assert.True(Choose(panel, Resources + "/texture_capture", "capture1"));
        Assert.True(Set(panel, "elements/element1/anchor/source", VisualEffectAnchorSource.Capture));
        Assert.True(Choose(panel, "elements/element1/resources/texture_capture", "capture2"));

        Assert.True(Set(panel, First + "/name", "cut"));
        Assert.Equal(("cut", "cut", "cut", "capture2"), Names());
        Undo(panel);
        Assert.Equal(("capture1", "capture1", "capture1", "capture2"), Names());
        Redo(panel);
        Assert.Equal(("cut", "cut", "cut", "capture2"), Names());

        // Another image has it, or it is empty.
        Assert.False(panel.RenameCapture(0, "capture2"));
        Assert.False(panel.RenameCapture(0, " "));
        Assert.Equal(("cut", "cut", "cut", "capture2"), Names());
        AssertValid(panel.Asset!);

        (string, string, string, string) Names()
            => (panel.Asset!.Captures[0].Name, Mesh(panel).TextureCapture, Mesh(panel, 1).Anchor!.Capture, Mesh(panel, 1).TextureCapture);
    }

    [Fact]
    public void AnImage_IsDuplicatedWithItsSettings_AndRemoved_LeavingAProblemWhereItIsCited()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(panel.AddCapture());
        panel.FlushPendingRefresh();
        Assert.True(Set(panel, First + "/name", "ground"));
        Assert.True(Set(panel, First + "/camera/width", 6f));
        Assert.True(Choose(panel, Resources + "/texture_capture", "ground"));

        Assert.True(panel.DuplicateCapture(0));
        panel.FlushPendingRefresh();
        Assert.Equal(new[] { "ground", "ground2" }, panel.Asset!.Captures.Select(capture => capture.Name));
        Assert.Equal(6f, panel.Asset.Captures[1].Camera.Width);

        // The copy is another image.
        Assert.True(Set(panel, "captures/capture1/camera/width", 3f));
        Assert.True(Set(panel, "captures/capture1/targets", "Rocks"));
        Assert.Equal((6f, "$target"), (panel.Asset.Captures[0].Camera.Width, panel.Asset.Captures[0].Targets[0]));

        Assert.True(panel.RemoveCapture(0));
        panel.FlushPendingRefresh();
        Assert.Equal("ground2", Assert.Single(panel.Asset!.Captures).Name);
        Assert.Contains(panel.Asset.Validate().Errors, error => error.Path == "elements[0].texture_capture" && error.Message.Contains("'ground'", StringComparison.Ordinal));
        Assert.Equal("ground (missing)", Row<CutsceneChoice>(panel, Resources + "/texture_capture").GetValue().Label);

        Undo(panel);
        AssertValid(panel.Asset!);
        Assert.False(panel.RemoveCapture(5));
        Assert.False(panel.DuplicateCapture(-1));
    }

    [Fact]
    public void WhatDoesNotGoWithAChoice_LeavesInTheSameEntry()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(panel.AddCapture());
        panel.FlushPendingRefresh();
        Assert.True(Set(panel, First + "/camera/anchor/inherit_bone_rotation", true));
        Assert.True(Set(panel, First + "/camera/anchor/axes", EffectAnchorAxes.RootYaw));
        Assert.True(Set(panel, First + "/background", Vector3.One));

        // The camera of the view has its own orientation and planes.
        Assert.True(Set(panel, First + "/camera/type", VisualEffectCaptureCameraType.View));
        VisualEffectCaptureCamera camera = panel.Asset!.Captures[0].Camera;
        Assert.Equal((Vector3.Zero, null, null, false), (camera.RotationDegrees, camera.Near, camera.Far, camera.Anchor!.InheritBoneRotation));
        Assert.False(Has(panel, First + "/camera/near"));
        Assert.False(Has(panel, First + "/camera/rotation"));
        Assert.False(Has(panel, First + "/camera/anchor/inherit_bone_rotation"));
        AssertValid(panel.Asset);
        Assert.True(Set(panel, First + "/camera/type", VisualEffectCaptureCameraType.Declared));
        AssertValid(panel.Asset!);
        Assert.True(Has(panel, First + "/camera/far"));

        // A transparent image has no background.
        Assert.True(Set(panel, First + "/transparent", true));
        Assert.Null(panel.Asset!.Captures[0].Background);
        Assert.False(Has(panel, First + "/background"));

        // The camera of an image taken once is read once.
        Assert.True(Set(panel, First + "/update", VisualEffectCaptureUpdate.EveryFrame));
        Assert.True(Set(panel, First + "/camera/anchor/follow", false));
        Assert.True(Set(panel, First + "/update", VisualEffectCaptureUpdate.Once));
        Assert.True(panel.Asset!.Captures[0].Camera.Anchor!.Follow);

        // Either entities or a group.
        Assert.True(Set(panel, First + "/subject", VisualEffectCaptureSubject.Group));
        Assert.True(Set(panel, First + "/group", "party"));
        Assert.False(Has(panel, First + "/targets"));
        Assert.Empty(panel.Asset!.Captures[0].Targets);
        AssertValid(panel.Asset);
        Undo(panel);
        Assert.Equal((null, "$target"), (panel.Asset!.Captures[0].Group, Assert.Single(panel.Asset.Captures[0].Targets)));
        Assert.True(Set(panel, First + "/camera/anchor/source", VisualEffectCaptureAnchorSource.Position));
        Assert.True(Has(panel, First + "/camera/anchor/position"));
        AssertValid(panel.Asset!);
    }

    [Fact]
    public void WithABeamOfTheSameNumber_AnImageKeepsItsOwnRows_AndEachEditIsUndoneAlone()
    {
        var asset = new VisualEffectAsset { Name = "capture", DurationSeconds = 1.0, RandomSeed = true };
        asset.Elements.Add(new VisualEffectBeamElement
        {
            Width = 0.5f,
            Anchor = new EffectAnchorData { Position = Vector3.Up },
            EndAnchor = new EffectAnchorData { Position = Vector3.Zero },
        });
        using VisualEffectAssetInspectorPanel panel = Open(asset);
        Assert.True(panel.AddCapture());
        panel.FlushPendingRefresh();
        AssertValid(panel.Asset!);

        // The camera of the image has an orientation, a beam has none, and neither end of a beam is on the frame of an image.
        Assert.True(Has(panel, First + "/camera/anchor/inherit_bone_rotation"));
        Assert.False(Has(panel, Anchor + "/inherit_bone_rotation"));
        Set(panel, Anchor + "/source", VisualEffectAnchorSource.Capture);
        Assert.Equal(Vector3.Up, Beam().Anchor!.Position);

        Assert.True(Set(panel, First + "/camera/anchor/offset", new Vector3(0f, 7f, 0f)));
        Assert.True(Set(panel, Anchor + "/offset", new Vector3(3f, 0f, 0f)));
        Assert.Equal((new Vector3(0f, 7f, 0f), new Vector3(3f, 0f, 0f)), (CameraOffset(), Beam().Anchor!.Offset));
        Undo(panel);
        Assert.Equal((new Vector3(0f, 7f, 0f), Vector3.Zero), (CameraOffset(), Beam().Anchor!.Offset));
        Undo(panel);
        Assert.NotEqual(new Vector3(0f, 7f, 0f), CameraOffset());
        Undo(panel);
        Assert.Empty(panel.Asset!.Captures);
        Assert.Equal((0.5f, true), (Beam().Width, panel.Asset.RandomSeed));
        Redo(panel);
        Redo(panel);
        Assert.Equal(new Vector3(0f, 7f, 0f), CameraOffset());
        Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        Assert.Contains("\"version\": 15", File.ReadAllText(FilePath), StringComparison.Ordinal);

        VisualEffectBeamElement Beam() => Assert.IsType<VisualEffectBeamElement>(panel.Asset!.Elements[0]);

        Vector3 CameraOffset() => panel.Asset!.Captures[0].Camera.Anchor!.Offset;
    }

    [Fact]
    public void AValueTheFormatRefuses_IsRefusedAndLeavesTheImage()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(panel.AddCapture());
        panel.FlushPendingRefresh();

        Assert.False(Set(panel, First + "/pixel_width", 8));
        Assert.False(Set(panel, First + "/camera/width", 0f));
        Assert.False(Set(panel, First + "/camera/far", 0.05f));
        Assert.False(Set(panel, First + "/start", 1.0));
        Assert.False(Set(panel, First + "/targets", " "));
        VisualEffectCapture capture = panel.Asset!.Captures[0];
        Assert.Equal((512, 2f, 10f, 0.0, 1), (capture.PixelWidth, capture.Camera.Width, capture.Camera.Far, capture.StartSeconds, capture.Targets.Count));
        AssertValid(panel.Asset);
    }

    [Fact]
    public void AMesh_StandsOnTheFrameOfAnImageOfTheView()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(panel.AddCapture());
        panel.FlushPendingRefresh();
        Set(panel, Anchor + "/source", VisualEffectAnchorSource.Capture);
        Assert.Null(Mesh(panel).Anchor!.Capture);

        Assert.True(Set(panel, First + "/camera/type", VisualEffectCaptureCameraType.View));
        Assert.True(Set(panel, Anchor + "/source", VisualEffectAnchorSource.Target));
        Assert.True(Set(panel, Anchor + "/follow", false));
        Assert.True(Set(panel, Resources + "/facing", CameraFacingMode.CameraPlane));
        Assert.True(Set(panel, Anchor + "/source", VisualEffectAnchorSource.Capture));
        EffectAnchorData anchor = Mesh(panel).Anchor!;
        Assert.Equal(("capture1", null, true, CameraFacingMode.None), (anchor.Capture, anchor.Target, anchor.Follow, Mesh(panel).Facing));
        Assert.True(Set(panel, Anchor + "/offset", new Vector3(0f, 0f, 0.1f)));
        Assert.False(Has(panel, Anchor + "/follow"));
        AssertValid(panel.Asset!);
        Assert.Equal(VisualEffectAnchorSource.Capture, Row<VisualEffectAnchorSource>(panel, Anchor + "/source").GetValue());

        // Its frame is chosen, not taken away; another place leaves it.
        Set(panel, Anchor + "/capture", new CutsceneChoice("(none)", string.Empty));
        Assert.Equal("capture1", Mesh(panel).Anchor!.Capture);
        Assert.True(Set(panel, Anchor + "/source", VisualEffectAnchorSource.Position));
        Assert.Equal((null, Vector3.Zero), (Mesh(panel).Anchor!.Capture, Mesh(panel).Anchor!.Position!.Value));
        Undo(panel);
        Assert.Equal("capture1", Mesh(panel).Anchor!.Capture);
    }

    [Fact]
    public void AnOpaqueSurface_IsRefusedWithWhatBlends_AndOffersNoTrackThatDoes()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(Set(panel, Resources + "/blend", RiggedMaterialBlendMode.Additive));
        Assert.False(Set(panel, Resources + "/surface", VisualEffectMeshSurface.Opaque));
        Assert.Equal(VisualEffectMeshSurface.Transparent, Mesh(panel).Surface);
        Assert.True(Set(panel, Resources + "/blend", RiggedMaterialBlendMode.Alpha));
        Assert.True(Set(panel, Resources + "/surface", VisualEffectMeshSurface.Opaque));

        List<VisualEffectProperty> addable = VisualEffectAssetEditing.GetAddableProperties(Mesh(panel));
        Assert.DoesNotContain(VisualEffectProperty.Opacity, addable);
        Assert.DoesNotContain(VisualEffectProperty.Blend, addable);
        Assert.Contains(VisualEffectProperty.Position, addable);
        Assert.Contains(VisualEffectProperty.TintColor, addable);
    }

    [Fact]
    public void TheRolesOfTheImages_AreThoseOfTheEffect()
    {
        var asset = new VisualEffectAsset { Name = "roles", DurationSeconds = 1.0 };
        VisualEffectCapture capture = VisualEffectAssetEditing.AddCapture(asset);
        capture.Targets.Add("$ground");
        capture.Targets.Add("Rocks");
        capture.Camera.Anchor!.Target = "$center";

        Assert.Equal(new[] { "target", "ground", "center" }, VisualEffectAssetEditing.CollectRoles(asset));
        Assert.Empty(VisualEffectAssetEditing.CollectEndRoles(asset));
    }

    [Fact]
    public void EditingATrail_KeepsTheAxesOfItsAnchor()
    {
        var asset = new VisualEffectAsset { Name = "trail", DurationSeconds = 1.0 };
        var trail = (VisualEffectTrailElement)VisualEffectAssetEditing.AddElement(asset, VisualEffectElementType.Trail);
        trail.Anchor!.Axes = EffectAnchorAxes.RootYaw;

        Assert.True(VisualEffectAssetEditing.TryEditTrail(asset, 0, edited => edited.SegmentLifetimeSeconds = 0.3, out string error), error);

        var after = (VisualEffectTrailElement)asset.Elements[0];
        Assert.Equal((0.3, EffectAnchorAxes.RootYaw), (after.SegmentLifetimeSeconds, after.Anchor!.Axes));
    }
}
