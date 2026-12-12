namespace CasaEngine.Core.Inspection;

/// <summary>
/// Shows the property in the collapsed "Advanced" group of its section in the editor inspector, as the advanced properties of the
/// Unreal Details panel. Display information only (ADR-0301).
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class InspectorAdvancedAttribute : Attribute
{
}
