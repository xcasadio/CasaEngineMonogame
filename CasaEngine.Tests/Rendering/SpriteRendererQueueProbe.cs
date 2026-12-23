using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering.Depth;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>A sprite renderer without a device, whose queue is read back by reflection (its entries are private structs).</summary>
internal sealed class SpriteRendererQueueProbe
{
    public SpriteRendererQueueProbe()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
        Renderer = new SpriteRendererComponent(game);
    }

    public SpriteRendererQueueProbe(SpriteRendererComponent renderer)
    {
        Renderer = renderer;
    }

    public SpriteRendererComponent Renderer { get; }

    public System.Collections.IList Queue => (System.Collections.IList)Field(Renderer, "_spriteDatas");

    public Entry this[int index] => new(Queue[index]!);

    /// <summary>Empties the queue as a flush does: the entries go back to the pool.</summary>
    public void Clear()
    {
        typeof(SpriteRendererComponent).GetMethod("Clear", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Renderer, null);
    }

    public static Sprite CreateSprite(Rectangle source, Point origin, int textureSize = 64,
        SpritePsxSemiTransparency psxSemiTransparency = SpritePsxSemiTransparency.None)
    {
        var sprite = (Sprite)RuntimeHelpers.GetUninitializedObject(typeof(Sprite));
        SetField(sprite, "<Texture>k__BackingField", new CasaEngine.Framework.Assets.Textures.Texture { Resource = CreateTexture(textureSize) });
        SetField(sprite, "<SpriteData>k__BackingField", new SpriteData
        {
            PositionInTexture = source,
            Origin = origin,
            PsxSemiTransparency = psxSemiTransparency,
        });
        return sprite;
    }

    public static Texture2D CreateTexture(int size)
    {
        var texture = (Texture2D)RuntimeHelpers.GetUninitializedObject(typeof(Texture2D));
        typeof(Texture2D).GetField("width", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(texture, size);
        typeof(Texture2D).GetField("height", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(texture, size);
        return texture;
    }

    public static object Field(object instance, string name)
    {
        var field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return field!.GetValue(instance)!;
    }

    public static void SetField(object instance, string name, object value)
    {
        var field = instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }

    /// <summary>One entry of the queue.</summary>
    internal readonly struct Entry(object data)
    {
        public T Get<T>(string name) => (T)Field(data, name);

        /// <summary>The four corners in the world, each with its texture coordinate, in the order of the vertex slots.</summary>
        public (Vector3 Position, Vector2 Texel)[] Vertices(int textureSize = 64)
        {
            Matrix world = Get<Matrix>("WorldMatrix");
            var vertices = new (Vector3, Vector2)[4];
            string[] slots = ["TopLeft", "TopRight", "BottomRight", "BottomLeft"];
            for (int index = 0; index < slots.Length; index++)
            {
                var vertex = Get<VertexPositionTexture>(slots[index]);
                vertices[index] = (Vector3.Transform(vertex.Position, world), vertex.TextureCoordinate * textureSize);
            }

            return vertices;
        }

        /// <summary>The corner of the world that shows the texel corner <paramref name="texel"/>.</summary>
        public Vector3 CornerAt(Vector2 texel, int textureSize = 64)
        {
            foreach (var (position, coordinate) in Vertices(textureSize))
            {
                if ((coordinate - texel).Length() < 1e-3f)
                {
                    return position;
                }
            }

            Assert.Fail($"no corner shows the texel {texel}");
            return default;
        }
    }
}
