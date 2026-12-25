using CasaEngine.EditorServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0261 on a real <see cref="World"/>: a <see cref="LensFlareComponent"/> registers with the renderer of its game in
/// <c>OnEnable</c> and leaves it in <c>OnDisable</c> (ADR-0255, ADR-0257), whatever the place of the component and the
/// path by which its entity enters or leaves; the renderer draws, for the view of a world, the registered components of
/// that world whose entity is visible in the hierarchy. "Drawn" is read without a device: the sprites the renderer lays
/// out for the view (<see cref="LensFlareRendererComponent.CollectSprites"/>).
/// </summary>
public sealed class LensFlareWorldTests
{
    private const int Width = 1280;
    private const int Height = 720;

    private static readonly Guid TextureId = Guid.Parse("0f1a0000-0000-4000-8000-000000000021");

    private sealed class Rig
    {
        public Rig()
        {
            Harness = new WorldVideoHarness(null);
            Renderer = new LensFlareRendererComponent(Harness.Game);
        }

        public WorldVideoHarness Harness { get; }

        public World World => Harness.World;

        public LensFlareRendererComponent Renderer { get; }

        public void Enter(Entity entity) => EditorWorldEditingService.AddEntity(World, entity);

        public int Registrations(LensFlareComponent component)
            => Renderer.RegisteredComponents.Count(registered => ReferenceEquals(registered, component));

        /// <summary>The sprites laid out for a view of <paramref name="world"/> (this rig's world by default).</summary>
        public int Drawn(Vector3? cameraPosition = null, World world = null)
        {
            Vector3 camera = cameraPosition ?? Vector3.Zero;
            var frame = new RenderFrame(
                Matrix.CreateLookAt(camera, camera - Vector3.UnitZ, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, Width / (float)Height, 1f, 1000f),
                camera,
                new Rectangle(0, 0, Width, Height));
            Renderer.BeginView(new RenderView(world ?? World, null, null));
            return Renderer.CollectSprites(in frame);
        }
    }

    /// <summary>A flare of one element, ten units in front of a camera at the origin looking down -Z.</summary>
    private static LensFlareComponent NewFlare()
    {
        var flare = new LensFlareComponent { LocalPosition = new Vector3(0f, 0f, -10f) };
        flare.Elements.Add(new LensFlareElement { TextureAssetId = TextureId, Position = 1f, Scale = 0.5f });
        return flare;
    }

    private static Entity NewEntity(string name = "Entity") => new() { Name = name, RootComponent = new TransformComponent() };

    // ---- 1. relative to the camera ----

    [Fact]
    public void AFlareRelativeToTheCamera_IsPlacedFromTheCameraOfTheView()
    {
        var rig = new Rig();
        // The offset (0, 0, -10), taken as a position, is behind a camera at (0, 0, -100) looking down -Z; camera plus
        // offset, (0, 0, -110), is in front of it.
        var flare = NewFlare();
        flare.CameraRelative = true;
        rig.Enter(new Entity { Name = "Sun", RootComponent = flare });

        Assert.Equal(1, rig.Drawn(new Vector3(0f, 0f, -100f)));

        flare.CameraRelative = false;
        Assert.Equal(0, rig.Drawn(new Vector3(0f, 0f, -100f)));
    }

    // ---- 2. the places of the component ----

    public enum Place
    {
        Root,
        ChildOfTheRoot,
        ComponentOfTheEntity,
    }

    private static Entity Hold(LensFlareComponent flare, Place place)
    {
        switch (place)
        {
            case Place.Root:
                return new Entity { Name = "Holder", RootComponent = flare };
            case Place.ChildOfTheRoot:
                var root = new TransformComponent();
                root.AddChildComponent(flare);
                return new Entity { Name = "Holder", RootComponent = root };
            default:
                var entity = NewEntity("Holder");
                entity.AddComponent(flare);
                return entity;
        }
    }

    [Theory]
    [InlineData(Place.Root)]
    [InlineData(Place.ChildOfTheRoot)]
    [InlineData(Place.ComponentOfTheEntity)]
    public void AFlareInAHierarchyBuiltBeforeTheEntry_IsRegisteredAndDrawn(Place place)
    {
        var rig = new Rig();
        var flare = NewFlare();

        rig.Enter(Hold(flare, place));

        Assert.True(flare.IsActiveInWorld);
        Assert.Equal(1, rig.Registrations(flare));
        Assert.Same(rig.Renderer, flare.RegisteredRenderer);
        Assert.Equal(1, rig.Drawn());
    }

    [Fact]
    public void AFlareAddedAsAChildOfARootAlreadyEntered_IsRegisteredAndDrawn()
    {
        var rig = new Rig();
        var entity = NewEntity();
        rig.Enter(entity);
        var flare = NewFlare();

        ((SceneComponent)entity.RootComponent).AddChildComponent(flare);

        Assert.Equal(1, rig.Registrations(flare));
        Assert.Equal(1, rig.Drawn());
    }

    [Fact]
    public void AFlareSetAsTheRootOfAnEntityAlreadyEntered_IsRegisteredAndDrawn()
    {
        var rig = new Rig();
        var entity = new Entity { Name = "Holder" };
        rig.Enter(entity);
        var flare = NewFlare();

        entity.RootComponent = flare;

        Assert.Equal(1, rig.Registrations(flare));
        Assert.Equal(1, rig.Drawn());
    }

    [Fact]
    public void AFlareAddedToAnEntityAlreadyEntered_IsRegisteredAndDrawn()
    {
        var rig = new Rig();
        var entity = NewEntity();
        rig.Enter(entity);
        var flare = NewFlare();

        entity.AddComponent(flare);

        Assert.Equal(1, rig.Registrations(flare));
        Assert.Equal(1, rig.Drawn());
    }

    // ---- 3. the world of the view ----

    [Fact]
    public void TheViewOfAnotherWorld_DoesNotDrawTheFlare()
    {
        var rig = new Rig();
        var flare = NewFlare();
        rig.Enter(new Entity { Name = "Sun", RootComponent = flare });

        Assert.Equal(0, rig.Drawn(world: new World { Name = "Other" }));
        Assert.Equal(1, rig.Drawn());
    }

    // ---- 4. visibility and intensity ----

    [Fact]
    public void AnInvisibleEntity_StaysRegistered_AndIsNotDrawnUntilItIsVisibleAgain()
    {
        var rig = new Rig();
        var flare = NewFlare();
        var entity = new Entity { Name = "Sun", RootComponent = flare };
        rig.Enter(entity);

        entity.IsVisible = false;
        Assert.Equal(1, rig.Registrations(flare));
        Assert.Equal(0, rig.Drawn());

        entity.IsVisible = true;
        Assert.Equal(1, rig.Drawn());
    }

    [Fact]
    public void AHiddenRenderGroup_DoesNotDrawItsFlare_UntilItIsShown()
    {
        var rig = new Rig();
        var entity = new Entity { Name = "Sun", RootComponent = NewFlare() };
        entity.AddComponent(new RenderGroupComponent { Group = "sky" });
        rig.Enter(entity);

        RenderGroupHideHandle hide = rig.World.RuntimeSystems.RenderGroups.Hide("sky");
        Assert.Equal(0, rig.Drawn());

        rig.World.RuntimeSystems.RenderGroups.Show(hide);
        Assert.Equal(1, rig.Drawn());
    }

    [Fact]
    public void AZeroIntensity_DrawsNothing()
    {
        var rig = new Rig();
        var flare = NewFlare();
        rig.Enter(new Entity { Name = "Sun", RootComponent = flare });

        flare.Intensity = 0f;

        Assert.Equal(0, rig.Drawn());
    }

    // ---- 5. the ways out, without a world update ----

    [Fact]
    public void RemoveEntity_UnregistersAtOnce()
    {
        var rig = new Rig();
        var flare = NewFlare();
        var entity = new Entity { Name = "Sun", RootComponent = flare };
        rig.Enter(entity);

        rig.World.RemoveEntity(entity);

        Assert.Equal(0, rig.Registrations(flare));
        Assert.Null(flare.RegisteredRenderer);
        Assert.Equal(0, rig.Drawn());
    }

    [Fact]
    public void RemoveEntityImmediate_Unregisters()
    {
        var rig = new Rig();
        var flare = NewFlare();
        var entity = new Entity { Name = "Sun", RootComponent = flare };
        rig.Enter(entity);

        rig.World.RemoveEntityImmediate(entity);

        Assert.Equal(0, rig.Registrations(flare));
        Assert.Equal(0, rig.Drawn());
    }

    [Fact]
    public void ClearEntities_Unregisters()
    {
        var rig = new Rig();
        var flare = NewFlare();
        rig.Enter(new Entity { Name = "Sun", RootComponent = flare });

        rig.World.ClearEntities(true);

        Assert.Equal(0, rig.Registrations(flare));
        Assert.Equal(0, rig.Drawn());
    }

    [Fact]
    public void RemovingTheComponentFromItsEntity_Unregisters()
    {
        var rig = new Rig();
        var flare = NewFlare();
        var entity = Hold(flare, Place.ComponentOfTheEntity);
        rig.Enter(entity);

        entity.RemoveComponent(flare);

        Assert.Equal(0, rig.Registrations(flare));
        Assert.Equal(0, rig.Drawn());
    }

    // ---- 6. a single registration ----

    [Fact]
    public void ASecondInitializeWithWorld_KeepsASingleRegistration()
    {
        var rig = new Rig();
        var flare = NewFlare();
        var entity = new Entity { Name = "Sun", RootComponent = flare };
        rig.Enter(entity);

        entity.InitializeWithWorld(rig.World);

        Assert.Equal(1, rig.Registrations(flare));
        Assert.Equal(1, rig.Drawn());
    }

    [Fact]
    public void AChildRemovedAndAddedBackTheWayOfTheEditor_KeepsASingleRegistration()
    {
        var rig = new Rig();
        var parent = NewEntity("Parent");
        var flare = NewFlare();
        var child = new Entity { Name = "Child", RootComponent = flare };
        parent.AddChild(child);
        rig.Enter(parent);

        var flags = EditorWorldEditingService.LeaveWorld(rig.World, child);
        Assert.Equal(0, rig.Registrations(flare));

        EditorWorldEditingService.EnterWorld(rig.World, child, parent, flags);

        Assert.Equal(1, rig.Registrations(flare));
        Assert.Equal(1, rig.Drawn());
    }

    // ---- 7. the parents ----

    /// <summary>A flare on the root of <paramref name="depth"/> generations under an entity of the world's list.</summary>
    private static (Entity Top, Entity Holder, LensFlareComponent Flare) BuildLineage(Rig rig, int depth)
    {
        var top = NewEntity("Top");
        var parent = top;
        for (var i = 1; i < depth; i++)
        {
            var middle = NewEntity("Middle" + i);
            parent.AddChild(middle);
            parent = middle;
        }

        var flare = NewFlare();
        var holder = new Entity { Name = "Holder", RootComponent = flare };
        parent.AddChild(holder);
        rig.Enter(top);
        Assert.Equal(1, rig.Registrations(flare));
        return (top, holder, flare);
    }

    public enum ParentExit
    {
        RemoveEntity,
        RemoveEntityImmediate,
        Disabled,
    }

    [Theory]
    [InlineData(1, ParentExit.RemoveEntity)]
    [InlineData(1, ParentExit.RemoveEntityImmediate)]
    [InlineData(1, ParentExit.Disabled)]
    [InlineData(2, ParentExit.RemoveEntity)]
    [InlineData(2, ParentExit.RemoveEntityImmediate)]
    [InlineData(2, ParentExit.Disabled)]
    public void AnAncestorThatLeavesOrIsDisabled_UnregistersTheFlare(int depth, ParentExit exit)
    {
        var rig = new Rig();
        var (top, _, flare) = BuildLineage(rig, depth);

        switch (exit)
        {
            case ParentExit.RemoveEntity:
                rig.World.RemoveEntity(top);
                break;
            case ParentExit.RemoveEntityImmediate:
                rig.World.RemoveEntityImmediate(top);
                break;
            default:
                top.IsEnabled = false;
                break;
        }

        Assert.Equal(0, rig.Registrations(flare));
        Assert.Equal(0, rig.Drawn());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void AnInvisibleAncestor_KeepsTheFlareRegistered_AndHidesItUntilItIsVisibleAgain(int depth)
    {
        var rig = new Rig();
        var (top, _, flare) = BuildLineage(rig, depth);

        top.IsVisible = false;
        Assert.Equal(1, rig.Registrations(flare));
        Assert.Equal(0, rig.Drawn());

        top.IsVisible = true;
        Assert.Equal(1, rig.Drawn());
    }

    // ---- 8. disabled, then enabled ----

    [Fact]
    public void AnEntityDisabledThenEnabled_UnregistersThenRegistersAgain()
    {
        var rig = new Rig();
        var flare = NewFlare();
        var entity = new Entity { Name = "Sun", RootComponent = flare };
        rig.Enter(entity);

        entity.IsEnabled = false;
        Assert.Equal(0, rig.Registrations(flare));
        Assert.Equal(0, rig.Drawn());

        entity.IsEnabled = true;
        Assert.Equal(1, rig.Registrations(flare));
        Assert.Equal(1, rig.Drawn());
    }

    // ---- 9. the world asleep ----

    [Fact]
    public void AWorldAsleep_UnregistersTheFlare_AndItsWakeRegistersItAgain()
    {
        var rig = new Rig();
        var flare = NewFlare();
        rig.Enter(new Entity { Name = "Sun", RootComponent = flare });

        rig.World.Sleep();
        Assert.Equal(0, rig.Registrations(flare));
        Assert.Equal(0, rig.Drawn());

        rig.World.Wake();
        Assert.Equal(1, rig.Registrations(flare));
        Assert.Equal(1, rig.Drawn());
    }
}
