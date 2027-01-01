#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using MGUI.Shared.Text;
using MGUI.Shared.Text.Engines;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The texts of the viewport toolbar are shown whole. The text engine gives every character the advance of the editor font
/// (JetBrains Mono, 9 pixels), which the default headless engine narrows to 6.
/// </summary>
public sealed class ViewportToolbarTextTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const int Advance = 9;

    [Theory]
    [InlineData(915)] // the viewport panel of a 1600x900 window
    [InlineData(600)] // about the one of a 1280 wide window
    public void TheArgumentsBox_ShowsItsPlaceholderOnOneLine_InsideTheToolbar(int width)
    {
        var (desktop, runtime, panel, window) = NewPanel(width);
        var toolbar = (MGElement)Call(panel, "BuildGizmoToolbar")!;
        window.SetContent(toolbar);
        desktop.Windows.Add(window);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 16);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 32);

        var box = (MGTextBox)panel.PlayArgumentsBox;
        var placeholder = box.PlaceholderTextBlockComponent.Element;

        Assert.Single(placeholder.Lines);
        Assert.True(placeholder.LayoutBounds.Width >= "Arguments".Length * Advance, $"placeholder width {placeholder.LayoutBounds.Width}");
        Assert.True(box.LayoutBounds.Right <= window.LayoutBounds.Right, $"box ends at {box.LayoutBounds.Right} of {window.LayoutBounds.Right}");
    }

    [Fact]
    public void TheArgumentsBox_KeepsItsWidthAndHeight_WithALongText()
    {
        var (desktop, runtime, panel, window) = NewPanel(915);
        var toolbar = (MGElement)Call(panel, "BuildGizmoToolbar")!;
        window.SetContent(toolbar);
        desktop.Windows.Add(window);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 16);
        var box = (MGTextBox)panel.PlayArgumentsBox;
        int emptyHeight = box.LayoutBounds.Height;

        box.Text = "--level village --difficulty hard --seed 1234";
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 32);
        HeadlessUiTestHarness.AdvanceFrame(runtime, desktop, 48);

        Assert.Equal(emptyHeight, box.LayoutBounds.Height);
        Assert.InRange(box.LayoutBounds.Width, 110, 160);
    }

    [Fact]
    public void TheArgumentsToolTip_IsAsWideAsItsText()
    {
        var (_, _, panel, window) = NewPanel(915);
        var button = new MGButton(window);
        const string text = "The launch arguments the game receives; quotes keep spaces";

        Call(panel, "AttachToolbarToolTip", button, text);

        Assert.True(button.ToolTip.WindowWidth >= text.Length * Advance + 12, $"tooltip width {button.ToolTip.WindowWidth}");
    }

    private static (MGDesktop Desktop, HeadlessUiTestHarness.HeadlessRuntime Runtime, WorldViewportPanel Panel, MGWindow Window) NewPanel(int width)
    {
        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(1600, 900);
        runtime.TextEngine = new FixedAdvanceTextEngine();
        var window = new MGWindow(desktop, 0, 0, width, 120) { Padding = new MonoGame.Extended.Thickness(0) };
        var panel = Uninitialized<WorldViewportPanel>();
        panel.ShowGizmoToolbar = true;
        var controller = Uninitialized<EditorViewportGizmoController>();
        Set(typeof(EditorViewportGizmoController), controller, "_gizmo", new CasaEngine.Editor.Runtime.TransformGizmos.TransformGizmo());
        Set(typeof(WorldViewportPanel), panel, "_gizmoController", controller);
        Set(typeof(WorldViewportPanel), panel, "_window", window);
        Set(typeof(WorldViewportPanel), panel, "_playOptions", CasaEngine.EditorServices.PlayMode.EditorPlayOptions.Default);
        return (desktop, runtime, panel, window);
    }

    private static object? Call(object target, string method, params object?[] arguments)
        => typeof(WorldViewportPanel).GetMethod(method, Members)!.Invoke(target, arguments);

    private static void Set(Type type, object target, string field, object value)
        => type.GetField(field, Members)!.SetValue(target, value);

    private static T Uninitialized<T>() where T : class
    {
        var instance = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        GC.SuppressFinalize(instance);
        return instance;
    }

    private sealed class FixedAdvanceTextEngine : ITextMeasurementEngine
    {
        public ResolvedFont ResolveFont(FontSpec spec)
        {
            int size = Math.Max(1, spec.Size);
            return new ResolvedFont(spec, size, 1.0f, 1.0f, size, Advance, Vector2.Zero, false, new object());
        }

        public Vector2 MeasureText(ResolvedFont font, string text) => new((text?.Length ?? 0) * Advance, font.LineHeight);

        public GlyphMetrics MeasureGlyph(ResolvedFont font, char character) => new(0.0f, Advance, 0.0f, font.LineHeight);

        public float GetLineHeight(ResolvedFont font) => font.LineHeight;

        public float GetSpaceWidth(ResolvedFont font) => font.SpaceWidth;

        public void InvalidateCache()
        {
        }
    }
}
