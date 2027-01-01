#nullable enable

using System;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

/// <summary>A docked view that shows a part of the active document, or a line saying that there is none.</summary>
internal sealed class EditorDocumentViewHost
{
    private readonly MGWindow _window;
    private readonly string _emptyText;

    private MGStackPanel? _root;
    private Func<MGElement>? _createDocumentContent;

    public EditorDocumentViewHost(MGWindow window, string emptyText)
    {
        _window = window;
        _emptyText = emptyText;
    }

    public void Show(Func<MGElement>? createDocumentContent)
    {
        _createDocumentContent = createDocumentContent;
        RefreshContent();
    }

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _root = new MGStackPanel(_window, Orientation.Vertical)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };

        RefreshContent();
        return _root;
    }

    private void RefreshContent()
    {
        if (_root == null)
        {
            return;
        }

        _root.TryRemoveAll();
        if (_createDocumentContent == null)
        {
            _root.TryAddChild(new MGTextBlock(_window, _emptyText)
            {
                Margin = new Thickness(8, 6, 8, 4),
                Opacity = 0.75f,
                WrapText = true,
            });
            return;
        }

        _root.TryAddChild(_createDocumentContent());
    }
}
