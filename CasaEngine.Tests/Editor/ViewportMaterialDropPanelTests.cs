using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.DragDrop;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// What the viewport does around a material drop. The panel is built without its constructor, which needs a window and a
/// device; the two views that accept a drop are read in the sources, their panels needing both.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ViewportMaterialDropPanelTests : IDisposable
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly EditorHistoryContext ViewContext = new(EditorHistoryContextKind.Entity, "drop-panel-tests");

    private readonly WorldViewportPanel _panel = Uninitialized<WorldViewportPanel>();
    private readonly ViewportMaterialDrop _drop = new();
    private readonly World _world = new();
    private readonly MGWindow _window;
    private readonly StaticModelComponent _model;

    public ViewportMaterialDropPanelTests()
    {
        EditorHistoryService.Current.IsSuspended = false;
        EditorHistoryService.Current.Remove(ViewContext);
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(800, 600);
        _window = new MGWindow(desktop, 0, 0, 400, 300);

        var mesh = new StaticModelMesh { SlotName = "Lid" };
        var vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(0f, 1f, 0f) }
            .Select(position => new VertexPositionNormalTexture(position, Vector3.UnitZ, Vector2.Zero)).ToArray();
        mesh.SetData(vertices, new uint[] { 0, 2, 1 });
        var entity = new Entity { Name = "Crate" };
        _model = new StaticModelComponent { StaticModel = new StaticModel() };
        _model.StaticModel.Meshes.Add(mesh);
        entity.RootComponent = _model;
        _model.AddChildComponent(new StaticModelSubMeshComponent { ModelMesh = mesh, IsGeneratedFromModel = true });
        _world.Entities.Add(entity);

        var hostType = typeof(WorldViewportPanel).GetNestedType("ViewportHostPanel", BindingFlags.NonPublic)!;
        Set("_viewportHost", Activator.CreateInstance(hostType, _window)!);
        Set("_window", _window);
        Set("_viewportOverlay", new MGOverlayPanel(_window));
        Set("_materialDrop", _drop);
        Set("_gizmoController", Uninitialized<EditorViewportGizmoController>());
        Set("_renderWorldOverride", _world);
        _panel.AcceptsMaterialDrop = true;
        _panel.GizmoHistoryContext = ViewContext;
    }

    public void Dispose() => EditorHistoryService.Current.Remove(ViewContext);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavingTheViewOrDropping_ClearsTheBoxAndTheText(bool drops)
    {
        // During a play session the hover shows a text without a camera.
        Set("_isPlayModeActive", true);
        var items = new List<CasaEngine.Editor.ContentBrowser.Models.ContentItem>();
        var data = new DragDropData(items);
        Set("_draggedItems", items);
        Set("_dragMaterialCount", 1);
        Call("OnViewportDragOver", null, new DragOverEventArgs(data, null, Point.Zero));
        Aim();
        var label = (MGTextBlock)Get("_dropTargetLabel")!;
        Assert.Equal(Visibility.Visible, label.Visibility);

        if (drops)
        {
            Call("OnViewportDrop", null, new DropEventArgs(data, null, Point.Zero));
        }
        else
        {
            Call("OnViewportDragLeave", null, new DragLeaveEventArgs(data, null, Point.Zero));
        }

        Assert.Empty(_drop.Bounds);
        Assert.False(_drop.IsAccepted);
        Assert.Equal(Visibility.Collapsed, label.Visibility);
    }

    [Fact]
    public void TheEntry_GoesToTheHistoryOfTheView()
    {
        Assert.Equal(ViewContext, Call("GetDropHistoryContext"));

        Set("_renderWorldOverride", null);

        Assert.Equal(EditorHistoryContextKind.World, ((EditorHistoryContext)Call("GetDropHistoryContext")!).Kind);
    }

    [Fact]
    public void TheUndoOfADrop_SelectsTheComponentAgain()
    {
        var before = new Entity { Name = "before" };
        var component = new TransformComponent();
        before.RootComponent = component;
        Set("_selectedEntity", before);
        Set("_selectedComponent", component);
        Set("_dragMaterialId", Guid.NewGuid());
        var restored = new List<EntityComponent>();
        _panel.SelectedComponentRestored += restored.Add;
        Aim();

        Call("ApplySurfaceDrop");
        EditorHistoryService.Current.GetOrCreate(ViewContext).Undo();

        Assert.Same(component, Assert.Single(restored));
        Assert.Same(before, Get("_selectedEntity"));
    }

    [Fact]
    public void AWriteThatFails_IsReported()
    {
        var root = Directory.CreateTempSubdirectory("casa-drop-failed-");
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = root.FullName;
            EditorAssetCatalogService.Clear();
            var textureId = Guid.NewGuid();
            EditorAssetCatalogService.Add(textureId, "wood", "wood.texture");
            string catalog = Path.Combine(root.FullName, "AssetInfos.json");
            File.WriteAllText(catalog, "old");
            File.SetAttributes(catalog, FileAttributes.ReadOnly);
            Set("_dragTexture", AssetCatalog.Get(textureId));
            var reasons = new List<string>();
            _panel.DropFailed += reasons.Add;
            Aim();

            Call("ApplySurfaceDrop");

            Assert.NotEmpty(Assert.Single(reasons));
            Assert.False(EditorHistoryService.Current.GetOrCreate(ViewContext).CanUndo);
            File.SetAttributes(catalog, FileAttributes.Normal);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            root.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("CasaEngine.Editor/GameEditor.cs", "_worldViewportPanel.AcceptsMaterialDrop = true;")]
    [InlineData("CasaEngine.Editor/GameEditor.cs", "_worldViewportPanel.DropFailed +=")]
    [InlineData("CasaEngine.Editor/GameEditor.cs", "_worldViewportPanel.HasUnsavedChanges = HasUnsavedMaterial;")]
    [InlineData("CasaEngine.Editor/GameEditor.cs", "_worldViewportPanel.SelectedComponentRestored +=")]
    [InlineData("CasaEngine.Editor/GameEditor.cs", "entityAssetEditorPanel.DropFailed +=")]
    [InlineData("CasaEngine.Editor/GameEditor.cs", "entityAssetEditorPanel.HasUnsavedChanges = HasUnsavedMaterial;")]
    [InlineData("CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs", "_viewportPanel.AcceptsMaterialDrop = true;")]
    [InlineData("CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs", "_viewportPanel.DropFailed +=")]
    [InlineData("CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs", "_viewportPanel.HasUnsavedChanges = HasUnsavedChanges;")]
    [InlineData("CasaEngine.Editor/Controls/EntityAssetEditorPanel.cs", "_viewportPanel.SelectedComponentRestored +=")]
    public void TheViewsThatAcceptADrop_AreWired(string source, string line)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root!.FullName, "CasaEngine.Editor.MonoGame.sln")))
        {
            root = root.Parent;
        }

        Assert.Contains(line, File.ReadAllText(Path.Combine(root.FullName, source)));
    }

    // The part under the pointer, without a camera: the hover of the panel needs one.
    private void Aim()
    {
        var ray = new Ray(new Vector3(0f, 0f, 10f), -Vector3.UnitZ);
        _drop.Update(_world, in ray, true, 1);
        Assert.True(_drop.IsAccepted);
    }

    private void Set(string field, object? value) => Field(field).SetValue(_panel, value);

    private object? Get(string field) => Field(field).GetValue(_panel);

    private static FieldInfo Field(string name) => typeof(WorldViewportPanel).GetField(name, Members)!;

    private object? Call(string method, params object?[] arguments)
        => typeof(WorldViewportPanel).GetMethod(method, Members)!.Invoke(_panel, arguments);

    private static T Uninitialized<T>() where T : class
    {
        var instance = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
        GC.SuppressFinalize(instance);
        return instance;
    }
}
