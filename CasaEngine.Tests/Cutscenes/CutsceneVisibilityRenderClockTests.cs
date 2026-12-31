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
        // The body moves, so it is on the clock from the first step; the floor is drawn on no clock before it is hidden.
        DrawnComponent body = Add("Body");
        DrawnComponent floor = Add("Floor");
        DrawnComponent scenery = Add("Scenery");
        scenery.Owner.AddComponent(new RenderGroupComponent { Group = "scenery" });
        Play(Parallel(
            new MoveByCutsceneActionData { EntityName = "Body", Seconds = 8f / Rate, Offset = Vector3.UnitX },
            At(3, Visible("Body", false), Visible("Floor", false), Tint(1f)),
            At(6, Visible("Body", true), Visible("Floor", true), Tint(0f)),
            At(8)));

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
                Assert.Null(floor.RenderInterpolationClock);
            }
        }

        Assert.Null(floor.DrawnVisibilityClock);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEntityTheGameMovesAtEachImage_IsDrawnAtItsPlace_DuringAndAfterThePlay(bool stepsAfterThePlay)
    {
        DrawnComponent actor = Add("Actor");
        DrawnComponent child = new();
        actor.Owner.AddChild(new Entity { Name = "Child", RootComponent = child });
        Play(Parallel(At(2, Visible("Actor", true)), At(3, Visible("Actor", false)), At(5, Visible("Actor", true)), At(8)));

        for (int image = 0; image < 15 * ImagesPerStep; image++)
        {
            int step = image / ImagesPerStep;
            NextImage(steps: image % ImagesPerStep == 0 && (step <= 8 || stepsAfterThePlay));
            var place = new Vector3(image + 1f, image * 0.5f, 0f);
            actor.LocalPosition = place;

            Vector3 drawn = default;
            Vector3 drawnChild = default;
            InScope(() =>
            {
                drawn = actor.WorldMatrixWithScale.Translation;
                drawnChild = child.WorldMatrixWithScale.Translation;
            });
            Assert.True(drawn == place, $"image {image}: drawn at {drawn}, placed at {place}");
            Assert.True(drawnChild == place, $"image {image}: child drawn at {drawnChild}, placed at {place}");
            Assert.Null(actor.RenderInterpolationClock);
            Assert.True(Draws(actor) == step - 1 is not (>= 3 and < 5), $"image {image}");
        }

        Assert.False(_director.IsPlaying);
    }

    [Fact]
    public void WhatTheGameHidesAfterThePlay_IsDrawnWithoutWaitingForAStepThatNeverComes()
    {
        DrawnComponent actor = Add("Actor");
        Play(Visible("Actor", true));
        NextImage(steps: true);
        Assert.False(_director.IsPlaying);

        // The last step is reached, and the game steps the director no more.
        for (int image = 0; image < ImagesPerStep; image++)
        {
            NextImage(steps: false);
        }

        actor.Owner.IsVisible = false;
        Assert.False(Draws(actor));
        actor.Owner.IsVisible = true;
        Assert.True(Draws(actor));
        actor.Owner.IsVisible = false;
        Assert.False(Draws(actor));

        // A step that comes later starts from what was drawn: the entity does not come back for an interval.
        _clock.Commit();
        Assert.False(Draws(actor));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AGestureOnTheHiddenEntity_AttachesItsPlace_AndKeepsItsVisibilityByStep(bool hiddenFirst)
    {
        DrawnComponent body = Add("Body");
        CutsceneActionData move = new MoveByCutsceneActionData { EntityName = "Body", Seconds = 4f / Rate, Offset = Vector3.UnitX * 4f };
        CutsceneActionData hide = Visible("Body", false);
        Play(Parallel(At(2, hiddenFirst ? Parallel(hide, move) : Parallel(move, hide)), At(4, Visible("Body", true)), At(8)));

        for (int step = 0; step < 10; step++)
        {
            for (int image = 0; image < ImagesPerStep; image++)
            {
                NextImage(steps: image == 0);
                Assert.True(Draws(body) == step - 1 is not (>= 2 and < 4), $"step {step}, image {image}");
                if (step is >= 3 and < 7)
                {
                    float drawn = 0f;
                    InScope(() => drawn = body.WorldMatrixWithScale.Translation.X);
                    Assert.Equal(step - 3 + (image / (float)ImagesPerStep), drawn, 1e-3f);
                }
            }
        }

        Assert.Null(body.DrawnVisibilityClock);
    }

    [Fact]
    public void AClockTheGameGivesMeanwhile_TakesTheVisibilityOver_AndThePlayLeavesIt()
    {
        DrawnComponent floor = Add("Floor");
        Play(Parallel(Visible("Floor", false), At(2)));
        NextImage(steps: true);
        int attached = _clock.AttachedCount;
        var own = new RenderInterpolationClock(1d / Rate);

        floor.AttachRenderInterpolation(own);

        Assert.Same(own, floor.DrawnVisibilityClock);
        Assert.Equal(attached - 1, _clock.AttachedCount);
        Assert.False(Draws(floor));
        for (int step = 0; step < 5; step++)
        {
            NextImage(steps: true);
        }

        Assert.Same(own, floor.RenderInterpolationClock);
    }

    [Fact]
    public void AnEntityThatLeavesTheWorld_LeavesTheClock()
    {
        DrawnComponent floor = Add("Floor");
        int attached = _clock.AttachedCount;
        Play(Parallel(Visible("Floor", false), At(20)));
        NextImage(steps: true);
        Assert.Equal(attached + 1, _clock.AttachedCount);

        _world.RemoveEntity(floor.Owner);
        _world.Update(0f);

        Assert.Equal(attached, _clock.AttachedCount);
        Assert.Null(floor.DrawnVisibilityClock);
    }

    [Fact]
    public void AnEntityTheCutsceneHidesOnly_LeavesTheClockAfterThePlay_AndStaysHidden()
    {
        DrawnComponent floor = Add("Floor");
        Play(Visible("Floor", false));

        NextImage(steps: true);
        Assert.False(floor.Owner.IsVisible);
        Assert.Same(_clock, floor.DrawnVisibilityClock);
        Assert.Null(floor.RenderInterpolationClock);
        Assert.True(Draws(floor));

        NextImage(steps: true);
        Assert.Null(floor.DrawnVisibilityClock);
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

        Assert.Null(sprite.DrawnVisibilityClock);
        Assert.False(DrawsSprite(sprite));
    }

    [Fact]
    public void ASpriteTheGameMovesAtEachImage_IsDrawnAtItsPlace_ThoughTheCutsceneShowsAndHidesIt()
    {
        DrawnSprite sprite = AddSprite();
        Play(Parallel(
            At(2, new HideSpriteCutsceneActionData { EntityName = "Sprite" }),
            At(4, new ShowSpriteCutsceneActionData { EntityName = "Sprite" }),
            At(6)));

        for (int image = 0; image < 10 * ImagesPerStep; image++)
        {
            NextImage(steps: image % ImagesPerStep == 0);
            sprite.LocalPosition = new Vector3(image + 1f, 0f, 0f);
            bool drawn = DrawsSprite(sprite);

            Assert.True(drawn == ((image / ImagesPerStep) - 1 is not (>= 2 and < 4)), $"image {image}");
            Assert.True(!drawn || sprite.DrawnAt == sprite.LocalPosition, $"image {image}: drawn at {sprite.DrawnAt}");
            Assert.Null(sprite.RenderInterpolationClock);
        }
    }

    [Fact]
    public void ASpriteAGestureMoves_IsPlacedByShowSpriteWithoutASlide()
    {
        DrawnSprite sprite = AddSprite();
        Play(Parallel(
            new MoveByCutsceneActionData { EntityName = "Sprite", Seconds = 2f / Rate, Offset = Vector3.UnitX * 2f },
            At(4, new ShowSpriteCutsceneActionData { EntityName = "Sprite", X = 9f, Y = 0f }),
            At(6)));

        for (int step = 0; step < 7; step++)
        {
            for (int image = 0; image < ImagesPerStep; image++)
            {
                NextImage(steps: image == 0);
                Assert.True(DrawsSprite(sprite));
                Assert.True(step < 4 ? sprite.DrawnAt.X <= 2f : sprite.DrawnAt.X == 9f, $"step {step}, image {image}: {sprite.DrawnAt.X}");
            }
        }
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
