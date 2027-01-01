using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering.ParallaxLayers;

/// <summary>
/// A world whose static sprites are drawn by a real sprite renderer on the real device, for the parallax layers (ADR-0612). The
/// world draws the frame it is given: what is queued can be read before the flush, or the picture after it.
/// </summary>
internal sealed class LayerScene : IDisposable
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly List<IDisposable> _owned = new();

    public LayerScene()
        : this(CreateHarness())
    {
    }

    /// <summary>The layers of a world that exists already.</summary>
    public LayerScene(WorldVideoHarness harness)
    {
        Game host = GpuDeviceHost.Instance.Game;
        Device = host.GraphicsDevice;
        Harness = harness;
        foreach ((string field, string content) in Effects)
        {
            SetField(Harness.Renderer, field, host.Content.Load<Effect>(content));
        }
    }

    private static WorldVideoHarness CreateHarness()
    {
        Game host = GpuDeviceHost.Instance.Game;
        var harness = new WorldVideoHarness(null, host.GraphicsDevice);
        harness.PrepareRendering(host);
        return harness;
    }

    // The effects the renderer loads from its own game at their first use: the game of the harness has no content.
    private static (string Field, string Content)[] Effects =>
    [
        ("_screenTexelEffect", SpriteRendererComponent.ScreenTexelSpriteContentName),
        ("_layerSpriteEffect", SpriteRendererComponent.LayerSpriteContentName),
    ];

    public GraphicsDevice Device { get; }

    public WorldVideoHarness Harness { get; }

    public World World => Harness.World;

    public SpriteRendererComponent Renderer => Harness.Renderer;

    /// <summary>A 2D view of one unit per pixel, or <paramref name="zoom"/> pixels per unit, whose middle is at (x, y).</summary>
    public static RenderFrame Frame2D(float x, float y, int width, int height, float zoom = 1f)
    {
        var eye = new Vector3(x, y, 500f);
        return new RenderFrame(Matrix.CreateLookAt(eye, eye + Vector3.Forward, Vector3.Up),
            Matrix.CreateOrthographic(width / zoom, height / zoom, 1f, 1000f), eye, new Rectangle(0, 0, width, height));
    }

    public static RenderFrame FramePerspective(Vector3 eye, Vector3 target, int width, int height, float far = 1000f)
        => new(Matrix.CreateLookAt(eye, target, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, width / (float)height, 1f, far), eye, new Rectangle(0, 0, width, height));

    /// <summary>The frame as the camera draws it while it is shaken.</summary>
    public static RenderFrame Shake(in RenderFrame frame, Vector3 position, Vector3 degrees)
    {
        Matrix shake = Matrix.Invert(Matrix.CreateFromYawPitchRoll(
            MathHelper.ToRadians(degrees.Y), MathHelper.ToRadians(degrees.X), MathHelper.ToRadians(degrees.Z)) * Matrix.CreateTranslation(position));
        Matrix view = frame.View * shake;
        return frame with { View = view, ViewProjection = view * frame.Projection, CameraPosition = Matrix.Invert(view).Translation };
    }

    public Texture2D Texture(int width, int height, Func<int, int, Color> texel)
    {
        var texture = new Texture2D(Device, width, height, false, SurfaceFormat.Color);
        var data = new Color[width * height];
        for (int index = 0; index < data.Length; index++)
        {
            data[index] = texel(index % width, index / width);
        }

        texture.SetData(data);
        _owned.Add(texture);
        return texture;
    }

    public Texture2D Texture(int size, Color color) => Texture(size, size, (_, _) => color);

    /// <summary>A static sprite that shows <paramref name="source"/>, or the whole texture, by its centre.</summary>
    public StaticSpriteComponent Sprite(Texture2D texture, Vector3 position, Rectangle? source = null, Point? origin = null)
    {
        Rectangle rectangle = source ?? texture.Bounds;
        var spriteData = new SpriteData
        {
            PositionInTexture = rectangle,
            Origin = origin ?? new Point(rectangle.Width / 2, rectangle.Height / 2),
        };
        var sprite = (Sprite)RuntimeHelpers.GetUninitializedObject(typeof(Sprite));
        SetField(sprite, $"<{nameof(CasaEngine.Framework.Assets.Sprites.Sprite.Texture)}>k__BackingField",
            new CasaEngine.Framework.Assets.Textures.Texture { Resource = texture });
        SetField(sprite, $"<{nameof(CasaEngine.Framework.Assets.Sprites.Sprite.SpriteData)}>k__BackingField", spriteData);

        var component = new StaticSpriteComponent { LocalPosition = position };
        SetField(component, "_spriteData", spriteData);
        SetField(component, "_sprite", sprite);
        return component;
    }

    /// <summary>An entity of the world with this root and these components.</summary>
    public Entity Add(string name, SceneComponent root, params EntityComponent[] components)
    {
        var entity = new Entity { Name = name, RootComponent = root };
        foreach (EntityComponent component in components)
        {
            entity.AddComponent(component);
        }

        World.AddRuntimeEntityImmediate(entity);
        return entity;
    }

    /// <summary>The place of the centre of each image the world queues for <paramref name="frame"/>, in the order of the queue.</summary>
    public List<Vector3> Queue(in RenderFrame frame)
    {
        World.Draw(in frame);
        List<Vector3> places = Read(entry => ((Matrix)WorldVideoHarness.Field(entry, "WorldMatrix")).Translation);
        Clear();
        return places;
    }

    /// <summary>Reads each entry of the queue, which is kept.</summary>
    public List<T> Read<T>(Func<object, T> read)
    {
        var values = new List<T>();
        foreach (object entry in Harness.Queue)
        {
            values.Add(read(entry));
        }

        return values;
    }

    public void Clear() => typeof(SpriteRendererComponent).GetMethod("Clear", Hidden)!.Invoke(Renderer, null);

    /// <summary>The picture of <paramref name="frame"/>, on <paramref name="background"/>; <paramref name="submit"/> queues more.</summary>
    public Color[] Render(in RenderFrame frame, Color background, Action submit = null)
    {
        int width = frame.ViewportRect.Width;
        int height = frame.ViewportRect.Height;
        using var target = new RenderTarget2D(Device, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        RenderTargetBinding[] previous = Device.GetRenderTargets();
        Device.SetRenderTarget(target);
        Device.Viewport = new Viewport(0, 0, width, height);
        Device.ScissorRectangle = target.Bounds;
        Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, background, 1f, 0);
        World.Draw(in frame);
        submit?.Invoke();
        Renderer.Flush(in frame);
        Device.SetRenderTargets(previous);
        var pixels = new Color[width * height];
        target.GetData(pixels);
        return pixels;
    }

    public void Dispose()
    {
        foreach (IDisposable owned in _owned)
        {
            owned.Dispose();
        }
    }

    public static void SetField(object instance, string name, object value)
        => instance.GetType().GetField(name, Hidden)!.SetValue(instance, value);
}
