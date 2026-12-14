using System;
using CasaEngine.Editor.Controls;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Inspector;

/// <summary>Shows an asset id as the name of the asset with a Browse button (<see cref="AssetSelector"/>), in an <see cref="MGInspector"/>.</summary>
public sealed class EditorAssetValueEditor : InspectorValueEditor<Guid>
{
    private readonly AssetSelector _selector;

    public EditorAssetValueEditor(MGWindow window)
        : base(window)
    {
        _selector = new AssetSelector(window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _selector.AssetChanged += (_, assetId) => Commit(assetId);
    }

    public override MGElement Element => _selector;

    public AssetSelector Selector => _selector;

    /// <summary>The factory registered under <see cref="EditorInspectorOptions.AssetEditorKey"/>.</summary>
    public static IInspectorValueEditor Create(MGWindow window) => new EditorAssetValueEditor(window);

    protected override void Show(Guid value) => _selector.AssetId = value;

    protected override void ShowMixed() => _selector.AssetId = Guid.Empty;

    public override void SetReadOnly(bool isReadOnly) => _selector.IsEnabled = !isReadOnly;
}
