using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// What a cutscene shows and hides is drawn with the step it changes at (ADR-0463): a director at 15 steps per second on a render
/// clock, drawn at 60 images per second, where every image is checked.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CutsceneVisibilityRenderClockTests
{
    private const int Rate = 15;
    private const int ImagesPerStep = 4;

    private readonly World _world = new();
    private readonly RenderInterpolationClock _clock;
    private readonly CutsceneDirector _director;

    public CutsceneVisibilityRenderClockTests()
    {
        _clock = _world.RuntimeSystems.CreateRenderInterpolationClock(1d / Rate);
        _clock.AdvancesWithWorld = false;
        _clock.Commit();
        _director = _world.RuntimeSystems.CreateCutsceneDirector(Rate);
        _director.RenderInterpolationClock = _clock;
    }

    [Fact]
    public void AFloorWithoutAClock_ShowsAndHidesOnTheSameImageAsWhatMovesAndWhatIsTinted()
    {
        // The body moves, so it is on the clock from the first step; the floor is not on any clock.
        DrawnComponent body = Add("Body");
        DrawnComponent floor = Add("Floor");
        DrawnComponent scenery = Add("Scenery");
        scenery.Owner.AddComponent(new RenderGroupComponent { Group = "scenery" });
        Play(Parallel(
            new MoveByCutsceneActionData { EntityName = "Body", Seconds = 8f / Rate, Offset = Vector3.UnitX },
            At(3, Visible("Body", false), Visible("Floor", false), Tint(1f)),
            At(6, Visible("Body", true), Visible("Floor", true), Tint(0f)),
            At(8)));
        Assert.Null(floor.RenderInterpolationClock);

        for (int step = 0; step < 10; step++)
        {
            for (int image = 0; image < ImagesPerStep; image++)
            {
                NextImage(steps: image == 0);
                (bool bodyDrawn, bool floorDrawn, float amount) = (Draws(body), Draws(floor), DrawnTint(scenery.Owner));

                // The step on screen is the one before the last step, until the next step.
                bool hidden = step - 1 is >= 3 and < 6;
                Assert.True(bodyDrawn == !hidden, $"body, step {step}, image {image}");
                Assert.True(floorDrawn == !hidden, $"floor, step {step}, image {image}");
                Assert.True(amount == (hidden ? 1f : 0f), $"tint, step {step}, image {image}");
            }
        }
    }

    [Fact]
    public void AnEntityTheCutsceneHidesOnly_LeavesTheClockAfterThePlay_AndStaysHidden()
    {
        DrawnComponent floor = Add("Floor");
        Play(Visible("Floor", false));

        NextImage(steps: true);
        Assert.False(floor.Owner.IsVisible);
        Assert.Same(_clock, floor.RenderInterpolationClock);
        Assert.True(Draws(floor));

        NextImage(steps: true);
        Assert.Null(floor.RenderInterpolationClock);
        Assert.False(Draws(floor));
    }

    [Fact]
    public void AnEntityOnAnotherClock_KeepsIt()
    {
        DrawnComponent floor = Add("Floor");
        var own = new RenderInterpolationClock(1d / Rate);
        floor.AttachRenderInterpolation(own);
        Play(Visible("Floor", false));

        NextImage(steps: true);

        Assert.Same(own, floor.RenderInterpolationClock);
        Assert.False(floor.Owner.IsVisible);
    }

    private static CutsceneActionData Visible(string entity, bool visible) => new SetVisibleCutsceneActionData { EntityName = entity, Visible = visible };

    private static CutsceneActionData Tint(float amount) => new TintGroupCutsceneActionData { Group = "scenery", Color = Vector3.Zero, Amount = amount };

    private static AtCutsceneActionData At(int step, params CutsceneActionData[] actions)
    {
        var at = new AtCutsceneActionData { Seconds = step / (float)Rate };
        at.Actions.AddRange(actions);
        return at;
    }

    private static ParallelCutsceneActionData Parallel(params CutsceneActionData[] actions)
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.AddRange(actions);
        return parallel;
    }

    private void Play(CutsceneActionData root) => _director.Play(new CutsceneAsset { Name = "visibility", RootAction = root });

    private DrawnComponent Add(string name)
    {
        var component = new DrawnComponent();
        _world.AddRuntimeEntityImmediate(new Entity { Name = name, RootComponent = component });
        return component;
    }

    private void NextImage(bool steps)
    {
        _clock.Advance(1d / (Rate * ImagesPerStep));
        if (steps)
        {
            _director.Step();
            _clock.Commit();
        }
    }

    private bool Draws(DrawnComponent component)
    {
        int before = component.DrawCount;
        InScope(() => component.Owner.Draw(0f));
        return component.DrawCount > before;
    }

    private float DrawnTint(Entity entity)
    {
        RenderGroupTint tint = default;
        InScope(() => tint = _world.RuntimeSystems.RenderGroups.GetDrawnTint(entity));
        return tint.Amount;
    }

    private void InScope(Action draw)
    {
        _clock.OpenRenderScope();
        try
        {
            draw();
        }
        finally
        {
            _clock.CloseRenderScope();
        }
    }

    private sealed class DrawnComponent : SceneComponent
    {
        public int DrawCount { get; private set; }

        public override void Draw(float elapsedTime)
        {
            DrawCount++;
            base.Draw(elapsedTime);
        }

        public override EntityComponent Clone() => new DrawnComponent();
    }
}
