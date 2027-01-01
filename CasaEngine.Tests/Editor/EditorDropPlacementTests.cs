using CasaEngine.Core.Math.Geometry;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>An asset dropped in the view goes under the pointer.</summary>
public sealed class EditorDropPlacementTests
{
    private static readonly Ray Down = new(new Vector3(2, 10, 5), Vector3.Normalize(new Vector3(0, -1, -1)));

    private static void Near(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"expected {expected}, got {actual}");

    [Fact]
    public void ASurfaceUnderThePointer_HoldsTheDrop()
        => Near(Down.Position + Down.Direction * 3, EditorDropPlacement.InSpace(Down, 3f, Vector3.Up, 10f, out _));

    [Fact]
    public void ASurfaceWithinTwentyTimesTheDistanceOfTheTarget_HoldsTheDrop()
        => Near(Down.Position + Down.Direction * 199, EditorDropPlacement.InSpace(Down, 199f, Vector3.Up, 10f, out _));

    [Fact]
    public void ASurfaceFartherThanThat_IsOutOfReach_AsTheGridIs()
    {
        var ray = new Ray(new Vector3(0, 10, 0), Vector3.Normalize(new Vector3(0, -0.001f, -1)));

        Near(ray.Position + ray.Direction * 10, EditorDropPlacement.InSpace(ray, 10000f, Vector3.Up, 10f, out _));
    }

    [Fact]
    public void WithoutSurface_TheDropGoesOnTheGrid()
        => Near(new Vector3(2, 0, -5), EditorDropPlacement.InSpace(Down, null, Vector3.Up, 10f, out _));

    [Fact]
    public void TheGridFollowsTheUpAxis()
    {
        var ray = new Ray(new Vector3(1, 2, 10), Vector3.Normalize(new Vector3(0, 1, -1)));

        Near(new Vector3(1, 12, 0), EditorDropPlacement.InSpace(ray, null, Vector3.UnitZ, 10f, out _));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0f)]
    [InlineData(-0.001f)]
    public void WithoutSurfaceOrReachableGrid_TheDropGoesAtTheDistanceOfTheTarget(float vertical)
    {
        var ray = new Ray(new Vector3(0, 10, 0), Vector3.Normalize(new Vector3(0, vertical, -1)));

        Near(ray.Position + ray.Direction * 7, EditorDropPlacement.InSpace(ray, null, Vector3.Up, 7f, out _));
    }

    [Fact]
    public void InA2dView_TheDropGoesUnderThePointer_AtTheDepthOfTheTarget()
    {
        var ray = new Ray(new Vector3(30, 40, 1000), Vector3.Forward);

        Near(new Vector3(30, 40, 2), EditorDropPlacement.InPlane(ray, 2f));
    }

    [Fact]
    public void InA2dView_AssetsDroppedTogether_StandSideBySide_ByTheirSize()
    {
        var point = new Vector3(100, 20, 2);
        float? right = null;

        // 64 wide around the origin, then 32 wide with its origin at the left corner.
        var first = EditorDropPlacement.InRow(point, Box(point, -32, 32), ref right);
        var second = EditorDropPlacement.InRow(point, Box(point, 0, 32), ref right);
        var third = EditorDropPlacement.InRow(point, Box(point, -16, 16), ref right);

        Near(point, first);
        Near(new Vector3(132 + 3.2f, 20, 2), second);
        Near(new Vector3(167.2f + 3.2f + 16, 20, 2), third);
    }

    [Fact]
    public void InA2dView_WhatDrawsNothing_StillTakesARoomInTheRow()
    {
        var point = new Vector3(100, 20, 2);
        float? right = null;

        var first = EditorDropPlacement.InRow(point, null, ref right);
        var second = EditorDropPlacement.InRow(point, null, ref right);

        Near(point, first);
        Near(point + new Vector3(35.2f, 0, 0), second);
    }

    private static BoundingBox Box(Vector3 origin, float left, float right)
        => new(origin + new Vector3(left, -1, 0), origin + new Vector3(right, 1, 0));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASurfaceOrTheGrid_IsSomethingToStandOn(bool onASurface)
    {
        EditorDropPlacement.InSpace(Down, onASurface ? 3f : null, Vector3.Up, 10f, out bool rests);

        Assert.True(rests);
    }

    [Fact]
    public void APointInTheAir_IsNothingToStandOn()
    {
        var ray = new Ray(new Vector3(0, 10, 0), Vector3.Forward);

        EditorDropPlacement.InSpace(ray, null, Vector3.Up, 7f, out bool rests);

        Assert.False(rests);
    }

    [Theory]
    // The origin at the middle, at the base, and under a model that floats above it.
    [InlineData(-1f, 3f)]
    [InlineData(0f, 2f)]
    [InlineData(0.5f, 1.5f)]
    public void WhatStands_HasItsBottomOnThePoint(float bottom, float expectedHeight)
    {
        var point = new Vector3(4, 2, 5);
        var bounds = new BoundingBox(point + new Vector3(-1, bottom, -1), point + new Vector3(1, bottom + 2, 1));

        Near(new Vector3(4, expectedHeight, 5), EditorDropPlacement.Standing(point, bounds, Vector3.Up));
    }

    [Fact]
    public void Standing_FollowsTheUpAxis()
    {
        var point = new Vector3(4, 2, 5);
        var bounds = new BoundingBox(point - Vector3.One, point + Vector3.One);

        Near(new Vector3(4, 2, 6), EditorDropPlacement.Standing(point, bounds, Vector3.UnitZ));
    }

    [Fact]
    public void AModelAndTheChildEntities_GiveTheSolidBounds()
    {
        var entity = new Entity { Name = "model", RootComponent = Model() };
        var child = new Entity { Name = "child", RootComponent = Model() };
        child.RootComponent.LocalPosition = new Vector3(0, -3, 0);
        entity.AddChild(child);

        Assert.True(EditorDrawnBounds.TryGetSolidBounds(entity, out BoundingBox bounds));

        Assert.Equal(-3.5f, bounds.Min.Y, 3);
        Assert.Equal(0.5f, bounds.Max.Y, 3);
    }

    // A model added while the entity is selected sits beside the root, and does not follow it: it must not move the root.
    [Fact]
    public void AModelBesideTheRoot_DoesNotCountInTheSolidBounds()
    {
        var entity = new Entity { Name = "two models", RootComponent = Model() };
        var beside = Model();
        entity.AddComponent(beside);
        beside.LocalPosition = new Vector3(0, -10, 0);
        Assert.Null(beside.Parent);

        Assert.True(EditorDrawnBounds.TryGetSolidBounds(entity, out BoundingBox bounds));

        Assert.Equal(-0.5f, bounds.Min.Y, 3);
    }

    [Fact]
    public void AMarkerOrParticles_HaveNoSolidBounds()
    {
        var light = new Entity { Name = "light", RootComponent = new LightComponent() };
        var particles = new Entity { Name = "particles", RootComponent = new ParticleSystemComponent() };

        Assert.False(EditorDrawnBounds.TryGetSolidBounds(light, out _));
        Assert.False(EditorDrawnBounds.TryGetSolidBounds(particles, out _));
    }

    private static StaticModelComponent Model()
    {
        var mesh = ViewportEntityPickerTests.Quad(0f);
        var model = new StaticModelComponent { StaticModel = new StaticModel() };
        model.StaticModel.Meshes.Add(mesh);
        model.AddChildComponent(new StaticModelSubMeshComponent { ModelMesh = mesh, IsGeneratedFromModel = true });
        return model;
    }
}

