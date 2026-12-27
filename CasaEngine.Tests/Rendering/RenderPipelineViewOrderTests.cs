using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

public class RenderPipelineViewOrderTests
{
    private readonly World _world = new();

    private RenderView View(string name, bool backBuffer, bool enabled = true, World? world = null)
        => new(world ?? _world, new Camera2dComponent(), new FakeSurface(backBuffer)) { Name = name, Enabled = enabled };

    [Fact]
    public void TargetViewsComeBeforeBackBufferViews_AndDisabledOrHiddenViewsAreSkipped()
    {
        var hidden = View("hidden", false);
        hidden.IsVisible = false;
        var views = new List<RenderView>
        {
            View("screen 1", true), View("target 1", false), View("off", false, enabled: false), hidden,
            View("screen 2", true), View("target 2", false)
        };
        var names = new List<string>();

        int cursor = 0;
        while (RenderPipeline.NextViewToRender(views, ref cursor) is { } view)
        {
            names.Add(view.Name);
        }

        Assert.Equal(["target 1", "target 2", "screen 1", "screen 2"], names);
    }

    [Fact]
    public void OneViewPerWorld_IsTheFirstOfItsWorld()
    {
        var other = new World();
        var views = new List<RenderView>
        {
            View("a", true), View("b", false, world: other), View("c", false), View("d", false, world: other)
        };

        Assert.Equal([true, true, false, false],
            Enumerable.Range(0, views.Count).Select(i => RenderPipeline.IsFirstViewOfItsWorld(views, i)).ToArray());
    }

    [Fact]
    public void ChoosingAndOrderingTheViews_AllocatesNothing()
    {
        var views = new List<RenderView> { View("a", true), View("b", false), View("c", false) };
        int found = Walk(views);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            found += Walk(views);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Equal(101 * 5, found);
    }

    // The order and the choice are the same with or without the two methods, so only the source shows that Render uses them.
    [Fact]
    public void Render_ChoosesItsViewsWithTheseMethods_AndNotWithLinq()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot(), "CasaEngine", "Framework", "Rendering", "RenderPipeline.cs"));
        int start = source.IndexOf("public void Render(IReadOnlyList<RenderView> views", StringComparison.Ordinal);
        int end = source.IndexOf("ShouldRenderThisFrame(view", start, StringComparison.Ordinal);
        string selection = source[start..end];

        Assert.Contains("IsFirstViewOfItsWorld(views", selection, StringComparison.Ordinal);
        Assert.Contains("NextViewToRender(views", selection, StringComparison.Ordinal);
        Assert.DoesNotContain(".Where(", selection, StringComparison.Ordinal);
        Assert.DoesNotContain(".OrderBy(", selection, StringComparison.Ordinal);
        Assert.DoesNotContain(".Distinct(", selection, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory!.FullName;
    }

    private static int Walk(List<RenderView> views)
    {
        int found = 0;
        for (int i = 0; i < views.Count; i++)
        {
            if (RenderPipeline.IsFirstViewOfItsWorld(views, i))
            {
                found++;
            }
        }

        int cursor = 0;
        while (RenderPipeline.NextViewToRender(views, ref cursor) is not null)
        {
            found++;
        }

        // One world and three views: four per walk, plus the world counted again.
        return found + 1;
    }

    private sealed class FakeSurface(bool isBackBuffer) : IRenderSurface
    {
        public bool IsBackBuffer => isBackBuffer;
        public Rectangle ViewportRect => new(0, 0, 64, 64);
        public RenderTarget2D RenderTarget => null!;
        public void Apply(GraphicsDevice graphicsDevice) { }
        public void Restore(GraphicsDevice graphicsDevice) { }
    }
}
