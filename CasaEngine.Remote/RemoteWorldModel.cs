using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Serialization;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Remote;

/// <summary>Lookups and JSON shapes of the world for the remote commands of the editor and of a game (ADR-0092). Game thread only.</summary>
internal static class RemoteWorldModel
{
    /// <summary>Longest text value returned to a client (security review S9: returned text is truncated).</summary>
    public const int MaxReturnedTextLength = 2000;

    public static IEnumerable<Entity> EnumerateEntities(World world)
    {
        var visited = new HashSet<Entity>();
        foreach (Entity root in world.Entities)
        {
            if (root.Parent == null)
            {
                foreach (Entity entity in EnumerateTree(root, visited))
                {
                    yield return entity;
                }
            }
        }
    }

    public static Entity FindEntity(World world, Guid id)
    {
        foreach (Entity entity in EnumerateEntities(world))
        {
            if (entity.Id == id)
            {
                return entity;
            }
        }

        return null;
    }

    /// <summary>Every component of the entity: the root tree, then the list and the trees under list scene components.</summary>
    public static IEnumerable<EntityComponent> EnumerateComponents(Entity entity)
    {
        if (entity.RootComponent != null)
        {
            foreach (SceneComponent component in EnumerateSceneTree(entity.RootComponent))
            {
                yield return component;
            }
        }

        foreach (EntityComponent component in entity.Components)
        {
            if (component is SceneComponent sceneComponent)
            {
                foreach (SceneComponent nested in EnumerateSceneTree(sceneComponent))
                {
                    yield return nested;
                }
            }
            else
            {
                yield return component;
            }
        }
    }

    public static EntityComponent FindComponent(Entity entity, Guid id)
    {
        foreach (EntityComponent component in EnumerateComponents(entity))
        {
            if (component.Id == id)
            {
                return component;
            }
        }

        return null;
    }

    public static string GetPath(Entity entity)
    {
        var names = new List<string>();
        for (Entity current = entity; current != null; current = current.Parent)
        {
            names.Add(current.Name ?? string.Empty);
        }

        names.Reverse();
        return string.Join("/", names);
    }

    public static string GetTypeName(EntityComponent component)
        => component.GetType().GetCustomAttribute<DisplayNameAttribute>()?.DisplayName ?? component.GetType().Name;

    public static RemoteEntitySummary DescribeEntity(Entity entity)
    {
        var components = new List<RemoteComponentSummary>();
        foreach (EntityComponent component in EnumerateComponents(entity))
        {
            components.Add(DescribeComponent(entity, component, includeProperties: false));
        }

        return new RemoteEntitySummary
        {
            Id = entity.Id,
            Name = Truncate(entity.Name),
            Path = Truncate(GetPath(entity)),
            ParentId = entity.Parent?.Id,
            Components = components,
        };
    }

    public static RemoteComponentSummary DescribeComponent(Entity entity, EntityComponent component, bool includeProperties)
    {
        SceneComponent parent = (component as SceneComponent)?.Parent;
        // The three places of a component, as the edits of the editor name them.
        string placement = parent != null ? "child" : ReferenceEquals(entity.RootComponent, component) ? "root" : "list";
        List<RemotePropertyValue> properties = null;
        if (includeProperties)
        {
            properties = new List<RemotePropertyValue>();
            foreach (PropertyDescriptor property in InspectableProperties.GetEditableProperties(component))
            {
                properties.Add(ReadProperty(property, component));
            }
        }

        return new RemoteComponentSummary
        {
            Id = component.Id,
            Type = GetTypeName(component),
            Placement = placement,
            ParentId = parent?.Id,
            Properties = properties,
        };
    }

    /// <summary>One property; one that throws is reported alone, the others are still read.</summary>
    public static RemotePropertyValue ReadProperty(PropertyDescriptor property, object component)
    {
        object value = null;
        string error = null;
        try
        {
            value = ToJsonValue(property.GetValue(component));
            // A value of a game may also fail to be written, and would then take the whole answer with it.
            RemoteMessageCodec.ToElement(value);
        }
        catch (Exception exception)
        {
            value = null;
            error = $"It cannot be read ({NameOf(exception)}).";
        }

        return new RemotePropertyValue
        {
            Name = property.Name,
            Type = DescribeType(property.PropertyType),
            Value = value,
            Error = error,
        };
    }

    /// <summary>What a failure of the code of a game says to a client: its type, never its message, which may hold paths.</summary>
    public static string NameOf(Exception exception)
        => (exception is TargetInvocationException { InnerException: { } inner } ? inner : exception).GetType().Name;

    /// <summary>Type name a client sees: the primitive names, <c>vector3</c>, <c>color</c>, <c>guid</c>, or <c>enum:A|B|C</c>.</summary>
    public static string DescribeType(Type type)
    {
        Type valueType = Nullable.GetUnderlyingType(type) ?? type;
        if (valueType.IsEnum)
        {
            return "enum:" + string.Join("|", Enum.GetNames(valueType));
        }

        if (valueType == typeof(string)) return "string";
        if (valueType == typeof(bool)) return "bool";
        if (valueType == typeof(int)) return "int";
        if (valueType == typeof(float)) return "float";
        if (valueType == typeof(double)) return "double";
        if (valueType == typeof(Vector2)) return "vector2";
        if (valueType == typeof(Vector3)) return "vector3";
        if (valueType == typeof(Color)) return "color";
        if (valueType == typeof(Guid)) return "guid";
        return valueType.Name;
    }

    /// <summary>A JSON-friendly copy of a supported value: vectors as [x, y] or [x, y, z], colours as [r, g, b, a].</summary>
    public static object ToJsonValue(object value) => value switch
    {
        null => null,
        string text => Truncate(text),
        Vector2 vector => new[] { vector.X, vector.Y },
        Vector3 vector => new[] { vector.X, vector.Y, vector.Z },
        Color color => new[] { (int)color.R, color.G, color.B, color.A },
        Guid guid => guid.ToString(),
        Enum enumValue => enumValue.ToString(),
        _ => value,
    };

    public static string Truncate(string text)
        => text == null || text.Length <= MaxReturnedTextLength ? text : text[..MaxReturnedTextLength] + "…";

    private static IEnumerable<Entity> EnumerateTree(Entity entity, HashSet<Entity> visited)
    {
        if (!visited.Add(entity))
        {
            yield break;
        }

        yield return entity;
        foreach (Entity child in entity.Children)
        {
            foreach (Entity nested in EnumerateTree(child, visited))
            {
                yield return nested;
            }
        }
    }

    private static IEnumerable<SceneComponent> EnumerateSceneTree(SceneComponent component)
    {
        yield return component;
        foreach (SceneComponent child in component.Children)
        {
            foreach (SceneComponent nested in EnumerateSceneTree(child))
            {
                yield return nested;
            }
        }
    }
}

internal sealed class RemoteEntitySummary
{
    public Guid Id { get; init; }

    public string Name { get; init; }

    public string Path { get; init; }

    public Guid? ParentId { get; init; }

    public IReadOnlyList<RemoteComponentSummary> Components { get; init; }
}

internal sealed class RemoteComponentSummary
{
    public Guid Id { get; init; }

    public string Type { get; init; }

    /// <summary><c>list</c>, <c>root</c> or <c>child</c>.</summary>
    public string Placement { get; init; }

    public Guid? ParentId { get; init; }

    public IReadOnlyList<RemotePropertyValue> Properties { get; init; }
}

internal sealed class RemotePropertyValue
{
    public string Name { get; init; }

    public string Type { get; init; }

    public object Value { get; init; }

    /// <summary>Why there is no value; absent otherwise.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Error { get; init; }
}
