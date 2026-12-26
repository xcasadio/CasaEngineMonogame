#nullable enable
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.ViewportHandles.Splines;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>ADR-0398: the order of save, Play and a change of world with a spline edited in the viewport.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class HandleEditingLifecycleTests : IDisposable
{
    private readonly string _projectPath = Path.Combine(Path.GetTempPath(), "casa-handle-lifecycle-" + Guid.NewGuid().ToString("N"));
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly SplineHandleScene _scene = new();
    private readonly SplineHandleTarget _target;
    private readonly HandleEditingLifecycle _lifecycle;

    public HandleEditingLifecycleTests()
    {
        Directory.CreateDirectory(_projectPath);
        EngineEnvironment.ProjectPath = _projectPath;
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(_scene.Asset.Id) { Name = "curve", FileName = "curve.spline" });
        _scene.Spline.AddPoint(new SplinePoint(Vector3.Zero));
        _scene.Spline.AddPoint(new SplinePoint(Vector3.UnitX));
        _target = _scene.Target(_scene.AddComponent());
        _lifecycle = new HandleEditingLifecycle(_scene.History, _scene.Pending);
    }

    private string FilePath => Path.Combine(_projectPath, "curve.spline");

    private Vector3 PointPosition => _scene.Spline.GetPoint(1).Position;

    public void Dispose()
    {
        _scene.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        AssetCatalog.ClearInternal();
        if (File.Exists(FilePath))
        {
            File.SetAttributes(FilePath, FileAttributes.Normal);
        }

        Directory.Delete(_projectPath, recursive: true);
    }

    private void OpenGesture()
    {
        _scene.Selection.Select(_target.Component, SplineHandleScene.Point(1));
        Assert.True(_scene.Session.Arm(_target, SplineHandleScene.Point(1)));
        Assert.True(_scene.Session.Move(new Vector3(0f, 5f, 0f)));
    }

    [Fact]
    public void Save_WritesTheAsset_ThenUndoMakesItModifiedAgain()
    {
        _scene.Drag(_target, SplineHandleScene.Point(1), Vector3.UnitY);

        Assert.True(_lifecycle.TrySaveAssets());
        string saved = File.ReadAllText(FilePath);
        Assert.Empty(_scene.Pending.GetModifiedAssets());

        Assert.True(_scene.History.Undo());
        Assert.Equal(Vector3.UnitX, PointPosition);
        Assert.Single(_scene.Pending.GetModifiedAssets());
        Assert.True(_lifecycle.TrySaveAssets());
        Assert.NotEqual(saved, File.ReadAllText(FilePath));
    }

    [Fact]
    public void TheHistory_KeepsTheAssetOfItsEntries_UntilTheyAreForgotten()
    {
        var component = Assert.IsType<SplineComponent>(_target.Component);
        var world = component.Owner!.World!;
        _scene.Drag(_target, SplineHandleScene.Point(1), Vector3.UnitY);
        Assert.True(_lifecycle.TrySaveAssets());

        // The only user is deleted, and a world change (Play, Stop) frees what nobody holds.
        component.Detach();
        _scene.ReleaseHold();
        Assert.Equal(0, _scene.Assets.CollectUnreferenced());

        // The deletion is undone, then the drag: the component shows the curve the entry changes, and the save writes it.
        component.InitializeWithWorld(world);
        Assert.Same(_scene.Spline, component.Spline);
        Assert.True(_scene.History.Undo());
        Assert.Equal(Vector3.UnitX, component.Spline.GetPoint(1).Position);
        Assert.True(_lifecycle.TrySaveAssets());
        Assert.Equal(0f, (float)JObject.Parse(File.ReadAllText(FilePath))["points"]![1]!["position"]!["y"]!);

        // A reload of the plugins empties the histories: nothing holds the asset any more.
        _scene.History.ClearCommands();
        component.Detach();
        Assert.Equal(1, _scene.Assets.CollectUnreferenced());
    }

    [Fact]
    public void Save_CancelsTheOpenGestureFirst_AndWritesTheCommittedContentOnly()
    {
        _scene.Drag(_target, SplineHandleScene.Point(1), Vector3.UnitY);
        OpenGesture();

        Assert.True(_lifecycle.TrySaveAssets());

        Assert.False(_scene.Session.IsActive);
        Assert.Equal(new Vector3(1f, 1f, 0f), PointPosition);
        Assert.Equal(1f, (float)JObject.Parse(File.ReadAllText(FilePath))["points"]![1]!["position"]!["y"]!);
    }

    [Fact]
    public void Save_OfAReadOnlyFile_FailsAndKeepsTheAssetModified()
    {
        _scene.Drag(_target, SplineHandleScene.Point(1), Vector3.UnitY);
        File.WriteAllText(FilePath, "{}");
        File.SetAttributes(FilePath, FileAttributes.ReadOnly);

        Assert.False(_lifecycle.TrySaveAssets());
        Assert.Single(_scene.Pending.GetModifiedAssets());

        File.SetAttributes(FilePath, FileAttributes.Normal);
        Assert.True(_lifecycle.TrySaveAssets());
    }

    [Fact]
    public void Discard_PutsTheOriginalContentBack_AndLeavesTheFile()
    {
        File.WriteAllText(FilePath, "untouched");
        _scene.Drag(_target, SplineHandleScene.Point(1), Vector3.UnitY);
        OpenGesture();

        _lifecycle.DiscardAssets();

        Assert.False(_scene.Session.IsActive);
        Assert.Equal(Vector3.UnitX, PointPosition);
        Assert.Equal("untouched", File.ReadAllText(FilePath));
        Assert.Equal(0, _scene.Pending.Count);
    }

    [Fact]
    public void Play_CancelsTheGesture_ThenUpdatesTheScripts_ThenCopiesTheWorld()
    {
        OpenGesture();
        var steps = new List<string>();

        Assert.True(_lifecycle.TryStartPlay(
            () =>
            {
                steps.Add($"scripts, point at {PointPosition.Y}");
                return true;
            },
            () => steps.Add($"copy and start, point at {PointPosition.Y}")));

        Assert.Equal(["scripts, point at 0", "copy and start, point at 0"], steps);
        Assert.False(_scene.Session.IsActive);
        Assert.False(_scene.Stack.CanUndo);
    }

    [Fact]
    public void Play_DoesNotStart_WhenTheScriptsAreNotReady()
    {
        bool started = false;

        Assert.False(_lifecycle.TryStartPlay(() => false, () => started = true));

        Assert.False(started);
    }
}
