#nullable enable

using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Scripting;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The Add Component window: a filtered list, built at every opening.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AddComponentDialogTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "add-component-dialog-tests");

    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly EntityDetailsPanel _panel;
    private readonly Entity _entity = new() { Name = "e", RootComponent = new LightComponent() };
    private int _clock;

    public AddComponentDialogTests()
    {
        EditorHistoryService.Current.Remove(Context);
        _panel = new EntityDetailsPanel(_harness.Window, includeComponentTree: false) { HistoryContext = Context };
        _harness.Window.SetContent(_panel.CreateContent());
        _panel.SetSelectedEntity(_entity);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    [Fact]
    public void TypingAndEnter_AddsTheComponent_AsOneHistoryEntry()
    {
        var opened = Open();

        Type(opened, "addcomponentlist visible");
        Press(Keys.Enter);

        Assert.Empty(_harness.Window.ModalWindows);
        // Not a scene component: it goes in the component list of the entity.
        Assert.IsType<AddComponentListVisibleComponent>(Assert.Single(_entity.Components));
        var history = EditorHistoryService.Current.GetOrCreate(Context);
        history.Undo();
        Assert.Empty(_entity.Components);
        Assert.False(history.CanUndo);
    }

    [Fact]
    public void TheList_IsBuiltAgainAfterAScriptReload()
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-add-component-dialog-" + Guid.NewGuid().ToString("N"));
        var host = new ScriptAssemblyHost();
        try
        {
            string assemblyPath = ScriptAssemblyCompiler.CompileScriptAssembly(directory, "AddComponentDialogScripts", version: 1,
                ElementFactoryReloadTests.AnnotatedComponentSource);
            Assert.DoesNotContain("TestScriptAnnotatedComponent", NamesAtOpening());

            Register(host, assemblyPath);

            Assert.Contains("TestScriptAnnotatedComponent", NamesAtOpening());
        }
        finally
        {
            if (host.LoadedAssembly != null)
            {
                ElementFactory.UnregisterScriptAssembly(host.LoadedAssembly);
            }

            host.Unload();
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Register(ScriptAssemblyHost host, string assemblyPath)
        => ElementFactory.RegisterScriptAssembly(host.Load(assemblyPath));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private List<string> NamesAtOpening()
    {
        var names = Open().TraverseVisualTree<MGListBox<string>>().Single().ItemsSource.ToList();
        Press(Keys.Escape);
        return names;
    }

    private MGWindow Open()
    {
        _panel.ShowAddComponentDialog();
        Frames(3);
        return Assert.IsType<MGWindow>(_harness.Window.ModalWindow);
    }

    private void Type(MGWindow opened, string text)
    {
        opened.TraverseVisualTree<MGTextBox>().Single().SetText(text);
        Frames(3);
    }

    private void Frames(int count)
    {
        for (int frame = 0; frame < count; frame++)
        {
            _harness.AdvanceFrame(_clock += 16);
        }
    }

    private void Press(Keys key)
    {
        _harness.AdvanceFrame(_clock += 16, pressedKeys: [key]);
        Frames(2);
    }
}
