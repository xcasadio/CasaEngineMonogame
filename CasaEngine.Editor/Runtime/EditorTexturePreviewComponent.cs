using System;
using System.Collections.Generic;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// Draws one or several raw textures as flat quads, one world unit per pixel, for a front 2D preview (ADR-0307): an image, the
/// six faces of a cube map side by side, the pages of a bitmap font. A tile is placed by the offset of its top-left corner in
/// pixels from the top-left corner of the picture, y growing downward, like a picture. The component does not own the
/// textures: the document that created them disposes them, after the world that shows them.
/// </summary>
internal sealed class EditorTexturePreviewComponent : SceneComponent, IComponentDrawable, IBoundingBoxable
{
    private readonly List<Texture2D> _textures = new();
    private readonly List<Point> _offsets = new();
    private SpriteRendererComponent _spriteRendererComponent;

    /// <summary>Number of quads drawn.</summary>
    public int TileCount => _textures.Count;

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        _spriteRendererComponent = Owner.World.Game.GetGameComponent<SpriteRendererComponent>();
        IsBoundingBoxDirty = true;
    }

    /// <summary>Replaces the quads: texture <c>i</c> is drawn with its top-left corner at <c>offsets[i]</c>.</summary>
    public void SetTiles(IReadOnlyList<Texture2D> textures, IReadOnlyList<Point> offsets)
    {
        ArgumentNullException.ThrowIfNull(textures);
        ArgumentNullException.ThrowIfNull(offsets);
        if (textures.Count != offsets.Count)
        {
            throw new ArgumentException("There must be one offset per texture.", nameof(offsets));
        }

        _textures.Clear();
        _offsets.Clear();
        for (int index = 0; index < textures.Count; index++)
        {
            _textures.Add(textures[index]);
            _offsets.Add(offsets[index]);
        }

        IsBoundingBoxDirty = true;
    }

    public override EditorTexturePreviewComponent Clone()
    {
        var clone = new EditorTexturePreviewComponent();
        clone.SetTiles(_textures, _offsets);
        return clone;
    }

    public override BoundingBox GetBoundingBox()
    {
        if (_textures.Count == 0)
        {
            return base.GetBoundingBox();
        }

        var min = new Vector3(float.MaxValue, float.MaxValue, 0f);
        var max = new Vector3(float.MinValue, float.MinValue, 0.1f);
        for (int index = 0; index < _textures.Count; index++)
        {
            Point offset = _offsets[index];
            Texture2D texture = _textures[index];
            min.X = MathF.Min(min.X, offset.X);
            min.Y = MathF.Min(min.Y, -(offset.Y + texture.Height));
            max.X = MathF.Max(max.X, offset.X + texture.Width);
            max.Y = MathF.Max(max.Y, -offset.Y);
        }

        return new BoundingBox(min, max).Transform(WorldMatrixWithScale);
    }

    public override void Draw(float elapsedTime)
    {
        if (_spriteRendererComponent == null)
        {
            return;
        }

        var scale = new Vector2(Scale.X, Scale.Y);
        for (int index = 0; index < _textures.Count; index++)
        {
            Texture2D texture = _textures[index];
            if (texture == null || texture.IsDisposed)
            {
                continue;
            }

            Point offset = _offsets[index];
            var position = new Vector2(Position.X + offset.X * scale.X, Position.Y - offset.Y * scale.Y);
            _spriteRendererComponent.DrawSprite(texture, texture.Bounds, Point.Zero, position, 0.0f, scale, Color.White, Position.Z, SpriteEffects.None);
        }
    }
}
