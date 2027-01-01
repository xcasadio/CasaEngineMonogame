using CasaEngine.Framework.Assets;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CasaEngineTexture = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Framework.Application.Components;

/// <summary>What the components that draw layers ask from the graphics device of a game that may have none.</summary>
internal static class LayerDrawResources
{
    /// <summary>
    /// The scissor rectangle of the device, or the whole screen without one. A headless or partially constructed game can
    /// throw from the GraphicsDevice getter itself rather than returning null: both mean there is no device.
    /// </summary>
    public static Rectangle ResolveScissorRectangle(CasaEngineGame game)
    {
        GraphicsDevice graphicsDevice;
        try
        {
            graphicsDevice = game?.GraphicsDevice;
        }
        catch (System.Exception)
        {
            graphicsDevice = null;
        }

        if (graphicsDevice != null)
        {
            return graphicsDevice.ScissorRectangle;
        }

        return new Rectangle(0, 0, game?.ScreenSizeWidth ?? 0, game?.ScreenSizeHeight ?? 0);
    }

    /// <summary>The white pixel kept in <paramref name="texture"/>, created at the first call; null without a device.</summary>
    public static Texture2D GetOrCreateWhitePixel(CasaEngineGame game, ref Texture2D texture)
    {
        if (texture != null)
        {
            return texture;
        }

        GraphicsDevice graphicsDevice;
        try
        {
            graphicsDevice = game?.GraphicsDevice;
        }
        catch (System.Exception)
        {
            return null;
        }

        if (graphicsDevice == null)
        {
            return null;
        }

        texture = new Texture2D(graphicsDevice, 1, 1, false, SurfaceFormat.Color);
        texture.SetData(new[] { Color.White });
        return texture;
    }
}

/// <summary>The textures a component holds for its layers, released together.</summary>
internal sealed class LayerTextures
{
    private readonly System.Collections.Generic.List<AssetHandle<CasaEngineTexture>> _handles = new();

    public Texture2D Load(CasaEngineGame game, System.Guid id)
    {
        if (game == null)
        {
            return null;
        }

        var handle = game.AssetContentManager.Acquire<CasaEngineTexture>(id);
        _handles.Add(handle);
        // A texture already loaded is kept as it is.
        handle.Asset.Load(game.AssetContentManager);
        return handle.Asset.Resource;
    }

    public void Release()
    {
        for (var i = 0; i < _handles.Count; i++)
        {
            _handles[i].Dispose();
        }

        _handles.Clear();
    }
}
