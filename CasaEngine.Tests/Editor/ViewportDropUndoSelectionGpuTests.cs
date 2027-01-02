using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Workspaces;
using CasaEngine.Engine;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Ctrl+Z after a material drop in the world view, through <c>GameEditor.TryUndo</c> and the refresh it does, the viewport
/// panel and a real gizmo. A real device is needed: the gizmo creates its meshes on it.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ViewportDropUndoSelectionGpuTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [GpuFact]
    public void TheWholeSelection_ComesBackInItsOrder_WithItsComponent()
        => GpuDeviceHost.Instance.Invoke(Run);

    private static void Run()
    {
        var host = GpuDeviceHost.Instance;
        var world = new World();
        var (_, crateModel) = AddModel(world, "Crate", 0f);
        var (_, other) = AddModel(world, "Other", 5f);

        var game = Uninitialized<CasaEngineGame>();
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        TestReflection.SetField(typeof(CasaEngineGame), game, "_screenSizeWidth", 800);
        TestReflection.SetField(typeof(CasaEngineGame), game, "_screenSizeHeight", 600);
        TestReflection.SetField(typeof(World), world, "<Game>k__BackingField", game);
        var navigation = new EditorViewportCameraController();
        navigation.CreateCameraEntity("EditorViewportCamera", world, out var camera, out _);
        camera.OnScreenResized(800, 600);

        var runtime = Uninitialized<HostedEditorGameAdapter>();
        TestReflection.SetField(typeof(Game), runtime, "_components", new GameComponentCollection());
        TestReflection.SetField(typeof(Game), runtime, "_services", host.Game.Services);
        TestReflection.SetField(typeof(Game), runtime, "_content", host.Game.Content);
        TestReflection.SetField(typeof(CasaEngineGame), runtime, "<FontSystem>k__BackingField", new FontSystem());

        var context = new EditorHistoryContext(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);
        var controller = new EditorViewportGizmoController(runtime) { HistoryContext = context };
        var view = new RenderView(world, null, null);
        controller.EnsureInitialized(view, camera, new RenderTargetSurface(host.GraphicsDevice, 800, 600), world);

        var drop = new ViewportMaterialDrop();
        var panel = Uninitialized<WorldViewportPanel>();
        TestReflection.SetField(typeof(WorldViewportPanel), panel, "_gizmoController", controller);
        TestReflection.SetField(typeof(WorldViewportPanel), panel, "_renderView", view);
        TestReflection.SetField(typeof(WorldViewportPanel), panel, "_materialDrop", drop);
        TestReflection.SetField(typeof(WorldViewportPanel), panel, "_dragMaterialId", Guid.NewGuid());

        using var editor = new UninitializedGameEditor();
        var selection = new EditorSelection();
        editor.Set("_editorSelection", selection);
        editor.Set("_worldViewportPanel", panel);
        editor.Set("_automationOptions", EditorAutomationOptions.Parse([]));
        selection.SelectionChanged += Handler<Entity>(editor, "OnEditorSelectionChanged");
        selection.ComponentSelectionChanged += Handler<EntityComponent>(editor, "OnEditorComponentSelectionChanged");
        // As GameEditor wires the world view.
        panel.SelectedEntityChanged += Handler<Entity>(editor, "OnViewportSelectedEntityChanged");
        panel.SelectedComponentRestored += selection.SetSelectedComponent;

        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(context);
        try
        {
            EditorHistoryService.Current.SetActiveContext(context);
            EntityComponent component = crateModel;
            selection.SetSelectedComponent(component);
            ITransformableObject[] before = [other, crateModel];
            controller.RestoreSelection(before);
            Assert.Equal(before, controller.Selection);

            var ray = new Ray(new Vector3(0f, 0f, 10f), -Vector3.UnitZ);
            drop.Update(world, in ray, true, 1);
            Assert.True(drop.IsAccepted);
            typeof(WorldViewportPanel).GetMethod("ApplySurfaceDrop", Members)!.Invoke(panel, null);

            Assert.True((bool)editor.Call("TryUndo")!);

            Assert.Equal(before, controller.Selection);
            Assert.Same(component, selection.SelectedComponent);
        }
        finally
        {
            EditorHistoryService.Current.Remove(context);
        }
    }

    private static (Entity Entity, StaticModelComponent Model) AddModel(World world, string name, float x)
    {
        var mesh = new StaticModelMesh { SlotName = "Lid" };
        var vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(0f, 1f, 0f) }
            .Select(position => new VertexPositionNormalTexture(position, Vector3.UnitZ, Vector2.Zero)).ToArray();
        mesh.SetData(vertices, new uint[] { 0, 2, 1 });
        var model = new StaticModelComponent { StaticModel = new StaticModel() };
        model.StaticModel.Meshes.Add(mesh);
        var entity = new Entity { Name = name, RootComponent = model };
        model.Position = new Vector3(x, 0f, 0f);
        model.AddChildComponent(new StaticModelSubMeshComponent { ModelMesh = mesh, IsGeneratedFromModel = true });
        world.Entities.Add(entity);
        return (entity, model);
    }

    private static Action<T> Handler<T>(UninitializedGameEditor editor, string method)
        => typeof(GameEditor).GetMethod(method, Members)!.CreateDelegate<Action<T>>(editor.Instance);

    private static T Uninitialized<T>() where T : class
    {
        var instance = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        GC.SuppressFinalize(instance);
        return instance;
    }
}
