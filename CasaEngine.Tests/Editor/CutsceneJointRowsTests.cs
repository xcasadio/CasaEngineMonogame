using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Cutscenes;
using CasaEngine.Tests.Editor.Inspector;
using MGUI.Core.UI.Inspector;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The bone fields of the Inspector view of a cutscene document (ADR-0381 D3, D5, D6, D9): a list of the joints of the model the
/// preview world binds, "(none)" first, a point shown as "name (point)" and written as its name, a stored name the model lacks
/// kept and marked "(missing)", and a text field when nothing can be listed. The preview world is given to the document
/// directly (<see cref="CutsceneAssetInspectorPanel.SetPreviewWorldForTests"/>).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneJointRowsTests : IDisposable
{
    private const string ContextId = CasaEngine.Editor.Workspaces.EditorPanelIds.CutsceneAssetDocumentPrefix + "joints";

    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Cutscene, ContextId);

    private readonly string _projectDirectory;
    private readonly string _previousProjectPath;
    private readonly List<CutsceneAssetInspectorPanel> _panels = [];
    private readonly List<string> _probes = [];

    public CutsceneJointRowsTests()
    {
        _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-cutscene-joints-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_projectDirectory);
        _previousProjectPath = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
    }

    public void Dispose()
    {
        foreach (var panel in _panels)
        {
            panel.Dispose();
        }

        foreach (string probe in _probes)
        {
            AttachPointJointTests.DeleteProbeDirectory(probe);
        }

        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        EditorDirtyStateService.Current.Remove(Context);
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();

        try
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is harmless.
        }
    }

    /// <summary>A cutscene with the role "hero" and four actions that cite a bone, written as a sample file is.</summary>
    private const string CutsceneText = """
        {
          "id": "3f0e9b8c-5a1d-4e7f-8b2c-6d9a0e1f2b3c",
          "name": "Joints",
          "type": "CutsceneAsset",
          "version": 2,
          "schema_version": 2,
          "roles": [ "hero" ],
          "root_action": {
            "type": "Sequence",
            "actions": [
              { "type": "PlaySound", "sound_asset_id": "00000000-0000-0000-0000-000000000000", "entity": "$hero", "bone": "tip_socket" },
              { "type": "PlayEffect", "effect": "00000000-0000-0000-0000-000000000000", "entity": "$hero", "bone": "tip_sockte" },
              { "type": "CameraShot", "eye": { "target": "$hero", "bone": "arm" }, "focus": { "targets": [ "$hero" ], "bone": "arm" } },
              { "type": "PlayCameraTrack", "entity": "Camera", "track": "orbit", "follow": "$hero" }
            ]
          }
        }
        """;

    private sealed class Rig
    {
        public required CutsceneAssetInspectorPanel Document { get; init; }

        public required CutsceneDetailsPanel Details { get; init; }

        public required string FullPath { get; init; }

        public CutsceneActionData Action(int index) => ((SequenceCutsceneActionData)Document.Session!.Asset.RootAction!).Actions[index];

        public CutsceneActionData Select(int index)
        {
            CutsceneActionData action = Action(index);
            Document.SelectAction(null);
            Document.SelectAction(action);
            return action;
        }

        private InspectorRow RowOf(string key)
        {
            Assert.True(Details.Inspector!.Tree.TryFind("properties/" + key, out InspectorNode node), $"No property '{key}'.");
            Assert.True(Details.Inspector.TryGetRow(node, out InspectorRow row), $"The row of '{key}' is not built.");
            return row;
        }

        public CutsceneChoiceValueEditor Choice(string key) => Assert.IsType<CutsceneChoiceValueEditor>(RowOf(key).Editor);

        public bool IsText(string key) => RowOf(key).Editor is not CutsceneChoiceValueEditor;
    }

    private Rig Open()
    {
        string fullPath = Path.Combine(_projectDirectory, "Joints.cutscene");
        File.WriteAllText(fullPath, CutsceneText);
        Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(fullPath, out var session));

        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        var panel = new CutsceneAssetInspectorPanel(harness.Window);
        _panels.Add(panel);
        panel.SetHistoryContextId(ContextId);
        panel.LoadAsset(session!, fullPath);

        var details = new CutsceneDetailsPanel(harness.Window);
        harness.Window.SetContent(details.CreateContent());
        details.SetEditorPanel(panel);
        return new Rig { Document = panel, Details = details, FullPath = fullPath };
    }

    /// <summary>A world with the attach point rig as "Rig", and a binding of "hero" to it.</summary>
    private (World World, CutscenePreviewBinding Binding, Entity Rig) RigWorld()
    {
        string probe = AttachPointJointTests.CreateAttachPointGltfProbe();
        _probes.Add(probe);
        var world = new World();
        var rig = new Entity { Name = "Rig", RootComponent = AttachPointJointTests.CreateRig(probe) };
        world.Entities.Add(rig);
        return (world, Bind(rig), rig);
    }

    private static CutscenePreviewBinding Bind(Entity entity)
        => CutscenePreviewBinding.None with { IsBound = true, Roles = new Dictionary<string, Entity>(StringComparer.Ordinal) { ["hero"] = entity } };

    private static List<string> Labels(CutsceneChoiceValueEditor editor) => editor.ShownChoices.Select(choice => choice.Label).ToList();

    private static void Pick(CutsceneChoiceValueEditor editor, string label)
        => editor.Combo.SelectedItem = editor.ShownChoices.Single(choice => choice.Label == label);

    [Fact]
    public void ABoundRole_ListsTheJointsOfItsModel_APointUnderItsLabel()
    {
        var rig = Open();
        var (world, binding, _) = RigWorld();
        rig.Document.SetPreviewWorldForTests(world, binding);
        rig.Select(0);

        CutsceneChoiceValueEditor row = rig.Choice("bone");

        Assert.Equal("(none)", Labels(row)[0]);
        Assert.Contains("arm", Labels(row));
        Assert.Contains("tip_socket (point)", Labels(row));
        Assert.Equal("tip_socket (point)", row.Combo.SelectedItem.Label);
        Assert.Equal("tip_socket", row.Combo.SelectedItem.Value);
    }

    [Fact]
    public void ChoosingAPoint_WritesItsNameAlone_AndNoneClearsTheBone()
    {
        var rig = Open();
        var (world, binding, _) = RigWorld();
        rig.Document.SetPreviewWorldForTests(world, binding);
        var action = (PlaySoundCutsceneActionData)rig.Select(0);

        Pick(rig.Choice("bone"), "arm");
        Assert.Equal("arm", action.Bone);

        Pick(rig.Choice("bone"), "tip_socket (point)");
        Assert.Equal("tip_socket", action.Bone);

        Pick(rig.Choice("bone"), "(none)");
        Assert.Equal(string.Empty, action.Bone);
    }

    [Fact]
    public void ANameTheModelLacks_IsKeptAndMarkedMissing()
    {
        var rig = Open();
        var (world, binding, _) = RigWorld();
        rig.Document.SetPreviewWorldForTests(world, binding);
        var action = (PlayEffectCutsceneActionData)rig.Select(1);

        CutsceneChoiceValueEditor row = rig.Choice("bone");

        Assert.Equal("tip_sockte (missing)", row.Combo.SelectedItem.Label);
        Assert.Equal("tip_sockte", action.Bone);
        Assert.False(rig.Document.IsDirty);
    }

    [Fact]
    public void WithoutAPreviewWorld_OrABinding_TheBoneStaysAText()
    {
        var rig = Open();
        rig.Select(0);
        Assert.True(rig.IsText("bone"));

        var (world, _, _) = RigWorld();
        rig.Document.SetPreviewWorldForTests(world, CutscenePreviewBinding.None);
        rig.Select(0);
        Assert.True(rig.IsText("bone"));
    }

    [Fact]
    public void ACameraShotPoint_ListsUnderTarget_AndStaysATextUnderTargets()
    {
        var rig = Open();
        var (world, binding, _) = RigWorld();
        rig.Document.SetPreviewWorldForTests(world, binding);
        rig.Select(2);

        Assert.Equal("arm", rig.Choice("eye.bone").Combo.SelectedItem.Label);
        Assert.True(rig.IsText("focus.bone"));
    }

    [Fact]
    public void TheFollowOfACameraTrack_GivesTheListOfItsBone()
    {
        var rig = Open();
        var (world, binding, _) = RigWorld();
        rig.Document.SetPreviewWorldForTests(world, binding);
        rig.Select(3);

        Assert.Equal("(none)", rig.Choice("bone").Combo.SelectedItem.Label);
    }

    [Fact]
    public void ChangingTheEntity_BuildsTheListAnew()
    {
        var rig = Open();
        var (world, binding, _) = RigWorld();
        world.Entities.Add(new Entity { Name = "Actor", RootComponent = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() } });
        rig.Document.SetPreviewWorldForTests(world, binding);
        CutsceneActionData action = rig.Select(0);
        Assert.Contains("tip_socket (point)", Labels(rig.Choice("bone")));

        Assert.Null(rig.Document.SetProperty(action, CutsceneActionPropertyEditor.FindProperty(action, "entity")!, "Actor"));

        Assert.Equal(["(none)", "Root", "Hand", "tip_socket (missing)"], Labels(rig.Choice("bone")));
    }

    [Fact]
    public void AnotherPreviewWorld_WithTheActionSelected_BuildsTheListAnew()
    {
        var rig = Open();
        rig.Select(0);
        Assert.True(rig.IsText("bone"));

        var (world, binding, _) = RigWorld();
        rig.Document.SetPreviewWorldForTests(world, binding);
        Assert.Contains("tip_socket (point)", Labels(rig.Choice("bone")));

        var other = new World();
        var actor = new Entity { Name = "Actor", RootComponent = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh() } };
        other.Entities.Add(actor);
        rig.Document.SetPreviewWorldForTests(other, Bind(actor));
        Assert.Equal(["(none)", "Root", "Hand", "tip_socket (missing)"], Labels(rig.Choice("bone")));
    }

    /// <summary>The same joints in the same order: only the declaration of "prop" differs (ADR-0395).</summary>
    [Fact]
    public void AJointThatBecomesADeclaredAttachPoint_BuildsTheListAnew()
    {
        var rig = Open();
        var (bones, boneBinding) = MarkWorld();
        rig.Document.SetPreviewWorldForTests(bones, boneBinding);
        rig.Select(0);
        List<string> before = Labels(rig.Choice("bone"));
        Assert.Contains("prop", before);

        var (points, pointBinding) = MarkWorld((GltfAttachPointMarkTests.Prop, true));
        rig.Document.SetPreviewWorldForTests(points, pointBinding);

        Assert.Equal(before.Select(label => label == "prop" ? "prop (point)" : label), Labels(rig.Choice("bone")));
    }

    private (World World, CutscenePreviewBinding Binding) MarkWorld(params (string Node, Newtonsoft.Json.Linq.JToken Mark)[] marks)
    {
        string probe = GltfAttachPointMarkTests.CreateProbe(marks);
        _probes.Add(probe);
        var world = new World();
        var entity = new Entity { Name = "Rig", RootComponent = AttachPointJointTests.CreateRig(probe) };
        world.Entities.Add(entity);
        return (world, Bind(entity));
    }

    [Fact]
    public void ChoosingTheValueAlreadyWritten_ChangesNothing_AndTheSavedFileKeepsItsBytes()
    {
        var rig = Open();
        byte[] before = File.ReadAllBytes(rig.FullPath);
        var (world, binding, _) = RigWorld();
        rig.Document.SetPreviewWorldForTests(world, binding);
        rig.Select(0);

        Pick(rig.Choice("bone"), "tip_socket (point)");
        rig.Select(2);
        Pick(rig.Choice("eye.bone"), "arm");

        Assert.False(rig.Document.IsDirty);
        Assert.True(rig.Document.TrySaveLoadedAsset(out string? error), error);
        Assert.Equal(before, File.ReadAllBytes(rig.FullPath));
    }

    // ---- The joints the selection cites (T3.2) ----

    private static int JointIndex(Entity rig, string name)
    {
        var mesh = Assert.IsType<SkinnedMeshComponent>(rig.RootComponent);
        Assert.True(mesh.CurrentModelPose.Skeleton.TryGetJointIndex(name, out int index));
        return index;
    }

    [Fact]
    public void TheSelectedAction_HighlightsTheJointsItCites_AndDeselectingClearsThem()
    {
        var rig = Open();
        var (world, binding, model) = RigWorld();
        var mesh = (SkinnedMeshComponent)model.RootComponent!;
        rig.Document.SetPreviewWorldForTests(world, binding);
        Assert.Empty(rig.Document.HighlightedJoints);

        rig.Select(0);
        Assert.Equal([new EditorJointHighlight(mesh, JointIndex(model, "tip_socket"))], rig.Document.HighlightedJoints);

        // The eye cites "arm"; the focus is under targets, where a bone is never valid.
        rig.Select(2);
        Assert.Equal([new EditorJointHighlight(mesh, JointIndex(model, "arm"))], rig.Document.HighlightedJoints);

        // A name the model lacks, and an action without bone, cite nothing.
        rig.Select(1);
        Assert.Empty(rig.Document.HighlightedJoints);
        rig.Select(3);
        Assert.Empty(rig.Document.HighlightedJoints);

        rig.Select(0);
        rig.Document.SelectAction(null);
        Assert.Empty(rig.Document.HighlightedJoints);
    }

    [Fact]
    public void AnotherBone_OrAnotherPreviewWorld_IsResolvedAgain_WithoutTheOldMesh()
    {
        var rig = Open();
        var (world, binding, model) = RigWorld();
        rig.Document.SetPreviewWorldForTests(world, binding);
        CutsceneActionData action = rig.Select(0);

        Assert.Null(rig.Document.SetProperty(action, CutsceneActionPropertyEditor.FindProperty(action, "bone")!, "arm"));
        Assert.Equal([new EditorJointHighlight((SkinnedMeshComponent)model.RootComponent!, JointIndex(model, "arm"))], rig.Document.HighlightedJoints);

        var (otherWorld, otherBinding, otherModel) = RigWorld();
        rig.Document.SetPreviewWorldForTests(otherWorld, otherBinding);
        Assert.Equal([new EditorJointHighlight((SkinnedMeshComponent)otherModel.RootComponent!, JointIndex(otherModel, "arm"))], rig.Document.HighlightedJoints);
        Assert.DoesNotContain(rig.Document.HighlightedJoints, joint => ReferenceEquals(joint.Mesh, model.RootComponent));

        rig.Document.SetPreviewWorldForTests(null, CutscenePreviewBinding.None);
        Assert.Empty(rig.Document.HighlightedJoints);
    }
}
