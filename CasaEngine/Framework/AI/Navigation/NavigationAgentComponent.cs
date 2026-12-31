using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.AI.Navigation;

public sealed class NavigationAgentComponent : EntityComponent, IWorldSystemDrivenComponent
{
    private CharacterControllerNavigationDriverComponent _driver;
    private bool _needsPath;

    public NavigationGrid2D NavigationMap { get; set; }

    public NavigationQuery Query { get; set; } = new();

    public Vector3 Destination { get; private set; }

    public NavigationPath CurrentPath { get; private set; }

    [SerializedProperty("stopping_distance")]
    public float StoppingDistance { get; set; } = 0.1f;

    [SerializedProperty("auto_request_path_on_update")]
    public bool AutoRequestPathOnUpdate { get; set; } = true;

    public bool HasDestination { get; private set; }

    public bool HasPath { get; private set; }

    public bool ReachedDestination { get; private set; }

    public bool IsPathRequestPending => _needsPath;

    public override void Attach(Entity actor)
    {
        base.Attach(actor);
        ResolveDriver();
    }

    // The motion system drives this component only while it is active (ADR-0256, ADR-0257).
    protected override void OnEnable()
    {
        base.OnEnable();
        Owner?.World?.CharacterMotion.Register(this);
    }

    protected override void OnDisable()
    {
        Owner?.World?.CharacterMotion.Unregister(this);
        base.OnDisable();
    }

    public override void InitializeWithWorld(Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        ResolveDriver();
    }

    public void MoveTo(Vector3 destination)
    {
        Destination = destination;
        CurrentPath = null;
        HasDestination = true;
        HasPath = false;
        ReachedDestination = false;
        _needsPath = true;
    }

    public void Cancel()
    {
        _needsPath = false;
        HasDestination = false;
        HasPath = false;
        ReachedDestination = false;
        CurrentPath = null;
        ResolveDriver();
        _driver?.Cancel();
    }

    public bool RequestPath()
    {
        _needsPath = false;
        ResolveDriver();

        if (!HasDestination || NavigationMap == null || Owner?.RootComponent == null
            || !NavigationMap.TryFindPath(Owner.RootComponent.Position, Destination, Query, out NavigationPath path) || path == null)
        {
            EndWithoutArrival();
            return false;
        }

        CurrentPath = path;
        HasPath = true;
        ReachedDestination = false;

        if (_driver != null)
        {
            _driver.SetPath(path.Points, StoppingDistance);
        }

        return true;
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        if (AutoRequestPathOnUpdate && _needsPath)
        {
            RequestPath();
        }

        ResolveDriver();
        if (HasPath && _driver != null && !_driver.IsMoving)
        {
            if (_driver.HasReachedDestination)
            {
                HasPath = false;
                HasDestination = false;
                ReachedDestination = true;
            }
            else
            {
                EndWithoutArrival();
            }
        }
    }

    //  The agent is not on its way any more: neither a path nor a destination, and not arrived.
    private void EndWithoutArrival()
    {
        HasDestination = false;
        HasPath = false;
        ReachedDestination = false;
        CurrentPath = null;
    }

    // The navigation map is not shifted with the entity (ADR-0323): the path in progress was found from a position the
    // entity left, so it is dropped and asked again from the new one, to the same destination, at the next update (or by
    // RequestPath when AutoRequestPathOnUpdate is off).
    internal override void OnEntityShifted(Vector3 offset)
    {
        if (!HasPath)
        {
            return;
        }

        CurrentPath = null;
        HasPath = false;
        ReachedDestination = false;
        _needsPath = true;
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        var block = element["query"] as JObject;
        string owner = $"the query of the navigation agent '{element["name"]}'";
        if (NavigationSettingsJson.TryRead(block, "layer_mask", owner, out NavigationLayerMask layers)) Query.LayerMask = layers;
        if (NavigationSettingsJson.TryRead(block, "allow_diagonal_movement", owner, out bool diagonal)) Query.AllowDiagonalMovement = diagonal;
        if (NavigationSettingsJson.TryRead(block, "prevent_diagonal_corner_cutting", owner, out bool corners)) Query.PreventDiagonalCornerCutting = corners;

        var agent = block?["agent_settings"] as JObject;
        if (NavigationSettingsJson.TryRead(agent, "radius", owner, out float radius)) Query.AgentSettings.Radius = radius;
        if (NavigationSettingsJson.TryRead(agent, "height", owner, out float height)) Query.AgentSettings.Height = height;
        if (NavigationSettingsJson.TryRead(agent, "max_speed", owner, out float maxSpeed)) Query.AgentSettings.MaxSpeed = maxSpeed;
        if (NavigationSettingsJson.TryRead(agent, "layer_mask", owner, out NavigationLayerMask agentLayers)) Query.AgentSettings.LayerMask = agentLayers;
    }

    public override EntityComponent Clone()
    {
        return new NavigationAgentComponent
        {
            NavigationMap = NavigationMap,
            Query = Query.Clone(),
            Destination = Destination,
            CurrentPath = CurrentPath,
            StoppingDistance = StoppingDistance,
            AutoRequestPathOnUpdate = AutoRequestPathOnUpdate,
            HasDestination = HasDestination,
            HasPath = HasPath,
            ReachedDestination = ReachedDestination,
            _needsPath = _needsPath,
        };
    }

    private void ResolveDriver()
    {
        _driver = Owner?.GetComponent<CharacterControllerNavigationDriverComponent>();
    }
}