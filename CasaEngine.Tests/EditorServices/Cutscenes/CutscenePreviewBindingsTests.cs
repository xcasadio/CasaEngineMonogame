using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// What the editor preview plays a cutscene with in a demo world (ADR-0313): the first binding of the cutscene in the world,
/// its entity names resolved in the world; a name the world lacks names the role and the entity; several bindings use the
/// first and say so; a world without a binding plays as before.
/// </summary>
public sealed class CutscenePreviewBindingsTests
{
    private static readonly Guid CutsceneId = Guid.Parse("00000000-0000-0000-0000-00000000c310");
    private static readonly Guid ActorsId = Guid.Parse("00000000-0000-0000-0000-00000000c356");
    private static readonly Guid OtherId = Guid.Parse("00000000-0000-0000-0000-00000000c357");

    private static CutsceneAsset Asset()
    {
        var root = new SequenceCutsceneActionData();
        root.Actions.Add(new WaitCutsceneActionData { Seconds = 1 });
        var asset = new CutsceneAsset { Name = "Strike", RootAction = root, AssetId = CutsceneId };
        asset.Roles.AddRange(["self", "target"]);
        return asset;
    }

    private static CutsceneBindingComponent Binding(string selfEntity = "Hero", string targetEntity = "Enemy")
    {
        var binding = new CutsceneBindingComponent { CutsceneAssetId = CutsceneId };
        binding.SetRole("self", selfEntity);
        binding.SetRole("target", targetEntity);
        binding.SetParameter("reach", 1.5f);
        return binding;
    }

    private static List<Entity> Entities(params CutsceneBindingComponent[] bindings)
    {
        var hero = new Entity { Name = "Hero" };
        var group = new Entity { Name = "Enemies" };
        group.AddChild(new Entity { Name = "Enemy" });
        var holder = new Entity { Name = "Bindings" };
        foreach (var binding in bindings)
        {
            holder.AddComponent(binding);
        }

        return [hero, group, holder];
    }

    [Fact]
    public void ABoundCutscene_ResolvesItsEntities_ChildrenIncluded_AndPlays()
    {
        var entities = Entities(Binding());

        var binding = CutscenePreviewBindings.Resolve(entities, CutsceneId);

        Assert.True(binding.IsBound);
        Assert.Equal(string.Empty, binding.Error);
        Assert.Same(entities[0], binding.Roles["self"]);
        Assert.Equal("Enemy", binding.Roles["target"].Name);
        Assert.Equal(1.5f, binding.Parameters["reach"]);
        Assert.Equal("Bindings: 'Bindings'.", binding.Note);

        var world = new World();
        world.CutsceneDirector.Play(Asset(), binding.Roles, binding.Parameters);
        Assert.Equal(CutsceneRuntimeState.Playing, world.CutsceneDirector.GetDebugSnapshot().State);
    }

    [Fact]
    public void AnEntityNameTheWorldLacks_IsAnErrorThatNamesTheRoleAndTheEntity()
    {
        var binding = CutscenePreviewBindings.Resolve(Entities(Binding(targetEntity: "Nobody")), CutsceneId);

        Assert.True(binding.IsBound);
        Assert.Contains("'target'", binding.Error, StringComparison.Ordinal);
        Assert.Contains("'Nobody'", binding.Error, StringComparison.Ordinal);
        Assert.False(binding.Roles.ContainsKey("target"));
    }

    [Fact]
    public void TwoBindingsOfTheCutscene_UseTheFirst_AndTheNoteSaysSo()
    {
        var first = Binding();
        var second = Binding(selfEntity: "Enemy", targetEntity: "Hero");

        var binding = CutscenePreviewBindings.Resolve(Entities(first, second), CutsceneId);

        Assert.Equal("Hero", binding.Roles["self"].Name);
        Assert.Equal(2, binding.BindingCount);
        Assert.Contains("2 bindings", binding.Note, StringComparison.Ordinal);
    }

    [Fact]
    public void AWorldThatBindsAnotherCutscene_IsNotBound()
    {
        var other = new CutsceneBindingComponent { CutsceneAssetId = Guid.NewGuid() };

        var binding = CutscenePreviewBindings.Resolve(Entities(other), CutsceneId);

        Assert.False(binding.IsBound);
        Assert.Empty(binding.Roles);
        Assert.Equal(string.Empty, binding.Note);
        Assert.Equal(string.Empty, binding.Error);
    }

    [Fact]
    public void ABindingThatLacksARole_IsReportedAsTheBindingsFault()
    {
        var partial = new CutsceneBindingComponent { CutsceneAssetId = CutsceneId };
        partial.SetRole("self", "Hero");
        var binding = CutscenePreviewBindings.Resolve(Entities(partial), CutsceneId);
        var world = new World();

        world.CutsceneDirector.Play(Asset(), binding.Roles, binding.Parameters);
        var snapshot = world.CutsceneDirector.GetDebugSnapshot();
        string report = CutscenePreviewRoleReport.Describe(snapshot.ValidationMessages, binding.IsBound);

        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains("'target'", report, StringComparison.Ordinal);
        Assert.EndsWith("The Cutscene Binding of the preview world does not bind this role.", report, StringComparison.Ordinal);
    }

    [Fact]
    public void ARoleReference_ResolvesToTheBoundEntityName_AndAnythingElseStaysAsItIs()
    {
        var binding = CutscenePreviewBindings.Resolve(Entities(Binding()), CutsceneId);

        Assert.Equal("Hero", binding.ResolveEntityName("$self"));
        Assert.Equal("Enemy", binding.ResolveEntityName("$target"));
        Assert.Equal("$other", binding.ResolveEntityName("$other"));
        Assert.Equal("Prop", binding.ResolveEntityName("Prop"));
        Assert.Equal(new Dictionary<string, string> { ["self"] = "Hero", ["target"] = "Enemy" }, binding.EntityNames);
    }

    [Fact]
    public void WithoutABinding_OrWithAMissingEntity_TheRoleStaysARoleReference()
    {
        var none = CutscenePreviewBindings.Resolve(Entities(), CutsceneId);
        var missing = CutscenePreviewBindings.Resolve(Entities(Binding(targetEntity: "Nobody")), CutsceneId);

        Assert.Equal("$self", none.ResolveEntityName("$self"));
        Assert.Empty(none.EntityNames);
        Assert.Equal("$target", missing.ResolveEntityName("$target"));
        Assert.Equal("Hero", missing.ResolveEntityName("$self"));
        Assert.False(missing.EntityNames.ContainsKey("target"));
    }

    [Fact]
    public void ABindingWithoutCompanions_ResolvesAsBefore_WithNoCompanion()
    {
        var binding = CutscenePreviewBindings.Resolve(Entities(Binding()), CutsceneId);

        Assert.True(binding.IsBound);
        Assert.Empty(binding.Companions);
        Assert.Empty(CutscenePreviewBinding.None.Companions);
        Assert.Empty(CutscenePreviewBindings.Resolve(Entities(), CutsceneId).Companions);
    }

    [Fact]
    public void Companions_KeepTheirOrderAndStart_EachWithItsOwnBinding()
    {
        var main = Binding();
        main.AddCompanion(OtherId, 0.5f);
        main.AddCompanion(ActorsId, -1f);
        var actors = new CutsceneBindingComponent { CutsceneAssetId = ActorsId };
        actors.SetRole("self", "Enemy");
        actors.SetParameter("reach", 3f);
        var entities = Entities(main, actors);

        var binding = CutscenePreviewBindings.Resolve(entities, CutsceneId);

        Assert.Equal(new[] { OtherId, ActorsId }, binding.Companions.Select(companion => companion.CutsceneAssetId));
        Assert.Equal(new[] { 0.5f, -1f }, binding.Companions.Select(companion => companion.StartSeconds));

        // A companion the world does not bind plays without roles or parameters.
        Assert.False(binding.Companions[0].Binding.IsBound);
        Assert.Equal(string.Empty, binding.Companions[0].Binding.Error);

        var actorsBinding = binding.Companions[1].Binding;
        Assert.True(actorsBinding.IsBound);
        Assert.Same(entities[1].Children.First(), actorsBinding.Roles["self"]);
        Assert.Equal(3f, actorsBinding.Parameters["reach"]);
        Assert.Equal(0, binding.Companions[1].IgnoredCompanionCount);
    }

    [Fact]
    public void ACompanionWhoseBindingNamesAMissingEntity_GivesAnErrorThatNamesTheRoleAndTheEntity()
    {
        var main = Binding();
        main.AddCompanion(ActorsId);
        var actors = new CutsceneBindingComponent { CutsceneAssetId = ActorsId };
        actors.SetRole("self", "Nobody");

        var binding = CutscenePreviewBindings.Resolve(Entities(main, actors), CutsceneId);

        Assert.Equal(string.Empty, binding.Error);
        string error = binding.Companions[0].Binding.Error;
        Assert.Contains("'self'", error, StringComparison.Ordinal);
        Assert.Contains("'Nobody'", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCompanionsOfACompanion_AreNotFollowed_AndAreCounted()
    {
        var main = Binding();
        main.AddCompanion(ActorsId);
        var actors = new CutsceneBindingComponent { CutsceneAssetId = ActorsId };
        actors.AddCompanion(CutsceneId);
        actors.AddCompanion(OtherId);

        var binding = CutscenePreviewBindings.Resolve(Entities(main, actors), CutsceneId);

        Assert.Single(binding.Companions);
        Assert.Equal(2, binding.Companions[0].IgnoredCompanionCount);
        Assert.Empty(binding.Companions[0].Binding.Companions);
    }

    [Fact]
    public void ACompanionThatIsTheBoundCutsceneItself_IsLeftOut()
    {
        var main = new CutsceneBindingComponent { CutsceneAssetId = OtherId };
        main.AddCompanion(CutsceneId);
        main.AddCompanion(ActorsId);
        main.CutsceneAssetId = CutsceneId;

        var binding = CutscenePreviewBindings.Resolve(Entities(main), CutsceneId);

        Assert.Equal(new[] { ActorsId }, binding.Companions.Select(companion => companion.CutsceneAssetId));
    }
}
