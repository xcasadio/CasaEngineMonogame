using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.Scripting;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

/// <summary>
/// The class a screen names (ADR-0426) seen from the editor: the preview never creates it, and a screen that closed does not
/// keep the assembly of the game loaded.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class UIScreenClassEditorTests : IDisposable
{
    private const string Xaml = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="320" Height="200" WindowStyle="None">
          <StackPanel Orientation="Vertical"><TextBlock Name="title" Text="Title" /><Button Name="play" Content="Play" CommandName="Play" /></StackPanel>
        </Window>
        """;

    private const string GameScreen = """
        namespace TestScripts;

        public class GameScreen : CasaEngine.Framework.UI.DataDrivenScreen
        {
            public static int LoadedCount;

            protected override void OnLoaded()
            {
                LoadedCount++;
                PlayAnimation("fade");
            }
        }
        """;

    // Passes with that commit, checked on 2026-12-23. Remove the Skip when the MGUI submodule contains it.
    private const string NeedsTheRetentionFixOfMgui =
        "Needs MGUI commit 4ec6616d (fix/collectible-assembly-retention): before it, MGUI keeps the assembly of a closed screen.";

    private readonly string _root = Directory.CreateTempSubdirectory("ui-screen-class-").FullName;

    public UIScreenClassEditorTests() => File.WriteAllText(Path.Combine(_root, "menu.xaml"), Xaml);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("CasaEngine.Tests.ScreenEditor.ScreenThatCannotBeCreated")]
    [InlineData("Game.Missing")]
    public void ThePreview_ShowsTheScreen_WithoutItsClass(string className)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 400, 300);
        desktop.Windows.Add(window);
        var panel = new UIScreenPreviewPanel(window) { VirtualResolutionSource = () => null };

        string path = Path.Combine(_root, "menu.uiscreen");
        File.WriteAllText(path, Envelope(className).ToString());
        panel.LoadAsset(Asset(className), path);

        Assert.Equal("Title", Assert.IsType<MGTextBlock>(Assert.Single(panel.ShownPreviewWindowForTests.TraverseVisualTree<MGTextBlock>(
            includeComponents: false, includeToolTips: false, includeContextMenus: false), block => block.Text == "Title")).Text);
    }

    /// <summary>Without a screen, the control: what a failure of the other case is compared with.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true, Skip = NeedsTheRetentionFixOfMgui)]
    public void AScreenThatClosed_LetsTheAssemblyOfTheGameUnload(bool opensTheScreen)
    {
        var host = new ScriptAssemblyHost();
        Register(host, ScriptAssemblyCompiler.CompileScriptAssembly(_root, "ScreenScripts", 1, GameScreen));

        if (opensTheScreen)
        {
            OpenAndClose();
        }

        Unregister(host);
        Assert.True(host.Unload());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Register(ScriptAssemblyHost host, string path) => ElementFactory.RegisterScriptAssembly(host.Load(path));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Unregister(ScriptAssemblyHost host) => ElementFactory.UnregisterScriptAssembly(host.LoadedAssembly!);

    // A method of its own: no reference to the screen may stay on the frame of the test.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void OpenAndClose()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(1280, 720);
        var asset = Asset("TestScripts.GameScreen");
        var assets = new AssetContentManager { RuntimeContext = new EngineRuntimeContext(new ProjectSettings(), _root, _ => null) };
        assets.Register(asset.Id, asset).Dispose();
        var stack = new ScreenStack(null);
        var screen = DataDrivenScreen.Create(assets, asset.Id.ToString(), new UIScreenActionContext
        {
            ScreenExists = _ => true,
            WorldExists = _ => true,
            AcquireSound = _ => throw new NotSupportedException(),
            IsTopScreen = candidate => ReferenceEquals(stack.Top, candidate),
            OpenScreen = _ => { },
            CloseScreen = _ => { },
            ChangeWorld = _ => { },
            PlaySound = _ => { },
            Quit = () => { },
            StartFade = _ => { },
            IsFadeRunning = () => false,
        }, null);
        Assert.Equal("TestScripts.GameScreen", screen.GetType().FullName);

        var window = screen.BuildWindow(desktop);
        desktop.Windows.Add(window);
        stack.PushBuilt(screen);
        for (int i = 0; i < 3; i++)
        {
            desktop.Animations.Update(TimeSpan.FromMilliseconds(16));
            screen.Update(new GameTime(TimeSpan.Zero, TimeSpan.FromMilliseconds(16)));
        }

        Assert.Equal(1, screen.GetType().GetField("LoadedCount")!.GetValue(null));
        stack.RemoveBuilt(screen);
        screen.Hide();
        desktop.Windows.Remove(window);

        // The desktop outlives the screens in a game.
        _desktop = desktop;
    }

    private object? _desktop;

    private static UIScreenAsset Asset(string className)
    {
        var asset = new UIScreenAsset();
        asset.Load(Envelope(className));
        asset.FileName = "menu.uiscreen";
        return asset;
    }

    private static JObject Envelope(string className) => JObject.Parse($$"""
            { "id": "{{Guid.NewGuid()}}", "name": "menu", "source_xaml_file": "menu.xaml", "screen_class_name": "{{className}}",
              "ui_commands": [ { "name": "Play", "actions": [] } ],
              "ui_animations": [ { "name": "fade", "completed_command": "Play", "animation": { "version": 1, "root": {
                "kind": "Property", "element": "title", "path": "Opacity", "valueType": "Single", "from": "0", "to": "1", "duration": "00:00:01" } } } ] }
            """);
}

/// <summary>The preview would fail if it created the class of the screen.</summary>
public class ScreenThatCannotBeCreated : DataDrivenScreen
{
    public ScreenThatCannotBeCreated() => throw new InvalidOperationException("The editor created the class of a screen.");
}
