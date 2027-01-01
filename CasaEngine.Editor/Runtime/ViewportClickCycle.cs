using System.Collections.Generic;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The series of plain clicks at one place (ADR-0592): each gives the object behind the one of the click before, the
/// nearest again after the farthest. It keeps the pointer and the camera of the first click, so the pointer cannot drift.
/// </summary>
internal struct ViewportClickCycle
{
    private Vector2 _firstPointer;
    private Matrix _view;
    private Matrix _projection;
    private ITransformableObject _given;

    public void Reset() => _given = null;

    /// <summary>
    /// The index in <paramref name="under"/> of the object a plain click gives, -1 with nothing under the pointer.
    /// <paramref name="onlySelected"/> is the object selected alone, or null. <paramref name="threshold"/> is the pointer
    /// movement, in pixels, from which a click is at another place. <paramref name="again"/> is true when the click gives the
    /// object the click before gave.
    /// </summary>
    public int Next(
        IReadOnlyList<ITransformableObject> under,
        Vector2 pointer,
        in ViewportPickView view,
        float threshold,
        ITransformableObject onlySelected,
        out bool again)
    {
        int previous = -1;
        if (_given != null
            && ReferenceEquals(_given, onlySelected)
            && Vector2.Distance(pointer, _firstPointer) < threshold
            && view.View == _view
            && view.Projection == _projection)
        {
            for (int index = 0; index < under.Count && previous < 0; index++)
            {
                if (ReferenceEquals(under[index], _given))
                {
                    previous = index;
                }
            }
        }

        if (under.Count == 0)
        {
            again = false;
            _given = null;
            return -1;
        }

        if (previous < 0)
        {
            _firstPointer = pointer;
            _view = view.View;
            _projection = view.Projection;
        }

        int next = previous < 0 ? 0 : (previous + 1) % under.Count;
        again = previous >= 0 && next == previous;
        _given = under[next];
        return next;
    }
}
