using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Application.Components.DebugTools
{
    /// <summary>
    /// Where and at which scale the unit lines of the 3d grid are drawn (ADR-0275): the spacing between two lines and
    /// the origin of the grid in the world.
    /// </summary>
    public readonly struct GridPlacement
    {
        /// <summary>The grid of the fixed world: spacing 1, at the origin.</summary>
        public static readonly GridPlacement Default = new(1.0f, Vector3.Zero);

        public GridPlacement(float spacing, Vector3 origin)
        {
            Spacing = spacing;
            Origin = origin;
        }

        /// <summary>Distance between two lines, in world units.</summary>
        public float Spacing { get; }

        /// <summary>World position of the centre of the grid.</summary>
        public Vector3 Origin { get; }

        /// <summary>The world matrix that scales the unit lines to <see cref="Spacing"/> and moves them to <see cref="Origin"/>.</summary>
        public Matrix ToWorldMatrix()
        {
            return Matrix.CreateScale(Spacing) * Matrix.CreateTranslation(Origin);
        }
    }
}
