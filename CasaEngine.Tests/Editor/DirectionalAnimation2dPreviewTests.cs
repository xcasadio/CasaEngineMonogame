using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>The preview of a directional animation: the angle chosen by the user, and the time that goes on whatever the angle.</summary>
public sealed class DirectionalAnimation2dPreviewTests
{
    private static Guid SpriteOf(int direction, int step) => new(direction + 1, (short)step, 0, new byte[8]);

    // Two images of one second each, per direction.
    private static DirectionalAnimation2d CreateSet(AnimationType type, params (float Angle, bool FlipX)[] directions)
    {
        var data = new DirectionalAnimation2dData { Name = "walk" };
        var animations = new List<Animation2dData>();
        for (var index = 0; index < directions.Length; index++)
        {
            var animation = new Animation2dData { Name = "walk" + index, AnimationType = type };
            animation.Parts.Add(new Animation2dPartData { Id = "body" });
            var sprites = new Animation2dTrackData { TargetPartId = "body", Property = Animation2dTrackProperty.Sprite };
            sprites.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(0f, SpriteOf(index, 0)));
            sprites.SpriteKeyframes.Add(new Animation2dGuidKeyframeData(1f, SpriteOf(index, 1)));
            animation.Tracks.Add(sprites);
            var visible = new Animation2dTrackData { TargetPartId = "body", Property = Animation2dTrackProperty.Visible };
            visible.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(0f, true));
            visible.VisibleKeyframes.Add(new Animation2dBoolKeyframeData(2f, true));
            animation.Tracks.Add(visible);
            animations.Add(animation);
            data.Directions.Add(new DirectionalAnimation2dDirection
            {
                AngleDegrees = directions[index].Angle,
                AnimationId = animation.Id,
                FlipX = directions[index].FlipX,
            });
        }

        return new DirectionalAnimation2d(data, animations);
    }

    private static DirectionalAnimation2d FourWays(AnimationType type)
        => CreateSet(type, (0f, false), (90f, false), (180f, false), (270f, true));

    private static AnimatedSpriteComponent Bind(DirectionalAnimation2dPreview preview, DirectionalAnimation2d set, out World world)
    {
        var component = AnimatedSpriteClockTestHost.Create(out world, out _);
        preview.Bind(component.Owner, component, set);
        return component;
    }

    // The front camera of the preview viewports: on +Z, looking along -Z.
    private static (Guid Sprite, bool Mirrored) Shown(AnimatedSpriteComponent component, World world)
    {
        var camera = new Vector3(0f, 0f, 300f);
        world.SetCurrentRenderFrame(new RenderFrame(
            Matrix.CreateLookAt(camera, Vector3.Zero, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(0.8f, 1f, 1f, 5000f),
            camera,
            new Rectangle(0, 0, 64, 64)));
        var state = component.SampleDisplayedState(out var mirrored);
        world.SetCurrentRenderFrame(null);
        return (state.Parts[0].SpriteId, mirrored);
    }

    [Theory]
    [InlineData(0f, 0)]
    [InlineData(80f, 1)]
    [InlineData(180f, 2)]
    [InlineData(280f, 3)]
    [InlineData(360f, 0)]
    public void TheEngineShowsTheDirectionOfTheChosenAngle(float angle, int direction)
    {
        var preview = new DirectionalAnimation2dPreview();
        var set = FourWays(AnimationType.Loop);
        var component = Bind(preview, set, out var world);

        preview.AngleDegrees = angle;

        Assert.Equal((SpriteOf(direction, 0), direction == 3), Shown(component, world));
        Assert.Equal(direction, DirectionalAnimation2dAngles.FindNearest(set.DirectionalAnimation2dData.Directions, preview.AngleDegrees));
    }

    [Fact]
    public void ChangingTheAngleWhilePlaying_ChangesTheDirection_AndDoesNotGoBackToTheStart()
    {
        var preview = new DirectionalAnimation2dPreview();
        var component = Bind(preview, FourWays(AnimationType.Loop), out var world);
        preview.Advance(1.2f);
        Assert.Equal(SpriteOf(0, 1), Shown(component, world).Sprite);

        preview.AngleDegrees = 90f;

        Assert.True(preview.IsPlaying);
        Assert.Equal(1.2f, preview.TimeSeconds);
        Assert.Equal(1.2f, component.CurrentAnimationTimeSeconds);
        Assert.Equal(SpriteOf(1, 1), Shown(component, world).Sprite);

        preview.Advance(1f);
        Assert.Equal(0.2f, preview.TimeSeconds, 0.0001f);
        Assert.Equal(SpriteOf(1, 0), Shown(component, world).Sprite);
    }

    [Fact]
    public void AnEditedSet_GoesOnFromTheSameTimeAndAngle()
    {
        var preview = new DirectionalAnimation2dPreview { AngleDegrees = 90f };
        Bind(preview, FourWays(AnimationType.Loop), out _);
        preview.Advance(1.2f);

        preview.Detach();
        Assert.False(preview.CanPlay);
        var component = Bind(preview, FourWays(AnimationType.Loop), out var world);

        Assert.Equal(1.2f, component.CurrentAnimationTimeSeconds);
        Assert.Equal(SpriteOf(1, 1), Shown(component, world).Sprite);
    }

    [Fact]
    public void APausedPreview_KeepsItsImage_WhenItsWorldLoadsTheComponent()
    {
        var preview = new DirectionalAnimation2dPreview();
        var component = Bind(preview, FourWays(AnimationType.Loop), out var world);
        preview.Advance(1.2f);
        preview.Pause();

        // What the first update of a preview world does to an entity that was just added.
        component.InitializeWithWorld(world);
        Assert.Equal(0f, component.CurrentAnimationTimeSeconds);
        preview.Advance(0.1f);

        Assert.Equal(1.2f, preview.TimeSeconds);
        Assert.Equal(1.2f, component.CurrentAnimationTimeSeconds);
        Assert.Equal(SpriteOf(0, 1), Shown(component, world).Sprite);
    }

    [Fact]
    public void AnAnimationThatDoesNotLoop_StopsAtItsEnd_AndPlayStartsItAgain()
    {
        var preview = new DirectionalAnimation2dPreview();
        Bind(preview, FourWays(AnimationType.Once), out _);

        preview.Advance(5f);
        Assert.False(preview.IsPlaying);
        Assert.Equal(2f, preview.TimeSeconds);

        preview.Play();
        Assert.True(preview.IsPlaying);
        Assert.Equal(0f, preview.TimeSeconds);

        preview.Advance(0.5f);
        preview.Pause();
        preview.Advance(0.5f);
        Assert.Equal(0.5f, preview.TimeSeconds);

        preview.Stop();
        Assert.Equal(0f, preview.TimeSeconds);
    }
}
