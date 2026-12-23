using CasaEngine.Editor.Inspector;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The HDR colour row of the inspector (ADR-0363, key <c>hdr_color</c>): the existing HDR picker with an intensity,
/// <c>Vector3ColorEditor</c>, shows and gives back components above 1, bounded to 100 per channel by the picker only.
/// The picker is driven through its own API (open, edited value, commit), as its controls and its OK button do.
/// </summary>
public sealed class EditorHdrColorValueEditorTests
{
    private static (EditorHdrColorValueEditor Editor, MGWindow Window) Create()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 640, 480);
        desktop.Windows.Add(window);
        var editor = Assert.IsType<EditorHdrColorValueEditor>(EditorInspectorOptions.CreateEditorRegistry()
            .Resolve(new InspectorProperty<Vector3>(() => Vector3.One).WithEditorKey(EditorInspectorOptions.HdrColorEditorKey))(window));
        return (editor, window);
    }

    [Fact]
    public void A_Value_Above_One_Is_Shown_And_A_Picked_Value_Above_One_Is_Written()
    {
        var (editor, _) = Create();
        Vector3 value = new(2f, 1f, 0.5f);
        var written = new List<Vector3>();
        editor.Bind(new InspectorProperty<Vector3>(() => value, v =>
        {
            written.Add(v);
            value = v;
            return true;
        }));
        editor.Refresh(force: true);

        Assert.Equal(new Vector3(2f, 1f, 0.5f), editor.Field.Value);
        Assert.Empty(written);

        var popup = editor.Field.Popup;
        popup.Open(Point.Zero, ColorValue.FromVector3(editor.Field.Value));
        Assert.True(editor.IsEditing);
        popup.Picker.Model.PreviewValue(new ColorValue(3f, 1.5f, 0.25f));
        Assert.True(popup.CommitAndClose());

        Assert.False(editor.IsEditing);
        Assert.Equal([new Vector3(3f, 1.5f, 0.25f)], written);
        Assert.Equal(new Vector3(3f, 1.5f, 0.25f), editor.Field.Value);
    }

    [Fact]
    public void The_Picker_Bounds_A_Channel_To_The_Edit_Bound()
    {
        var (editor, _) = Create();
        Vector3 value = Vector3.One;
        editor.Bind(new InspectorProperty<Vector3>(() => value, v =>
        {
            value = v;
            return true;
        }));
        editor.Refresh(force: true);

        var popup = editor.Field.Popup;
        popup.Open(Point.Zero, ColorValue.FromVector3(editor.Field.Value));
        popup.Picker.Model.PreviewValue(new ColorValue(150f, 0f, 0f));
        Assert.True(popup.CommitAndClose());

        Assert.Equal(new Vector3(EditorHdrColorValueEditor.MaxChannelValue, 0f, 0f), value);
    }

    [Fact]
    public void A_Refresh_Shows_The_New_Value_Without_Writing_It()
    {
        var (editor, _) = Create();
        Vector3 value = new(5f, 0f, 1f);
        int writes = 0;
        editor.Bind(new InspectorProperty<Vector3>(() => value, _ =>
        {
            writes++;
            return true;
        }));
        editor.Refresh(force: true);
        value = new Vector3(0.5f, 8f, 2f);
        editor.Refresh(force: false);

        Assert.Equal(new Vector3(0.5f, 8f, 2f), editor.Field.Value);
        Assert.Equal(0, writes);
    }
}
