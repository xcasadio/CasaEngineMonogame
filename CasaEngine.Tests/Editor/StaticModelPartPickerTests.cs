using System.Diagnostics;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;

namespace CasaEngine.Tests.Editor;

/// <summary>The part of a static model under the pointer (improve-asset-picking, task 3.1).</summary>
public sealed class StaticModelPartPickerTests
{
    private readonly ITestOutputHelper _output;
    private readonly World _world = new();

    public StaticModelPartPickerTests(ITestOutputHelper output) => _output = output;

    // Unit quads facing +Z, one per x offset, each its own sub mesh of one mesh.
    private static StaticModelMesh Quads(params float[] offsets)
    {
        var vertices = new List<VertexPositionNormalTexture>();
        var indices = new List<uint>();
        var mesh = new StaticModelMesh();
        foreach (float x in offsets)
        {
            uint first = (uint)vertices.Count;
            foreach (var (dx, dy) in new[] { (-0.5f, -0.5f), (0.5f, -0.5f), (0.5f, 0.5f), (-0.5f, 0.5f) })
            {
                vertices.Add(new VertexPositionNormalTexture(new Vector3(x + dx, dy, 0f), Vector3.UnitZ, Vector2.Zero));
            }

            mesh.SubMeshes.Add(new SubMesh { IndexStart = indices.Count, PrimitiveCount = 2 });
            indices.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        mesh.SetData(vertices.ToArray(), indices.ToArray());
        return mesh;
    }

    private (Entity Entity, StaticModelComponent Model, StaticModelSubMeshComponent[] Parts) AddModel(Vector3 position, params StaticModelMesh[] meshes)
    {
        var entity = new Entity { Name = "model" };
        var model = new StaticModelComponent { StaticModel = new StaticModel() };
        entity.RootComponent = model;
        model.Position = position;
        var parts = new StaticModelSubMeshComponent[meshes.Length];
        for (int i = 0; i < meshes.Length; i++)
        {
            model.StaticModel.Meshes.Add(meshes[i]);
            parts[i] = new StaticModelSubMeshComponent { ModelMesh = meshes[i], IsGeneratedFromModel = true };
            model.AddChildComponent(parts[i]);
        }

        _world.Entities.Add(entity);
        return (entity, model, parts);
    }

    private static Ray Down(float x, float y = 0f) => new(new Vector3(x, y, 10f), -Vector3.UnitZ);

    private StaticModelPartHit Pick(Ray ray, bool includeHidden = true)
    {
        Assert.True(StaticModelPartPicker.TryPick(_world, in ray, includeHidden, out var hit));
        return hit;
    }

    [Fact]
    public void TwoPartsOfOneMesh_AreToldApart_AndGiveTheirSlot()
    {
        var (_, model, parts) = AddModel(Vector3.Zero, Quads(-2f, 2f));

        var left = Pick(Down(-2f));
        var right = Pick(Down(2f));

        Assert.Equal((model, parts[0], 0), (left.Model, left.SubMeshComponent, left.SubMeshIndex));
        Assert.Equal(1, right.SubMeshIndex);
        Assert.Equal(10f, right.Distance, 3);
        Assert.Equal(1, right.FindSlot().SubMeshIndex);
    }

    [Fact]
    public void TwoMeshes_AreToldApart()
    {
        var (_, _, parts) = AddModel(Vector3.Zero, Quads(-2f), Quads(2f));

        Assert.Same(parts[0], Pick(Down(-2f)).SubMeshComponent);
        Assert.Same(parts[1], Pick(Down(2f)).SubMeshComponent);
        Assert.Same(parts[1].ModelMesh, Pick(Down(2f)).FindSlot().Mesh);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheNearestObject_Wins(bool nearestAddedFirst)
    {
        var first = AddModel(new Vector3(0f, 0f, nearestAddedFirst ? 2f : 0f), Quads(0f));
        var second = AddModel(new Vector3(0f, 0f, nearestAddedFirst ? 0f : 2f), Quads(0f));

        Assert.Same(nearestAddedFirst ? first.Model : second.Model, Pick(Down(0f)).Model);
    }

    [Fact]
    public void ARotatedObject_IsMetWhereItIsDrawn()
    {
        var (_, model, _) = AddModel(Vector3.Zero, Quads(2f));
        model.Orientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);

        Assert.Same(model, Pick(Down(0f, 2f)).Model);
        var away = Down(2f);
        Assert.False(StaticModelPartPicker.TryPick(_world, in away, true, out _));
    }

    [Fact]
    public void ANegativeScale_MirrorsTheParts()
    {
        var (_, model, _) = AddModel(Vector3.Zero, Quads(-2f, 2f));
        model.Scale = new Vector3(-1f, 1f, 1f);

        Assert.Equal(1, Pick(Down(-2f)).SubMeshIndex);
        Assert.Equal(0, Pick(Down(2f)).SubMeshIndex);
    }

    [Fact]
    public void AHoleInTheBox_LetsTheRayThrough()
    {
        AddModel(Vector3.Zero, Quads(-2f, 2f));
        var (_, behind, _) = AddModel(new Vector3(0f, 0f, -3f), Quads(0f));

        Assert.Same(behind, Pick(Down(0f)).Model);
    }

    [Fact]
    public void AnOrthographicView_PicksThePartUnderThePointer()
    {
        AddModel(Vector3.Zero, Quads(-2f, 2f));
        var viewport = new Viewport(0, 0, 800, 400);
        var view = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
        var projection = Matrix.CreateOrthographic(8f, 4f, 0.1f, 100f);

        // x = +2 is three quarters of the width.
        var ray = GizmoRay.FromScreen(new Vector2(600f, 200f), viewport, view, projection);

        Assert.Equal(1, Pick(ray).SubMeshIndex);
    }

    [Fact]
    public void AHiddenEntity_IsPickedOnlyWhenTheViewShowsIt()
    {
        var (entity, model, _) = AddModel(Vector3.Zero, Quads(0f));
        entity.IsVisible = false;

        var ray = Down(0f);
        Assert.False(StaticModelPartPicker.TryPick(_world, in ray, includeHiddenEntities: false, out _));
        Assert.Same(model, Pick(ray, includeHidden: true).Model);
    }

    [Fact]
    public void AWarmPick_AllocatesNothing()
    {
        var (entity, _, _) = AddModel(Vector3.Zero, Quads(-2f, 2f));
        var child = new Entity { Name = "child" };
        child.RootComponent = new StaticModelComponent();
        entity.AddChild(child);
        var ray = Down(2f);
        StaticModelPartPicker.TryPick(_world, in ray, true, out _);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            StaticModelPartPicker.TryPick(_world, in ray, true, out _);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // The measure the task asks for: the biggest static model of the demos, and the biggest of the sample projects.
    [Theory]
    [InlineData("CasaEngine.Demos/Content/EditorWorld/Entities/Halo.staticModel")]
    [InlineData("Projects/SkinnedAnimationSample/Models/EffectElements/waving-grid.staticModel")]
    public void TheBiggestModels_ArePickedWithinTheBudget(string relativePath)
    {
        string root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "CasaEngine.Editor.MonoGame.sln")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        var staticModel = new StaticModel();
        staticModel.Load(JObject.Parse(File.ReadAllText(Path.Combine(root, relativePath))));
        AddModel(Vector3.Zero, staticModel.Meshes.ToArray());
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        int triangles = 0;
        foreach (var mesh in staticModel.Meshes)
        {
            min = Vector3.Min(min, mesh.Min);
            max = Vector3.Max(max, mesh.Max);
            triangles += mesh.GetIndices().Count / 3;
        }

        // Through the centre of the box, so that the triangles are walked.
        var centre = (min + max) * 0.5f;
        var direction = Vector3.Normalize(new Vector3(0.3f, -0.5f, -1f));
        var ray = new Ray(centre - direction * (max - min).Length() * 2f, direction);
        for (int i = 0; i < 20; i++)
        {
            StaticModelPartPicker.TryPick(_world, in ray, true, out _);
        }

        var stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++)
        {
            StaticModelPartPicker.TryPick(_world, in ray, true, out _);
        }

        double milliseconds = stopwatch.Elapsed.TotalMilliseconds / 100;
        _output.WriteLine($"{relativePath}: {triangles} triangles, {milliseconds:F3} ms per pick");
        Assert.True(milliseconds <= 4.0, $"{milliseconds:F3} ms for {triangles} triangles");
    }
}
