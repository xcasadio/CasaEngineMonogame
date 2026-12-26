#nullable enable
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Editor.History;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.Editor.ViewportHandles.Example;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>The provider example of docs/architecture/viewport-component-handles.md: it is the compiled one, and it works.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class RailHandleExampleTests
{
    [Fact]
    public void TheDocument_ShowsTheCompiledExample()
    {
        string root = FindRepositoryRoot();
        string source = Read(root, "CasaEngine.Tests/Editor/ViewportHandles/RailHandleExample.cs");
        string document = Read(root, "docs/architecture/viewport-component-handles.md");

        Assert.Contains("```csharp\n" + Between(source, "// <example>\n", "// </example>") + "```", document);
    }

    [Fact]
    public void ADragOfTheExample_IsOneHistoryEntry_AndUndoIsExact()
    {
        var rail = new RailComponent { Scale = new Vector3(2f), Start = new Vector3(-0f, 1f, 0.1f) };
        var entity = new Entity { Name = "Rail", RootComponent = rail };
        var world = new World { Name = "Level" };
        world.AddEntity(entity);
        world.Update(0f);

        var plugin = new EditorPluginContext(new EditorExtensionRegistries(), "rail", "rail", string.Empty, string.Empty, null, null, _ => { });
        new RailEditorPlugin().Activate(plugin);
        try
        {
            Assert.True(ViewportHandleProviderRegistry.Current.TryGetProvider(typeof(RailComponent), out var provider));
            using var target = provider!.CreateTarget(rail)!;
            var handles = new List<ViewportHandle>();
            target.CollectHandles(null, handles);
            Assert.Equal(2, handles.Count);

            var context = new EditorHistoryContext(EditorHistoryContextKind.World, "rail-example-test");
            var history = new EditorHistoryService();
            history.SetActiveContext(context);
            var pending = new PendingSharedAssetEdits();
            var session = new ViewportHandleEditSession(history, context, pending, new ViewportHandleSelection(() => entity, _ => { }));

            Assert.True(session.Arm(target, handles[0].Id));
            Assert.True(session.Move(new Vector3(2f, 0f, 0f)));
            Assert.True(session.Move(new Vector3(4f, 0f, 0f)));
            Assert.True(session.Commit());
            Assert.Equal(new Vector3(2f, 1f, 0.1f), rail.Start);
            Assert.Equal(0, pending.Count);

            history.Undo();
            Assert.Equal(BitConverter.SingleToInt32Bits(-0f), BitConverter.SingleToInt32Bits(rail.Start.X));
            Assert.False(history.CanUndo);

            Assert.True(session.Arm(target, handles[1].Id));
            Assert.True(session.Move(Vector3.UnitY));
            session.Cancel();
            Assert.Equal(Vector3.UnitX * 10f, rail.End);
            Assert.False(history.CanUndo);
        }
        finally
        {
            plugin.Registrations.Dispose();
        }

        Assert.False(ViewportHandleProviderRegistry.Current.TryGetProvider(typeof(RailComponent), out _));
    }

    private static string Read(string root, string path) => File.ReadAllText(Path.Combine(root, path)).ReplaceLineEndings("\n");

    private static string Between(string text, string start, string end)
    {
        int from = text.IndexOf(start, StringComparison.Ordinal) + start.Length;
        return text[from..text.IndexOf(end, from, StringComparison.Ordinal)];
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory != null && !File.Exists(Path.Combine(directory, "CasaEngine.MonoGame.sln")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
