
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Engine.Geometry;

public class Shape2dCompound : Shape2d, IEquatable<Shape2dCompound>
{
    public List<Shape2d> Shapes { get; } = new();

    public override BoundingBox BoundingBox
    {
        get
        {
            var boundingBox = new BoundingBox();

            foreach (var shape in Shapes)
            {
                boundingBox.ExpandBy(shape.BoundingBox);
            }

            return boundingBox;
        }
    }

    public Shape2dCompound() : base(Shape2dType.Compound)
    {

    }

    public override void Load(JObject element)
        => throw new InvalidDataException("A compound shape has no saved data: it cannot be read from a file (ADR-0534).");
    public bool Equals(Shape2dCompound other)
    {
        if (ReferenceEquals(null, other))
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return Shapes.Equals(other.Shapes);
    }

    public override bool Equals(object obj)
    {
        if (ReferenceEquals(null, obj))
        {
            return false;
        }

        if (ReferenceEquals(this, obj))
        {
            return true;
        }

        if (obj.GetType() != GetType())
        {
            return false;
        }

        return Equals((Shape2dCompound)obj);
    }

    public override int GetHashCode()
    {
        return Shapes.GetHashCode();
    }

}