using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>The flat spatial index (ADR-0574): what a query keeps, the places entities keep in it, and what it refuses.</summary>
public sealed class FlatWorldSpatialIndexTests
{
    private readonly FlatWorldSpatialIndex _index = new();

    private static Entity NewEntity(string name = "entity") => new() { Name = name };

    private static BoundingBox Box(Vector3 center, float half = 1f) => new(center - new Vector3(half), center + new Vector3(half));

    // Looks along -Z from (0, 0, 10), 2 units wide and high.
    private static BoundingFrustum NarrowView()
    {
        var view = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
        return new BoundingFrustum(view * Matrix.CreateOrthographic(2f, 2f, 1f, 100f));
    }

    private List<Entity> Query(BoundingFrustum frustum, Func<Entity, bool> filter = null)
    {
        var results = new List<Entity>();
        _index.Query(frustum, results, filter);
        return results;
    }

    private List<Entity> Query(BoundingBox bounds)
    {
        var results = new List<Entity>();
        _index.Query(bounds, results);
        return results;
    }

    [Fact]
    public void ABoxWithAnyNumbers_IsKeptByAQueryThatTouchesItsVeryEdge()
    {
        var random = new Random(20261231);
        var missed = 0;

        for (int step = 0; step < 2000; step++)
        {
            // Large boxes with fractions: neither the centre nor the half size is exact.
            var scale = MathF.Pow(10f, random.Next(2, 8));
            float Any() => (float)(random.NextDouble() - 0.5) * scale;
            var first = new Vector3(Any(), Any(), Any());
            var second = new Vector3(Any(), Any(), Any());
            var box = new BoundingBox(Vector3.Min(first, second), Vector3.Max(first, second));
            var entity = NewEntity();
            _index.Add(entity, box);

            if (!Query(new BoundingBox(box.Min - new Vector3(scale), box.Min)).Contains(entity)
                || !Query(new BoundingBox(box.Max, box.Max + new Vector3(scale))).Contains(entity))
            {
                missed++;
            }

            Assert.True(_index.Remove(entity));
        }

        Assert.Equal(0, missed);
    }

    [Fact]
    public void RandomOperations_GiveWhatASimpleWalkGives()
    {
        var random = new Random(20261231);
        var expected = new Dictionary<Entity, BoundingBox>();

        // Whole numbers: the centre and the half size of a box are then exact.
        BoundingBox RandomBox()
        {
            var min = new Vector3(random.Next(-200, 200), random.Next(-200, 200), random.Next(-200, 200));
            return new BoundingBox(min, min + new Vector3(random.Next(0, 40), random.Next(0, 40), random.Next(0, 40)));
        }

        for (int step = 0; step < 3000; step++)
        {
            int operation = random.Next(expected.Count == 0 ? 1 : 10);
            if (operation < 4)
            {
                var entity = NewEntity();
                var box = RandomBox();
                _index.Add(entity, box);
                expected.Add(entity, box);
            }
            else
            {
                var entity = expected.Keys.ElementAt(random.Next(expected.Count));
                if (operation < 8)
                {
                    var box = RandomBox();
                    Assert.True(_index.Move(entity, box));
                    expected[entity] = box;
                }
                else
                {
                    Assert.True(_index.Remove(entity));
                    expected.Remove(entity);
                }
            }

            if (step % 50 != 0)
            {
                continue;
            }

            Assert.Equal(expected.Count, _index.Count);

            var eye = new Vector3(random.Next(-300, 300), random.Next(-100, 100), 300f);
            var frustum = new BoundingFrustum(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up)
                                              * Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1.6f, 1f, 450f));
            AssertSame(expected.Where(pair => frustum.Contains(pair.Value) != ContainmentType.Disjoint), Query(frustum));

            var volume = RandomBox();
            volume.Max += new Vector3(100f);
            AssertSame(expected.Where(pair => volume.Intersects(pair.Value)), Query(volume));
        }
    }

    private static void AssertSame(IEnumerable<KeyValuePair<Entity, BoundingBox>> expected, List<Entity> actual)
    {
        var wanted = expected.Select(pair => pair.Key).ToHashSet();
        Assert.Equal(wanted.Count, actual.Count);
        Assert.True(wanted.SetEquals(actual));
    }

    public static TheoryData<Vector3, Vector3> FlatBoxes => new()
    {
        { new Vector3(10f, 0f, 10f), new Vector3(20f, 0f, 20f) },
        { new Vector3(0f, -20f, -20f), new Vector3(0f, -10f, -10f) },
        { new Vector3(10f, -20f, 0f), new Vector3(20f, -10f, 0f) },
        { Vector3.Zero, Vector3.Zero },
    };

    [Theory]
    [MemberData(nameof(FlatBoxes))]
    public void AFlatBox_IsFoundOnce_ByABoxAndByAView(Vector3 min, Vector3 max)
    {
        var flat = NewEntity();
        _index.Add(flat, new BoundingBox(min, max));
        var center = (min + max) * 0.5f;

        Assert.Single(Query(Box(center, 50f)), flat);

        // Camera above the box, looking down at it.
        var view = Matrix.CreateLookAt(center + new Vector3(0f, 50f, 0f), center, Vector3.UnitZ);
        var projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, 1f, 1000f);
        Assert.Single(Query(new BoundingFrustum(view * projection)), flat);
    }

    [Fact]
    public void AThousandZeroBoxesAtOnePoint_AreAllStoredAndFound()
    {
        var point = new Vector3(10f, 10f, 10f);
        for (int i = 0; i < 1000; i++)
        {
            _index.Add(NewEntity(), new BoundingBox(point, point));
        }

        Assert.Equal(1000, _index.Count);
        Assert.Equal(1000, Query(Box(point)).Count);
    }

    [Theory]
    [InlineData(1e9f)]
    [InlineData(-1e9f)]
    [InlineData(1e30f)]
    public void AnEntityVeryFarAway_IsFoundWhereItIs(float position)
    {
        var far = NewEntity();
        var near = NewEntity();
        _index.Add(far, new BoundingBox(new Vector3(position), new Vector3(position)));
        _index.Add(near, Box(Vector3.Zero));

        Assert.Equal(new[] { near }, Query(NarrowView()));
        Assert.Equal(new[] { far }, Query(new BoundingBox(new Vector3(position), new Vector3(position))));
    }

    [Fact]
    public void ABoxOverTheWholeRangeOfTheNumbers_IsKept()
    {
        var huge = NewEntity();
        _index.Add(huge, new BoundingBox(new Vector3(-float.MaxValue), new Vector3(float.MaxValue)));

        Assert.Single(Query(NarrowView()), huge);
        Assert.Single(Query(Box(Vector3.Zero)), huge);
    }

    [Fact]
    public void AnInfiniteFarPlane_HidesNothingInFrontOfTheView()
    {
        var view = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
        var projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, 1f, float.PositiveInfinity);
        var frustum = new BoundingFrustum(view * projection);

        var ahead = NewEntity();
        var aside = NewEntity();
        _index.Add(ahead, Box(new Vector3(0f, 0f, -1000f)));
        _index.Add(aside, Box(new Vector3(1000f, 0f, 0f)));

        Assert.Equal(new[] { ahead }, Query(frustum));
    }

    [Fact]
    public void ABoxTouchingAPlane_IsKept_AndOneJustBeyondIsNot()
    {
        var touching = NewEntity();
        var beyond = NewEntity();
        _index.Add(touching, new BoundingBox(new Vector3(1f, 0f, 0f), new Vector3(3f, 0f, 0f)));
        _index.Add(beyond, new BoundingBox(new Vector3(1.01f, 0f, 0f), new Vector3(3f, 0f, 0f)));

        Assert.Equal(new[] { touching }, Query(NarrowView()));
        Assert.Equal(new[] { touching }, Query(new BoundingBox(new Vector3(-1f), new Vector3(1f))));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(9)]
    [InlineData(63)]
    [InlineData(65)]
    [InlineData(131)]
    public void ACountThatIsNotAMultipleOfEight_IsSearchedToTheEnd(int count)
    {
        var entities = new List<Entity>();
        for (int i = 0; i < count; i++)
        {
            var entity = NewEntity();
            entities.Add(entity);
            _index.Add(entity, Box(Vector3.Zero));
        }

        Assert.Equal(entities, Query(NarrowView()));
    }

    [Fact]
    public void EntitiesThatStay_NeverChangeOrder()
    {
        var entities = Enumerable.Range(0, 20).Select(i => NewEntity("e" + i)).ToList();
        foreach (var entity in entities)
        {
            _index.Add(entity, Box(Vector3.Zero));
        }

        _index.Move(entities[3], Box(Vector3.Zero, 2f));
        _index.Remove(entities[5]);
        _index.Remove(entities[11]);
        var newcomer = NewEntity("newcomer");
        _index.Add(newcomer, Box(Vector3.Zero));

        var found = Query(NarrowView());
        Assert.Equal(19, found.Count);
        Assert.Equal(entities.Where((_, i) => i != 5 && i != 11), found.Where(entity => entity != newcomer));
    }

    [Fact]
    public void TheFilter_LeavesOutWhatItRefuses()
    {
        var kept = NewEntity("kept");
        var refused = NewEntity("refused");
        _index.Add(kept, Box(Vector3.Zero));
        _index.Add(refused, Box(Vector3.Zero));

        Assert.Equal(new[] { kept }, Query(NarrowView(), entity => entity == kept));
    }

    [Fact]
    public void AClearedIndex_CanBeFilledAgain()
    {
        var entity = NewEntity();
        _index.Add(entity, Box(Vector3.Zero));
        _index.Clear();

        Assert.Equal(0, _index.Count);
        Assert.Empty(Query(NarrowView()));
        Assert.False(_index.Remove(entity));

        _index.Add(entity, Box(Vector3.Zero));
        Assert.Single(Query(NarrowView()), entity);
    }

    [Fact]
    public void AnEntityIsStoredOnce_InOneIndexOnly()
    {
        var entity = NewEntity();
        _index.Add(entity, Box(Vector3.Zero));
        var other = new FlatWorldSpatialIndex();

        Assert.Throws<ArgumentException>(() => _index.Add(entity, Box(Vector3.Zero)));
        Assert.Throws<ArgumentException>(() => other.Add(entity, Box(Vector3.Zero)));
        Assert.False(other.Move(entity, Box(Vector3.Zero)));
        Assert.False(other.Remove(entity));

        Assert.True(_index.Remove(entity));
        other.Add(entity, Box(Vector3.Zero));
        Assert.Equal(1, other.Count);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void ABoxThatIsNotFinite_IsRefused(float value)
    {
        var entity = NewEntity();
        var bad = new BoundingBox(new Vector3(value, 0f, 0f), new Vector3(value, 1f, 1f));

        Assert.Throws<ArgumentException>(() => _index.Add(entity, bad));
        Assert.Equal(0, _index.Count);

        _index.Add(entity, Box(Vector3.Zero));
        Assert.Throws<ArgumentException>(() => _index.Move(entity, bad));
        Assert.Single(Query(NarrowView()), entity);
    }

    [Fact]
    public void MovingAndSearching_AllocateNothing()
    {
        var entities = Enumerable.Range(0, 100).Select(_ => NewEntity()).ToList();
        foreach (var entity in entities)
        {
            _index.Add(entity, Box(Vector3.Zero));
        }

        var frustum = NarrowView();
        var results = new List<Entity>(200);

        void Work()
        {
            for (int i = 0; i < entities.Count; i++)
            {
                _index.Move(entities[i], Box(Vector3.Zero));
            }

            _index.Remove(entities[0]);
            _index.Add(entities[0], Box(Vector3.Zero));
            results.Clear();
            _index.Query(frustum, results);
            results.Clear();
            _index.Query(Box(Vector3.Zero), results);
        }

        Work();
        long before = AllocationWindow.Start();
        for (int i = 0; i < 20; i++)
        {
            Work();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
