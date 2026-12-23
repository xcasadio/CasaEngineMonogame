using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Plugins;

/// <summary>The viewport handle providers of a plugin go to the registry of the editor and leave with the plugin (ADR-0394, ADR-0398).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PluginViewportHandleRegistrationTests : IDisposable
{
    private readonly EditorPluginContext _first = CreateContext("first");
    private readonly EditorPluginContext _second = CreateContext("second");

    public void Dispose()
    {
        _first.Registrations.Dispose();
        _second.Registrations.Dispose();
    }

    [Fact]
    public void AProvider_IsFoundWhileItsPluginIsActive_AndTheTypeIsFreeAfterwards()
    {
        var provider = new Provider();
        _first.ViewportHandles.Register(typeof(HandledComponent), provider);

        Assert.True(ViewportHandleProviderRegistry.Current.TryGetProvider(typeof(HandledComponent), out var found));
        Assert.Same(provider, found);
        Assert.Throws<InvalidOperationException>(() => _second.ViewportHandles.Register(typeof(HandledComponent), new Provider()));

        _first.Registrations.Dispose();

        Assert.False(ViewportHandleProviderRegistry.Current.TryGetProvider(typeof(HandledComponent), out _));
        _second.ViewportHandles.Register(typeof(HandledComponent), provider);
        Assert.True(ViewportHandleProviderRegistry.Current.TryGetProvider(typeof(HandledComponent), out _));
    }

    [Fact]
    public void AProvider_CanBeRemovedEarlier()
    {
        _first.ViewportHandles.Register(typeof(HandledComponent), new Provider()).Dispose();

        Assert.False(ViewportHandleProviderRegistry.Current.TryGetProvider(typeof(HandledComponent), out _));
    }

    private static EditorPluginContext CreateContext(string id)
        => new(new EditorExtensionRegistries(), id, id, string.Empty, string.Empty, null, null, _ => { });

    private sealed class HandledComponent : EntityComponent
    {
        public override EntityComponent Clone() => new HandledComponent();
    }

    private sealed class Provider : IViewportHandleProvider
    {
        public IViewportHandleTarget CreateTarget(EntityComponent component) => null;
    }
}
