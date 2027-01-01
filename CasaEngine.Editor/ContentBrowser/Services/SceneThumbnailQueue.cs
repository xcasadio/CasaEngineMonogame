using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.ContentBrowser.Services;

/// <summary>The offscreen view that draws the scene of a thumbnail, and its surface.</summary>
internal readonly record struct SceneThumbnailView(RenderView View, RenderTargetSurface Surface);

/// <summary>
/// The requests of a thumbnail renderer that draws a scene: one at a time, completed once its view has drawn a frame.
/// </summary>
internal sealed class SceneThumbnailQueue
{
    private readonly record struct Request(long RequestId, string Path);

    /// <summary>Sets the scene of an asset up; null when no thumbnail can be drawn for it.</summary>
    private readonly Func<string, SceneThumbnailView?> _setUpScene;
    private readonly Func<RenderTarget2D, (byte[] ImageBytes, Point SourceSize)> _encode;
    private readonly Queue<Request> _pendingRequests = new();
    private readonly Queue<AssetThumbnailRenderResult> _completedResults = new();

    private Request _activeRequest;
    private SceneThumbnailView? _activeView;
    private bool _closed;

    public SceneThumbnailQueue(
        Func<string, SceneThumbnailView?> setUpScene,
        Func<RenderTarget2D, (byte[] ImageBytes, Point SourceSize)> encode)
    {
        _setUpScene = setUpScene;
        _encode = encode;
    }

    public void Enqueue(string path, long requestId)
    {
        if (_closed || string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        _pendingRequests.Enqueue(new Request(requestId, path));
    }

    public void Update()
    {
        if (_closed)
        {
            return;
        }

        if (_activeView is { } activeView)
        {
            if (!TryComplete(activeView))
            {
                return;
            }

            _activeView = null;
        }

        if (_pendingRequests.Count > 0)
        {
            Start(_pendingRequests.Dequeue());
        }
    }

    public bool TryDequeueCompleted(out AssetThumbnailRenderResult result)
    {
        if (_completedResults.Count > 0)
        {
            result = _completedResults.Dequeue();
            return true;
        }

        result = default;
        return false;
    }

    /// <summary>Drops every request and accepts no other one.</summary>
    public void Close()
    {
        _closed = true;
        _pendingRequests.Clear();
        _completedResults.Clear();
        _activeView = null;
    }

    private void Start(Request request)
    {
        if (_setUpScene(request.Path) is not { Surface.RenderTarget: not null } view)
        {
            Fail(request);
            return;
        }

        view.View.RenderStats.RenderedThisFrame = false;
        view.View.Invalidate();
        _activeRequest = request;
        _activeView = view;
    }

    private bool TryComplete(SceneThumbnailView view)
    {
        RenderTarget2D renderTarget = view.Surface.RenderTarget;
        if (renderTarget == null)
        {
            Fail(_activeRequest);
            return true;
        }

        if (!view.View.RenderStats.RenderedThisFrame)
        {
            return false;
        }

        try
        {
            (byte[] imageBytes, Point sourceSize) = _encode(renderTarget);
            _completedResults.Enqueue(new AssetThumbnailRenderResult(
                _activeRequest.RequestId,
                _activeRequest.Path,
                imageBytes,
                sourceSize,
                true));
        }
        catch (Exception exception)
        {
            ContentBrowserWarnings.WarnOnce(_activeRequest.Path, "Cannot render the thumbnail of", exception);
            Fail(_activeRequest);
        }
        finally
        {
            view.View.RenderStats.RenderedThisFrame = false;
        }

        return true;
    }

    private void Fail(Request request)
    {
        _completedResults.Enqueue(new AssetThumbnailRenderResult(request.RequestId, request.Path, null, null, false));
    }

    public static byte[] SavePng(RenderTarget2D renderTarget)
    {
        using var output = new MemoryStream();
        renderTarget.SaveAsPng(output, renderTarget.Width, renderTarget.Height);
        return output.ToArray();
    }
}
