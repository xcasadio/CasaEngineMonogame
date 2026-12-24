#nullable enable
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.ViewportHandles;

/// <summary>
/// Identity of a handle inside one component. <paramref name="Kind"/> is a constant of the provider ("point", "tangent_in").
/// It names a place, not an object: after an insertion, index 5 is the new handle 5.
/// </summary>
public readonly record struct ViewportHandleId(string Kind, int Index);

public enum ViewportHandleStyle
{
    Primary,
    Secondary,
}

/// <summary>One handle, as the world viewport draws and picks it.</summary>
public readonly record struct ViewportHandle(
    ViewportHandleId Id,
    Vector3 WorldPosition,
    ViewportHandleStyle Style,
    bool CanMove);

public enum ViewportHandleLineStyle
{
    Normal,
    Highlight,
    Guide,
}

/// <summary>One world space line drawn with the handles.</summary>
public readonly record struct ViewportHandleLine(Vector3 Start, Vector3 End, ViewportHandleLineStyle Style);

/// <summary>An operation a target offers on its handles, such as inserting or deleting one.</summary>
public sealed record ViewportHandleAction(string Id, string Label)
{
    /// <summary>The action the Insert key runs on the selected handle, when the target offers it.</summary>
    public const string InsertAfterId = "insert_after";

    /// <summary>The action the Delete key runs on the selected handle, when the target offers it.</summary>
    public const string DeleteId = "delete";
}

public enum ViewportHandleEditOutcome
{
    Committed,
    Cancelled,
}

/// <summary>
/// A shared asset edited through handles. <paramref name="Acquire"/> returns a counted hold on <paramref name="Asset"/>,
/// released by its <see cref="IDisposable.Dispose"/>.
/// </summary>
public sealed record ViewportSharedAsset(Guid AssetId, string Name, object Asset, Func<IDisposable> Acquire);
