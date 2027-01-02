using CasaEngine.Editor.Inspector;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The optional number box follows the other number fields (MGUI ADR-0075): rounded at rest, whole under the focus, and the
/// display never writes.</summary>
public sealed class EditorOptionalNumberValueEditorTests
{
    [Fact]
    public void AnOptionalNumber_IsRoundedAtRest_ShownWholeUnderTheFocus_AndTheDisplayWritesNothing()
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(800, 600);
        var window = new MGWindow(desktop, 0, 0, 500, 400);
        desktop.Windows.Add(window);
        var inspector = new MGInspector(window) { EditorRegistry = EditorInspectorOptions.CreateEditorRegistry() };
        window.SetContent(inspector);

        float? value = 4.999999f;
        int writes = 0;
        var builder = new InspectorBuilder();
        builder.Category("Move").Property("X", new InspectorProperty<float?>(() => value, v => { writes++; value = v; return true; }));
        inspector.Tree = builder.Build();

        int time = 0;
        void Frames()
        {
            for (int frame = 0; frame < 3; frame++)
            {
                HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, time += 16);
            }
        }

        Frames();

        Assert.True(inspector.Tree.TryFind("Move/X", out InspectorNode node));
        Assert.True(inspector.TryGetRow(node, out InspectorRow row));
        MGTextBox box = InspectorAdoptionAssert.TextBoxOf(row.Editor);
        Assert.Equal("5", box.Text);

        desktop.QueueFocusedKeyboardHandler(box, KeyboardFocusSource.Programmatic);
        Frames();
        Assert.Same(box, desktop.FocusedKeyboardHandler);
        Assert.Equal("4.999999", box.Text);
        Assert.False(box.TryUndo());

        desktop.ClearFocusedKeyboardHandler();
        Frames();

        Assert.Equal("5", box.Text);
        Assert.Equal(0, writes);
        Assert.Equal(4.999999f, value);
    }
}
