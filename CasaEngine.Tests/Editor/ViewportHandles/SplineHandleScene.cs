#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.History;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.Editor.ViewportHandles.Splines;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Splines;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>A world with a shared spline asset, an edit session and its history, without any graphics object.</summary>
internal sealed class SplineHandleScene : IDisposable
{
    private readonly World _world = new() { Name = "Level" };
    private readonly AssetHandle<SplineAsset> _hold;
    private readonly bool _usesEditorState;
    private readonly EditorHistoryContext _context = new(EditorHistoryContextKind.World, "spline-handle-tests");
    private Entity? _selectedEntity;

    /// <param name="usesEditorState">True for the inspector, which edits through the current history, selection and pending assets of the editor.</param>
    public SplineHandleScene(bool usesEditorState = false)
    {
        _usesEditorState = usesEditorState;
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), Assets);
        SetBackingField(_world, nameof(World.Game), game);
        _hold = Assets.Register(Asset.Id, Asset);
        // An asset of the project: one that left it is not to be saved.
        AssetCatalog.AddInternal(new AssetInfo(Asset.Id) { Name = Asset.Name, FileName = "Curve.spline" });
        History = usesEditorState ? EditorHistoryService.Current : new EditorHistoryService();
        Pending = usesEditorState ? PendingSharedAssetEdits.Current : new PendingSharedAssetEdits();
        Selection = usesEditorState
            ? ViewportHandleSelection.Current
            : new ViewportHandleSelection(() => _selectedEntity, component => _selectedEntity = component.Owner);
        History.Remove(_context);
        History.SetActiveContext(_context);
        Stack = History.GetOrCreate(_context);
        Session = new ViewportHandleEditSession(History, _context, Pending, Selection);
        Registry = new ViewportHandleProviderRegistry();
        BuiltInViewportHandleProviders.RegisterAll(Registry);
    }

    public AssetContentManager Assets { get; } = new();

    public SplineAsset Asset { get; } = new() { Name = "Curve" };

    public Spline Spline => Asset.Spline;

    public EditorHistoryService History { get; }

    public EditorHistoryContext Context => _context;

    public EditorHistoryStack Stack { get; }

    public PendingSharedAssetEdits Pending { get; }

    public ViewportHandleSelection Selection { get; }

    public ViewportHandleEditSession Session { get; }

    public ViewportHandleProviderRegistry Registry { get; }

    public static ViewportHandleId Point(int index) => new(SplineHandleTarget.PointKind, index);

    public static ViewportHandleId Marker(int index) => new(SplineHandleTarget.MarkerKind, index);

    public SplineComponent AddComponent()
    {
        var component = new SplineComponent { SplineAssetId = Asset.Id };
        var entity = new Entity { Name = "Curve", RootComponent = component };
        entity.InitializeWithWorld(_world);
        _world.Entities.Add(entity);
        return component;
    }

    public SplineHandleTarget Target(SplineComponent component)
    {
        Assert.True(Registry.TryGetProvider(component.GetType(), out var provider));
        return Assert.IsType<SplineHandleTarget>(provider.CreateTarget(component));
    }

    /// <summary>Selects and drags a handle as the mouse does, in one entry.</summary>
    public bool Drag(SplineHandleTarget target, ViewportHandleId handle, params Microsoft.Xna.Framework.Vector3[] totals)
    {
        Selection.Select(target.Component, handle);
        Assert.True(Session.Arm(target, handle));
        foreach (var total in totals)
        {
            Session.Move(total);
        }

        return Session.Commit();
    }

    public bool Run(SplineHandleTarget target, string action, ViewportHandleId? handle, out string reason)
    {
        if (handle is { } id)
        {
            Selection.Select(target.Component, id);
        }

        return Session.ExecuteAction(target, action, handle, out reason);
    }

    public static List<ViewportHandle> Handles(SplineHandleTarget target, ViewportHandleId? selected = null)
    {
        var handles = new List<ViewportHandle>();
        target.CollectHandles(selected, handles);
        return handles;
    }

    public static List<ViewportHandleLine> Lines(SplineHandleTarget target, ViewportHandleId? selected = null)
    {
        var lines = new List<ViewportHandleLine>();
        target.CollectLines(selected, lines);
        return lines;
    }

    /// <summary>Gives back the hold of the scene: only the components, the pending edits and the history are left.</summary>
    public void ReleaseHold() => _hold.Dispose();

    public void Dispose()
    {
        if (_usesEditorState)
        {
            Pending.DiscardAll();
            Selection.Clear();
            EditorSelection.Current.SetSelectedEntity(null);
            History.IsSuspended = false;
            History.Remove(_context);
            History.Deactivate();
        }

        _hold.Dispose();
        AssetCatalog.ClearInternal();
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(instance, value);
    }
}
