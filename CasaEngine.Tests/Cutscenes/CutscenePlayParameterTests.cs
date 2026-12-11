using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>The play parameters of a cutscene (ADR-0303): copied, checked, read by the actions, and cleared like the role bindings.</summary>
public sealed class CutscenePlayParameterTests
{
    private const float Step = 0.25f;

    private long _frame;

    [Fact]
    public void AParameterTheAssetNamesAndThePlayDoesNotSupply_MakesThePlayInvalid_NamingItAndTheCutscene()
    {
        var world = new World();
        AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
        AddActor(world, "Target", Vector3.Zero);
        CutsceneAsset asset = AssetWith("radius");

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>(), new Dictionary<string, float> { ["other"] = 1f });

        CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        string message = Assert.Single(snapshot.ValidationMessages).Message;
        Assert.Contains("'radius'", message);
        Assert.Contains("'Attack'", message);
        Assert.False(world.CutsceneDirector.IsPlaying);
        Assert.False(world.CutsceneDirector.TryGetPlayParameter("other", out _));
    }

    [Fact]
    public void ThePlaysWithoutParameters_AreInvalidToo_WhenTheAssetNamesOne()
    {
        var world = new World();
        CutsceneAsset asset = AssetWith("radius");

        world.CutsceneDirector.Play(asset);
        Assert.Equal(CutsceneRuntimeState.Invalid, world.CutsceneDirector.GetDebugSnapshot().State);

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>());
        Assert.Equal(CutsceneRuntimeState.Invalid, world.CutsceneDirector.GetDebugSnapshot().State);
    }

    [Fact]
    public void AMissingParameterInANestedAction_IsFound_AtItsPath()
    {
        var world = new World();
        var asset = new CutsceneAsset
        {
            Name = "Nested",
            RootAction = new SequenceCutsceneActionData
            {
                Actions =
                {
                    new WaitCutsceneActionData(),
                    new ParallelCutsceneActionData
                    {
                        Actions = { new AtCutsceneActionData { Actions = { new RepeatCutsceneActionData { Count = 2, Actions = { Move("radius") } } } } },
                    },
                },
            },
        };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>(), new Dictionary<string, float>());

        var message = Assert.Single(world.CutsceneDirector.GetDebugSnapshot().ValidationMessages);
        Assert.Equal("root_action.actions[1].actions[0].actions[0].actions[0]", message.Path);
    }

    [Fact]
    public void TheParameterNames_CompareOrdinally_WhateverTheComparerOfTheDictionaryOfTheCaller()
    {
        var world = new World();
        CutsceneAsset asset = AssetWith("radius");
        var caseInsensitive = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase) { ["Radius"] = 2f };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>(), caseInsensitive);

        Assert.Equal(CutsceneRuntimeState.Invalid, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Contains("'radius'", Assert.Single(world.CutsceneDirector.GetDebugSnapshot().ValidationMessages).Message);
        Assert.False(world.CutsceneDirector.TryGetPlayParameter("Radius", out _));
        Assert.False(world.CutsceneDirector.TryGetPlayParameter("radius", out _));
    }

    [Fact]
    public void TheParameters_AreCopied_ChangingTheDictionaryLaterChangesNothing()
    {
        var world = new World();
        Entity actor = AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
        AddActor(world, "Target", Vector3.Zero);
        var parameters = new Dictionary<string, float> { ["radius"] = 1f };

        world.CutsceneDirector.Play(AssetWith("radius", seconds: 1f), new Dictionary<string, Entity>(), parameters);
        Start(world);
        parameters["radius"] = 6f;
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(1f, actor.RootComponent!.Position.X, 4);
    }

    [Fact]
    public void TheParameters_DoNotOutliveTheirPlay()
    {
        var world = new World();
        AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
        AddActor(world, "Target", Vector3.Zero);
        CutsceneDirector director = world.CutsceneDirector;
        CutsceneAsset waiting = AssetWith("radius", seconds: 5f);
        Dictionary<string, float> given = new() { ["radius"] = 1f };
        Dictionary<string, Entity> noRoles = new();

        director.Play(AssetWith("radius"), noRoles, given);
        Assert.True(director.TryGetPlayParameter("radius", out float value));
        Assert.Equal(1f, value);
        Start(world);
        Tick(world);
        Assert.Equal(CutsceneRuntimeState.Completed, director.GetDebugSnapshot().State);
        Assert.False(director.TryGetPlayParameter("radius", out _));

        director.Play(waiting, noRoles, given);
        Start(world);
        Tick(world);
        director.Stop();
        Assert.False(director.TryGetPlayParameter("radius", out _));

        director.Play(waiting, noRoles, given);
        Start(world);
        director.Play(new CutsceneAsset { Name = "Plain", RootAction = new WaitCutsceneActionData { Seconds = 1f } });
        Assert.False(director.TryGetPlayParameter("radius", out _));

        director.Play(waiting, noRoles, given);
        director.Play(waiting, noRoles, new Dictionary<string, float>());
        Assert.Equal(CutsceneRuntimeState.Invalid, director.GetDebugSnapshot().State);
        Assert.False(director.TryGetPlayParameter("radius", out _));
    }

    [Fact]
    public void AnEndedHandler_ThatPlaysAgainWithOtherParameters_KeepsTheNewOnes()
    {
        var world = new World();
        Entity actor = AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
        AddActor(world, "Target", Vector3.Zero);
        CutsceneAsset asset = AssetWith("radius");
        int ended = 0;
        world.CutsceneDirector.Ended += (_, _) =>
        {
            ended++;
            if (ended == 1)
            {
                actor.RootComponent!.Position = new Vector3(10f, 0f, 0f);
                world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>(), new Dictionary<string, float> { ["radius"] = 4f });
            }
        };

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>(), new Dictionary<string, float> { ["radius"] = 1f });
        Start(world);
        Tick(world);
        Tick(world);

        Assert.Equal(2, ended);
        Assert.Equal(4f, actor.RootComponent!.Position.X, 4);
    }

    [Fact]
    public void TwoDirectorsPlayingTheSameAsset_ReadTheirOwnParameters()
    {
        var world = new World();
        Entity first = AddActor(world, "First", new Vector3(10f, 0f, 0f));
        Entity second = AddActor(world, "Second", new Vector3(0f, 0f, 20f));
        AddActor(world, "Target", Vector3.Zero);
        var asset = new CutsceneAsset
        {
            Name = "Attack",
            Roles = { "actor" },
            RootAction = new MoveRelativeCutsceneActionData { EntityName = "$actor", TowardName = "Target", StopDistance = 1f, StopDistanceAddParameter = "radius", Seconds = 1f },
        };
        CutsceneDirector otherDirector = world.RuntimeSystems.CreateCutsceneDirector();

        world.CutsceneDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = first }, new Dictionary<string, float> { ["radius"] = 2f });
        otherDirector.Play(asset, new Dictionary<string, Entity> { ["actor"] = second }, new Dictionary<string, float> { ["radius"] = 5f });
        Start(world);
        for (int index = 0; index < 5; index++)
        {
            Tick(world);
        }

        Assert.Equal(CutsceneRuntimeState.Completed, world.CutsceneDirector.GetDebugSnapshot().State);
        Assert.Equal(CutsceneRuntimeState.Completed, otherDirector.GetDebugSnapshot().State);
        Assert.Equal(3f, first.RootComponent!.Position.X, 4);
        Assert.Equal(6f, second.RootComponent!.Position.Z, 4);
    }

    [Fact]
    public void AParameterNobodyReads_IsIgnored()
    {
        var world = new World();
        world.CutsceneDirector.Play(
            new CutsceneAsset { Name = "Plain", RootAction = new WaitCutsceneActionData() },
            new Dictionary<string, Entity>(),
            new Dictionary<string, float> { ["unused"] = 1f });

        Assert.Equal(CutsceneRuntimeState.Playing, world.CutsceneDirector.GetDebugSnapshot().State);
    }

    [Fact]
    public void ThePlayOverload_RefusesNullRolesAndNullParameters()
    {
        var world = new World();
        CutsceneAsset asset = AssetWith("radius");

        Assert.Throws<ArgumentNullException>(() => world.CutsceneDirector.Play(asset, null!, new Dictionary<string, float>()));
        Assert.Throws<ArgumentNullException>(() => world.CutsceneDirector.Play(asset, new Dictionary<string, Entity>(), null!));
    }

    [Fact]
    public void ANonFiniteOrNegativeStopDistance_FailsTheActionNamingTheEntity()
    {
        foreach (float radius in new[] { float.NaN, -5f })
        {
            var world = new World();
            Entity actor = AddActor(world, "Actor", new Vector3(10f, 0f, 0f));
            AddActor(world, "Target", Vector3.Zero);

            world.CutsceneDirector.Play(AssetWith("radius"), new Dictionary<string, Entity>(), new Dictionary<string, float> { ["radius"] = radius });
            Start(world);
            Tick(world);

            CutsceneDebugSnapshot snapshot = world.CutsceneDirector.GetDebugSnapshot();
            Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
            Assert.Contains("'Actor'", snapshot.ActiveActionStopReason);
            Assert.Equal(new Vector3(10f, 0f, 0f), actor.RootComponent!.Position);
        }
    }

    private static MoveRelativeCutsceneActionData Move(string parameter, float seconds = 0f)
        => new() { EntityName = "Actor", TowardName = "Target", StopDistanceAddParameter = parameter, Seconds = seconds };

    private static CutsceneAsset AssetWith(string parameter, float seconds = 0f)
        => new() { Name = "Attack", RootAction = Move(parameter, seconds) };

    private static Entity AddActor(World world, string name, Vector3 position)
    {
        var root = new TestSceneComponent();
        root.LocalPosition = position;
        var entity = new Entity { Name = name, RootComponent = root };
        world.Entities.Add(entity);
        return entity;
    }

    private void Start(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(0f, _frame));
    }

    private void Tick(World world)
    {
        _frame++;
        world.RuntimeSystems.Update(FrameTime.FromElapsedTime(Step, _frame));
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
