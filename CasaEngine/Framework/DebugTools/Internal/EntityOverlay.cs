using System.Globalization;
using System.Text;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The state of the entity chosen in the entities inspector, written above it: its character controller and the animation it
/// plays. The text is made at most four times a second, and nothing is made while the tool is off.
/// </summary>
internal sealed class EntityOverlay
{
    private const double RefreshSeconds = 0.25;

    private readonly CasaEngineGame _game;
    private readonly WeakReference<Entity> _made = new(null);
    private string _text;
    private double _madeAt;

    public EntityOverlay(CasaEngineGame game)
    {
        _game = game;
        Seconds = () => _game.RealTotalTime.TotalSeconds;
    }

    public bool IsOn { get; set; }

    public Func<double> Seconds { get; set; }

    public void Register(DebugToolRegistry registry)
        => registry.Register(new DebugToggle(
            "inspect.overlay", "State above the entity", "Inspection",
            "Writes above the entity chosen in the Entities tab the state of its character controller and its animation.",
            () => IsOn, value => IsOn = value));

    public bool HasSomething => IsOn && _game.DebugTools.Selection.TryGetTarget(out _);

    /// <summary>The chosen entity, when it is still in the world of this view.</summary>
    public bool TryGetTarget(RenderView view, out Entity entity)
        => _game.DebugTools.Selection.TryGetTarget(out entity) && !entity.ToBeRemoved && entity.World != null
           && ReferenceEquals(entity.World, view.World);

    public void Draw(RenderView view, in RenderFrame frame, DebugOverlay overlay)
    {
        if (!IsOn || overlay == null || !TryGetTarget(view, out var entity))
        {
            return;
        }

        var viewport = view.Surface.ViewportRect;
        if (!DebugDrawStore.TryProject(Above(entity), frame.ViewProjection, viewport.Width, viewport.Height, out var position))
        {
            return;
        }

        overlay.BeginLabels();
        overlay.DrawLabel(Text(entity), position, Color.Yellow);
        overlay.EndLabels();
    }

    public string Text(Entity entity)
    {
        double now = Seconds();
        if (!_made.TryGetTarget(out var made) || !ReferenceEquals(made, entity) || now - _madeAt >= RefreshSeconds || now < _madeAt)
        {
            _text = Describe(entity);
            _made.SetTarget(entity);
            _madeAt = now;
        }

        return _text;
    }

    /// <summary>One line per thing the entity has to say; what it does not have is left out.</summary>
    internal static string Describe(Entity entity)
    {
        var text = new StringBuilder(string.IsNullOrEmpty(entity.Name) ? entity.Id.ToString() : entity.Name);
        if (entity.GetComponent<CharacterControllerComponent>() is { } controller)
        {
            var state = controller.DebugSnapshot;
            text.Append('\n').Append(state.MovementState).Append(state.IsGrounded ? ", on the ground" : ", in the air")
                .Append(", speed ").Append(state.Velocity.Length().ToString("0.##", CultureInfo.InvariantCulture));
        }

        if (entity.GetComponent<AnimatedSpriteComponent>()?.CurrentAnimation is { } animation)
        {
            text.Append('\n').Append("animation ").Append(animation.Animation2dData.Name);
        }

        if (entity.GetComponent<SkinnedMeshComponent>() is { } mesh && mesh.CurrentAnimationIndex is var index and >= 0)
        {
            text.Append('\n').Append("animation ").Append(mesh.AnimationClips[index].Name);
        }

        return text.ToString();
    }

    private static Vector3 Above(Entity entity)
    {
        if (entity.RootComponent is { } root && root.HasDrawnContent())
        {
            var box = entity.GetBoundingBox();
            return new Vector3((box.Min.X + box.Max.X) * 0.5f, box.Max.Y, (box.Min.Z + box.Max.Z) * 0.5f);
        }

        return entity.RootComponent?.Position ?? Vector3.Zero;
    }
}
