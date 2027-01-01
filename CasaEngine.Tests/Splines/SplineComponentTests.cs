using CasaEngine.Editor.Runtime;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Splines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Splines;

/// <summary><see cref="SplineComponent"/>: placement, shared asset, relayed changes and curve of an instance (ADR-0405).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SplineComponentTests : IDisposable
{
    private static readonly Guid FirstId = Guid.Parse("11111111-aaaa-aaaa-aaaa-111111111111");
    private static readonly Guid SecondId = Guid.Parse("22222222-aaaa-aaaa-aaaa-222222222222");
    private static readonly Guid InvalidId = Guid.Parse("33333333-aaaa-aaaa-aaaa-333333333333");
    private static readonly Guid MissingId = Guid.Parse("44444444-aaaa-aaaa-aaaa-444444444444");

    private readonly string _folder = Directory.CreateTempSubdirectory("casaengine-spline-component-").FullName;
    private readonly AssetContentManager _manager;
    private readonly World _world;

    public SplineComponentTests()
    {
        var infos = new Dictionary<Guid, AssetInfo>();
        AddAsset(infos, FirstId, "first", """[ { "position": { "x": 0, "y": 0, "z": 0 } }, { "position": { "x": 10, "y": 0, "z": 0 } } ]""");
        AddAsset(infos, SecondId, "second", """[ { "position": { "x": 0, "y": 5, "z": 0 } }, { "position": { "x": 0, "y": 5, "z": 8 } } ]""");
        AddAsset(infos, InvalidId, "invalid", "4");
        _manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _folder, id => infos.GetValueOrDefault(id)),
        };
        _manager.RegisterAssetLoader(typeof(SplineAsset), new SplineAssetLoader());
        _world = CreateWorld(_manager);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private void AddAsset(Dictionary<Guid, AssetInfo> infos, Guid id, string name, string points)
    {
        File.WriteAllText(Path.Combine(_folder, name + ".spline"), $$"""{ "id": "{{id}}", "name": "{{name}}", "points": {{points}} }""");
        infos[id] = new AssetInfo(id) { Name = name, FileName = name + ".spline" };
    }

    private static World CreateWorld(AssetContentManager assetContentManager)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        SetBackingField(game, nameof(CasaEngineGame.AssetContentManager), assetContentManager);
        var world = new World();
        SetBackingField(world, nameof(World.Game), game);
        return world;
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field.SetValue(instance, value);
    }

    private SplineComponent Enter(SplineComponent component)
    {
        var entity = new Entity { Name = "guard", RootComponent = component };
        entity.InitializeWithWorld(_world);
        return component;
    }

    private static List<SplineChangeKind> Record(SplineComponent component)
    {
        var kinds = new List<SplineChangeKind>();
        component.SplineChanged += (sender, kind) =>
        {
            Assert.Same(component, sender);
            kinds.Add(kind);
        };
        return kinds;
    }

    private static int CountHandlers(Spline spline)
    {
        var field = typeof(Spline).GetField(nameof(Spline.Changed), BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return ((Delegate)field.GetValue(spline))?.GetInvocationList().Length ?? 0;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"{expected} expected, {actual} given");

    [Fact]
    public void TheAsset_IsHeldFromTheEntryToDetach()
    {
        var component = new SplineComponent { SplineAssetId = FirstId };
        Assert.Null(component.Spline);

        Enter(component);
        var spline = component.Spline;
        Assert.Equal(2, spline.PointCount);
        Assert.Equal(1, CountHandlers(spline));
        Assert.Equal(0, _manager.CollectUnreferenced());

        // Entered again without leaving, as the editor does: held once, followed once.
        int revision = component.Revision;
        component.InitializeWithWorld(_world);
        Assert.Equal(1, CountHandlers(spline));
        Assert.Equal(revision, component.Revision);

        var kinds = Record(component);
        component.Detach();
        Assert.Null(component.Spline);
        Assert.NotEqual(revision, component.Revision);
        Assert.Equal(0, CountHandlers(spline));

        revision = component.Revision;
        spline.SetPointPosition(0, Vector3.One);
        Assert.Equal(revision, component.Revision);
        Assert.Empty(kinds);
        Assert.Equal(1, _manager.CollectUnreferenced());
        component.Detach();
    }

    [Fact]
    public void AReEntry_TakesTheAssetAgain()
    {
        var component = Enter(new SplineComponent { SplineAssetId = FirstId });
        var entity = component.Owner;

        component.Detach();
        entity.AttachDetachedComponents();
        entity.InitializeWithWorld(_world);

        Assert.NotNull(component.Spline);
        Assert.Equal(1, CountHandlers(component.Spline));
        Assert.Equal(0, _manager.CollectUnreferenced());
    }

    [Fact]
    public void EveryComponentOnTheAsset_SeesItsChanges()
    {
        var first = Enter(new SplineComponent { SplineAssetId = FirstId });
        var second = Enter(new SplineComponent { SplineAssetId = FirstId });
        Assert.Same(first.Spline, second.Spline);
        var firstKinds = Record(first);
        var secondKinds = Record(second);
        int firstRevision = first.Revision, secondRevision = second.Revision;

        using (var session = first.Spline.BeginEdit())
        {
            Assert.True(second.IsEditing);
            first.Spline.SetPointPosition(0, Vector3.One);
            Assert.NotEqual(firstRevision, first.Revision);
            Assert.NotEqual(secondRevision, second.Revision);
            session.Commit();
        }

        Assert.False(second.IsEditing);
        Assert.Equal([SplineChangeKind.Preview, SplineChangeKind.Committed], firstKinds);
        Assert.Equal(firstKinds, secondKinds);
    }

    [Fact]
    public void AnotherAssetId_ReplacesTheCurveInTheWorld()
    {
        var component = Enter(new SplineComponent { SplineAssetId = FirstId });
        var previous = component.Spline;
        var kinds = Record(component);
        int revision = component.Revision;
        component.ClearBoundingBoxDirtyRecursive();

        component.SplineAssetId = SecondId;

        Assert.NotSame(previous, component.Spline);
        Assert.Equal(5f, component.Spline.GetPoint(0).Position.Y);
        Assert.Equal([SplineChangeKind.Committed], kinds);
        Assert.NotEqual(revision, component.Revision);
        Assert.True(component.IsBoundingBoxDirty);
        Assert.Equal(0, CountHandlers(previous));
        Assert.Equal(1, _manager.CollectUnreferenced());

        component.SplineAssetId = Guid.Empty;
        Assert.Null(component.Spline);
        Assert.Equal(2, kinds.Count);
        Assert.Equal(1, _manager.CollectUnreferenced());

        component.SplineAssetId = Guid.Empty;
        Assert.Equal(2, kinds.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnAssetThatCannotBeLoaded_IsReportedOnce(bool missing)
    {
        var id = missing ? MissingId : InvalidId;
        var logger = new RecordingLogger(id.ToString());
        Logs.AddLogger(logger);
        var component = Enter(new SplineComponent { Name = "patrol", SplineAssetId = id });
        component.InitializeWithWorld(_world);
        component.Update(0.016f);

        Assert.Null(component.Spline);
        Assert.False(component.IsEditing);
        string error = Assert.Single(logger.Errors);
        Assert.Contains("'guard'", error);
        Assert.Contains("'patrol'", error);
        Assert.Throws<InvalidOperationException>(() => component.EvaluateWorldPosition(default));
        Assert.False(component.TryEvaluateWorldDirection(default, out _));

        // The identifier can be corrected in place.
        component.SplineAssetId = FirstId;
        Assert.NotNull(component.Spline);
    }

    [Fact]
    public void AnEmptyIdentifier_ReportsNothing()
    {
        var logger = new RecordingLogger("spline component");
        Logs.AddLogger(logger);

        var component = Enter(new SplineComponent());

        Assert.Null(component.Spline);
        Assert.Empty(logger.Errors);
        Assert.Equal(0, component.Revision);
    }

    [Fact]
    public void TheTransform_PlacesTheCurveWithoutTouchingTheAsset()
    {
        var component = Enter(new SplineComponent { SplineAssetId = FirstId });
        var before = component.Spline.Clone();
        component.LocalPosition = new Vector3(100, 0, 0);
        component.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        component.LocalScale = new Vector3(2f);

        // A quarter turn around Y takes +X to -Z.
        AssertNear(new Vector3(100, 0, -20), component.EvaluateWorldPosition(new SplineLocation(0, 1f)));
        Assert.True(component.TryEvaluateWorldDirection(new SplineLocation(0, 0.5f), out var direction));
        AssertNear(new Vector3(0, 0, -1), direction);
        Assert.True(component.Spline.ContentEquals(before));
    }

    [Fact]
    public void ARuntimeSpline_LeavesTheAssetAlone()
    {
        var component = Enter(new SplineComponent { SplineAssetId = FirstId });
        var other = Enter(new SplineComponent { SplineAssetId = FirstId });
        var asset = component.Spline;
        var before = asset.Clone();
        var kinds = Record(component);
        int otherRevision = other.Revision;

        var copy = asset.Clone();
        component.RuntimeSpline = copy;
        copy.SetPointPosition(0, Vector3.One);

        Assert.Same(copy, component.Spline);
        Assert.Equal([SplineChangeKind.Committed, SplineChangeKind.Committed], kinds);
        Assert.True(asset.ContentEquals(before));
        Assert.Equal(otherRevision, other.Revision);

        // The asset is no longer followed, until the component comes back to it.
        asset.SetPointPosition(1, Vector3.One);
        Assert.Equal(2, kinds.Count);
        component.RuntimeSpline = null;
        Assert.Same(asset, component.Spline);
        Assert.Equal(3, kinds.Count);
        Assert.Equal(0, CountHandlers(copy));
    }

    [Fact]
    public void ARuntimeSpline_SurvivesDetachWithoutAnyHandler()
    {
        var spline = new Spline();
        var component = new SplineComponent { RuntimeSpline = spline };
        Assert.Equal(0, CountHandlers(spline));
        Enter(component);
        Assert.Equal(1, CountHandlers(spline));

        component.Detach();

        Assert.Same(spline, component.Spline);
        Assert.Equal(0, CountHandlers(spline));
    }

    [Fact]
    public void AClone_PlacesTheSameCurveWithoutListening()
    {
        var runtime = new Spline();
        var component = Enter(new SplineComponent { SplineAssetId = FirstId, LocalPosition = Vector3.One });
        component.RuntimeSpline = runtime;

        var clone = component.Clone();

        Assert.Equal(FirstId, clone.SplineAssetId);
        Assert.Same(runtime, clone.RuntimeSpline);
        Assert.Equal(Vector3.One, clone.LocalPosition);
        Assert.Equal(1, CountHandlers(runtime));
    }

    [Fact]
    public void ASavedEntity_IsReadBackWithItsAssetAndTransform()
    {
        var component = Enter(new SplineComponent
        {
            Name = "patrol",
            SplineAssetId = FirstId,
            RuntimeSpline = new Spline(),
            LocalPosition = new Vector3(1, 2, 3),
            LocalScale = new Vector3(2, 1, 1),
        });
        var node = new JObject();

        EditorEntityJsonSerializer.SaveEntity(component.Owner, node);
        var entity = new Entity();
        entity.Load(node);

        var read = Assert.IsType<SplineComponent>(entity.RootComponent);
        Assert.Equal(FirstId.ToString(), (string)node["root_component"]["spline_asset_id"]);
        Assert.Equal(FirstId, read.SplineAssetId);
        Assert.Equal("patrol", read.Name);
        Assert.Equal(new Vector3(1, 2, 3), read.LocalPosition);
        Assert.Equal(new Vector3(2, 1, 1), read.LocalScale);
        Assert.Null(read.RuntimeSpline);
    }

    [Fact]
    public void TheBounds_HoldTheCurveBeyondItsPoints()
    {
        var spline = new Spline();
        foreach (var point in new[] { new Vector3(0, 0, 0), new Vector3(0, 10, 0), new Vector3(10, 10, 0), new Vector3(10, 0, 0) })
        {
            spline.AddPoint(new SplinePoint(point));
        }

        var component = Enter(new SplineComponent { RuntimeSpline = spline, LocalPosition = new Vector3(5, 0, 0) });
        AssertHoldsTheCurve();
        Assert.True(component.GetBoundingBox().Max.Y > 10.5f);

        // Read again after a change.
        spline.SetPointPosition(3, new Vector3(50, -20, 30));
        AssertHoldsTheCurve();
        Assert.True(component.GetBoundingBox().Max.Z >= 30f);

        spline.CopyFrom(new Spline());
        Assert.Equal(new Vector3(4.5f, -0.5f, -0.5f), component.GetBoundingBox().Min);

        void AssertHoldsTheCurve()
        {
            var box = component.GetBoundingBox();
            for (int segment = 0; segment < spline.SegmentCount; segment++)
            {
                for (int i = 0; i <= 200; i++)
                {
                    var position = component.EvaluateWorldPosition(new SplineLocation(segment, i / 200f));
                    var inside = Vector3.Clamp(position, box.Min, box.Max);
                    // The box holds a sampled curve: a few thousandths may stick out between two samples.
                    Assert.True(Vector3.Distance(position, inside) < 2e-2f, $"{position} is outside {box}");
                }
            }
        }
    }

    [Fact]
    public void AddComponent_OffersTheSpline()
    {
        Assert.Equal(typeof(SplineComponent), EditorWorldOperations.ComponentTypes["Spline"]);
    }

    // Logs has no way to remove a logger, so this one only keeps what concerns its test.
    private sealed class RecordingLogger(string filter) : ILogger
    {
        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }

        public void WriteError(string msg)
        {
            if (msg.Contains(filter, StringComparison.Ordinal))
            {
                Errors.Add(msg);
            }
        }
    }

    [Fact]
    public void AHandlerThatThrows_DoesNotHideTheChangeFromTheComponents()
    {
        var spline = new Spline();
        spline.AddPoint(new SplinePoint(Vector3.Zero));
        spline.Changed += (_, _) => throw new NotSupportedException();
        var first = Enter(new SplineComponent { RuntimeSpline = spline });
        first.SplineChanged += (_, _) => throw new NotImplementedException();
        var kinds = Record(first);
        var second = Enter(new SplineComponent { RuntimeSpline = spline });
        int firstRevision = first.Revision;
        int secondRevision = second.Revision;

        var exception = Assert.Throws<AggregateException>(() => spline.SetPointPosition(0, Vector3.One));

        Assert.Equal([typeof(NotSupportedException), typeof(NotImplementedException)], exception.InnerExceptions.Select(inner => inner.GetType()));
        Assert.NotEqual(firstRevision, first.Revision);
        Assert.NotEqual(secondRevision, second.Revision);
        Assert.Equal([SplineChangeKind.Committed], kinds);
    }
}
