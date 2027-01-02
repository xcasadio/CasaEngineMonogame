using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Models;
using MGUI.Core.UI.Containers;
using CasaEngine.Editor.Controls;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using MouseButton = MGUI.Shared.Input.Mouse.MouseButton;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>Dragging one item of a selection carries the whole selection, as in the file explorer of Windows.</summary>
public partial class GridViewVirtualizationTests
{
    [Fact]
    public void DraggingASelectedItem_CarriesTheWholeSelection()
    {
        var drag = new SelectionDrag();
        drag.SelectTheFirstTwo();

        drag.Press(drag.First);
        drag.MoveAway(drag.First);

        Assert.Equal(new[] { drag.Path(0), drag.Path(1) }, drag.DraggedPaths);
        drag.Release();
        Assert.Equal(2, drag.Selection.Count);
    }

    [Fact]
    public void AClickOnASelectedItem_ReducesTheSelectionToIt_OnRelease()
    {
        var drag = new SelectionDrag();
        drag.SelectTheFirstTwo();

        drag.Press(drag.First);
        Assert.Equal(2, drag.Selection.Count);

        drag.Release();
        Assert.Equal(drag.Path(0), Assert.Single(drag.Selection));
    }

    [Fact]
    public void DraggingAnItemOutsideTheSelection_CarriesItAlone()
    {
        var drag = new SelectionDrag();
        drag.SelectTheFirstTwo();

        drag.Press(drag.Third);
        drag.MoveAway(drag.Third);

        Assert.Equal(new[] { drag.Path(2) }, drag.DraggedPaths);
        Assert.Equal(drag.Path(2), Assert.Single(drag.Selection));
    }

    [Fact]
    public void Escape_CancelsTheDrag_AndKeepsTheSelection()
    {
        var drag = new SelectionDrag();
        drag.SelectTheFirstTwo();
        drag.Press(drag.First);
        drag.MoveAway(drag.First);

        drag.PressEscape();

        Assert.Empty(drag.DraggedPaths);
        drag.Release();
        Assert.Equal(2, drag.Selection.Count);
    }

    // The grid of a panel wired as the editor wires it, driven by the pointer.
    private sealed class SelectionDrag
    {
        private readonly GridViewHarness _harness = CreateHarness(width: 640, height: 400);
        private Point _pointer = new(1, 1);
        private bool _held;
        private int _time;

        public SelectionDrag()
        {
            for (int index = 0; index < 6; index++)
            {
                _harness.Items.Add(new ContentItem($@"D:\TestAssets\Models\Item{index}.staticModel", false));
            }

            var grid = _harness.GridView;
            grid.SetItems(_harness.Items);
            var panel = (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));
            Set(panel, "_window", _harness.Window);
            Set(panel, "_gridView", grid);
            Set(panel, "_activeContentView", grid);
            Set(panel, "_contentViewHost", new MGContentPresenter(_harness.Window));
            typeof(ContentBrowserPanel).GetMethod("ConfigureContentViewInteractions", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(panel, new object[] { grid.RootElement });
            Frame();
            Frame();
        }

        public Point First => Center(0);

        public Point Third => Center(2);

        public IReadOnlyList<string> Selection => _harness.GridView.SelectedItems.Select(item => item.FullPath).ToList();

        public IReadOnlyList<string> DraggedPaths
            => _harness.Desktop.DragDropManager.ActiveDrag?.GetData<List<ContentItem>>().Select(item => item.FullPath).ToList()
               ?? new List<string>();

        public string Path(int index) => _harness.Items[index].FullPath;

        public void SelectTheFirstTwo()
        {
            Press(Center(0));
            Release();
            Press(Center(1), Keys.LeftControl);
            Release(Keys.LeftControl);
            Frame();
            Assert.Equal(2, Selection.Count);
        }

        public void Press(Point position, params Keys[] keys)
        {
            // Time between two presses, so that none is read as a double-click.
            _time += 1000;
            _pointer = position;
            Frame(keys);
            _held = true;
            Frame(keys);
        }

        public void MoveAway(Point from)
        {
            _pointer = from + new Point(20, 30);
            Frame();
            Frame();
        }

        public void PressEscape()
        {
            Frame(Keys.Escape);
            Frame();
        }

        public void Release(params Keys[] keys)
        {
            _held = false;
            Frame(keys);
            Frame(keys);
        }

        private Point Center(int index)
        {
            var itemsPanel = GetRequiredPrivateField<VirtualizingWrapPanel>(_harness.GridView, "_itemsPanel");
            Assert.True(itemsPanel.TryGetRealizedElement(index, out MGElement? card));
            return card!.ActualLayoutBounds.Center;
        }

        private void Frame(params Keys[] keys)
        {
            _time += 16;
            AdvanceFrame(_harness.Runtime, _harness.Desktop, _time, _pointer, _held ? MouseButton.Left : null, keys);
        }

        private static void Set(object target, string field, object value)
            => typeof(ContentBrowserPanel).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
    }
}
