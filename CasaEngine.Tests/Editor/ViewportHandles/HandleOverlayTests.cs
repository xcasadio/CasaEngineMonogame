#nullable enable
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0398: what the view shows for the selection, and how.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class HandleOverlayTests
{
    private static readonly Viewport Viewport = new(0, 0, 200, 100);
    private static readonly Matrix View = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
    private static readonly Matrix Projection = Matrix.CreateOrthographic(200f, 100f, 0.1f, 100f);

    private readonly FakeHandleComponent _root = CreateComponent(3);
    private readonly FakeHandleComponent _child = CreateComponent(2);
    private readonly FakeHandleComponent _listed = CreateComponent(2);
    private readonly Entity _entity;
    private readonly FakeHandleProvider _provider = new();
    private readonly ViewportHandleProviderRegistry _registry = new();
    private readonly ViewportHandleSelection _selection = new(() => null, _ => { });
    private readonly EditorHandleOverlayCollector _collector;

    public HandleOverlayTests()
    {
        _root.AddChildComponent(_child);
        _entity = new Entity { Name = "Curve", RootComponent = _root };
        _entity.AddComponent(_listed);
        var world = new World { Name = "Level" };
        world.AddEntity(_entity);
        world.Update(0f);
        _registry.Register(typeof(FakeHandleComponent), _provider);
        _collector = new EditorHandleOverlayCollector(_registry);
    }

    private static FakeHandleComponent CreateComponent(int points)
    {
        var asset = new FakeHandleAsset();
        for (int index = 0; index < points; index++)
        {
            asset.Points.Add(new Vector3(index * 20f, 0f, 0f));
        }

        return new FakeHandleComponent { Asset = asset };
    }

    [Fact]
    public void WithoutSelection_NothingIsCollected()
    {
        _collector.Update(null, null, _selection);

        Assert.Empty(_collector.Items);
        Assert.Empty(_collector.Lines);
        Assert.Empty(_provider.Targets);
    }

    [Fact]
    public void AnEntity_ShowsTheHandlesOfAllItsComponents_AComponentShowsItsOwn()
    {
        _collector.Update(_entity, null, _selection);
        Assert.Equal(7, _collector.Items.Count);
        Assert.Equal(4, _collector.Lines.Count);

        _collector.Update(_entity, _child, _selection);
        Assert.Equal(2, _collector.Items.Count);
        Assert.All(_collector.Items, item => Assert.Same(_child, Assert.IsAssignableFrom<IViewportHandleTarget>(item.Target).Component));
        // The target of the component is kept, the two others are released.
        Assert.Equal(3, _provider.Targets.Count);
        Assert.Equal(2, _provider.Targets.Count(target => target.IsDisposed));
    }

    [Fact]
    public void ADeselection_EmptiesTheListsAndReleasesTheTargets()
    {
        _collector.Update(_entity, null, _selection);
        _collector.Update(null, null, _selection);

        Assert.Empty(_collector.Items);
        Assert.All(_provider.Targets, target => Assert.True(target.IsDisposed));
    }

    [Fact]
    public void TheListsAreFilledAgain_OnlyWhenSomethingChanged()
    {
        _collector.Update(_entity, _root, _selection);
        _collector.Update(_entity, _root, _selection);
        Assert.Equal(1, _collector.CollectionCount);

        _root.Asset!.Touch();
        _collector.Update(_entity, _root, _selection);
        Assert.Equal(2, _collector.CollectionCount);

        _root.Position = new Vector3(1f, 0f, 0f);
        _collector.Update(_entity, _root, _selection);
        Assert.Equal(3, _collector.CollectionCount);

        _selection.Select(_root, FakeHandleTarget.Point(1));
        _collector.Update(_entity, _root, _selection);
        Assert.Equal(4, _collector.CollectionCount);

        _collector.Update(_entity, _root, _selection);
        Assert.Equal(4, _collector.CollectionCount);
    }

    [Fact]
    public void AStableSelection_AllocatesNothingOver120Frames()
    {
        var vertices = new VertexPositionColor[64 * EditorHandleOverlayRenderer.VerticesPerHandle];
        var lineVertices = new VertexPositionColor[64];
        _selection.Select(_root, FakeHandleTarget.Point(1));
        void Frame()
        {
            _collector.Update(_entity, null, _selection);
            EditorHandleOverlayRenderer.FillLineVertices(_collector.Lines, lineVertices);
            EditorHandleOverlayRenderer.FillHandleVertices(
                _collector.Items, Viewport, View, Projection, _collector.GetTarget(_root), _selection.Handle, vertices);
        }

        Frame();
        Frame();
        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 120; frame++)
        {
            Frame();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(1, _collector.CollectionCount);
    }

    [Fact]
    public void AProviderRemoved_TakesItsHandlesAway()
    {
        var registry = new ViewportHandleProviderRegistry();
        IDisposable registration = registry.Register(typeof(FakeHandleComponent), _provider);
        using var collector = new EditorHandleOverlayCollector(registry);
        registry.Changed += collector.InvalidateProviders;
        collector.Update(_entity, _root, _selection);
        Assert.Equal(3, collector.Items.Count);

        registration.Dispose();
        Assert.Empty(collector.Items);
        Assert.All(_provider.Targets, target => Assert.True(target.IsDisposed));

        collector.Update(_entity, _root, _selection);
        Assert.Empty(collector.Items);

        registry.Register(typeof(FakeHandleComponent), _provider);
        collector.Update(_entity, _root, _selection);
        Assert.Equal(3, collector.Items.Count);
    }

    [Fact]
    public void AComponentThatReceivesItsAsset_ShowsItsHandlesAfterARetry()
    {
        FakeHandleAsset asset = _root.Asset!;
        _root.Asset = null;
        _collector.Update(_entity, _root, _selection);
        Assert.Empty(_collector.Items);

        _root.Asset = asset;
        _collector.RetryMissingTargets();
        _collector.Update(_entity, _root, _selection);
        Assert.Equal(3, _collector.Items.Count);
    }

    [Fact]
    public void AComponentAddedToTheEntity_ShowsItsHandles()
    {
        _collector.Update(_entity, null, _selection);
        _entity.AddComponent(CreateComponent(2));
        _collector.Update(_entity, null, _selection);
        Assert.Equal(9, _collector.Items.Count);
    }

    [Fact]
    public void AFailingProvider_LosesItsHandlesUntilTheSelectionChanges_AndTheOthersStay()
    {
        _collector.Update(_entity, null, _selection);
        FakeHandleTarget failing = _provider.Targets.Single(target => ReferenceEquals(target.Component, _child));
        failing.ThrowOnCollect = true;
        _child.Asset!.Touch();

        _collector.Update(_entity, null, _selection);
        _collector.RetryMissingTargets();
        _collector.Update(_entity, null, _selection);

        Assert.Equal(5, _collector.Items.Count);
        Assert.True(failing.IsDisposed);
        Assert.Equal(3, _provider.Targets.Count);

        _collector.Update(_entity, _child, _selection);
        Assert.Equal(2, _collector.Items.Count);
    }

    [Fact]
    public void MarkFailed_RemovesTheHandlesOfTheTarget()
    {
        _collector.Update(_entity, null, _selection);
        _collector.MarkFailed(_collector.GetTarget(_root)!);

        Assert.Equal(4, _collector.Items.Count);
        Assert.Null(_collector.GetTarget(_root));
    }

    [Fact]
    public void Lines_AreLimitedToTheBuffer_AndKeepTheirColor()
    {
        var lines = new List<ViewportHandleLine>
        {
            new(Vector3.Zero, Vector3.One, ViewportHandleLineStyle.Normal),
            new(Vector3.Zero, Vector3.One, ViewportHandleLineStyle.Highlight),
            new(Vector3.Zero, Vector3.One, ViewportHandleLineStyle.Guide),
        };
        var vertices = new VertexPositionColor[5];

        Assert.Equal(4, EditorHandleOverlayRenderer.FillLineVertices(lines, vertices));
        Assert.Equal(EditorHandleOverlayRenderer.LineColor, vertices[0].Color);
        Assert.Equal(EditorHandleOverlayRenderer.HighlightLineColor, vertices[2].Color);
        Assert.Equal(default, vertices[4]);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(3f)]
    public void AHandle_KeepsItsSizeOnScreen_WhateverTheZoom(float zoom)
    {
        _collector.Update(_entity, _root, _selection);
        var vertices = new VertexPositionColor[EditorHandleOverlayRenderer.VerticesPerHandle];
        Matrix projection = Matrix.CreateOrthographic(200f * zoom, 100f * zoom, 0.1f, 100f);

        Assert.Equal(12, EditorHandleOverlayRenderer.FillHandleVertices(_collector.Items, Viewport, View, projection, null, null, vertices));

        float width = vertices.Max(vertex => vertex.Position.X) - vertices.Min(vertex => vertex.Position.X);
        Assert.Equal(2f * (EditorHandleOverlayRenderer.PrimaryHalfSizePixels + EditorHandleOverlayRenderer.OutlinePixels), width, 0.001f);
    }

    [Fact]
    public void TheSelectedHandle_IsDrawnLast_EvenInAFullBuffer()
    {
        _collector.Update(_entity, _root, _selection);
        var vertices = new VertexPositionColor[2 * EditorHandleOverlayRenderer.VerticesPerHandle];

        int count = EditorHandleOverlayRenderer.FillHandleVertices(
            _collector.Items, Viewport, View, Projection, _collector.GetTarget(_root), FakeHandleTarget.Point(0), vertices);

        Assert.Equal(24, count);
        Assert.Equal(EditorHandleOverlayRenderer.SelectedColor, vertices[23].Color);
        Assert.Equal(EditorHandleOverlayRenderer.PrimaryColor, vertices[11].Color);
    }

    [Collection(GpuDeviceCollection.Name)]
    public sealed class OnARealDevice
    {
        [GpuFact]
        public void TheOverlay_DrawsLinesAndHandles_AndGivesTheDeviceStateBack()
        {
            Color[] pixels = new Color[200 * 100];
            GpuDeviceHost.Instance.Invoke(() =>
            {
                GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
                using var renderer = new EditorHandleOverlayRenderer(GpuDeviceHost.Instance.Game.Content);
                using var target = new RenderTarget2D(device, 200, 100, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
                FakeHandleComponent component = CreateComponent(3);
                var handleTarget = new FakeHandleTarget(component, component.Asset!, sharesAsset: true);
                var handles = new List<ViewportHandle>();
                var lines = new List<ViewportHandleLine>();
                handleTarget.CollectHandles(null, handles);
                handleTarget.CollectLines(null, lines);
                var items = handles.Select(handle => new ViewportHandleItem(handleTarget, handle)).ToList();
                try
                {
                    device.SetRenderTarget(target);
                    device.Clear(Color.Black);
                    device.BlendState = BlendState.Additive;
                    device.DepthStencilState = DepthStencilState.DepthRead;
                    device.RasterizerState = RasterizerState.CullClockwise;
                    device.ScissorRectangle = new Rectangle(1, 2, 3, 4);

                    var frame = new RenderFrame(View, Projection, new Vector3(0f, 0f, 10f), new Rectangle(0, 0, 200, 100));
                    renderer.Draw(device, in frame, items, lines, handleTarget, FakeHandleTarget.Point(1));

                    Assert.Same(BlendState.Additive, device.BlendState);
                    Assert.Same(DepthStencilState.DepthRead, device.DepthStencilState);
                    Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
                    Assert.Equal(new Rectangle(1, 2, 3, 4), device.ScissorRectangle);
                    Assert.Same(target, device.GetRenderTargets()[0].RenderTarget);
                    Assert.Equal(new Rectangle(0, 0, 200, 100), device.Viewport.Bounds);
                    Assert.Equal(3, renderer.LastDrawnHandleCount);
                    Assert.Equal(2, renderer.LastDrawnLineCount);
                }
                finally
                {
                    device.SetRenderTarget(null);
                    device.BlendState = BlendState.Opaque;
                    device.DepthStencilState = DepthStencilState.Default;
                    device.RasterizerState = RasterizerState.CullCounterClockwise;
                }

                target.GetData(pixels);
            });

            // Points at x 100, 120 and 140 of the image, on its middle row; the line passes between them.
            Assert.NotEqual(Color.Black, pixels[50 * 200 + 100]);
            Assert.NotEqual(pixels[50 * 200 + 100], pixels[50 * 200 + 120]);
            Assert.Equal(pixels[50 * 200 + 100], pixels[50 * 200 + 140]);
            Assert.Contains(Enumerable.Range(48, 5), row => pixels[row * 200 + 110] != Color.Black);
            Assert.Equal(Color.Black, pixels[20 * 200 + 110]);
        }
    }
}
