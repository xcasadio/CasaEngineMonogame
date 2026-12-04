using CasaEngine.EditorServices.ScreenEditor.Preview;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

/// <summary>
/// The bitmap fonts a previewed screen declares are held as the game holds them (ADR-0279): resolved by name, held while
/// shown, given back when another screen is shown, and a font that fails is reported without stopping the others.
/// </summary>
public class UIScreenPreviewFontsTests
{
    private static readonly Guid First = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Second = new("22222222-2222-2222-2222-222222222222");

    private readonly Dictionary<string, Guid> _catalogue = new() { ["first"] = First, ["second"] = Second };
    private readonly Dictionary<Guid, int> _holders = new();
    private readonly List<string> _events = new();

    private UIScreenPreviewFonts NewFonts()
        => new(Resolve, Acquire);

    private Guid Resolve(string name)
        => _catalogue.TryGetValue(name, out var id) ? id : throw new InvalidOperationException($"No bitmap font asset '{name}' is registered in this project.");

    private IDisposable Acquire(Guid id)
    {
        _holders[id] = _holders.GetValueOrDefault(id) + 1;
        _events.Add($"hold {id.ToString()[0]}");
        return new Hold(this, id);
    }

    private sealed class Hold(UIScreenPreviewFontsTests owner, Guid id) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            owner._holders[id]--;
            owner._events.Add($"release {id.ToString()[0]}");
        }
    }

    [Fact]
    public void Hold_HoldsEachDeclaredFont()
    {
        using var fonts = NewFonts();

        var errors = fonts.Hold(new[] { "first", "second" });

        Assert.Empty(errors);
        Assert.Equal(2, fonts.HeldCount);
        Assert.Equal(1, _holders[First]);
        Assert.Equal(1, _holders[Second]);
    }

    [Fact]
    public void Hold_AnotherScreen_HoldsItsFontsBeforeGivingTheOldOnesBack()
    {
        using var fonts = NewFonts();
        fonts.Hold(new[] { "first", "second" });
        _events.Clear();

        fonts.Hold(new[] { "first" });

        Assert.Equal(new[] { "hold 1", "release 1", "release 2" }, _events);
        Assert.Equal(1, _holders[First]);
        Assert.Equal(0, _holders[Second]);
    }

    [Fact]
    public void AFontThatCannotBeResolved_IsReported_AndTheOthersAreHeld()
    {
        using var fonts = NewFonts();

        var errors = fonts.Hold(new[] { "missing", "second" });

        var error = Assert.Single(errors);
        Assert.Contains("'missing'", error);
        Assert.Equal(1, fonts.HeldCount);
        Assert.Equal(1, _holders[Second]);
    }

    [Fact]
    public void AFontThatCannotBeLoaded_IsReported()
    {
        using var fonts = new UIScreenPreviewFonts(_ => First, _ => throw new InvalidOperationException("cannot load"));

        var error = Assert.Single(fonts.Hold(new[] { "first" }));

        Assert.Contains("cannot load", error);
        Assert.Equal(0, fonts.HeldCount);
    }

    [Fact]
    public void Release_GivesEverythingBack_AndForgetsTheErrors()
    {
        var fonts = NewFonts();
        fonts.Hold(new[] { "first", "missing" });

        fonts.Dispose();

        Assert.Equal(0, _holders[First]);
        Assert.Equal(0, fonts.HeldCount);
        Assert.Empty(fonts.Errors);
    }

    [Fact]
    public void NoFonts_HoldsNothing()
    {
        using var fonts = NewFonts();

        Assert.Empty(fonts.Hold(Array.Empty<string>()));
        Assert.Empty(fonts.Hold(null!));
        Assert.Equal(0, fonts.HeldCount);
    }
}
