using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>What a key of a movement action holds.</summary>
public enum CutsceneMovementKeyKind
{
    /// <summary>A point of a <c>FollowPath</c>.</summary>
    Point,

    /// <summary>A key of the position track of an <c>AnimateTransform</c>.</summary>
    Position,

    /// <summary>A key of the rotation track of an <c>AnimateTransform</c>.</summary>
    Rotation,

    /// <summary>A key of the scale track of an <c>AnimateTransform</c>.</summary>
    Scale,
}

/// <summary>
/// One key of a movement action (ADR-0638): its action, its kind and its index among the keys of that kind, so that it still
/// names the same key after the views of the document are built again.
/// </summary>
public readonly record struct CutsceneMovementKey(CutsceneActionData Action, CutsceneMovementKeyKind Kind, int Index)
{
    /// <summary>True when the action still has a key of this kind at this index.</summary>
    public bool Exists
    {
        get
        {
            if (Index < 0)
            {
                return false;
            }

            if (Action is FollowPathCutsceneActionData path)
            {
                return Kind == CutsceneMovementKeyKind.Point && Index < path.Points.Count;
            }

            if (Action is not AnimateTransformCutsceneActionData animate || Kind == CutsceneMovementKeyKind.Point)
            {
                return false;
            }

            var property = Kind switch
            {
                CutsceneMovementKeyKind.Position => VisualEffectProperty.Position,
                CutsceneMovementKeyKind.Rotation => VisualEffectProperty.Rotation,
                _ => VisualEffectProperty.Scale,
            };
            var track = EffectTrackEditing.Find(animate.Tracks, property);
            return track != null && Index < track.Keys.Count;
        }
    }
}
