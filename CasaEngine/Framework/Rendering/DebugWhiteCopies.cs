using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The white textures of the lighting and no-texture debug views (ADR-0509): one white pixel, and for a material whose
/// cut-out or blending reads the alpha of its texture, a copy of that texture with white colours and the same alpha (colours equal
/// to the alpha for a premultiplied blend), drawn
/// on the graphics card. A draw asks for a copy; it is made at the start of the next render, before any view.
/// </summary>
internal sealed class DebugWhiteCopies
{
    // A texture no draw has asked for in this many renders was replaced or left the scene.
    internal const int UnusedRendersBeforeRelease = 300;

    private sealed class Entry
    {
        public RenderTarget2D Copy;
        public long LastUsed;
    }

    private readonly Dictionary<(Texture2D Source, bool Premultiplied), Entry> _copies = new();
    private readonly List<(Texture2D Source, bool Premultiplied)> _pending = new();
    private readonly List<(Texture2D Source, bool Premultiplied)> _stale = new();
    private readonly VertexPositionTexture[] _quad =
    [
        new(new(-1f, 1f, 0f), new(0f, 0f)),
        new(new(1f, 1f, 0f), new(1f, 0f)),
        new(new(-1f, -1f, 0f), new(0f, 1f)),
        new(new(1f, -1f, 0f), new(1f, 1f)),
    ];

    private Texture2D _white;
    private long _renderIndex;

    /// <summary>What is held on the graphics card: the white pixel and the copies.</summary>
    internal int TextureCount
    {
        get
        {
            int count = _white is null ? 0 : 1;
            foreach (var entry in _copies.Values)
            {
                count += entry.Copy is null ? 0 : 1;
            }

            return count;
        }
    }

    public Texture2D White(GraphicsDevice device)
    {
        if (_white is null)
        {
            _white = new Texture2D(device, 1, 1);
            _white.SetData(new[] { Microsoft.Xna.Framework.Color.White });
        }

        return _white;
    }

    /// <summary>
    /// The white copy of <paramref name="source"/>, or null while it is not made or when it cannot be.
    /// </summary>
    /// <param name="premultiplied">True for the copy whose colours are its alpha, black where the texture is empty.</param>
    public Texture2D TryGet(Texture2D source, bool premultiplied = false)
    {
        var key = (source, premultiplied);
        if (_copies.TryGetValue(key, out var entry))
        {
            entry.LastUsed = _renderIndex;
            return entry.Copy;
        }

        if (!_pending.Contains(key))
        {
            _pending.Add(key);
        }

        return null;
    }

    /// <summary>
    /// At the start of a render: releases the copies of the textures gone, then makes the copies asked for. The state of the
    /// device, render targets included, is put back.
    /// </summary>
    public void Make(GraphicsDevice device, ShaderWrapper shader, long renderIndex)
    {
        _renderIndex = renderIndex;
        foreach (var pair in _copies)
        {
            if (pair.Key.Source.IsDisposed || renderIndex - pair.Value.LastUsed > UnusedRendersBeforeRelease)
            {
                _stale.Add(pair.Key);
            }
        }

        for (int i = 0; i < _stale.Count; i++)
        {
            _copies[_stale[i]].Copy?.Dispose();
            _copies.Remove(_stale[i]);
        }

        _stale.Clear();
        if (_pending.Count == 0 || shader is null)
        {
            return;
        }

        var snapshot = GraphicsStateSnapshot.Capture(device);
        try
        {
            for (int i = 0; i < _pending.Count; i++)
            {
                var key = _pending[i];
                if (!key.Source.IsDisposed)
                {
                    _copies[key] = new Entry { Copy = Copy(device, shader, key.Source, key.Premultiplied), LastUsed = renderIndex };
                }
            }
        }
        finally
        {
            _pending.Clear();
            snapshot.Restore(device);
        }
    }

    public void Release()
    {
        foreach (var entry in _copies.Values)
        {
            entry.Copy?.Dispose();
        }

        _copies.Clear();
        _pending.Clear();
        _white?.Dispose();
        _white = null;
    }

    private RenderTarget2D Copy(GraphicsDevice device, ShaderWrapper shader, Texture2D source, bool premultiplied)
    {
        // The content of a render target changes: a copy made once would not follow it.
        if (source is RenderTarget2D)
        {
            return null;
        }

        RenderTarget2D copy = null;
        try
        {
            copy = new RenderTarget2D(device, source.Width, source.Height, source.LevelCount > 1, SurfaceFormat.Color,
                DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            device.SetRenderTarget(copy);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;
            device.SamplerStates[0] = SamplerState.PointClamp;
            shader.SelectTechnique(premultiplied ? "DebugWhiteCopyPremultiplied" : "DebugWhiteCopy");
            shader.SetTextureParameter(ShaderParameterNames.BasColorTexture, source);
            shader.ApplyPass(0);
            device.DrawUserPrimitives(PrimitiveType.TriangleStrip, _quad, 0, 2);
            // Leaving the target builds its mipmap chain.
            device.SetRenderTarget(null);
            return copy;
        }
        catch (Exception exception)
        {
            Logs.WriteWarning(
                $"[DebugViews] A {source.Width}x{source.Height} {source.Format} texture could not be copied: {exception.Message}");
            copy?.Dispose();
            return null;
        }
    }
}
