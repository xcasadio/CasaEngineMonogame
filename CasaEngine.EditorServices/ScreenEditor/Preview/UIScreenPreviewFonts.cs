using CasaEngine.Framework.Application;
using CasaEngine.Framework.UI;

namespace CasaEngine.EditorServices.ScreenEditor.Preview;

/// <summary>
/// The bitmap fonts a previewed screen declares in its <c>fonts</c> field, held while it is shown, as the game holds them for
/// a data-driven screen (ADR-0079, ADR-0176). Each name or id is resolved as the game resolves it
/// (<see cref="GameManager.FindFontAsset"/>: catalogued, of type <c>fnt</c>) and held on a font registry, whose families then
/// reach every text engine attached to it. A font that cannot be found or loaded does not stop the others: it is reported.
/// </summary>
public sealed class UIScreenPreviewFonts : IDisposable
{
    private readonly Func<string, Guid> _resolve;
    private readonly Func<Guid, IDisposable> _acquire;
    private readonly List<IDisposable> _holds = new();
    private readonly List<string> _errors = new();

    /// <summary>Holds fonts on <paramref name="registry"/>, resolving their names in the project catalogue.</summary>
    public UIScreenPreviewFonts(UIFontRegistry registry)
        : this(name => GameManager.FindFontAsset(name).Id, (registry ?? throw new ArgumentNullException(nameof(registry))).Acquire)
    {
    }

    /// <summary>For tests: how a name becomes a font id, and how an id is held. Both may throw to report a failure.</summary>
    internal UIScreenPreviewFonts(Func<string, Guid> resolve, Func<Guid, IDisposable> acquire)
    {
        _resolve = resolve ?? throw new ArgumentNullException(nameof(resolve));
        _acquire = acquire ?? throw new ArgumentNullException(nameof(acquire));
    }

    /// <summary>What the last <see cref="Hold"/> could not hold, one message per font, in the declared order.</summary>
    public IReadOnlyList<string> Errors => _errors;

    /// <summary>How many fonts are held now.</summary>
    public int HeldCount => _holds.Count;

    /// <summary>
    /// Holds <paramref name="fontNames"/> and then gives back what was held before, so that a font held again in between is
    /// never unregistered. Returns <see cref="Errors"/>.
    /// </summary>
    public IReadOnlyList<string> Hold(IEnumerable<string> fontNames)
    {
        var previous = _holds.ToArray();
        _holds.Clear();
        _errors.Clear();

        if (fontNames != null)
        {
            foreach (var name in fontNames)
            {
                try
                {
                    _holds.Add(_acquire(_resolve(name)));
                }
                catch (Exception exception)
                {
                    _errors.Add($"Font '{name}': {exception.Message}");
                }
            }
        }

        foreach (var hold in previous)
        {
            hold.Dispose();
        }

        return _errors;
    }

    /// <summary>Gives back every font held.</summary>
    public void Release()
    {
        foreach (var hold in _holds)
        {
            hold.Dispose();
        }

        _holds.Clear();
        _errors.Clear();
    }

    /// <inheritdoc/>
    public void Dispose() => Release();
}
