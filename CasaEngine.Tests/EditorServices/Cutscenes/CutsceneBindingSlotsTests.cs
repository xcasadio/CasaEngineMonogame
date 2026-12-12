using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>What the Inspector of a Cutscene Binding offers to bind (ADR-0310): roles, play parameters, entity names.</summary>
public sealed class CutsceneBindingSlotsTests
{
    [Fact]
    public void TheParametersReadByTheActions_AreListedOnce_InActionOrder_ChildrenIncluded()
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new MoveRelativeCutsceneActionData { EntityName = "$self", TowardName = "$target", StopDistanceAddParameter = "reach" });
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = "$self", Clip = "Walk", StartSecondsAddParameter = "phase" });
        var root = new SequenceCutsceneActionData();
        root.Actions.Add(parallel);
        root.Actions.Add(new MoveRelativeCutsceneActionData { EntityName = "$self", TowardName = "$target", StopDistanceAddParameter = "reach" });
        root.Actions.Add(new WaitCutsceneActionData { Seconds = 1 });
        var asset = new CutsceneAsset { RootAction = root };
        asset.Roles.AddRange(["self", "target"]);

        Assert.Equal(["reach", "phase"], CutsceneBindingSlots.GetParameters(asset));
        Assert.Equal(["self", "target"], CutsceneBindingSlots.GetRoles(asset));
    }

    [Fact]
    public void ACutsceneWithoutActions_ReadsNoParameter()
    {
        Assert.Empty(CutsceneBindingSlots.GetParameters(new CutsceneAsset()));
    }

    [Fact]
    public void TheEntityNames_AreListedOnce_ChildrenIncluded_WithoutEmptyNames()
    {
        var group = new Entity { Name = "Group" };
        group.AddChild(new Entity { Name = "Child" });
        group.AddChild(new Entity { Name = "Hero" });
        var entities = new List<Entity> { new() { Name = "Hero" }, group, new() { Name = string.Empty } };

        Assert.Equal(["Hero", "Group", "Child"], CutsceneBindingSlots.GetEntityNames(entities));
    }

    [Fact]
    public void AFileThatIsNotACutscene_IsNotRead_AndTheErrorSaysWhy()
    {
        string path = Path.Combine(Path.GetTempPath(), $"binding-slots-{Guid.NewGuid():N}.cutscene");
        File.WriteAllText(path, "not json");
        try
        {
            Assert.Null(CutsceneBindingSlots.TryRead(path, out string error));
            Assert.NotEmpty(error);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
