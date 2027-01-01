#nullable enable

using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.Application;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>An entity asset another program changed is read again, or asked about before it is overwritten. The project
/// path is global state.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityAssetExternalChangeTests : IDisposable
{
    private const string FileName = "rig.entity";

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Directory.CreateTempSubdirectory("casa-entity-external-").FullName;
    private readonly EditorHistoryContext _context = new(EditorHistoryContextKind.Entity, $"panel-{Guid.NewGuid():N}");
    private readonly EntityAssetEditorPanel _panel;

    public EntityAssetExternalChangeTests()
    {
        EngineEnvironment.ProjectPath = _directory;
        Write("first");

        var adapter = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));

        // The preview world of the panel loads in the adapter: it gets what a world load asks of its game.
        var rig = new HeadlessGameRig();
        adapter.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        Give(adapter, "RuntimeContext", rig.Context);
        Give(adapter, "AssetContentManager", rig.Assets);
        Give(adapter, "PhysicsSystemComponent", new PhysicsSystemComponent(rig.Game));
        _panel = new EntityAssetEditorPanel(null!, null!, adapter, null!);
        _panel.SetHistoryContextId(_context.Id);
        Assert.True(EntityAssetEditorPanel.TryLoadAsset(FullPath, out var entity, out string error), error);
        _panel.LoadAsset(entity, FullPath);
    }

    private string FullPath => Path.Combine(_directory, FileName);

    public void Dispose()
    {
        _panel.Dispose();
        EditorDirtyStateService.Current.Remove(_context);
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    private static void Give(HostedEditorGameAdapter adapter, string property, object value)
        => typeof(CasaEngineGame).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(adapter, value);

    private static void Write(string name)
        => EditorAssetWriterService.SaveAsset(FileName, new Entity { Name = name }, EditorAssetSaveSource.EntityAssetEditorPanel);

    [Fact]
    public void AModifiedAsset_IsNotWrittenOverTheChangeOfAnotherProgram()
    {
        Write("changed elsewhere");
        byte[] theirs = File.ReadAllBytes(FullPath);
        EditorDirtyStateService.Current.MarkUnsaved(_context);

        Assert.False(_panel.TrySaveLoadedAsset(out string error));

        Assert.Contains(FileName, error);
        Assert.Equal(theirs, File.ReadAllBytes(FullPath));
    }

    [Fact]
    public void AnUnmodifiedAsset_IsReadAgain()
    {
        int read = 0;
        _panel.ExternalChangeRead += () => read++;
        Write("changed elsewhere");

        Assert.True(_panel.FollowExternalChange());
        Assert.False(_panel.FollowExternalChange());

        Assert.Equal("changed elsewhere", _panel.LoadedEntity.Name);
        Assert.Equal(1, read);
    }

    [Fact]
    public void AModifiedAsset_KeepsItsEdits_AndSaysSoOnce()
    {
        var warnings = new List<string>();
        _panel.ExternalChangeKept += warnings.Add;
        EditorDirtyStateService.Current.MarkUnsaved(_context);
        Write("changed elsewhere");

        Assert.False(_panel.FollowExternalChange());
        Assert.False(_panel.FollowExternalChange());

        Assert.Equal("first", _panel.LoadedEntity.Name);
        Assert.True(_panel.HasExternalConflict());
        Assert.Contains(FileName, Assert.Single(warnings));
    }

    [Fact]
    public void AnAcceptedVersion_IsOverwritten_AndNoOther()
    {
        EditorDirtyStateService.Current.MarkUnsaved(_context);
        Write("changed elsewhere");
        byte[] asked = _panel.ReadExternalVersion();
        Write("changed again");

        _panel.AcceptExternalVersion(asked);
        Assert.False(_panel.TrySaveLoadedAsset(out _));

        _panel.AcceptExternalVersion(_panel.ReadExternalVersion());
        Assert.True(_panel.TrySaveLoadedAsset(out string error), error);
        Assert.True(EntityAssetEditorPanel.TryLoadAsset(FullPath, out var saved, out _));
        Assert.Equal("first", saved.Name);
    }

    [Fact]
    public void TheSaveOfTheEditor_IsNotAChangeFromElsewhere()
    {
        EditorDirtyStateService.Current.MarkUnsaved(_context);

        Assert.True(_panel.TrySaveLoadedAsset(out string error), error);

        Assert.False(_panel.FollowExternalChange());
        EditorDirtyStateService.Current.MarkUnsaved(_context);
        Assert.False(_panel.HasExternalConflict());
    }
}
