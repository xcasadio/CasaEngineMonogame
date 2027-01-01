using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The grid on which a sprite drawn with the screen texel snap (ADR-0301) picks its texels: the screen position, in pixels of
/// the viewport from its top-left corner, of the top-left corner of the first texel of the source rectangle, and the size of
/// one texel on the screen. The values are rounded to a fixed grid (<see cref="OriginStep"/>, <see cref="TexelSizeStep"/>), so
/// that two sprites whose exact grids are equal but are computed through different matrices get the same values, and so
/// pick the same texel at every pixel.
/// The world matrices of the scene are products of single-precision matrices: far from the origin of the world, the product
/// rounds the translation of each layer on its own, which moves its grid by a few hundredths of a pixel for a layer far from
/// the camera (0.04 pixel at 5000 units, measured by <c>ScreenTexelSnapGpuTests</c>) and by tenths of a pixel for a small layer
/// close to it. The view has the same flaw: inverted in single precision, its translation is rounded to about 3e-5 units at 421
/// units from the origin, an error that is the same in units for every sprite but not in pixels: it moved the grid of a layer
/// 0.125 unit in front of the camera by a quarter of a pixel and its texel size by 1/1024 (measured in a consumer project). So,
/// for a sprite owned by a <see cref="SceneComponent"/>, the chain of the sprite and the chain of the camera are multiplied again
/// in double precision from their single-precision local matrices, which are exact, and the camera's is inverted in double
/// precision. The steps stay coarse for the other owners. An origin rounded to a quarter of a pixel moves the picture by at
/// most an eighth of a pixel.
/// </summary>
internal static class ScreenTexelGrid
{
    /// <summary>The origin is rounded to this fraction of a pixel.</summary>
    internal const double OriginStep = 1.0 / 4.0;

    /// <summary>
    /// The size of a texel is rounded to this fraction of a pixel. The size is a difference of two projections of the same
    /// matrix, so the error of its translation cancels out; what remains is far below this step.
    /// </summary>
    internal const double TexelSizeStep = 1.0 / 1024.0;

    /// <summary>
    /// Largest distance, in pixels, between a projected corner and the place an axis-aligned, evenly scaled grid gives it.
    /// Beyond it the sprite is rotated about the view axis, tilted or bent by the perspective, and has no screen grid.
    /// </summary>
    internal const double Tolerance = 1.0 / 64.0;

    /// <summary>
    /// Computes the grid of a sprite entry. <paramref name="world"/> is the world matrix of the entry, whose unit quad,
    /// from (-0.5, -0.5) to (0.5, 0.5) with y up, holds the source rectangle of <paramref name="sourceWidth"/> by
    /// <paramref name="sourceHeight"/> texels, its top-left texel at the local corner (-0.5, 0.5).
    /// </summary>
    /// <returns>False when the projected quad is not an axis-aligned rectangle with a constant texel size, when a corner
    /// lies behind the camera, or when the sizes are not positive: the entry then has no screen grid.</returns>
    internal static bool TryCompute(in Matrix world, in Matrix viewProjection, int viewportWidth, int viewportHeight,
        int sourceWidth, int sourceHeight, out Vector2 origin, out Vector2 texelSize)
    {
        origin = default;
        texelSize = default;
        if (viewportWidth <= 0 || viewportHeight <= 0 || sourceWidth <= 0 || sourceHeight <= 0)
        {
            return false;
        }

        var transform = Matrix4d.From(world * viewProjection);
        return TryCompute(in transform, viewportWidth, viewportHeight, sourceWidth, sourceHeight, out origin, out texelSize);
    }

    /// <summary>
    /// Computes the grid of a sprite entry whose world matrix is <paramref name="quad"/> times the
    /// <see cref="SceneComponent.WorldMatrixWithScale"/> of <paramref name="owner"/>, with the whole chain multiplied in double
    /// precision from the single-precision local matrices. The view is the inverse, in double precision, of the
    /// <see cref="SceneComponent.WorldMatrixNoScale"/> of <paramref name="camera"/>, when the camera is given and that inverse
    /// is <paramref name="view"/> up to single-precision rounding; otherwise <paramref name="view"/> itself. A camera track
    /// sampled at render time supplies the local matrix used in the reconstruction.
    /// </summary>
    internal static bool TryCompute(SceneComponent owner, in Matrix quad, CameraComponent camera, in Matrix view, in Matrix projection,
        int viewportWidth, int viewportHeight, int sourceWidth, int sourceHeight, out Vector2 origin, out Vector2 texelSize)
        => TryCompute(owner, in quad, Vector3.Zero, camera, in view, in projection, viewportWidth, viewportHeight, sourceWidth, sourceHeight,
            out origin, out texelSize);

    /// <summary>The same for an entry drawn <paramref name="shift"/> away from its owner, in the world: a parallax layer (ADR-0612).</summary>
    internal static bool TryCompute(SceneComponent owner, in Matrix quad, Vector3 shift, CameraComponent camera, in Matrix view,
        in Matrix projection, int viewportWidth, int viewportHeight, int sourceWidth, int sourceHeight, out Vector2 origin, out Vector2 texelSize)
    {
        origin = default;
        texelSize = default;
        if (viewportWidth <= 0 || viewportHeight <= 0 || sourceWidth <= 0 || sourceHeight <= 0)
        {
            return false;
        }

        var transform = Matrix4d.From(quad);
        AppendWorld(owner, ref transform);
        transform.M41 += shift.X;
        transform.M42 += shift.Y;
        transform.M43 += shift.Z;
        transform = Matrix4d.Multiply(in transform, ViewOf(camera, in view));
        transform = Matrix4d.Multiply(in transform, Matrix4d.From(projection));
        return TryCompute(in transform, viewportWidth, viewportHeight, sourceWidth, sourceHeight, out origin, out texelSize);
    }

    /// <summary>Multiplies <paramref name="transform"/> by the world matrix of <paramref name="component"/>, in the order of
    /// <see cref="SceneComponent.WorldMatrixWithScale"/>: the local matrix, the bone of an attachment, then the world of
    /// <see cref="SceneComponent.SpatialParent"/>. An attachment under a world rule enters as one block, its world matrix in
    /// single precision, which holds all that is above it (ADR-0547).</summary>
    private static void AppendWorld(SceneComponent component, ref Matrix4d transform)
    {
        var attachment = component as BoneAttachmentComponent;
        if (attachment is { AbsoluteRotation: true } or { AbsoluteScale: true })
        {
            transform = Matrix4d.Multiply(in transform, Matrix4d.From(attachment.WorldMatrixWithScale));
            return;
        }

        transform = Matrix4d.Multiply(in transform, Matrix4d.From(component.LocalTransform.LocalMatrixWithScale));
        if (attachment != null)
        {
            transform = Matrix4d.Multiply(in transform, Matrix4d.From(attachment.GetBoneMatrix(withScale: true)));
        }

        if (component.SpatialParent is { } parent)
        {
            AppendWorld(parent, ref transform);
        }
    }

    /// <summary>Multiplies <paramref name="transform"/> by the world matrix without scale of <paramref name="component"/>, in the
    /// order of <see cref="SceneComponent.WorldMatrixNoScale"/>, an attachment as in <see cref="AppendWorld"/>.</summary>
    private static void AppendWorldNoScale(SceneComponent component, ref Matrix4d transform)
    {
        var attachment = component as BoneAttachmentComponent;
        if (attachment is { AbsoluteRotation: true } or { AbsoluteScale: true })
        {
            transform = Matrix4d.Multiply(in transform, Matrix4d.From(attachment.WorldMatrixNoScale));
            return;
        }

        var local = component.TryGetPresentedLocalMatrix(out var presented) ? presented : component.LocalTransform.LocalMatrixNoScale;
        transform = Matrix4d.Multiply(in transform, Matrix4d.From(local));
        if (attachment != null)
        {
            transform = Matrix4d.Multiply(in transform, Matrix4d.From(attachment.GetBoneMatrix(withScale: false)));
        }

        if (component.SpatialParent is { } parent)
        {
            AppendWorldNoScale(parent, ref transform);
        }
    }

    /// <summary>
    /// The view in double precision: the inverse of the camera's world matrix without scale (the view of a perspective
    /// camera, <c>PerspectiveCameraComponent.ComputeViewMatrix</c>). It is kept only if it is the single-precision
    /// <paramref name="view"/> up to its rounding, so that a camera whose view is built otherwise keeps its own.
    /// </summary>
    private static Matrix4d ViewOf(CameraComponent camera, in Matrix view)
    {
        var fallback = Matrix4d.From(view);
        if (camera == null)
        {
            return fallback;
        }

        var world = Matrix4d.Identity;
        AppendWorldNoScale(camera, ref world);
        if (!Matrix4d.TryInvertAffine(in world, out var inverse) || !Matrix4d.AreClose(in inverse, in fallback, ViewAgreement))
        {
            return fallback;
        }

        return inverse;
    }

    /// <summary>
    /// Largest difference, relative to the size of the values, between the view rebuilt in double precision and the view of the
    /// frame for the rebuilt one to be used: well above single-precision rounding, well below any other way to build a view.
    /// </summary>
    private const double ViewAgreement = 1e-4;

    private static bool TryCompute(in Matrix4d transform, int viewportWidth, int viewportHeight, int sourceWidth, int sourceHeight,
        out Vector2 origin, out Vector2 texelSize)
    {
        origin = default;
        texelSize = default;
        if (!TryProject(in transform, -0.5, 0.5, viewportWidth, viewportHeight, out var x0, out var y0)
            || !TryProject(in transform, -0.5 + 1.0 / sourceWidth, 0.5, viewportWidth, viewportHeight, out var xu, out var yu)
            || !TryProject(in transform, -0.5, 0.5 - 1.0 / sourceHeight, viewportWidth, viewportHeight, out var xv, out var yv)
            || !TryProject(in transform, 0.5, -0.5, viewportWidth, viewportHeight, out var x1, out var y1))
        {
            return false;
        }

        var sizeX = xu - x0;
        var sizeY = yv - y0;
        if (Math.Abs(sizeX) < TexelSizeStep || Math.Abs(sizeY) < TexelSizeStep)
        {
            return false;
        }

        // One texel along u moves only x, one along v only y, and the far corner is where a constant texel size puts it.
        if (Math.Abs(yu - y0) > Tolerance || Math.Abs(xv - x0) > Tolerance
            || Math.Abs(x0 + sizeX * sourceWidth - x1) > Tolerance || Math.Abs(y0 + sizeY * sourceHeight - y1) > Tolerance)
        {
            return false;
        }

        origin = new Vector2((float)RoundTo(x0, OriginStep), (float)RoundTo(y0, OriginStep));
        texelSize = new Vector2((float)RoundTo(sizeX, TexelSizeStep), (float)RoundTo(sizeY, TexelSizeStep));
        return true;
    }

    private static bool TryProject(in Matrix4d m, double x, double y, int viewportWidth, int viewportHeight,
        out double screenX, out double screenY)
    {
        // Row vector (x, y, 0, 1) times the matrix, in double precision.
        var clipX = x * m.M11 + y * m.M21 + m.M41;
        var clipY = x * m.M12 + y * m.M22 + m.M42;
        var clipW = x * m.M14 + y * m.M24 + m.M44;
        if (clipW <= 1e-9)
        {
            screenX = 0;
            screenY = 0;
            return false;
        }

        screenX = (clipX / clipW + 1.0) * 0.5 * viewportWidth;
        screenY = (1.0 - clipY / clipW) * 0.5 * viewportHeight;
        return true;
    }

    private static double RoundTo(double value, double step)
    {
        return Math.Round(value / step, MidpointRounding.AwayFromZero) * step;
    }

    /// <summary>A 4 x 4 matrix in double precision, with the layout and the row-vector convention of <see cref="Matrix"/>.</summary>
    private struct Matrix4d
    {
        public double M11, M12, M13, M14, M21, M22, M23, M24, M31, M32, M33, M34, M41, M42, M43, M44;

        public static Matrix4d Identity => new() { M11 = 1, M22 = 1, M33 = 1, M44 = 1 };

        /// <summary>True when every element of <paramref name="a"/> is within <paramref name="tolerance"/> times (1 + the
        /// magnitude of the corresponding element of <paramref name="b"/>).</summary>
        public static bool AreClose(in Matrix4d a, in Matrix4d b, double tolerance)
        {
            return Close(a.M11, b.M11) && Close(a.M12, b.M12) && Close(a.M13, b.M13) && Close(a.M14, b.M14)
                   && Close(a.M21, b.M21) && Close(a.M22, b.M22) && Close(a.M23, b.M23) && Close(a.M24, b.M24)
                   && Close(a.M31, b.M31) && Close(a.M32, b.M32) && Close(a.M33, b.M33) && Close(a.M34, b.M34)
                   && Close(a.M41, b.M41) && Close(a.M42, b.M42) && Close(a.M43, b.M43) && Close(a.M44, b.M44);

            bool Close(double x, double y) => Math.Abs(x - y) <= tolerance * (1.0 + Math.Abs(y));
        }

        /// <summary>Inverts an affine matrix (last column 0, 0, 0, 1): the 3 x 3 block by its cofactors, then the translation.</summary>
        public static bool TryInvertAffine(in Matrix4d m, out Matrix4d inverse)
        {
            inverse = default;
            if (m.M14 != 0 || m.M24 != 0 || m.M34 != 0 || m.M44 != 1)
            {
                return false;
            }

            var c11 = m.M22 * m.M33 - m.M23 * m.M32;
            var c12 = m.M23 * m.M31 - m.M21 * m.M33;
            var c13 = m.M21 * m.M32 - m.M22 * m.M31;
            var determinant = m.M11 * c11 + m.M12 * c12 + m.M13 * c13;
            if (Math.Abs(determinant) < 1e-12)
            {
                return false;
            }

            var d = 1.0 / determinant;
            var i11 = c11 * d;
            var i12 = (m.M13 * m.M32 - m.M12 * m.M33) * d;
            var i13 = (m.M12 * m.M23 - m.M13 * m.M22) * d;
            var i21 = c12 * d;
            var i22 = (m.M11 * m.M33 - m.M13 * m.M31) * d;
            var i23 = (m.M13 * m.M21 - m.M11 * m.M23) * d;
            var i31 = c13 * d;
            var i32 = (m.M12 * m.M31 - m.M11 * m.M32) * d;
            var i33 = (m.M11 * m.M22 - m.M12 * m.M21) * d;
            inverse = new Matrix4d
            {
                M11 = i11, M12 = i12, M13 = i13,
                M21 = i21, M22 = i22, M23 = i23,
                M31 = i31, M32 = i32, M33 = i33,
                M41 = -(m.M41 * i11 + m.M42 * i21 + m.M43 * i31),
                M42 = -(m.M41 * i12 + m.M42 * i22 + m.M43 * i32),
                M43 = -(m.M41 * i13 + m.M42 * i23 + m.M43 * i33),
                M44 = 1,
            };
            return true;
        }

        public static Matrix4d From(in Matrix m)
        {
            return new Matrix4d
            {
                M11 = m.M11, M12 = m.M12, M13 = m.M13, M14 = m.M14,
                M21 = m.M21, M22 = m.M22, M23 = m.M23, M24 = m.M24,
                M31 = m.M31, M32 = m.M32, M33 = m.M33, M34 = m.M34,
                M41 = m.M41, M42 = m.M42, M43 = m.M43, M44 = m.M44,
            };
        }

        public static Matrix4d Multiply(in Matrix4d a, in Matrix4d b)
        {
            return new Matrix4d
            {
                M11 = a.M11 * b.M11 + a.M12 * b.M21 + a.M13 * b.M31 + a.M14 * b.M41,
                M12 = a.M11 * b.M12 + a.M12 * b.M22 + a.M13 * b.M32 + a.M14 * b.M42,
                M13 = a.M11 * b.M13 + a.M12 * b.M23 + a.M13 * b.M33 + a.M14 * b.M43,
                M14 = a.M11 * b.M14 + a.M12 * b.M24 + a.M13 * b.M34 + a.M14 * b.M44,
                M21 = a.M21 * b.M11 + a.M22 * b.M21 + a.M23 * b.M31 + a.M24 * b.M41,
                M22 = a.M21 * b.M12 + a.M22 * b.M22 + a.M23 * b.M32 + a.M24 * b.M42,
                M23 = a.M21 * b.M13 + a.M22 * b.M23 + a.M23 * b.M33 + a.M24 * b.M43,
                M24 = a.M21 * b.M14 + a.M22 * b.M24 + a.M23 * b.M34 + a.M24 * b.M44,
                M31 = a.M31 * b.M11 + a.M32 * b.M21 + a.M33 * b.M31 + a.M34 * b.M41,
                M32 = a.M31 * b.M12 + a.M32 * b.M22 + a.M33 * b.M32 + a.M34 * b.M42,
                M33 = a.M31 * b.M13 + a.M32 * b.M23 + a.M33 * b.M33 + a.M34 * b.M43,
                M34 = a.M31 * b.M14 + a.M32 * b.M24 + a.M33 * b.M34 + a.M34 * b.M44,
                M41 = a.M41 * b.M11 + a.M42 * b.M21 + a.M43 * b.M31 + a.M44 * b.M41,
                M42 = a.M41 * b.M12 + a.M42 * b.M22 + a.M43 * b.M32 + a.M44 * b.M42,
                M43 = a.M41 * b.M13 + a.M42 * b.M23 + a.M43 * b.M33 + a.M44 * b.M43,
                M44 = a.M41 * b.M14 + a.M42 * b.M24 + a.M43 * b.M34 + a.M44 * b.M44,
            };
        }
    }
}
