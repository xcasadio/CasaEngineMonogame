using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.Backend.MonoGame;
using CasaEngine.Tests.UI.Backend;
using FontStashSharp;
using MGUI.Core.UI;
using MGUI.FontStashSharp;
using MGUI.Shared.Input;
using MGUI.Shared.Rendering;
using MGUI.Shared.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Dialogue;

/// <summary>The picture of a box whose answers are made from <c>btnChoice</c> (ADR-0613): the marked one has its focused background.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class DialogueScreenChoiceTemplateGpuTests
{
    private const int Width = 640;
    private const int Height = 360;
    private static readonly Color Plain = new(10, 20, 30, 255);
    private static readonly Color Marked = new(200, 100, 50, 255);

    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Height="150" Padding="14" IsTitleBarVisible="False">
          <StackPanel Name="pnlContent" Orientation="Vertical" Spacing="8">
            <TextBlock Name="lblLine" Text="" WrapText="True" />
            <StackPanel Name="pnlChoices" Orientation="Vertical" Spacing="4">
              <Button Name="btnChoice" HorizontalAlignment="Stretch" Padding="30,8" Background="rgba(10,20,30,255)" FocusedBackground="rgba(200,100,50,255)">
                <TextBlock Text="Sample answer" />
              </Button>
            </StackPanel>
          </StackPanel>
        </Window>
        """;

    [GpuFact]
    public void TheMarkedAnswer_IsDrawnWithTheFocusedBackgroundOfTheTemplate() => GpuDeviceHost.Instance.Invoke(() =>
    {
        string root = Directory.CreateTempSubdirectory("dialogue-choices-gpu-").FullName;
        var host = new StillHost(GpuDeviceHost.Instance.Game);
        CasaDesktopRuntime runtime = CasaMonoGameBackendBootstrap.Create(host).Runtime;
        var desktop = new MGDesktop(runtime);
        byte[] font = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "ttf", "LiberationSans-Regular.ttf"));
        using var fonts = new FontSystem();
        fonts.AddFont(font);
        var text = new FontStashSharpTextEngine();
        text.AddFontSystem(runtime.DefaultFontFamily, CustomFontStyles.Normal, fonts, font);
        text.MatchSpriteFontSizing(runtime.FontManager);
        desktop.TextEngine = text;
        var stack = new ScreenStack(null, desktop);
        var service = new DialogueService();
        using var screen = new DialogueScreen(service, static () => { }, null, DialogueMarkupAssets.Create(root, Guid.NewGuid(), Markup)) { ShowCloseButton = false };
        GraphicsDevice device = host.GraphicsDevice;
        using var target = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        try
        {
            screen.BuildWindow(desktop);
            desktop.Windows.Add(screen.WindowForTests);
            stack.PushBuilt(screen);
            screen.Show();
            service.ShowLine(new DialogueLine("A question?"));
            service.ShowChoices(["Yes", "No"], 1);
            for (int frame = 1; frame <= 60; frame++)
            {
                host.Frame(TimeSpan.FromMilliseconds(16 * frame), () =>
                    UIRoot.RunFrame(desktop, null, stack, new GameTime(TimeSpan.FromMilliseconds(16 * frame), TimeSpan.FromMilliseconds(16))));
            }

            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target | ClearOptions.Stencil | ClearOptions.DepthBuffer, Color.CornflowerBlue, 1f, 0);
            desktop.Draw();
            device.SetRenderTarget(null);
            var pixels = new Color[Width * Height];
            target.GetData(pixels);

            Assert.True(screen.UsesReplacementMarkupForTests);
            Assert.Equal(Plain, LeftOf(screen.ChoiceButtonsForTests[0]));
            Assert.Equal(Marked, LeftOf(screen.ChoiceButtonsForTests[1]));

            // In the left padding, where no text is.
            Color LeftOf(MGButton button)
            {
                Rectangle bounds = button.LayoutBounds;
                Point point = button.ConvertCoordinateSpace(CoordinateSpace.Layout, CoordinateSpace.Screen, new Point(bounds.Left + 12, bounds.Center.Y));
                return pixels[point.Y * Width + point.X];
            }
        }
        finally
        {
            device.SetRenderTarget(null);
            Directory.Delete(root, recursive: true);
        }
    });

    private sealed class StillHost(HeadlessGame game) : IRenderHost, IRawInputSource
    {
        public GraphicsDevice GraphicsDevice => game.GraphicsDevice;

        public event EventHandler<TimeSpan> PreviewUpdate;

        public event EventHandler<EventArgs> EndUpdate;

        public Rectangle GetBounds() => new(0, 0, Width, Height);

        public object GetService(Type serviceType) => game.Services.GetService(serviceType);

        public MouseState GetMouseState() => new(-100, -100, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);

        public KeyboardState GetKeyboardState() => default;

        public void Frame(TimeSpan total, Action update)
        {
            PreviewUpdate?.Invoke(this, total);
            update();
            EndUpdate?.Invoke(this, EventArgs.Empty);
        }
    }
}
