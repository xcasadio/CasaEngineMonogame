using CasaEngine.Engine.Physics;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>Covers the stateful move query of <see cref="TriangleMeshCollisionField"/>: locating, sliding, pushing.</summary>
public class TriangleMeshCollisionFieldMoverTests
{
    [Fact]
    public void Locating_from_any_hint_finds_a_triangle_containing_the_point()
    {
        var mesh = CollisionTriangleMeshGridTests.CreateJitteredGrid(10, seed: 5);
        var field = new TriangleMeshCollisionField(mesh);
        var random = new Random(11);

        for (var i = 0; i < 2000; i++)
        {
            var a = (float)(random.NextDouble() * 10.0);
            var b = (float)(random.NextDouble() * 10.0);
            var hint = random.Next(-1, mesh.TriangleCount);

            var found = field.Locate(new Vector3(a, 0f, b), hint);

            Assert.True(found >= 0);
            Assert.True(mesh.ContainsHorizontal(found, a, b, mesh.Tolerance));
        }
    }

    [Fact]
    public void Locating_without_a_hint_matches_the_index_and_off_field_points_find_nothing()
    {
        var mesh = CollisionTriangleMeshGridTests.CreateJitteredGrid(6, seed: 8);
        var field = new TriangleMeshCollisionField(mesh);
        var inside = new Vector3(2.5f, 0f, 3.5f);

        Assert.Equal(mesh.FindTriangle(inside), field.Locate(inside, -1));
        Assert.Equal(-1, field.Locate(new Vector3(-1f, 0f, 3f), 4));
        Assert.Equal(-1, field.Locate(new Vector3(float.NaN, 0f, 3f), 4));
    }

    [Fact]
    public void A_hint_containing_the_point_is_kept_on_a_shared_edge()
    {
        var field = new TriangleMeshCollisionField(CollisionTriangleMeshTests.CreateSquare());
        var onDiagonal = new Vector3(0.5f, 0f, 0.5f);

        Assert.Equal(1, field.Locate(onDiagonal, 1));
        Assert.Equal(0, field.Locate(onDiagonal, -1));
        Assert.Equal(1, field.Locate(new Vector3(0.2f, 0f, 0.8f), 0));
    }
}
