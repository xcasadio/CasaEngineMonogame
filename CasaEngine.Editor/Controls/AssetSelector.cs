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
/// picker window listing all assets from <see cref="AssetCatalog"/>.
/// </summary>
public class AssetSelector : MGStackPanel
{
    private readonly MGWindow _parentWindow;
    private readonly MGTextBlock _assetNameBlock;
    private readonly MGButton _browseButton;

    private Guid _assetId = Guid.Empty;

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

        _assetNameBlock = new MGTextBlock(window, "[i]None[/i]")
        {
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 80,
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
        _browseButton.PreferredWidth = 28;

        TryAddChild(_assetNameBlock);
        TryAddChild(_browseButton);
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private void UpdateDisplayName()
    {
        if (_assetId == Guid.Empty)
        {
            _assetNameBlock.Text = "[i]None[/i]";
        }
        else
        {
            var info = AssetCatalog.Get(_assetId);
            // A Guid takes no width specifier: the short id is the first group of its "D" form.
            _assetNameBlock.Text = info != null ? FTTokenizer.EscapeMarkdown(info.Name) : $"[c=Orange]Unknown ({_assetId.ToString("D")[..8]}…)[/c]";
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

    private void OpenPickerWindow()
    {
        if (_parentWindow?.Desktop == null)
        {
            return;
        }

        var assetList = GetPickableAssets();

        int winWidth  = 420;
        int winHeight = 500;
        var pickerWindow = EditorModalDialogHelper.CreateCenteredModalWindow(_parentWindow, winWidth, winHeight, "Select Asset");

        var content = new MGStackPanel(pickerWindow, Orientation.Vertical) { Spacing = 6, Padding = new Thickness(8) };

        var listBox = new MGListBox<AssetInfo>(pickerWindow);
        listBox.SetItemsSource(assetList);
        listBox.ItemTemplate = item => new MGTextBlock(pickerWindow, FTTokenizer.EscapeMarkdown(item.Name))
        {
            VerticalAlignment = VerticalAlignment.Center
        };
        listBox.PreferredHeight = 400;

        var buttonRow = new MGStackPanel(pickerWindow, Orientation.Horizontal) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };

        var selectButton = new MGButton(pickerWindow, _ =>
        {
            var selected = listBox.SelectedValue;
            if (selected != null)
            {
                SelectAsset(selected);
            }
            pickerWindow.TryCloseWindow();
        });
        selectButton.SetContent(new MGTextBlock(pickerWindow, "Select"));
        selectButton.PreferredWidth = 80;

        var cancelButton = new MGButton(pickerWindow, _ => pickerWindow.TryCloseWindow());
        cancelButton.SetContent(new MGTextBlock(pickerWindow, "Cancel"));
        cancelButton.PreferredWidth = 80;

        buttonRow.TryAddChild(selectButton);
        buttonRow.TryAddChild(cancelButton);

        content.TryAddChild(listBox);
        content.TryAddChild(buttonRow);
        pickerWindow.SetContent(content);

        // Mark currently selected item
        if (_assetId != Guid.Empty)
        {
            var current = assetList.FirstOrDefault(a => a.Id == _assetId);
            if (current != null)
            {
                listBox.SelectedValue = current;
            }
        }
    }
}
