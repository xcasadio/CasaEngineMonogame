using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Transform;

/// <summary>
/// Runtime-owned transform contract that editor tooling moves objects through, without the runtime depending on the editor.
/// </summary>
public interface ITransformableObject
{
    Vector3 Position { get; set; }
    Vector3 Scale { get; set; }
    Quaternion Orientation { get; set; }
    Vector3 Forward { get; }
    Vector3 Up { get; }
    BoundingBox BoundingBox { get; }
}