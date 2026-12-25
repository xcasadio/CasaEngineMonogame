using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>What a capture is drawn with (ADR-0413): the matrices of its image and the eye it is seen from.</summary>
/// <param name="Frame">
/// The rectangle the image covers, as a world matrix: origin at its centre, x to the right of the image, y to its top, z towards the
/// viewer, in world units. A flat panel of the size of the rectangle placed there covers the captured pixels in the source view.
/// </param>
/// <param name="LightEye">The eye the lights are ranked from: that of the source view without the shakes of its camera (ADR-0417), as the view ranks them.</param>
internal readonly record struct SceneCaptureShot(Matrix View, Matrix Projection, Vector3 Eye, Matrix Frame, Vector3 LightEye);
