using System.ComponentModel;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.RenderGroups;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Puts the models of its entity and of its child entities in a named render group (ADR-0436), which an effect, a cutscene or the
/// game tints as a whole (<see cref="RenderGroupSystem"/>). A cutscene or the game can also hide the entities of the group (ADR-0463). The nearest marker wins, on the entity then on its parents: a marker
/// with an empty group takes an entity and its children out of the group of their parent. An entity has one marker; a second one
/// is ignored, with a warning.
/// </summary>
[DisplayName("Render Group")]
public class RenderGroupComponent : EntityComponent
{
    private string _group = string.Empty;
    private RenderGroupSystem _registeredSystem;

    public RenderGroupComponent()
    {
    }

    public RenderGroupComponent(RenderGroupComponent other) : base(other)
    {
        SerializedProperties.Copy(other, this);
    }

    public override RenderGroupComponent Clone() => new(this);

    /// <summary>The name of the group, compared exactly; empty for no group.</summary>
    [SerializedProperty("group"), Category("Render Group"), DisplayName("Group"), DefaultValue("")]
    [Description("Name of the group of the models of this entity and of its children. Empty: they are in no group, even when a parent is in one.")]
    public string Group
    {
        get => _group;
        set => _group = value ?? string.Empty;
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        System.Diagnostics.Debug.Assert(_registeredSystem == null, "RenderGroupComponent.OnEnable twice in a row (ADR-0255).");
        RenderGroupSystem system = Owner?.World?.RuntimeSystems.RenderGroups;
        if (system == null)
        {
            return;
        }

        system.Register(this);
        _registeredSystem = system;
    }

    protected override void OnDisable()
    {
        _registeredSystem?.Unregister(this);
        _registeredSystem = null;

        base.OnDisable();
    }
}
