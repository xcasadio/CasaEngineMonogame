using CasaEngine.Framework.Scene.Spatial.Octree;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// Boxes with a zero extent on an axis, lying exactly on a split plane of an octree node. Neighbouring children share
/// their faces and containment is inclusive, so such a box fits in several children. The octree keeps it in a single
/// child: the one on the "greater or equal" side of the node centre, on each axis, using the centre of the box.
/// </summary>
public sealed class OctreeSplitPlaneTests
{
    private const float RootHalfSize = 100000f;
    private const int MaxChildren = 64;

    private static Octree<string> CreateWorldSizedOctree()
    {
        return new Octree<string>(new BoundingBox(Vector3.One * -RootHalfSize, Vector3.One * RootHalfSize), MaxChildren);
    }

    // Small boxes away from every split plane of the root, all in the (-, -, -) child.
    private static void AddFillers(Octree<string> octree, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var min = new Vector3(-1000f - (i * 2f), -1000f, -1000f);
            octree.AddItem(new BoundingBox(min, min + Vector3.One), "filler" + i);
        }
    }

    // Bounds of the root child on the given side of each axis (+1 or -1).
    private static BoundingBox RootChildBounds(int sideX, int sideY, int sideZ)
    {
        var min = new Vector3(sideX > 0 ? 0f : -RootHalfSize, sideY > 0 ? 0f : -RootHalfSize, sideZ > 0 ? 0f : -RootHalfSize);
        return new BoundingBox(min, min + Vector3.One * RootHalfSize);
    }

    private static int CountItems(Octree<string> octree, string item)
    {
        var count = 0;
        foreach (var octreeItem in octree.CurrentRoot.GetAllOctreeItems())
        {
            if (octreeItem.Item == item)
            {
                count++;
            }
        }

        return count;
    }

    private static void AssertFoundOnce(Octree<string> octree, string item, BoundingBox bounds)
    {
        Assert.Equal(1, CountItems(octree, item));

        var all = new List<string>();
        octree.GetAllContainedObjects(all);
        Assert.Single(all, item);

        var center = bounds.GetCenter();
        var boxQuery = new List<string>();
        octree.GetContainedObjects(new BoundingBox(center - Vector3.One * 50f, center + Vector3.One * 50f), boxQuery);
        Assert.Single(boxQuery, item);

        // Camera above the box, looking down at it.
        var view = Matrix.CreateLookAt(center + new Vector3(0f, 50f, 0f), center, Vector3.UnitZ);
        var projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, 1f, 1000f);
        var frustumQuery = new List<string>();
        octree.GetContainedObjects(new BoundingFrustum(view * projection), frustumQuery);
        Assert.Single(frustumQuery, item);
    }

    public static TheoryData<Vector3, Vector3, int, int, int> FlatBoxes => new()
    {
        // Flat in Y on y = 0, the case found in a loaded world.
        { new Vector3(10f, 0f, 10f), new Vector3(20f, 0f, 20f), 1, 1, 1 },
        { new Vector3(-20f, 0f, 10f), new Vector3(-10f, 0f, 20f), -1, 1, 1 },
        // Flat in X on x = 0.
        { new Vector3(0f, -20f, -20f), new Vector3(0f, -10f, -10f), 1, -1, -1 },
        // Flat in Z on z = 0.
        { new Vector3(10f, -20f, 0f), new Vector3(20f, -10f, 0f), 1, -1, 1 },
        // A point at the centre of the root, contained by the eight children.
        { Vector3.Zero, Vector3.Zero, 1, 1, 1 },
    };

    [Theory]
    [MemberData(nameof(FlatBoxes))]
    public void Split_triggered_by_a_flat_box_places_it_on_the_greater_or_equal_side(Vector3 min, Vector3 max, int sideX, int sideY, int sideZ)
    {
        var octree = CreateWorldSizedOctree();
        AddFillers(octree, MaxChildren);
        var bounds = new BoundingBox(min, max);

        var octreeItem = octree.AddItem(bounds, "flat");

        Assert.Equal(8, octree.CurrentRoot.Children.Length);
        Assert.Same(octree.CurrentRoot, octreeItem.Container.Parent);
        Assert.Equal(RootChildBounds(sideX, sideY, sideZ), octreeItem.Container.Bounds);
        AssertFoundOnce(octree, "flat", bounds);
    }

    [Theory]
    [MemberData(nameof(FlatBoxes))]
    public void Flat_box_added_to_a_split_node_goes_to_the_greater_or_equal_side(Vector3 min, Vector3 max, int sideX, int sideY, int sideZ)
    {
        var octree = CreateWorldSizedOctree();
        AddFillers(octree, MaxChildren + 1);
        Assert.Equal(8, octree.CurrentRoot.Children.Length);
        var bounds = new BoundingBox(min, max);

        var octreeItem = octree.AddItem(bounds, "flat");

        Assert.Same(octree.CurrentRoot, octreeItem.Container.Parent);
        Assert.Equal(RootChildBounds(sideX, sideY, sideZ), octreeItem.Container.Bounds);
        AssertFoundOnce(octree, "flat", bounds);
    }

    [Theory]
    [MemberData(nameof(FlatBoxes))]
    public void Flat_box_pushed_to_children_on_split_goes_to_the_greater_or_equal_side(Vector3 min, Vector3 max, int sideX, int sideY, int sideZ)
    {
        var octree = CreateWorldSizedOctree();
        var bounds = new BoundingBox(min, max);
        var octreeItem = octree.AddItem(bounds, "flat");
        AddFillers(octree, MaxChildren);

        Assert.Equal(8, octree.CurrentRoot.Children.Length);
        Assert.Same(octree.CurrentRoot, octreeItem.Container.Parent);
        Assert.Equal(RootChildBounds(sideX, sideY, sideZ), octreeItem.Container.Bounds);
        AssertFoundOnce(octree, "flat", bounds);
    }

    [Theory]
    [MemberData(nameof(FlatBoxes))]
    public void Flat_box_moved_inside_a_split_node_goes_to_the_greater_or_equal_side(Vector3 min, Vector3 max, int sideX, int sideY, int sideZ)
    {
        var octree = CreateWorldSizedOctree();
        AddFillers(octree, MaxChildren + 1);
        // Straddles the split planes of the root: stays in the root.
        var octreeItem = octree.AddItem(new BoundingBox(Vector3.One * -30f, Vector3.One * 30f), "flat");
        Assert.Same(octree.CurrentRoot, octreeItem.Container);
        var bounds = new BoundingBox(min, max);

        octree.MoveItem(octreeItem, bounds);

        Assert.Same(octree.CurrentRoot, octreeItem.Container.Parent);
        Assert.Equal(RootChildBounds(sideX, sideY, sideZ), octreeItem.Container.Bounds);
        AssertFoundOnce(octree, "flat", bounds);
    }

    [Fact]
    public void Resize_triggered_by_a_flat_box_on_the_new_split_plane_places_it_on_the_greater_or_equal_side()
    {
        var octree = new Octree<string>(new BoundingBox(-Vector3.One, Vector3.One), MaxChildren);
        var bounds = new BoundingBox(new Vector3(1.5f, 1f, 1.5f), new Vector3(2.5f, 1f, 2.5f));

        var octreeItem = octree.AddItem(bounds, "flat");

        // The grown root is [-1, 3] on each axis: its split planes are at 1, and the box lies on y = 1.
        Assert.Equal(new BoundingBox(-Vector3.One, Vector3.One * 3f), octree.CurrentRoot.Bounds);
        Assert.Same(octree.CurrentRoot, octreeItem.Container.Parent);
        Assert.Equal(new BoundingBox(Vector3.One, Vector3.One * 3f), octreeItem.Container.Bounds);
        AssertFoundOnce(octree, "flat", bounds);
    }

    // Splits a one-item root [min, max] on each axis and returns its children.
    private static OctreeNode<string>[] SplitRootChildren(float min, float max)
    {
        var octree = new Octree<string>(new BoundingBox(Vector3.One * min, Vector3.One * max), 1);
        octree.AddItem(new BoundingBox(Vector3.One * min, Vector3.One * min), "low corner");
        octree.AddItem(new BoundingBox(Vector3.One * max, Vector3.One * max), "high corner");
        return octree.CurrentRoot.Children;
    }

    [Fact]
    public void Flat_box_in_a_rounded_face_gap_goes_to_the_child_that_contains_it()
    {
        // The children's faces are computed (centre -/+ quarter, then -/+ quarter again) and may be rounded away from the
        // node centre. Search a root where a flat box next to the centre in Y fits only in the child its centre does not
        // pick; the octree must then keep the child that contains it.
        for (var i = 1; i < 200000; i++)
        {
            var min = (i * 1.37f) - 5000f;
            var max = min + 3.3f + (i * 0.917f);
            var rootBounds = new BoundingBox(Vector3.One * min, Vector3.One * max);
            var center = rootBounds.GetCenter().Y;
            var children = SplitRootChildren(min, max);
            var lower = children[0].Bounds;
            var upper = children[2].Bounds;

            foreach (var y in new[] { MathF.BitDecrement(center), center, MathF.BitIncrement(center) })
            {
                var inLower = y <= lower.Max.Y;
                var inUpper = y >= upper.Min.Y;
                var picksUpper = y >= center;
                if ((picksUpper && inUpper) || (!picksUpper && inLower) || (!inLower && !inUpper))
                {
                    continue;
                }

                // One item per node; the first item sits in the opposite corner child so the flat box is alone in its child.
                var octree = new Octree<string>(rootBounds, 1);
                octree.AddItem(new BoundingBox(Vector3.One * max, Vector3.One * max), "high corner");
                var corner = new Vector3(lower.Min.X, y, lower.Min.Z);
                var bounds = new BoundingBox(corner, corner);

                var octreeItem = octree.AddItem(bounds, "flat");

                Assert.Same(octree.CurrentRoot, octreeItem.Container.Parent);
                Assert.Equal(inLower ? lower : upper, octreeItem.Container.Bounds);
                return;
            }
        }

        Assert.Fail("No root with a rounded face gap was found: the test needs other bounds.");
    }
}
