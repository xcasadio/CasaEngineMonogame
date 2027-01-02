#nullable enable
using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Rendering;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A view that lets its input go takes the mouse from no other view.</summary>
public sealed class ViewInputReleaseTests
{
    [Fact]
    public void AViewReleasesTheMouseOnlyWhenItHoldsIt()
    {
        var views = new ViewManager();
        views.TryGetView(views.CreateView(new ViewDefinition { Name = "holder", World = null!, Camera = null!, Surface = null! }), out RenderView holder);
        views.TryGetView(views.CreateView(new ViewDefinition { Name = "other", World = null!, Camera = null!, Surface = null! }), out RenderView other);
        views.CaptureInput(holder);
        Assert.Same(holder, views.InputCaptureView);

        WorldViewportPanel.ReleaseInputOf(views, other);
        WorldViewportPanel.ReleaseInputOf(views, null);
        Assert.Same(holder, views.InputCaptureView);

        WorldViewportPanel.ReleaseInputOf(views, holder);
        Assert.Null(views.InputCaptureView);
    }
}
