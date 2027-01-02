using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Framework.Assets;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Displays the name of a selected asset and a Browse button that opens a
/// picker window listing all assets from <see cref="AssetCatalog"/>. A selector stretched on the width of its parent
/// keeps the button whole: a name that does not fit ends with an ellipsis and is shown in full in its tooltip.
/// </summary>
public class AssetSelector : MGStackPanel
{
    private const char Ellipsis = '\u2026';
    private const int NameMinWidth = 80;
    private const int ButtonWidth = 28;
    private const string NoneName = "None";
    private const float ReadOnlyNameOpacity = 0.5f;

    private readonly MGWindow _parentWindow;
    private readonly MGTextBlock _assetNameBlock;
    private readonly MGButton _browseButton;

    private Guid _assetId = Guid.Empty;

    // The name as plain text, the markup around it and the whole text with that markup.
    private string _name = NoneName;
    private string _prefix = "[i]";
    private string _suffix = "[/i]";
    private string _fullText = "[i]None[/i]";
    private bool _escapeName;

    // The room the name was last fitted to: fitting again to the same room does nothing, and allocates nothing.
    private int? _fittedWidth;

    private bool _isNameOutdated;
    private MGToolTip _fullNameToolTip;
    private MGTextBlock _fullNameToolTipText;

    // -------------------------------------------------------------------------
    // Properties
    // -------------------------------------------------------------------------

    /// <summary>The currently selected asset ID. Set to <see cref="Guid.Empty"/> for no selection.</summary>
    public Guid AssetId
    {
        get => _assetId;
        set
        {
            if (_assetId == value)
            {
                return;
            }

            _assetId = value;
            UpdateDisplayName();
        }
    }

    /// <summary>A read-only selector cannot browse. It stays enabled, so a cut name can still be read in its tooltip.</summary>
    public bool IsReadOnly
    {
        get => !_browseButton.IsEnabled;
        set
        {
            _browseButton.IsEnabled = !value;
            _assetNameBlock.Opacity = value ? ReadOnlyNameOpacity : 1f;
        }
    }

    /// <summary>Optional filter applied to the asset list in the picker window.</summary>
    public Func<AssetInfo, bool> Filter { get; set; }

    // -------------------------------------------------------------------------
    // Events
    // -------------------------------------------------------------------------

    public event EventHandler<Guid> AssetChanged;

    // -------------------------------------------------------------------------
    // Constructor
    // -------------------------------------------------------------------------

    public AssetSelector(MGWindow window)
        : base(window, Orientation.Horizontal)
    {
        _parentWindow = window;
        Spacing = 4;

        _assetNameBlock = new MGTextBlock(window, _fullText)
        {
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = NameMinWidth,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        _browseButton = new MGButton(window, _ => OpenPickerWindow());
        if (EditorIcons.FolderOpen != null)
        {
            var img = new MGImage(window, EditorIcons.AsImage(EditorIcons.FolderOpen)!, Stretch: Stretch.Uniform)
            {
                PreferredWidth  = 20,
                PreferredHeight = 20,
            };
            _browseButton.SetContent(img);
        }
        else
        {
            _browseButton.SetContent(new MGTextBlock(window, "Browse")
            {
                VerticalAlignment   = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            });
        }
        _browseButton.PreferredWidth = ButtonWidth;

        TryAddChild(_assetNameBlock);
        TryAddChild(_browseButton);

        OnLayoutBoundsChanged += (_, e) =>
        {
            // Raised inside the layout pass: the name is cut at the next update.
            if (e.NewValue.Width != e.PreviousValue.Width)
            {
                _isNameOutdated = true;
            }
        };
    }

    public override void UpdateSelf(ElementUpdateArgs UA)
    {
        base.UpdateSelf(UA);
        if (_isNameOutdated)
        {
            _isNameOutdated = false;
            FitName();
        }
    }

    protected internal override void OnThemeChanged(MGTheme previousTheme, MGTheme currentTheme)
    {
        base.OnThemeChanged(previousTheme, currentTheme);
        // The name block gets the font of the theme after this call.
        _fittedWidth = null;
        _isNameOutdated = true;
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private void UpdateDisplayName()
    {
        _escapeName = false;
        _prefix = _suffix = string.Empty;
        if (_assetId == Guid.Empty)
        {
            _name = NoneName;
            _prefix = "[i]";
            _suffix = "[/i]";
        }
        else if (AssetCatalog.Get(_assetId) is { } info)
        {
            _name = info.Name ?? string.Empty;
            _escapeName = true;
        }
        else
        {
            // A Guid takes no width specifier: the short id is the first group of its "D" form.
            _name = $"Unknown ({_assetId.ToString("D")[..8]}\u2026)";
            _prefix = "[c=Orange]";
            _suffix = "[/c]";
        }

        _fullText = Markup(_name);
        _fittedWidth = null;
        FitName();
    }

    private string Markup(string name) => string.Concat(_prefix, _escapeName ? FTTokenizer.EscapeMarkdown(name) : name, _suffix);

    /// <summary>Cuts the name to the room the button leaves, and shows the whole name in the tooltip then.</summary>
    internal void FitName()
    {
        // A selector as wide as its content cannot learn the room of its parent from its own width.
        var width = HorizontalAlignment == HorizontalAlignment.Stretch ? LayoutBounds.Width : 0;
        var available = width <= 0 ? -1
            : Math.Max(0, width - HorizontalPadding - BorderThickness.Width - Spacing
                - Math.Max(ButtonWidth, _browseButton.LayoutBounds.Width) - _browseButton.Margin.Width
                - _assetNameBlock.HorizontalPadding);
        if (_fittedWidth == available)
        {
            return;
        }

        _fittedWidth = available;
        _assetNameBlock.MinWidth = available < 0 ? NameMinWidth : Math.Min(NameMinWidth, available);

        var isItalic = _prefix == "[i]";
        if (available < 0 || _assetNameBlock.MeasureText(_name, false, isItalic).X <= available)
        {
            _assetNameBlock.Text = _fullText;
            _assetNameBlock.ToolTip = null;
            return;
        }

        // The longest start of the name that leaves room for the ellipsis.
        var low = 0;
        var high = _name.Length - 1;
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (_assetNameBlock.MeasureText(CutName(_name, middle), false, isItalic).X <= available)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        // Not even the ellipsis fits: the button keeps the room.
        var cut = CutName(_name, low);
        _assetNameBlock.Text = _assetNameBlock.MeasureText(cut, false, isItalic).X <= available ? Markup(cut) : string.Empty;
        ShowFullNameToolTip();
    }

    private static string CutName(string name, int length)
    {
        if (length > 0 && char.IsHighSurrogate(name[length - 1]))
        {
            length--;
        }

        return string.Concat(name.AsSpan(0, length).TrimEnd(), stackalloc char[] { Ellipsis });
    }

    private void ShowFullNameToolTip()
    {
        if (_fullNameToolTip == null)
        {
            _fullNameToolTip = new MGToolTip(_parentWindow, _assetNameBlock, 0, 0) { ShowDelayOverride = TimeSpan.FromMilliseconds(400) };
            _fullNameToolTipText = new MGTextBlock(_parentWindow, _name, null, null, false) { Margin = new Thickness(6, 4, 6, 4) };
            _fullNameToolTip.SetContent(_fullNameToolTipText);
        }

        if (_fullNameToolTipText.Text != _name)
        {
            _fullNameToolTipText.Text = _name;
        }

        if (_assetNameBlock.ToolTip != _fullNameToolTip)
        {
            _fullNameToolTip.ApplySizeToContent(SizeToContent.WidthAndHeight, 40, 24, 520, 360, false);
            _assetNameBlock.ToolTip = _fullNameToolTip;
        }
    }

    /// <summary>The assets the picker window lists: the whole catalogue, narrowed by <see cref="Filter"/>, sorted by name.</summary>
    internal List<AssetInfo> GetPickableAssets()
    {
        IEnumerable<AssetInfo> assets = AssetCatalog.AssetInfos;
        if (Filter != null)
        {
            assets = assets.Where(Filter);
        }

        return assets.OrderBy(a => a.Name).ToList();
    }

    /// <summary>Selects <paramref name="assetInfo"/> the way the picker window's Select button does, raising <see cref="AssetChanged"/>.</summary>
    internal void SelectAsset(AssetInfo assetInfo)
    {
        ArgumentNullException.ThrowIfNull(assetInfo);
        AssetId = assetInfo.Id;
        AssetChanged?.Invoke(this, _assetId);
    }

    internal void OpenPickerWindow()
    {
        if (_parentWindow?.Desktop == null)
        {
            return;
        }

        var assetList = GetPickableAssets();
        var current = _assetId != Guid.Empty ? assetList.FirstOrDefault(a => a.Id == _assetId) : null;

        _ = new EditorListDialog<AssetInfo>(_parentWindow, 420, 500, "Select Asset", null, "Select",
            assetList, item => item.Name, current, selected =>
            {
                SelectAsset(selected);
                return true;
            });
    }
}
