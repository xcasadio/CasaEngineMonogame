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
    private sealed class Rig
    {
        private readonly MGDesktop _desktop;
        private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
        private readonly MGInspector _inspector;
        private int _time;

        public float? Value;
        public int Writes;

        public Rig(float? value, bool mixed = false)
        {
            Value = value;
            (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(800, 600);
            var window = new MGWindow(_desktop, 0, 0, 500, 400);
            _desktop.Windows.Add(window);
            _inspector = new MGInspector(window) { EditorRegistry = EditorInspectorOptions.CreateEditorRegistry() };
            window.SetContent(_inspector);

            var builder = new InspectorBuilder();
            var property = new InspectorProperty<float?>(() => Value, v => { Writes++; Value = v; return true; });
            builder.Category("Move").Property("X", mixed ? property.WithMixedValues(() => true) : property);
            _inspector.Tree = builder.Build();
            Frames();
        }

        public MGTextBox Box
        {
            get
            {
                Assert.True(_inspector.Tree.TryFind("Move/X", out InspectorNode node));
                Assert.True(_inspector.TryGetRow(node, out InspectorRow row));
                return InspectorAdoptionAssert.TextBoxOf(row.Editor);
            }
        }

        public void Focus()
        {
            _desktop.QueueFocusedKeyboardHandler(Box, KeyboardFocusSource.Programmatic);
            Frames();
            Assert.Same(Box, _desktop.FocusedKeyboardHandler);
        }

        public void Leave()
        {
            _desktop.ClearFocusedKeyboardHandler();
            Frames();
        }

        private void Frames()
        {
            for (int frame = 0; frame < 3; frame++)
            {
                HeadlessUiTestHarness.AdvanceFrame(_runtime, _desktop, _time += 16);
            }
        }
    }

    [Fact]
    public void ATypedOptionalNumber_IsWritten_AndRoundedWhenTheBoxIsLeft()
    {
        var rig = new Rig(null);
        rig.Focus();
        Assert.Equal(string.Empty, rig.Box.Text);

        rig.Box.SetText("2.3456789");
        rig.Leave();

        Assert.Equal(1, rig.Writes);
        Assert.Equal(2.3456789f, rig.Value);
        Assert.Equal("2.34568", rig.Box.Text);
    }

    [Fact]
    public void AnEmptiedOptionalNumber_IsCleared_AndStaysEmptyUnderTheFocus()
    {
        var rig = new Rig(4.999999f);
        rig.Focus();

        rig.Box.SetText(string.Empty);
        rig.Leave();
        rig.Focus();
        rig.Leave();

        Assert.Null(rig.Value);
        Assert.Equal(1, rig.Writes);
        Assert.Equal(string.Empty, rig.Box.Text);
    }

    [Fact]
    public void AMixedOptionalNumber_StaysMixedUnderTheFocus_AndWritesNothing()
    {
        var rig = new Rig(4.999999f, mixed: true);
        string mixed = InspectorValueEditor<float?>.MixedValueText;

        rig.Focus();
        Assert.Equal(mixed, rig.Box.Text);
        rig.Leave();

        Assert.Equal(mixed, rig.Box.Text);
        Assert.Equal(0, rig.Writes);
    }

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
