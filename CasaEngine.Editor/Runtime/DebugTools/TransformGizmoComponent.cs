using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Transform;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components.DebugTools;

public class TransformGizmoComponent : DrawableGameComponent
{
    public Gizmo Gizmo { get; private set; }

    private CasaEngineGame _game;
    private readonly Dictionary<ITransformableObject, GizmoTransformableAdapter> _selectionAdapters = [];

    public event EventHandler<List<ITransformableObject>> DeleteSelectionEvent;
    public event EventHandler<List<ITransformableObject>> SelectionChanged;
    public event EventHandler<List<ITransformableObject>> CopyTriggered;

    public CameraComponent ActiveCamera { get; set; }

    public RenderTargetSurface ActiveSurface { get; set; }

    public bool IsActiveViewport { get; set; }

    public Scene.World.World SelectionWorld { get; set; }

    public TransformGizmoComponent(Game game) : base(game)
    {
        _game = game as CasaEngineGame;
        game.Components.Add(this);
        UpdateOrder = (int)ComponentUpdateOrder.Manipulator;
        DrawOrder = (int)ComponentDrawOrder.Manipulator;
    }

    public override void Initialize()
    {
        if (Gizmo != null) return;

        base.Initialize();

        var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        var arialPath = Path.Combine(fontsDir, "arial.ttf");
        if (File.Exists(arialPath))
        {
            _game?.FontSystem.AddFont(File.ReadAllBytes(arialPath));
        }

        var lineEffect = Game.Content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();
        var solidEffect = Game.Content.Load<Effect>("Shaders\\DebugSolidColor").Clone();

        Gizmo = new Gizmo(
            Game.GraphicsDevice,
            lineEffect,
            solidEffect.Clone(),
            solidEffect,
            lineEffect.Clone());

        Gizmo.TranslateEvent += GizmoTranslateEvent;
        Gizmo.RotateEvent += GizmoRotateEvent;
        Gizmo.ScaleEvent += GizmoScaleEvent;
        Gizmo.SelectionChanged += OnGizmoSelectionChanged;
        Gizmo.DeleteSelectionEvent += OnGizmoDeleteSelectionEvent;
        Gizmo.CopyTriggered += OnGizmoCopyTriggered;

        Visible = false;
    }

    public override void Update(GameTime gameTime)
    {
        var camera = ActiveCamera ?? _game?.GameManager.ViewManager.ActiveView?.Camera;
        if (camera != null)
        {
            Gizmo.UpdateCameraProperties(
                camera.ViewMatrix,
                camera.ProjectionMatrix,
                camera.WorldMatrixNoScale.Translation);
        }

        if (ActiveSurface != null)
        {
            var r = ActiveSurface.ViewportRect;
            Gizmo.ActiveViewport = new Viewport(r.X, r.Y, r.Width, r.Height);
        }

        if (!IsActiveViewport)
        {
            Gizmo.RefreshPresentation();
        }

        base.Update(gameTime);
    }

    public override void Draw(GameTime gameTime)
    {
        base.Draw(gameTime);
    }

    public void DrawForView(in RenderFrame frame)
    {
        Gizmo.UpdateCameraProperties(frame.View, frame.Projection, frame.CameraPosition);
        Gizmo.Draw();
    }

    public IReadOnlyList<ITransformableObject> CurrentSelection => UnwrapSelection(Gizmo.Selection);

    /// <summary>
    /// Adds to <paramref name="target"/> the entities of the selected objects. Unlike <see cref="CurrentSelection"/>, which
    /// builds a list, it can be read every frame.
    /// </summary>
    internal void FillSelectedEntities(HashSet<Entity> target)
    {
        var selection = Gizmo.Selection;
        for (var i = 0; i < selection.Count; i++)
        {
            if (selection[i] is GizmoTransformableAdapter { Transformable: EntityComponent { Owner: { } owner } })
            {
                target.Add(owner);
            }
        }
    }

    public void ClearSelection()
    {
        Gizmo.Clear();
    }

    public void AddToSelection(ITransformableObject transformable)
    {
        Gizmo.AddToSelection(GetOrCreateAdapter(transformable));
    }

    public void RemoveFromSelection(ITransformableObject transformable)
    {
        if (_selectionAdapters.TryGetValue(transformable, out var adapter))
        {
            Gizmo.RemoveFromSelection(adapter);
        }
    }

    private GizmoTransformableAdapter GetOrCreateAdapter(ITransformableObject transformable)
    {
        if (_selectionAdapters.TryGetValue(transformable, out var adapter))
        {
            return adapter;
        }

        adapter = new GizmoTransformableAdapter(transformable);
        _selectionAdapters.Add(transformable, adapter);
        return adapter;
    }

    private static List<ITransformableObject> UnwrapSelection(IEnumerable<ITransformable> selection)
    {
        return selection
            .OfType<GizmoTransformableAdapter>()
            .Select(adapter => adapter.Transformable)
            .ToList();
    }

    private void OnGizmoSelectionChanged(object sender, List<ITransformable> selection)
    {
        // Every change of the selection passes here.
        _selectionAdapters.Clear();
        for (int index = 0; index < selection.Count; index++)
        {
            if (selection[index] is GizmoTransformableAdapter adapter)
            {
                _selectionAdapters[adapter.Transformable] = adapter;
            }
        }

        SelectionChanged?.Invoke(this, UnwrapSelection(selection));
    }

    private void OnGizmoDeleteSelectionEvent(object sender, List<ITransformable> selection)
    {
        DeleteSelectionEvent?.Invoke(this, UnwrapSelection(selection));
    }

    private void OnGizmoCopyTriggered(object sender, List<ITransformable> selection)
    {
        CopyTriggered?.Invoke(this, UnwrapSelection(selection));
    }

    // A component placed under another selected one already follows it: transforming it too would apply the drag twice.
    // Called for each selected object on each move of a drag: no allocation.
    private bool FollowsASelectedAncestor(GizmoTransformableAdapter adapter)
    {
        var ancestor = adapter.Transformable as SceneComponent;
        while (ancestor != null)
        {
            ancestor = EditorSpatialParent.Of(ancestor);
            for (int index = 0; ancestor != null && index < Gizmo.Selection.Count; index++)
            {
                if (Gizmo.Selection[index] is GizmoTransformableAdapter selected && ReferenceEquals(selected.Transformable, ancestor))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void GizmoTranslateEvent(ITransformable transformable, TransformationEventArgs e)
    {
        if (transformable is GizmoTransformableAdapter adapter && !FollowsASelectedAncestor(adapter))
        {
            adapter.Transformable.Position += (Vector3)e.Value;
        }
    }

    private void GizmoRotateEvent(ITransformable transformable, TransformationEventArgs e)
    {
        if (transformable is GizmoTransformableAdapter adapter && !FollowsASelectedAncestor(adapter))
        {
            Gizmo.RotationHelper(transformable, e);
        }
    }

    private void GizmoScaleEvent(ITransformable transformable, TransformationEventArgs e)
    {
        if (transformable is not GizmoTransformableAdapter adapter || FollowsASelectedAncestor(adapter))
        {
            return;
        }

        var delta = (Vector3)e.Value;
        var scale = adapter.Transformable.Scale;

        if (Gizmo.ActiveMode == GizmoMode.UniformScale)
        {
            scale *= 1 + ((delta.X + delta.Y + delta.Z) / 3);
        }
        else
        {
            scale += delta;
        }

        scale = Vector3.Clamp(scale, Vector3.Zero, scale);
        adapter.Transformable.Scale = scale;
    }
}