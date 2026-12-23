using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// An <see cref="AnimatedSpriteComponent"/> child of the root of an entity of a world, with its sprites and its renderer set by
/// hand: no asset catalogue.
/// </summary>
internal sealed class AnimatedSpriteRig
{
    public AnimatedSpriteRig(World world, SpriteRendererComponent renderer)
    {
        Root = new TransformComponent();
        Sprite = new AnimatedSpriteComponent();
        Root.AddChildComponent(Sprite);
        Entity = new Entity { Name = "animated", RootComponent = Root };
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(Entity, world);
        SpriteRendererQueueProbe.SetField(Sprite, "_spriteRenderer", renderer);
    }

    public Entity Entity { get; }

    public TransformComponent Root { get; }

    public AnimatedSpriteComponent Sprite { get; }

    public Animation2dData Data { get; } = new() { Name = "parts" };

    /// <summary>Adds a part that shows a sprite. Call <see cref="Play"/> once every part is there.</summary>
    public Animation2dPartData AddPart(Sprite sprite, int drawOrder, Vector2 position = default, float rotation = 0f)
    {
        var id = Guid.NewGuid();
        ((Dictionary<Guid, Sprite>)SpriteRendererQueueProbe.Field(Sprite, "_spriteById")).Add(id, sprite);
        ((Dictionary<Guid, SpriteData>)SpriteRendererQueueProbe.Field(Sprite, "_spriteDataById")).Add(id, sprite.SpriteData);
        var part = new Animation2dPartData
        {
            Id = "part" + Data.Parts.Count,
            DefaultSpriteId = id,
            DefaultDrawOrder = drawOrder,
            DefaultPosition = position,
            DefaultRotation = rotation,
        };
        Data.Parts.Add(part);
        return part;
    }

    public void AddCorners(Animation2dPartData part, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft, Vector2 bottomRight)
    {
        var track = new Animation2dTrackData { TargetPartId = part.Id, Property = Animation2dTrackProperty.Corners };
        track.CornerKeyframes.Add(new Animation2dCornersKeyframeData(0f, true, topLeft, topRight, bottomLeft, bottomRight, Point.Zero));
        Data.Tracks.Add(track);
    }

    public void Play()
    {
        Sprite.AddAnimation(new Animation2d(Data));
        Sprite.SetCurrentAnimation(0, true);
    }
}
