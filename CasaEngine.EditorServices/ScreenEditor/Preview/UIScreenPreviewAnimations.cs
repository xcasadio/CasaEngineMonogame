using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.Animation;

namespace CasaEngine.EditorServices.ScreenEditor.Preview;

/// <summary>
/// The animations a previewed screen declares in its <c>ui_animations</c> field, read on one built preview window and
/// played there without their completed command: no command of the screen ever runs in the editor. Each entry is read
/// and checked by <see cref="UIScreenAnimationReader"/>, as the game reads it when the screen loads; an entry it refuses
/// keeps its message, which names the animation, and cannot be played. The preview tags its elements with its own names
/// (<see cref="UIScreenPreviewBuilder.NodeIdNamePrefix"/>), so the names of the animation documents are resolved through
/// the document and the builder's node map. A new preview window takes a new instance: <see cref="Stop"/> the former one.
/// </summary>
public sealed class UIScreenPreviewAnimations
{
    private readonly MGWindow _window;
    private readonly List<Entry> _entries;
    private UIAnimation _playing;

    /// <summary>One entry of <c>ui_animations</c>, in the declared order.</summary>
    /// <param name="Name">The declared name.</param>
    /// <param name="Animation">The animation read on the preview window, never started by the reader; null when refused.</param>
    /// <param name="Error">Why the reader refused the entry, naming the animation; null when it was read.</param>
    public sealed record Entry(string Name, UIAnimation Animation, string Error)
    {
        /// <summary>True when the entry was read and can be played.</summary>
        public bool CanPlay => Animation != null;
    }

    private UIScreenPreviewAnimations(MGWindow window, List<Entry> entries)
    {
        _window = window;
        _entries = entries;
    }

    /// <summary>The screen's animations, in the declared order.</summary>
    public IReadOnlyList<Entry> Entries => _entries;

    /// <summary>The messages of the refused entries, in the declared order.</summary>
    public IEnumerable<string> Errors => _entries.Where(entry => entry.Error != null).Select(entry => entry.Error);

    /// <summary>True while an animation started by <see cref="Play"/> runs.</summary>
    public bool IsPlaying => _playing is { IsActive: true };

    /// <summary>An instance with no animation, for a screen that declares none or a preview that could not be built.</summary>
    public static UIScreenPreviewAnimations None { get; } = new(null, new List<Entry>());

    /// <summary>
    /// Reads every entry of <paramref name="asset"/>'s <c>ui_animations</c> on <paramref name="window"/>, built from
    /// <paramref name="document"/> with <paramref name="nodeMap"/>. A name of an animation document designates the
    /// element of the first node, in document order, that carries it.
    /// </summary>
    public static UIScreenPreviewAnimations Read(UIScreenAsset asset, UIScreenDocument document, MGWindow window,
        IReadOnlyDictionary<DocumentNodeId, MGElement> nodeMap)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(nodeMap);

        var entries = new List<Entry>(asset.UIAnimations.Count);
        if (asset.UIAnimations.Count == 0)
        {
            return new UIScreenPreviewAnimations(window, entries);
        }

        var elementsByName = new Dictionary<string, MGElement>(StringComparer.Ordinal);
        if (document.Root != null)
        {
            CollectNamedElements(document.Root, nodeMap, elementsByName);
        }

        MGElement Resolve(string name) => name != null && elementsByName.TryGetValue(name, out var element) ? element : null;

        foreach (var data in asset.UIAnimations)
        {
            try
            {
                entries.Add(new Entry(data.Name, UIScreenAnimationReader.Read(data, window, Resolve), null));
            }
            catch (InvalidOperationException exception)
            {
                entries.Add(new Entry(data.Name, null, exception.Message));
            }
        }

        return new UIScreenPreviewAnimations(window, entries);
    }

    /// <summary>
    /// Starts the entry at <paramref name="index"/> from its beginning, on the element its root names, else on the
    /// preview window, as the game plays it; the one playing before is stopped. Its completed command is not run.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> is not an entry.</exception>
    /// <exception cref="InvalidOperationException">The entry was refused by the reader.</exception>
    public void Play(int index)
    {
        if (index < 0 || index >= _entries.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var entry = _entries[index];
        if (!entry.CanPlay)
        {
            throw new InvalidOperationException(entry.Error);
        }

        if (!ReferenceEquals(_playing, entry.Animation))
        {
            Stop();
        }

        _playing = entry.Animation;
        (_playing.Owner ?? _window).Animations.Start(_playing);
    }

    /// <summary>Cancels the animation started by <see cref="Play"/> while it runs. Nothing else is done.</summary>
    public void Stop()
    {
        if (_playing is { IsActive: true })
        {
            _playing.Cancel();
        }

        _playing = null;
    }

    /// <summary>The elements of the named nodes under <paramref name="node"/>: for a name declared twice, that of the first node.</summary>
    internal static void CollectNamedElements(UIScreenNode node, IReadOnlyDictionary<DocumentNodeId, MGElement> nodeMap,
        Dictionary<string, MGElement> elementsByName)
    {
        if (!string.IsNullOrEmpty(node.Name) && nodeMap.TryGetValue(node.Id, out var element))
        {
            elementsByName.TryAdd(node.Name, element);
        }

        foreach (var child in node.Children)
        {
            CollectNamedElements(child, nodeMap, elementsByName);
        }
    }
}
