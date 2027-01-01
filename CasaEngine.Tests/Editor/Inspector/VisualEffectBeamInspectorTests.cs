using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>A beam in the Inspector of a <c>.vfx</c> (ADR-0416): each setting edited, undone, redone, refused, saved and opened again.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectBeamInspectorTests : IDisposable
{
    private const string HistoryId = "visual-effect-beam-inspector-tests";
    private const string Node = "elements/element0";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.VisualEffect, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-vfx-beam-" + Guid.NewGuid().ToString("N"));

    public VisualEffectBeamInspectorTests()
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

    private string FilePath => Path.Combine(_projectDirectory, "bolt.vfx");

    private VisualEffectAssetInspectorPanel Open(VisualEffectAsset asset = null)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 900);
        desktop.Windows.Add(window);
        var panel = new VisualEffectAssetInspectorPanel(window, null, null);
        panel.SetHistoryContextId(HistoryId);
        _ = panel.CreateInspectorContent();
        panel.LoadAsset(asset ?? new VisualEffectAsset { Name = "bolt", DurationSeconds = 1.0 }, FilePath);
        if (asset == null)
        {
            Assert.True(panel.AddElement(VisualEffectElementType.Beam));
            panel.FlushPendingRefresh();
        }

        return panel;
    }

    private static VisualEffectBeamElement Beam(VisualEffectAssetInspectorPanel panel)
        => Assert.IsType<VisualEffectBeamElement>(panel.Asset!.Elements[0]);

    private static IInspectorProperty<T> Row<T>(VisualEffectAssetInspectorPanel panel, string path)
        => InspectorAdoptionAssert.Property<T>(panel.Inspector!, $"{Node}/{path}");

    private static bool Has(VisualEffectAssetInspectorPanel panel, string path) => InspectorAdoptionAssert.HasNode(panel.Inspector!, $"{Node}/{path}");

    private static T[] Fields<T>(VisualEffectAssetInspectorPanel panel, string path)
        where T : MGElement
    {
        Assert.True(panel.Inspector!.Tree.TryFind($"{Node}/{path}/editor", out InspectorNode node), path);
        return Descendants(node.CustomElement).ToArray();

        static IEnumerable<T> Descendants(MGElement element)
            => element.GetVisualTreeChildren(true, true).SelectMany(child => (child is T match ? [match] : Enumerable.Empty<T>()).Concat(Descendants(child)));
    }

    [Fact]
    public void ANewBeam_IsValid_AndGoesToTheTargetOfTheAction()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(panel.Asset!.Validate().IsValid, string.Join("; ", panel.Asset.Validate().Errors));
        Assert.Equal(["target"], VisualEffectAssetEditing.CollectEndRoles(panel.Asset));
        Assert.Contains("beam", panel.Inspector!.Tree.TryFind(Node, out InspectorNode node) ? node.DisplayName : string.Empty, StringComparison.Ordinal);
        Assert.Equal(
            [VisualEffectProperty.Color, VisualEffectProperty.Opacity, VisualEffectProperty.Blend, VisualEffectProperty.Visible, VisualEffectProperty.UvOffset,
                VisualEffectProperty.VisibleLength],
            VisualEffectAssetEditing.GetAddableProperties(Beam(panel)).OrderBy(property => property));

        // The track of the drawn part starts at the whole beam.
        Assert.True(panel.AddTrack(0, VisualEffectProperty.VisibleLength));
        Assert.Equal(1f, Beam(panel).FindTrack(VisualEffectProperty.VisibleLength).Evaluate(0.0).X);
        Assert.True(panel.Asset.Validate().IsValid);
    }

    [Fact]
    public void EverySetting_IsOneEntryOfTheHistory_AndIsSavedAndOpenedAgain()
    {
        Guid texture = Guid.Parse("22222222-2222-2222-2222-222222222222");
        string edited;
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            EditorHistoryService.Current.SetActiveContext(Context);
            var states = new List<string> { VisualEffectAssetEditing.Capture(panel.Asset!) };
            Edit("beam/segments", 24, b => b.Segments);
            Edit("beam/width", 0.25f, b => b.Width);
            Edit("beam/jitter", 0.75f, b => b.Jitter);
            Edit("beam/jitter_interval", 0.125, b => b.JitterIntervalSeconds);
            Edit("beam/jitter_smooth", true, b => b.JitterSmooth);
            Edit("beam/jitter_scroll", -1.5f, b => b.JitterScrollSpeed);
            Edit("beam/has_width_curve", true, b => b.WidthOverLength != null);
            Edit("beam/has_branches", true, b => b.Branches != null);
            Edit("beam/branch_count", 5, b => b.Branches.Count);
            Edit("beam/branch_length_min", 0.1f, b => b.Branches.LengthMin);
            Edit("beam/branch_length_max", 0.6f, b => b.Branches.LengthMax);
            Edit("beam/branch_angle", 45f, b => b.Branches.AngleDegrees);
            Edit("beam/branch_segments", 9, b => b.Branches.Segments);
            Edit("beam/branch_width", 0.25f, b => b.Branches.WidthScale);
            Edit("appearance/texture", texture, b => b.TextureAssetId!.Value);
            Edit("appearance/texture_mode", VisualEffectBeamTextureMode.Tile, b => b.TextureMode);
            Edit("appearance/texture_tile_length", 2.5f, b => b.TextureTileLength!.Value);
            Edit("appearance/blend", RiggedMaterialBlendMode.Additive, b => b.Blend);
            Edit("appearance/has_color", true, b => b.ColorOverLength != null);
            Edit("anchor/source", VisualEffectAnchorSource.Target, b => b.Anchor.Target == "$target" ? VisualEffectAnchorSource.Target : VisualEffectAnchorSource.Action);
            Edit("anchor/bone", "Hand", b => b.Anchor.Bone);
            Edit("end_anchor/source", VisualEffectEndAnchorSource.Position, b => b.EndAnchor.Position.HasValue ? VisualEffectEndAnchorSource.Position : VisualEffectEndAnchorSource.None);
            Edit("end_anchor/position", new Vector3(0f, 8f, 0f), b => b.EndAnchor.Position!.Value);
            Edit("end_anchor/follow", false, b => b.EndAnchor.Follow);

            edited = states[^1];
            Assert.True(panel.Asset!.Validate().IsValid, string.Join("; ", panel.Asset.Validate().Errors));
            for (int state = states.Count - 2; state >= 0; state--)
            {
                Assert.True(EditorHistoryService.Current.Undo());
                Assert.Equal(states[state], VisualEffectAssetEditing.Capture(panel.Asset!));
            }

            for (int state = 1; state < states.Count; state++)
            {
                Assert.True(EditorHistoryService.Current.Redo());
                Assert.Equal(states[state], VisualEffectAssetEditing.Capture(panel.Asset!));
            }

            Assert.True(panel.TrySaveLoadedAsset(out string error), error);

            void Edit<T>(string row, T value, Func<VisualEffectBeamElement, T> read)
            {
                Assert.True(Row<T>(panel, row).TrySetValue(value), $"{row}: {panel.StatusMessage}");
                panel.FlushPendingRefresh();
                Assert.Equal(value, read(Beam(panel)));
                states.Add(VisualEffectAssetEditing.Capture(panel.Asset!));
                Assert.NotEqual(states[^2], states[^1]);
            }
        }

        Assert.Contains("\"version\": 15", File.ReadAllText(FilePath), StringComparison.Ordinal);
        Assert.True(VisualEffectAssetInspectorPanel.TryLoadAsset(FilePath, out VisualEffectAsset reopened, out string loadError), loadError);
        using VisualEffectAssetInspectorPanel again = Open(reopened);
        Assert.Equal(edited, VisualEffectAssetEditing.Capture(again.Asset!));
        Assert.Equal(5, Row<int>(again, "beam/branch_count").GetValue());

        // The rows of a setting that is off leave with it.
        Assert.True(Row<VisualEffectBeamTextureMode>(again, "appearance/texture_mode").TrySetValue(VisualEffectBeamTextureMode.Stretch));
        Assert.True(Row<bool>(again, "beam/has_branches").TrySetValue(false));
        again.FlushPendingRefresh();
        Assert.False(Has(again, "appearance/texture_tile_length"));
        Assert.False(Has(again, "beam/branch_count"));
        Assert.Null(Beam(again).TextureTileLength);
        Assert.True(again.Asset!.Validate().IsValid);
    }

    [Fact]
    public void WhatABeamRefuses_IsRefusedInItsRows_AndTheElementKeepsItsValues()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(Row<bool>(panel, "beam/has_branches").TrySetValue(true));
        panel.FlushPendingRefresh();
        string before = VisualEffectAssetEditing.Capture(panel.Asset!);

        Refuses("beam/width", 0f, "width");
        Refuses("beam/segments", 65, "segments");
        Refuses("beam/segments", 1, "2 or more with branches");
        Refuses("beam/jitter", -1f, "jitter");
        Refuses("beam/branch_count", 9, "count");
        Refuses("beam/branch_length_min", 0.9f, "length_max");
        Refuses("beam/branch_angle", 91f, "angle_degrees");
        Refuses("end_anchor/source", VisualEffectEndAnchorSource.None, "is required by a beam element");
        Row<VisualEffectAnchorSource>(panel, "anchor/source").TrySetValue(VisualEffectAnchorSource.Camera);
        Assert.Contains("a beam cannot start there", panel.StatusMessage, StringComparison.Ordinal);
        Assert.Equal(before, VisualEffectAssetEditing.Capture(panel.Asset!));

        // A beam has no orientation: the row of the rotation of the bone is not there.
        Assert.True(Row<VisualEffectAnchorSource>(panel, "anchor/source").TrySetValue(VisualEffectAnchorSource.Target));
        panel.FlushPendingRefresh();
        Assert.False(Has(panel, "anchor/inherit_bone_rotation"));
        Assert.False(Has(panel, "end_anchor/inherit_bone_rotation"));
        Assert.True(Has(panel, "anchor/offset_in_bone_space"));

        void Refuses<T>(string row, T value, string reason)
        {
            Assert.False(Row<T>(panel, row).TrySetValue(value), row);
            Assert.Contains(reason, panel.StatusMessage, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheKeysOfTheWidthAndOfTheColour_AreEditedByTheSharedEditors()
    {
        const string Widths = "beam/width_over_length";
        const string Colors = "appearance/color_over_length";
        using VisualEffectAssetInspectorPanel panel = Open();
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(Row<bool>(panel, "beam/has_width_curve").TrySetValue(true));
        Assert.True(Row<bool>(panel, "appearance/has_color").TrySetValue(true));
        panel.FlushPendingRefresh();
        string white = VisualEffectAssetEditing.Capture(panel.Asset!);
        int keys = Beam(panel).WidthOverLength.Keys.Count;

        Fields<NumericField>(panel, Widths).First(field => field.Label == "V").Value = 0.5f;
        Assert.Equal(0.5f, Beam(panel).WidthOverLength.Keys[0].Value);
        Fields<Vector3ColorEditor>(panel, Colors)[0].Value = new Vector3(4f, 2f, 0f);
        ColorGradientKey key = Beam(panel).ColorOverLength.ColorKeys[0];
        Assert.Equal((4f, new Color(255, 128, 0)), (key.Intensity, key.Color));

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(white, VisualEffectAssetEditing.Capture(panel.Asset!));
        panel.FlushPendingRefresh();

        // A width below 0 is refused with its reason, and the rows show the stored keys again.
        Fields<NumericField>(panel, Widths).First(field => field.Label == "V").Value = -1f;
        Assert.Contains("must be zero or more", panel.StatusMessage, StringComparison.Ordinal);
        Assert.Equal(white, VisualEffectAssetEditing.Capture(panel.Asset!));
        panel.FlushPendingRefresh();
        Assert.Equal(1f, Fields<NumericField>(panel, Widths).First(field => field.Label == "V").Value);

        // A selected key keeps its identity when it moves, and when its removal is refused.
        Guid first = panel.Selection.GetId($"{Node}/{Widths}/key0");
        Assert.True(panel.Selection.Select(first));
        if (keys > 1)
        {
            Fields<NumericField>(panel, Widths).First(field => field.Label == "T").Value = 0.9f;
            panel.FlushPendingRefresh();
        }

        Assert.Equal(first, panel.Selection.SelectedId);
        Assert.Equal(keys, Beam(panel).WidthOverLength.Keys.Count);
    }

    [Fact]
    public void AKeyWhoseRemovalIsRefused_KeepsItsIdentityAndItsSelection()
    {
        const string Widths = "beam/width_over_length";
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(Row<bool>(panel, "beam/has_width_curve").TrySetValue(true));
        panel.FlushPendingRefresh();
        RemoveFirst();
        Assert.Single(Beam(panel).WidthOverLength.Keys);
        Guid last = panel.Selection.GetId($"{Node}/{Widths}/key0");
        Assert.NotEqual(Guid.Empty, last);
        Assert.True(panel.Selection.Select(last));

        RemoveFirst();
        Assert.Contains("needs at least one key", panel.StatusMessage, StringComparison.Ordinal);
        Assert.Single(Beam(panel).WidthOverLength.Keys);
        Assert.Equal(last, panel.Selection.GetId($"{Node}/{Widths}/key0"));
        Assert.Equal(last, panel.Selection.SelectedId);

        void RemoveFirst()
        {
            MGButton button = Fields<MGButton>(panel, Widths).First(candidate => candidate.Content is MGTextBlock { Text: "Remove" });
            button.Command(button);
            panel.FlushPendingRefresh();
        }
    }

    [Fact]
    public void AColourKeyThatMovesPastAnother_KeepsItsIdentityItsColourAndItsIntensity()
    {
        const string Colors = "appearance/color_over_length";
        using VisualEffectAssetInspectorPanel panel = Open();
        VisualEffectAsset asset = panel.Asset!;
        var gradient = new ColorGradient();
        gradient.AddColorKey(0f, Color.Red, 3f);
        gradient.AddColorKey(0.5f, Color.Lime);
        gradient.AddColorKey(1f, Color.Blue);
        ((VisualEffectBeamElement)asset.Elements[0]).ColorOverLength = gradient;
        using VisualEffectAssetInspectorPanel edited = Open(asset);
        edited.FlushPendingRefresh();
        Guid red = edited.Selection.GetId($"{Node}/{Colors}/color0");
        Guid lime = edited.Selection.GetId($"{Node}/{Colors}/color1");
        Assert.NotEqual(Guid.Empty, red);
        Assert.True(edited.Selection.Select(red));

        Fields<NumericField>(edited, Colors).First(field => field.Label == "T").Value = 0.75f;
        edited.FlushPendingRefresh();

        Assert.Equal([(0.5f, Color.Lime, 1f), (0.75f, Color.Red, 3f), (1f, Color.Blue, 1f)],
            Beam(edited).ColorOverLength.ColorKeys.Select(key => (key.Time, key.Color, key.Intensity)));
        Assert.Equal(lime, edited.Selection.GetId($"{Node}/{Colors}/color0"));
        Assert.Equal(red, edited.Selection.GetId($"{Node}/{Colors}/color1"));
        Assert.Equal(red, edited.Selection.SelectedId);
    }

    [Fact]
    public void TheRandomSeed_IsARowOfTheEffect()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        IInspectorProperty<bool> row = InspectorAdoptionAssert.Property<bool>(panel.Inspector!, "effect/random_seed");
        Assert.False(row.GetValue());
        Assert.True(row.TrySetValue(true));
        Assert.True(panel.Asset!.RandomSeed);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.False(panel.Asset!.RandomSeed);
    }

    [Fact]
    public void TheDrawOrder_IsARowOfTheEffect_UndoneRedoneSavedAndOpenedAgain()
    {
        using (VisualEffectAssetInspectorPanel panel = Open())
        {
            IInspectorProperty<int> row = InspectorAdoptionAssert.Property<int>(panel.Inspector!, "effect/draw_order");
            Assert.Equal(0, row.GetValue());
            Assert.True(row.TrySetValue(1));
            Assert.Equal(1, panel.Asset!.DrawOrder);
            EditorHistoryService.Current.SetActiveContext(Context);
            Assert.True(EditorHistoryService.Current.Undo());
            Assert.Equal(0, panel.Asset!.DrawOrder);
            Assert.True(EditorHistoryService.Current.Redo());
            Assert.Equal(1, panel.Asset!.DrawOrder);
            Assert.True(panel.TrySaveLoadedAsset(out string error), error);
        }

        var written = new VisualEffectAsset();
        written.Load(Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(FilePath)));
        Assert.Empty(written.LoadErrors);
        using VisualEffectAssetInspectorPanel opened = Open(written);
        Assert.Equal(1, InspectorAdoptionAssert.Property<int>(opened.Inspector!, "effect/draw_order").GetValue());
    }

    [Fact]
    public void TheBoneOfEachEnd_IsHighlightedOnTheStandIn()
    {
        using VisualEffectAssetInspectorPanel panel = Open();
        Assert.True(Row<VisualEffectAnchorSource>(panel, "anchor/source").TrySetValue(VisualEffectAnchorSource.Target));
        panel.FlushPendingRefresh();
        var actor = new Framework.Scene.Entities.Entity
        {
            Name = "Actor",
            RootComponent = new Framework.Scene.Entities.Components.SkinnedMeshComponent { SkinnedMesh = Cutscenes.PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() },
        };
        panel.SetStandInForTests(actor);
        panel.FlushPendingRefresh();
        Assert.True(Row<CutsceneChoice>(panel, "anchor/bone").TrySetValue(new CutsceneChoice("Hand", "Hand")));
        panel.FlushPendingRefresh();
        Assert.True(Row<CutsceneChoice>(panel, "end_anchor/bone").TrySetValue(new CutsceneChoice("Root", "Root")));
        panel.FlushPendingRefresh();
        Assert.Equal(("Hand", "Root"), (Beam(panel).Anchor.Bone, Beam(panel).EndAnchor.Bone));
        Assert.True(panel.Selection.Select(panel.Selection.GetId(Node)));
        panel.FlushPendingRefresh();
        Assert.Equal(2, panel.HighlightedJoints.Count);
    }
}
