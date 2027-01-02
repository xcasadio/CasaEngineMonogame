using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>The queue of the scene thumbnails: one request at a time, completed once its view has drawn.</summary>
public class SceneThumbnailQueueTests
{
    private readonly List<string> _setUpPaths = new();
    private readonly SceneThumbnailView _view = NewViewWithoutDevice();

    [Fact]
    public void ARequestIsCompletedOnlyOnceItsViewHasDrawn_AndTheNextOneStartsThen()
    {
        var queue = NewQueue();
        queue.Enqueue("first", 1);
        queue.Enqueue("second", 2);

        queue.Update();
        queue.Update();

        Assert.False(queue.TryDequeueCompleted(out _));
        Assert.Equal(["first"], _setUpPaths);

        _view.View.RenderStats.RenderedThisFrame = true;
        queue.Update();

        Assert.True(queue.TryDequeueCompleted(out var result));
        Assert.True(result.Succeeded);
        Assert.Equal(1, result.RequestId);
        Assert.Equal("first", result.Path);
        Assert.Equal(new byte[] { 1, 2, 3 }, result.ImageBytes);
        Assert.Equal(new Point(8, 8), result.SourceSize);
        Assert.Equal(["first", "second"], _setUpPaths);
        Assert.False(_view.View.RenderStats.RenderedThisFrame);
        Assert.False(queue.TryDequeueCompleted(out _));
    }

    [Fact]
    public void Close_DropsTheRequests_AndAcceptsNoOtherOne()
    {
        var queue = NewQueue();
        queue.Enqueue("first", 1);
        queue.Enqueue("second", 2);
        queue.Update();
        _view.View.RenderStats.RenderedThisFrame = true;

        queue.Close();
        queue.Enqueue("third", 3);
        queue.Update();

        Assert.False(queue.TryDequeueCompleted(out _));
        Assert.Equal(["first"], _setUpPaths);
    }

    private SceneThumbnailQueue NewQueue() => new(
        path =>
        {
            _setUpPaths.Add(path);
            return _view;
        },
        _ => ([1, 2, 3], new Point(8, 8)));

    // The queue only reads the statistics of the view and whether the surface has a target: nothing here draws.
    private static SceneThumbnailView NewViewWithoutDevice()
    {
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;

        var view = (RenderView)RuntimeHelpers.GetUninitializedObject(typeof(RenderView));
        typeof(RenderView).GetField("<RenderStats>k__BackingField", members)!.SetValue(view, new RenderStats());

        var target = (RenderTarget2D)RuntimeHelpers.GetUninitializedObject(typeof(RenderTarget2D));
        GC.SuppressFinalize(target);
        var surface = (RenderTargetSurface)RuntimeHelpers.GetUninitializedObject(typeof(RenderTargetSurface));
        typeof(RenderTargetSurface).GetField("_renderTarget", members)!.SetValue(surface, target);

        return new SceneThumbnailView(view, surface);
    }
}
