using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The "Joints" overlay of the world viewport (ADR-0354 D2, D8): the bones of the skin as segments from their parent, the points
/// as three short axes, read in the logical pose of each skinned mesh of a drawn entity, without allocating once its lists have
/// grown; and its <c>viewport.show_joints</c> preference, off by default. The rig is the attach point probe of
/// <see cref="AttachPointJointTests"/>: the skin bones "root" and "arm", and the points "tip_socket", "body" and the root the
/// glTF reader adds above the nodes of the scene.
/// </summary>
public sealed class JointOverlayTests : IDisposable
{
    private readonly List<string> _probes = [];

    public void Dispose()
    {
        foreach (string probe in _probes)
        {
            AttachPointJointTests.DeleteProbeDirectory(probe);
        }
    }

    private SkinnedMeshComponent Rig(Vector3 position)
    {
        string probe = AttachPointJointTests.CreateAttachPointGltfProbe();
        _probes.Add(probe);
        SkinnedMeshComponent mesh = AttachPointJointTests.CreateRig(probe);
        mesh.LocalPosition = position;
        return mesh;
    }

    [Fact]
    public void TheRig_GivesOneSegmentPerBoneWithAParent_AndThreeAxesPerPoint()
    {
        var world = new World();
        SkinnedMeshComponent mesh = Rig(new Vector3(0f, 0f, -4f));
        world.Entities.Add(new Entity { Name = "Rig", RootComponent = mesh });
        var collector = new EditorJointOverlayCollector();

        IReadOnlyList<EditorJointLine> lines = collector.Collect(world);

        Assert.Equal(2, collector.BoneCount);
        Assert.Equal(3, collector.PointCount);
        // "root" is a segment from the root the reader adds, at the same place; "arm" is a segment from "root".
        EditorJointLine[] bones = lines.Where(line => line.Kind == EditorJointLineKind.Bone).ToArray();
        Assert.Equal(2, bones.Length);
        Assert.Contains(bones, line => Vector3.Distance(line.Start, new Vector3(0f, 0f, -4f)) < 1e-5f && Vector3.Distance(line.End, new Vector3(1f, 0f, -4f)) < 1e-5f);
        Assert.Equal(9, lines.Count(line => line.Kind == EditorJointLineKind.Point));

        // The socket at (3, 0, -4): its X axis is turned to Y by its rotation about Z, each axis of the fixed world length.
        EditorJointLine[] socketAxes = lines.Where(line => line.Kind == EditorJointLineKind.Point && Vector3.Distance(line.Start, new Vector3(3f, 0f, -4f)) < 1e-5f).ToArray();
        Assert.Equal(3, socketAxes.Length);
        Assert.Contains(socketAxes, line => Vector3.Distance(line.End - line.Start, Vector3.UnitY * EditorJointOverlayCollector.PointAxisLength) < 1e-5f);
        Assert.All(socketAxes, line => Assert.Equal(EditorJointOverlayCollector.PointAxisLength, (line.End - line.Start).Length(), 4));
    }

    [Fact]
    public void TheLogicalPose_IsRead_AsTheActionsReadIt()
    {
        var world = new World();
        SkinnedMeshComponent mesh = Rig(Vector3.Zero);
        world.Entities.Add(new Entity { Name = "Rig", RootComponent = mesh });
        Assert.True(mesh.PlayAnimation("Swing", false));
        mesh.Update(1f);

        IReadOnlyList<EditorJointLine> lines = new EditorJointOverlayCollector().Collect(world);

        // The arm turned 90 degrees about Y carries the socket from (3, 0, 0) to (1, 0, -2).
        Assert.Contains(lines, line => line.Kind == EditorJointLineKind.Point && Vector3.Distance(line.Start, new Vector3(1f, 0f, -2f)) < 1e-5f);
    }

    [Fact]
    public void AHiddenEntity_ItsChildren_AMeshWithoutPose_AndNoWorld_GiveNothing()
    {
        var world = new World();
        var hidden = new Entity { Name = "Hidden", RootComponent = Rig(Vector3.Zero), IsVisible = false };
        hidden.AddChild(new Entity { Name = "Child", RootComponent = Rig(Vector3.One) });
        world.Entities.Add(hidden);
        world.Entities.Add(new Entity { Name = "Unposed", RootComponent = new SkinnedMeshComponent() });
        var collector = new EditorJointOverlayCollector();

        Assert.Empty(collector.Collect(world));
        Assert.Empty(collector.Collect(null!));
    }

    [Fact]
    public void AMeshAmongTheComponents_AndAChildEntity_AreShown()
    {
        var world = new World();
        var parent = new Entity { Name = "Parent", RootComponent = Rig(Vector3.Zero) };
        parent.AddComponent(Rig(Vector3.UnitX));
        parent.AddChild(new Entity { Name = "Child", RootComponent = Rig(Vector3.UnitY) });
        world.Entities.Add(parent);
        var collector = new EditorJointOverlayCollector();

        collector.Collect(world);

        Assert.Equal(6, collector.BoneCount);
        Assert.Equal(9, collector.PointCount);
    }

    [Fact]
    public void CollectingAndFillingTheVertices_AllocatesNothing_OnceTheListsHaveGrown()
    {
        var world = new World();
        world.Entities.Add(new Entity { Name = "Rig", RootComponent = Rig(Vector3.Zero) });
        world.Entities.Add(new Entity { Name = "Hidden", RootComponent = Rig(Vector3.One), IsVisible = false });
        var collector = new EditorJointOverlayCollector();
        var vertices = new VertexPositionColor[EditorJointWireOverlayRenderer.MaxLines * 2];
        EditorJointWireOverlayRenderer.FillVertices(collector.Collect(world), vertices);

        long before = AllocationWindow.Start();
        int vertexCount = EditorJointWireOverlayRenderer.FillVertices(collector.Collect(world), vertices);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Equal(collector.Lines.Count * 2, vertexCount);
    }

    [Fact]
    public void TheVertices_TakeTheColorOfTheirKind_UpToTheLengthOfTheBuffer()
    {
        var lines = new List<EditorJointLine>
        {
            new(Vector3.Zero, Vector3.UnitX, EditorJointLineKind.Bone),
            new(Vector3.Zero, Vector3.UnitY, EditorJointLineKind.Point),
        };
        var vertices = new VertexPositionColor[4];

        Assert.Equal(4, EditorJointWireOverlayRenderer.FillVertices(lines, vertices));
        Assert.Equal(EditorJointWireOverlayRenderer.BoneColor, vertices[1].Color);
        Assert.Equal(EditorJointWireOverlayRenderer.PointColor, vertices[3].Color);
        Assert.NotEqual(EditorJointWireOverlayRenderer.BoneColor, EditorJointWireOverlayRenderer.PointColor);
        Assert.Equal(2, EditorJointWireOverlayRenderer.FillVertices(lines, new VertexPositionColor[3]));
    }

    // ---- The preference ----

    [Fact]
    public void ThePreference_IsOffByDefault()
    {
        Assert.False(EditorPreferences.Default.Viewport.ShowJoints);
        Assert.True(EditorPreferencesSerializer.TryRead(string.Empty, null, out var read));
        Assert.False(read.Viewport.ShowJoints);
    }

    [Fact]
    public void ThePreference_IsWrittenAndRead()
    {
        var on = EditorPreferences.Default with { Viewport = EditorPreferences.Default.Viewport with { ShowJoints = true } };

        string json = EditorPreferencesSerializer.Write(on);

        Assert.Contains("\"show_joints\": true", json);
        Assert.True(EditorPreferencesSerializer.TryRead(json, null, out var read));
        Assert.True(read.Viewport.ShowJoints);
        Assert.Equal(on.Viewport, read.Viewport);
    }

    [Fact]
    public void AFileWithoutTheKey_KeepsTheDefault()
    {
        var warnings = new List<string>();

        Assert.True(EditorPreferencesSerializer.TryRead("{ \"viewport\": { \"show_grid\": false } }", warnings.Add, out var read));

        Assert.False(read.Viewport.ShowJoints);
        Assert.False(read.Viewport.ShowGrid);
        Assert.Empty(warnings);
    }
}
