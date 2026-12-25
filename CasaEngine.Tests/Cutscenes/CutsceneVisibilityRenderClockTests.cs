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

    [Fact]
    public void AHiddenGroup_LeavesAndComesBackOnTheImageOfItsStep_WithThePosesOfThatStep()
    {
        DrawnComponent body = Add("Body");
        DrawnComponent scenery = Add("Scenery");
        scenery.Owner.AddComponent(new RenderGroupComponent { Group = "scenery" });
        Play(Parallel(
            new MoveByCutsceneActionData { EntityName = "Body", Seconds = 8f / Rate, Offset = Vector3.UnitX },
            At(3, Visible("Body", false), VisibleGroup(false)),
            At(6, Visible("Body", true), VisibleGroup(true)),
            At(8)));

        for (int step = 0; step < 11; step++)
        {
            for (int image = 0; image < ImagesPerStep; image++)
            {
                NextImage(steps: image == 0);
                bool hidden = step - 1 is >= 3 and < 6;
                Assert.True(Draws(body) == !hidden, $"body, step {step}, image {image}");
                Assert.True(Draws(scenery) == !hidden, $"scenery, step {step}, image {image}");
            }
        }

        Assert.True(scenery.Owner.IsVisible);
        Assert.Null(scenery.RenderInterpolationClock);
        Assert.False(_world.RuntimeSystems.RenderGroups.HasHides);
    }

    [Fact]
    public void ACompletedPlay_GivesTheGroupBack_OnceItsLastStepWasDrawn()
    {
        DrawnComponent scenery = Add("Scenery");
        scenery.Owner.AddComponent(new RenderGroupComponent { Group = "scenery" });
        Play(Parallel(VisibleGroup(false), At(2)));

        var drawn = new List<bool>();
        for (int step = 0; step < 6; step++)
        {
            NextImage(steps: true);
            drawn.Add(Draws(scenery));
        }

        // Hidden at step 0, given back at step 2: two steps without it on screen, one step late like everything on the clock.
        Assert.Equal([true, false, false, true, true, true], drawn);
        Assert.False(_world.RuntimeSystems.RenderGroups.HasHides);
        Assert.Equal(0, _director.DrawnEndedElementCount);
    }

    [Fact]
    public void AStoppedOrReplacedPlay_GivesTheGroupBackAtOnce()
    {
        DrawnComponent scenery = Add("Scenery");
        scenery.Owner.AddComponent(new RenderGroupComponent { Group = "scenery" });
        CutsceneActionData hide = Parallel(VisibleGroup(false), At(20));

        Play(hide);
        NextImage(steps: true);
        NextImage(steps: true);
        Assert.False(Draws(scenery));
        _director.Stop();
        Assert.True(Draws(scenery));

        Play(hide);
        NextImage(steps: true);
        NextImage(steps: true);
        Assert.False(Draws(scenery));
        Play(At(20));
        Assert.True(Draws(scenery));
        Assert.False(_world.RuntimeSystems.RenderGroups.HasHides);
    }

    [Fact]
    public void ASprite_ShowsAndHidesOnTheSameImageAsWhatSetVisibleChanges()
    {
        DrawnComponent floor = Add("Floor");
        DrawnSprite sprite = AddSprite();
        sprite.Owner.IsVisible = false;
        Play(Parallel(
            At(2, new ShowSpriteCutsceneActionData { EntityName = "Sprite", X = 5f, Y = 7f }, Visible("Floor", false)),
            At(5, new HideSpriteCutsceneActionData { EntityName = "Sprite" }, Visible("Floor", true)),
            At(8)));

        for (int step = 0; step < 10; step++)
        {
            for (int image = 0; image < ImagesPerStep; image++)
            {
                NextImage(steps: image == 0);
                bool shown = step - 1 is >= 2 and < 5;
                Assert.True(DrawsSprite(sprite) == shown, $"sprite, step {step}, image {image}");
                Assert.True(Draws(floor) == !shown, $"floor, step {step}, image {image}");
                if (shown)
                {
                    Assert.Equal(new Vector3(5f, 7f, 0f), sprite.DrawnAt);
                }
            }
        }
    }

    [Fact]
    public void AVisibleSpriteShownElsewhere_IsPlacedWithoutASlide_AndNeverMissing()
    {
        DrawnSprite sprite = AddSprite();
        Play(Parallel(
            At(2, new HideSpriteCutsceneActionData { EntityName = "Sprite" }, new ShowSpriteCutsceneActionData { EntityName = "Sprite", X = 8f, Y = 0f }),
            At(5)));

        for (int step = 0; step < 7; step++)
        {
            for (int image = 0; image < ImagesPerStep; image++)
            {
                NextImage(steps: image == 0);
                Assert.True(DrawsSprite(sprite), $"step {step}, image {image}");
                Assert.Equal(step < 2 ? 0f : 8f, sprite.DrawnAt.X);
            }
        }
    }

    [Fact]
    public void WithoutARenderClock_ASpriteChangesAtOnce()
    {
        _director.RenderInterpolationClock = null;
        DrawnSprite sprite = AddSprite();
        Play(new HideSpriteCutsceneActionData { EntityName = "Sprite" });

        NextImage(steps: true);

        Assert.Null(sprite.RenderInterpolationClock);
        Assert.False(DrawsSprite(sprite));
    }

    private static CutsceneActionData VisibleGroup(bool visible) => new SetVisibleCutsceneActionData { Group = "scenery", Visible = visible };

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

    private DrawnSprite AddSprite()
    {
        var sprite = new DrawnSprite();
        _world.AddRuntimeEntityImmediate(new Entity { Name = "Sprite", RootComponent = sprite });
        return sprite;
    }

    private bool DrawsSprite(DrawnSprite sprite)
    {
        int before = sprite.DrawCount;
        InScope(() => sprite.Owner.Draw(0f));
        return sprite.DrawCount > before;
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

    private sealed class DrawnSprite : StaticSpriteComponent
    {
        public int DrawCount { get; private set; }

        public Vector3 DrawnAt { get; private set; }

        // The renderer and the sheet of the sprite need a game: this one only says when and where it is drawn.
        public override void InitializeWithWorld(World world)
        {
        }

        public override void Draw(float elapsedTime)
        {
            DrawCount++;
            DrawnAt = WorldMatrixWithScale.Translation;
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
