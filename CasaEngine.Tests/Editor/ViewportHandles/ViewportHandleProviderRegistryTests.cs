#nullable enable
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

public sealed class ViewportHandleProviderRegistryTests
{
    private readonly ViewportHandleProviderRegistry _registry = new();

    [Fact]
    public void TryGetProvider_ReturnsTheProviderOfTheExactType()
    {
        var provider = new FakeHandleProvider();
        _registry.Register(typeof(FakeHandleComponent), provider);

        Assert.True(_registry.TryGetProvider(typeof(FakeHandleComponent), out var found));
        Assert.Same(provider, found);
    }

    [Fact]
    public void TryGetProvider_UsesTheNearestBaseType_ThenTheExactOne()
    {
        var far = new FakeHandleProvider();
        var near = new FakeHandleProvider();
        var exact = new FakeHandleProvider();
        _registry.Register(typeof(SceneComponent), far);
        _registry.Register(typeof(FakeHandleComponent), near);

        Assert.True(_registry.TryGetProvider(typeof(DerivedFakeHandleComponent), out var found));
        Assert.Same(near, found);

        _registry.Register(typeof(DerivedFakeHandleComponent), exact);
        Assert.True(_registry.TryGetProvider(typeof(DerivedFakeHandleComponent), out found));
        Assert.Same(exact, found);
    }

    [Fact]
    public void TryGetProvider_WithoutProvider_ReturnsFalse()
    {
        _registry.Register(typeof(DerivedFakeHandleComponent), new FakeHandleProvider());

        Assert.False(_registry.TryGetProvider(typeof(FakeHandleComponent), out var found));
        Assert.Null(found);
    }

    [Fact]
    public void Register_ASecondProviderForTheSameType_ThrowsWithTheTypeName_AndKeepsTheFirst()
    {
        var first = new FakeHandleProvider();
        _registry.Register(typeof(FakeHandleComponent), first);
        int changes = 0;
        _registry.Changed += () => changes++;

        var exception = Assert.Throws<InvalidOperationException>(
            () => _registry.Register(typeof(FakeHandleComponent), new FakeHandleProvider()));

        Assert.Contains(typeof(FakeHandleComponent).FullName!, exception.Message);
        Assert.Equal(0, changes);
        Assert.True(_registry.TryGetProvider(typeof(FakeHandleComponent), out var found));
        Assert.Same(first, found);
    }

    [Fact]
    public void Register_ATypeThatIsNotAComponent_Throws()
        => Assert.Throws<ArgumentException>(() => _registry.Register(typeof(string), new FakeHandleProvider()));

    [Fact]
    public void Dispose_UnregistersOnce_AndNeverRemovesALaterProvider()
    {
        var registration = _registry.Register(typeof(FakeHandleComponent), new FakeHandleProvider());
        registration.Dispose();
        Assert.False(_registry.TryGetProvider(typeof(FakeHandleComponent), out _));

        var second = new FakeHandleProvider();
        _registry.Register(typeof(FakeHandleComponent), second);
        registration.Dispose();

        Assert.True(_registry.TryGetProvider(typeof(FakeHandleComponent), out var found));
        Assert.Same(second, found);
    }

    [Fact]
    public void Changed_IsRaisedAfterEachRegistrationAndRemoval()
    {
        var seen = new List<bool>();
        _registry.Changed += () => seen.Add(_registry.TryGetProvider(typeof(FakeHandleComponent), out _));

        var registration = _registry.Register(typeof(FakeHandleComponent), new FakeHandleProvider());
        registration.Dispose();
        registration.Dispose();

        Assert.Equal([true, false], seen);
    }
}
