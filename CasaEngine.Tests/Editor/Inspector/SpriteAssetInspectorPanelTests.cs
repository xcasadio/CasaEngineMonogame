using CasaEngine.Core.Logging;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Engine.Environment;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Geometry;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a <c>.sprite</c> document shows the texture rectangle, the origin, and one group per socket and per collision
/// shape in one <see cref="MGInspector"/> (ADR-0315, plan T1.6); every value, and every add or remove, is an entry of the editor history,
/// and undo and redo put it back. The project path and the editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SpriteAssetInspectorPanelTests : IDisposable
{
    private const string HistoryId = "sprite-panel-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Sprite, HistoryId);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-sprite-panel-" + Guid.NewGuid().ToString("N"));

    public SpriteAssetInspectorPanelTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private sealed class Rig
    {
        public ContentBrowserViewTestHarness Harness { get; init; } = null!;

        public SpriteAssetInspectorPanel Panel { get; init; } = null!;

        public MGElement Content { get; init; } = null!;

        public SpriteData Sprite => Panel.LoadedSpriteData!;
    }

    private Rig Open(bool withShapes = true, int width = 900)
    {
        var harness = ContentBrowserViewTestHarness.Create(width, 900, surfaceHeight: 1600);
        var sprite = new SpriteData
        {
            PositionInTexture = new Rectangle(4, 8, 16, 32),
            Origin = new Point(2, 3),
        };
        if (withShapes)
        {
            sprite.Sockets.Add(new Socket { Name = "Hand", Position = new Point(5, 6) });
            sprite.Sockets.Add(new Socket { Name = "Head", Position = new Point(7, 8) });
            sprite.CollisionShapes.Add(new Collision2d { Shape = new ShapeRectangle(10f, 12f), LocalPosition = new Vector2(1f, 2f), ProfileName = "Body", Tag = "hurt" });
            sprite.CollisionShapes.Add(new Collision2d { Shape = new ShapeCircle { Radius = 4f }, Rotation = 30f });
        }

        var panel = new SpriteAssetInspectorPanel(harness.Window, null!, null!);
        panel.SetHistoryContextId(HistoryId);
        MGElement content = panel.CreateContent();
        harness.Window.SetContent(content);
        panel.LoadAsset(sprite, Path.Combine(_projectDirectory, "hero.sprite"));
        return new Rig { Harness = harness, Panel = panel, Content = content };
    }

    [Fact]
    public void The_Collision_Tools_Stay_Inside_A_Narrow_Inspector()
    {
        var rig = Open(width: 260);
        rig.Harness.AdvanceFrame(0);
        rig.Harness.AdvanceFrame(16);

        var tools = (MGMultiContentHost)CustomRow(rig, "collisions/tools");
        Assert.Equal(2, tools.Children.Count);
        Assert.All(tools.Children, button => Assert.True(
            button.LayoutBounds.Right <= rig.Panel.Inspector!.LayoutBounds.Right && button.LayoutBounds.Width >= 60,
            $"{button.LayoutBounds} is not inside {rig.Panel.Inspector!.LayoutBounds}."));
    }

    private static IInspectorProperty<T> Prop<T>(Rig rig, string id) => InspectorAdoptionAssert.Property<T>(rig.Panel.Inspector!, id);

    private static MGElement CustomRow(Rig rig, string id)
    {
        Assert.True(rig.Panel.Inspector!.Tree.TryFind(id, out InspectorNode node), $"No node '{id}'.");
        Assert.Equal(InspectorNodeKind.CustomRow, node.Kind);
        return node.CustomElement;
    }

    private static void Click(Rig rig, MGElement element)
    {
        // A frame to lay out the tree, one to hover the element, then press and release on it.
        rig.Harness.AdvanceFrame(0);
        rig.Harness.AdvanceFrame(16);
        var bounds = element.ActualLayoutBounds;
        Assert.False(bounds.IsEmpty);
        rig.Harness.AdvanceFrame(32, bounds.Center);
        rig.Harness.Click(48, bounds.Center);
    }

    private static EditorHistoryStack Stack()
    {
        Assert.True(EditorHistoryService.Current.TryGet(Context, out var stack));
        return stack;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_Sprite_Restored_Under_A_Free_Name_Is_Saved_There_And_The_New_File_Is_Left_Alone(bool reload)
    {
        var id = Guid.NewGuid();
        AssetCatalog.ClearInternal();
        try
        {
            AssetCatalog.AddInternal(id, "hero", "hero.sprite");
            var rig = Open();

            // Delete, a new sprite takes the name, undo: the old one comes back as hero_2 with its id.
            AssetCatalog.RemoveInternal(id, out _);
            AssetCatalog.AddInternal(Guid.NewGuid(), "hero new", "hero.sprite");
            AssetCatalog.AddInternal(id, "hero", "hero_2.sprite");
            string newFile = Path.Combine(_projectDirectory, "hero.sprite");
            File.WriteAllText(newFile, "the new sprite");
            if (reload)
            {
                File.WriteAllText(Path.Combine(_projectDirectory, "hero_2.sprite"), "not a sprite: nothing to reload");
                rig.Panel.ReloadFromDisk(discardChanges: true);
            }

            Assert.True(rig.Panel.TrySaveLoadedAsset(out string? error, force: true), error);

            Assert.Equal("the new sprite", File.ReadAllText(newFile));
            Assert.Contains("location", File.ReadAllText(Path.Combine(_projectDirectory, "hero_2.sprite")));
            Assert.Equal("hero_2.sprite", rig.Panel.LoadedRelativePath);
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    [Fact]
    public void A_Deleted_Sprite_Is_Not_Written_Back_To_Its_Old_Path()
    {
        var id = Guid.NewGuid();
        AssetCatalog.ClearInternal();
        try
        {
            AssetCatalog.AddInternal(id, "hero", "hero.sprite");
            var rig = Open();
            AssetCatalog.RemoveInternal(id, out _);

            Assert.False(rig.Panel.TrySaveLoadedAsset(out string? error, force: true));

            Assert.Contains("hero.sprite", error);
            Assert.False(File.Exists(Path.Combine(_projectDirectory, "hero.sprite")));
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    [Fact]
    public void The_Inspector_Shows_The_Rectangle_The_Origin_And_A_Group_Per_Socket_And_Collision_In_An_Inspector_Control()
    {
        var rig = Open();

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(rig.Content);
        Assert.Same(rig.Panel.Inspector, inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(rig.Content);
        Assert.True(inspector.IsSearchBoxVisible);
        Assert.Equal(new[] { "rectangle", "origin", "sockets", "collisions" }, InspectorAdoptionAssert.CategoryIds(inspector));

        Assert.Equal(4, Prop<int>(rig, "rectangle/x").GetValue());
        Assert.Equal(8, Prop<int>(rig, "rectangle/y").GetValue());
        Assert.Equal(16, Prop<int>(rig, "rectangle/width").GetValue());
        Assert.Equal(32, Prop<int>(rig, "rectangle/height").GetValue());
        Assert.Equal(1d, Prop<int>(rig, "rectangle/width").Metadata.Minimum);
        Assert.Equal(2, Prop<int>(rig, "origin/x").GetValue());
        Assert.Equal(3, Prop<int>(rig, "origin/y").GetValue());

        Assert.True(inspector.Tree.TryFind("sockets/socket1", out InspectorNode socket));
        Assert.Equal(InspectorNodeKind.Group, socket.Kind);
        Assert.Equal("Socket 2", socket.DisplayName);
        Assert.Equal("Head", Prop<string>(rig, "sockets/socket1/name").GetValue());
        Assert.Equal(7, Prop<int>(rig, "sockets/socket1/x").GetValue());
        Assert.IsType<MGButton>(CustomRow(rig, "sockets/socket1/remove"));
        Assert.IsType<MGButton>(CustomRow(rig, "sockets/add"));

        Assert.Equal("Body", Prop<string>(rig, "collisions/collision0/profile").GetValue());
        Assert.Equal("hurt", Prop<string>(rig, "collisions/collision0/tag").GetValue());
        Assert.Equal(10f, Prop<float>(rig, "collisions/collision0/width").GetValue());
        Assert.Equal("Rectangle", Prop<string>(rig, "collisions/collision0/shape").GetValue());
        Assert.Equal(4f, Prop<float>(rig, "collisions/collision1/radius").GetValue());
        Assert.Equal(30f, Prop<float>(rig, "collisions/collision1/rotation").GetValue());
        Assert.Equal("Circle", Prop<string>(rig, "collisions/collision1/shape").GetValue());
        Assert.IsType<MGWrapPanel>(CustomRow(rig, "collisions/tools"));
        Assert.IsType<MGButton>(CustomRow(rig, "collisions/collision1/remove"));
        Assert.False(rig.Panel.IsModified);
    }

    [Fact]
    public void A_Value_Edit_Is_One_History_Entry_That_Undo_And_Redo_Put_Back()
    {
        var rig = Open();
        Assert.True(Prop<int>(rig, "origin/x").TrySetValue(9));

        Assert.Equal(new Point(9, 3), rig.Sprite.Origin);
        Assert.True(rig.Panel.IsModified);
        Assert.False(rig.Panel.IsDirty);
        Assert.Equal("Set X", Stack().UndoDescription);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(new Point(2, 3), rig.Sprite.Origin);
        Assert.False(rig.Panel.IsModified);
        Assert.Equal(2, Prop<int>(rig, "origin/x").GetValue());

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(new Point(9, 3), rig.Sprite.Origin);
        Assert.Equal(9, Prop<int>(rig, "origin/x").GetValue());
        Assert.True(rig.Panel.IsModified);
    }

    [Fact]
    public void Every_Kind_Of_Row_Writes_The_Sprite_And_The_Same_Value_Adds_Nothing()
    {
        var rig = Open();

        Assert.True(Prop<int>(rig, "origin/x").TrySetValue(rig.Sprite.Origin.X));
        Assert.False(EditorHistoryService.Current.TryGet(Context, out _));

        Assert.True(Prop<int>(rig, "rectangle/y").TrySetValue(10));
        Assert.True(Prop<int>(rig, "rectangle/width").TrySetValue(-5));
        Assert.True(Prop<string>(rig, "sockets/socket0/name").TrySetValue("Foot"));
        Assert.True(Prop<int>(rig, "sockets/socket0/y").TrySetValue(11));
        Assert.True(Prop<string>(rig, "collisions/collision0/tag").TrySetValue("solid"));
        Assert.True(Prop<float>(rig, "collisions/collision0/height").TrySetValue(20f));
        Assert.True(Prop<float>(rig, "collisions/collision1/radius").TrySetValue(0f));

        Assert.Equal(10, rig.Sprite.PositionInTexture.Y);
        // The validation of the old fields stays: a width is at least 1, a radius at least 0.01.
        Assert.Equal(1, rig.Sprite.PositionInTexture.Width);
        Assert.Equal("Foot", rig.Sprite.Sockets[0].Name);
        Assert.Equal(11, rig.Sprite.Sockets[0].Position.Y);
        Assert.Equal("solid", rig.Sprite.CollisionShapes[0].Tag);
        Assert.Equal(20f, ((ShapeRectangle)rig.Sprite.CollisionShapes[0].Shape).Height);
        Assert.Equal(0.01f, ((ShapeCircle)rig.Sprite.CollisionShapes[1].Shape).Radius);

        var undone = 0;
        var stack = Stack();
        while (stack.CanUndo)
        {
            stack.Undo();
            undone++;
        }

        Assert.Equal(7, undone);
        Assert.Equal(8, rig.Sprite.PositionInTexture.Y);
        Assert.Equal(16, rig.Sprite.PositionInTexture.Width);
        Assert.Equal("Hand", rig.Sprite.Sockets[0].Name);
        Assert.Equal("hurt", rig.Sprite.CollisionShapes[0].Tag);
        Assert.Equal(12f, ((ShapeRectangle)rig.Sprite.CollisionShapes[0].Shape).Height);
        Assert.Equal(4f, ((ShapeCircle)rig.Sprite.CollisionShapes[1].Shape).Radius);
        Assert.False(rig.Panel.IsModified);
    }

    [Fact]
    public void Adding_And_Removing_Sockets_And_Collisions_With_The_Buttons_Are_Entries_To_Undo()
    {
        var rig = Open();

        Click(rig, CustomRow(rig, "sockets/add"));
        Assert.Equal(3, rig.Sprite.Sockets.Count);
        Assert.Equal("Socket3", rig.Sprite.Sockets[2].Name);
        Assert.Equal("Socket 3", rig.Panel.Inspector!.Tree.Roots.Single(root => root.Name == "sockets").Children.Last().DisplayName);

        Click(rig, CustomRow(rig, "sockets/socket0/remove"));
        Assert.Equal(new[] { "Head", "Socket3" }, rig.Sprite.Sockets.Select(socket => socket.Name));

        var tools = Assert.IsType<MGWrapPanel>(CustomRow(rig, "collisions/tools"));
        var buttons = tools.GetVisualTreeChildren(true, true).OfType<MGButton>().ToList();
        Assert.Equal(2, buttons.Count);
        Click(rig, buttons[0]);
        Click(rig, ((MGWrapPanel)CustomRow(rig, "collisions/tools")).GetVisualTreeChildren(true, true).OfType<MGButton>().ToList()[1]);
        Assert.Equal(4, rig.Sprite.CollisionShapes.Count);
        Assert.IsType<ShapeRectangle>(rig.Sprite.CollisionShapes[2].Shape);
        Assert.IsType<ShapeCircle>(rig.Sprite.CollisionShapes[3].Shape);

        Click(rig, CustomRow(rig, "collisions/collision0/remove"));
        Assert.Equal(3, rig.Sprite.CollisionShapes.Count);
        Assert.True(rig.Panel.Inspector.Tree.TryFind("collisions/collision2", out _));
        Assert.False(rig.Panel.Inspector.Tree.TryFind("collisions/collision3", out _));

        var stack = Stack();
        var undone = 0;
        while (stack.CanUndo)
        {
            stack.Undo();
            undone++;
        }

        Assert.Equal(5, undone);
        Assert.Equal(new[] { "Hand", "Head" }, rig.Sprite.Sockets.Select(socket => socket.Name));
        Assert.Equal(2, rig.Sprite.CollisionShapes.Count);
        Assert.True(rig.Panel.Inspector.Tree.TryFind("collisions/collision1", out _));
        Assert.False(rig.Panel.Inspector.Tree.TryFind("collisions/collision2", out _));
        Assert.False(rig.Panel.IsModified);

        while (stack.CanRedo)
        {
            stack.Redo();
        }

        Assert.Equal(new[] { "Head", "Socket3" }, rig.Sprite.Sockets.Select(socket => socket.Name));
        Assert.Equal(3, rig.Sprite.CollisionShapes.Count);
    }

    [Fact]
    public void An_Empty_Sprite_Says_So_And_Offers_The_Add_Buttons()
    {
        var rig = Open(withShapes: false);

        Assert.Equal(InspectorNodeKind.Decorator, FindNode(rig, "sockets/none").Kind);
        Assert.Equal("No sockets in asset.", FindNode(rig, "sockets/none").DisplayName);
        Assert.Equal("No collision shapes in asset.", FindNode(rig, "collisions/none").DisplayName);
        Assert.IsType<MGButton>(CustomRow(rig, "sockets/add"));
    }

    [Fact]
    public void Reloading_From_Disk_Forgets_The_History_And_Leaves_The_Document_Unmodified()
    {
        var rig = Open();
        Assert.True(rig.Panel.TrySaveLoadedAsset(out string? error, force: true), error);
        Assert.True(Prop<int>(rig, "origin/y").TrySetValue(30));
        Assert.True(rig.Panel.IsModified);

        Assert.True(rig.Panel.ReloadFromDisk(discardChanges: true));

        Assert.Equal(3, rig.Sprite.Origin.Y);
        Assert.Equal(3, Prop<int>(rig, "origin/y").GetValue());
        Assert.False(rig.Panel.IsModified);
        Assert.False(Stack().CanUndo);
    }

    [Fact]
    public void Opening_A_Sprite_Again_Reads_Its_File_Only_When_It_Is_Not_Modified()
    {
        var rig = Open();
        Assert.True(Prop<int>(rig, "origin/y").TrySetValue(30));

        Assert.False(GameEditor.ShouldLoadSpriteOnOpen(createdPanel: false, rig.Panel));
        Assert.True(GameEditor.ShouldLoadSpriteOnOpen(createdPanel: true, rig.Panel));

        Assert.True(rig.Panel.TrySaveLoadedAsset(out string? error, force: true), error);
        EditorDirtyStateService.Current.MarkSaved(Context);

        Assert.True(GameEditor.ShouldLoadSpriteOnOpen(createdPanel: false, rig.Panel));
    }

    private static InspectorNode FindNode(Rig rig, string id)
    {
        Assert.True(rig.Panel.Inspector!.Tree.TryFind(id, out InspectorNode node), $"No node '{id}'.");
        return node;
    }

    [Theory]
    [InlineData("{ not json", "parsing")]
    [InlineData("{ \"location\": {}, \"hotspot\": {} }", "sprite_sheet_asset_id")]
    public void A_Sprite_That_Cannot_Be_Read_Gives_False_And_One_Warning_With_The_File_And_The_Cause(string content, string cause)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "broken.sprite");
        File.WriteAllText(path, content);
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.False(SpriteAssetInspectorPanel.TryLoadAsset(path, out _));

            string warning = Assert.Single(logger.Warnings);
            Assert.Contains(path, warning);
            Assert.Contains(cause, warning, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            Directory.Delete(directory, recursive: true);
        }
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }
}
