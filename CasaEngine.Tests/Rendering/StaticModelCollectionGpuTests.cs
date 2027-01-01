using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>ADR-0637: a static model the asset manager frees takes its vertex and index buffers with it.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class StaticModelCollectionGpuTests
{
    private static readonly Guid ModelId = Guid.Parse("c0ffee00-0000-0000-0000-000000000001");

    [GpuFact]
    public void CollectUnreferenced_AModelNobodyHolds_ReleasesItsBuffers_AndOnlyOnce()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = NewAssets();
            var model = NewModel(assets);
            var mesh = model.Meshes[0];
            var vertexBuffer = mesh.VertexBuffer;
            var indexBuffer = mesh.IndexBuffer;
            assets.Register(ModelId, model).Dispose();

            Assert.Equal(1, assets.CollectUnreferenced());

            Assert.True(vertexBuffer.IsDisposed);
            Assert.True(indexBuffer.IsDisposed);
            Assert.Null(mesh.VertexBuffer);
            Assert.Null(mesh.IndexBuffer);
            Assert.False(model.IsInitialized);
            Assert.Equal(0, assets.CollectUnreferenced());
            mesh.ReleaseGraphicsBuffers();
        });
    }

    [GpuFact]
    public void CollectUnreferenced_AHeldModel_KeepsItsBuffers()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = NewAssets();
            var model = NewModel(assets);
            using var handle = assets.Register(ModelId, model);

            Assert.Equal(0, assets.CollectUnreferenced());

            Assert.False(model.Meshes[0].VertexBuffer.IsDisposed);
            Assert.False(model.Meshes[0].IndexBuffer.IsDisposed);
        });
    }

    [GpuFact]
    public void CollectUnreferenced_AMeshSharedWithAKeptModel_KeepsItsBuffers()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = NewAssets();
            var leaving = NewModel(assets);
            var shared = leaving.Meshes[0];
            var staying = new StaticModel();
            staying.Meshes.Add(shared);
            assets.Register(ModelId, leaving).Dispose();
            var kept = assets.Register(Guid.NewGuid(), staying);

            Assert.Equal(1, assets.CollectUnreferenced());
            Assert.False(shared.VertexBuffer.IsDisposed);
            Assert.False(shared.IndexBuffer.IsDisposed);

            var vertexBuffer = shared.VertexBuffer;
            kept.Dispose();
            Assert.Equal(1, assets.CollectUnreferenced());
            Assert.True(vertexBuffer.IsDisposed);
        });
    }

    [GpuFact]
    public void CollectUnreferenced_GoesThroughTheKeptModelsOnce_WhateverIsFreed()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = NewAssets();
            var staying = new StaticModel();
            var shared = new StaticModelMesh();
            staying.Meshes.Add(shared);
            using var kept = assets.Register(Guid.NewGuid(), staying);
            for (var i = 0; i < 3; i++)
            {
                var leaving = new StaticModel();
                for (var m = 0; m < 4; m++)
                {
                    leaving.Meshes.Add(m == 0 && i == 0 ? shared : new StaticModelMesh());
                }

                assets.Register(Guid.NewGuid(), leaving).Dispose();
            }

            Assert.Equal(3, assets.CollectUnreferenced());

            Assert.Equal(1, assets.KeptMeshScanCount);
            Assert.Equal(0, assets.CollectUnreferenced());
            Assert.Equal(1, assets.KeptMeshScanCount);
        });
    }

    [GpuFact]
    public void AModelLoadedAgain_OrKeptByCode_GetsNewBuffersWhenInitialized()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = NewAssets();
            var first = assets.Acquire<StaticModel>(ModelId);
            var old = first.Asset;
            old.Initialize(assets);
            first.Dispose();
            assets.CollectUnreferenced();

            using var second = assets.Acquire<StaticModel>(ModelId);
            Assert.NotSame(old, second.Asset);
            second.Asset.Initialize(assets);
            old.Initialize(assets);

            Assert.False(second.Asset.Meshes[0].VertexBuffer.IsDisposed);
            Assert.False(old.Meshes[0].VertexBuffer.IsDisposed);
        });
    }

    [GpuFact]
    public void ADeviceReset_AfterTheCollection_RestoresNothingOfTheFreedModel()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = NewAssets();
            var model = NewModel(assets);
            assets.Register(ModelId, model).Dispose();
            assets.CollectUnreferenced();

            assets.OnDeviceReset(this, EventArgs.Empty);

            Assert.Null(model.Meshes[0].VertexBuffer);
        });
    }

    private static StaticModel NewModel(AssetContentManager assets)
    {
        var model = StaticModel.CreateFromPrimitive(new BoxPrimitive());
        model.Meshes[0].Initialize(assets.GraphicsDevice);
        return model;
    }

    private static AssetContentManager NewAssets()
    {
        var info = new AssetInfo(ModelId) { Name = "box", FileName = "box.staticmodel" };
        var assets = new AssetContentManager();
        assets.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
        assets.RuntimeContext = new EngineRuntimeContext(new ProjectSettings(), Path.GetTempPath(), id => id == ModelId ? info : null);
        assets.RegisterAssetLoader(typeof(StaticModel), new BoxLoader());
        return assets;
    }

    private sealed class BoxLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => StaticModel.CreateFromPrimitive(new BoxPrimitive());

        public bool IsFileSupported(string fileName) => true;
    }
}
