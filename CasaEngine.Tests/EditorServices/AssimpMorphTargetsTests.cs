using System.Numerics;
using Assimp;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Import;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// A converted source loses its morph targets before the Assimp export, which would otherwise end the process. The converter does
/// not call that export with a target left, so a regression fails the import test instead of ending the test process.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AssimpMorphTargetsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineMorphTargets", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _errors = new();
    private readonly List<string> _warnings = new();

    public AssimpMorphTargetsTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));
        _service.ErrorOccurred += _errors.Add;
        _service.WarningOccurred += _warnings.Add;
    }

    public void Dispose()
    {
        _service.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_root, true);
    }

    [Fact]
    public void RemoveMorphTargets_LeavesNoTargetAndNoChannelOfOne()
    {
        var scene = new Assimp.Scene();
        var mesh = new Assimp.Mesh("mesh", PrimitiveType.Triangle);
        mesh.MeshAnimationAttachments.Add(new MeshAnimationAttachment { Name = "a" });
        mesh.MeshAnimationAttachments.Add(new MeshAnimationAttachment { Name = "b" });
        scene.Meshes.Add(mesh);
        var morphOnly = new Assimp.Animation { Name = "morph" };
        morphOnly.MeshMorphAnimationChannels.Add(new MeshMorphAnimationChannel { Name = "mesh" });
        var walk = new Assimp.Animation { Name = "walk" };
        walk.NodeAnimationChannels.Add(new NodeAnimationChannel { NodeName = "root" });
        walk.MeshMorphAnimationChannels.Add(new MeshMorphAnimationChannel { Name = "mesh" });
        scene.Animations.Add(morphOnly);
        scene.Animations.Add(walk);

        Assert.Equal(2, AssimpToGltfConverter.RemoveMorphTargets(scene));

        Assert.Empty(mesh.MeshAnimationAttachments);
        Assert.Same(walk, Assert.Single(scene.Animations));
        Assert.Empty(walk.MeshMorphAnimationChannels);
    }

    [Fact]
    public void Import_OfASourceWithMorphTargets_ImportsTheModelAndSaysWhatWasLeftOut()
    {
        string source = Path.Combine(_source, "face.fbx");
        File.WriteAllText(source, MorphFbx);

        Assert.True(_service.TryImportOperation(new[] { source }, _project, out _));

        Assert.Empty(_errors);
        Assert.Equal("'face.fbx': 1 morph target(s), counted on each mesh, were not imported. "
                     + "Morph targets are kept only from a .gltf or a .glb of a static model.", Assert.Single(_warnings));
        Assert.Contains(Directory.GetFiles(_project), path => path.EndsWith(".staticModel"));
    }

    // One triangle and one blend shape, as FBX writes them: the COLLADA reader of Assimp reads no morph controller.
    private const string MorphFbx = """
        ; FBX 7.4.0 project file
        FBXHeaderExtension:  {
        	FBXVersion: 7400
        }
        Objects:  {
        	Geometry: 100, "Geometry::face", "Mesh" {
        		Vertices: *9 {
        			a: 0,0,0,1,0,0,0,1,0
        		}
        		PolygonVertexIndex: *3 {
        			a: 0,1,-3
        		}
        	}
        	Geometry: 101, "Geometry::open", "Shape" {
        		Indexes: *1 {
        			a: 2
        		}
        		Vertices: *3 {
        			a: 0,0,1
        		}
        		Normals: *3 {
        			a: 0,0,0
        		}
        	}
        	Model: 200, "Model::face", "Mesh" {
        		Version: 232
        	}
        	Deformer: 300, "Deformer::blend", "BlendShape" {
        		Version: 100
        	}
        	Deformer: 301, "SubDeformer::open", "BlendShapeChannel" {
        		Version: 100
        		DeformPercent: 0
        		FullWeights: *1 {
        			a: 100
        		}
        	}
        }
        Connections:  {
        	C: "OO",200,0
        	C: "OO",100,200
        	C: "OO",300,100
        	C: "OO",301,300
        	C: "OO",101,301
        }
        """;
}
