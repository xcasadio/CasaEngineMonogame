using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets.Loaders;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Text;
using Xunit;

namespace CasaEngine.Tests.Graphics;

/// <summary>
/// Pins what the editor import reads from a model source before it writes the <c>.staticModel</c>: the serialized static model
/// and the list of imported materials, compared with reference files written by the current import. A change of the reader the
/// import uses must keep these files, except where a decision of the task plan names a difference.
/// Set the environment variable <c>CASA_UPDATE_STATIC_IMPORT_REFERENCES=1</c> to write the references again.
/// </summary>
public class StaticModelImportOutputTests
{
    private const string UpdateVariable = "CASA_UPDATE_STATIC_IMPORT_REFERENCES";

    // 1x1 RGBA PNG.
    internal const string PngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/q842iQAAAABJRU5ErkJggg==";

    public static TheoryData<string> Probes => new()
    {
        "plain",
        "no-normals",
        "tangents",
        "pbr-external-textures",
        "clearcoat",
        "unlit",
        "matrix-node",
        "two-roots-two-primitives",
        "instanced-mesh",
        "unused-material",
        "unnamed-nodes",
        "embedded-png",
        "vertex-colors",
        "refused-required-texture-transform",
        "refused-external-dds",
        "unreadable-embedded-bmp",
        "obj-triangle",
        "obj-textured-quad",
    };

    [Theory]
    [MemberData(nameof(Probes))]
    public void TheImportReadsTheReferenceOutput(string probe)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineStaticImportOutput", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string sourcePath = WriteProbe(probe, directory);
            var result = EditorAssetImportService.ReadStaticModelForImport(sourcePath, null);
            string actual = Dump(result, directory);

            string referencePath = Path.Combine(FindReferenceDirectory(), probe + ".json");
            if (Environment.GetEnvironmentVariable(UpdateVariable) == "1")
            {
                File.WriteAllText(referencePath, actual, new UTF8Encoding(false));
            }

            Assert.True(File.Exists(referencePath), $"No reference output for '{probe}': run the test with {UpdateVariable}=1.");
            string expected = File.ReadAllText(referencePath).Replace("\r\n", "\n");
            Assert.Equal(expected, actual);
        }
        finally
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    // ------------------------------------------------------------------
    //  Output
    // ------------------------------------------------------------------

    private static string Dump(StaticModelImportResult? result, string probeDirectory)
    {
        var root = new JObject();
        if (result == null)
        {
            root["refused"] = true;
        }
        else
        {
            Assert.True(EditorAssetJsonSerializer.TrySerialize(result.Model, out var modelObject));
            // The id of a new StaticModel is drawn at random, and the name of a converted source is the name of a temporary file:
            // the import replaces both with the id and the name of the asset it writes.
            modelObject.Remove("id");
            modelObject.Remove("name");
            if (result.Model.RootNode == null && result.Model.Meshes.Count == 0)
            {
                // The import writes nothing for an empty model (EditorAssetImportService.ImportFile).
                root["empty"] = true;
                return root.ToString(Formatting.Indented).Replace("\r\n", "\n") + "\n";
            }

            root["static_model"] = modelObject;

            var materials = new JArray();
            foreach (var material in result.Materials)
            {
                materials.Add(new JObject
                {
                    ["material_index"] = material.MaterialIndex,
                    ["name"] = material.Name,
                    ["display_name"] = material.DisplayName,
                    ["diffuse_texture"] = TexturePath(result, material.DiffuseTextureFilePath, probeDirectory),
                    ["normal_texture"] = TexturePath(result, material.NormalTextureFilePath, probeDirectory),
                    ["reflection_texture"] = TexturePath(result, material.ReflectionTextureFilePath, probeDirectory),
                    ["metallic_roughness_texture"] = TexturePath(result, material.MetallicRoughnessTextureFilePath, probeDirectory),
                    ["occlusion_texture"] = TexturePath(result, material.OcclusionTextureFilePath, probeDirectory),
                    ["emissive_texture"] = TexturePath(result, material.EmissiveTextureFilePath, probeDirectory),
                    ["effect_file"] = material.EffectFilePath,
                    ["legacy_technique_index"] = material.LegacyTechniqueIndex,
                    ["surface_intent"] = material.SurfaceIntent.ToString(),
                    ["uses_reflection"] = material.UsesReflection,
                    ["alpha_cutout_hint"] = material.AlphaCutoutHint,
                    ["bright_ambient_hint"] = material.BrightAmbientHint,
                    ["ambient_color"] = Vector(material.AmbientColor.X, material.AmbientColor.Y, material.AmbientColor.Z),
                    ["diffuse_color"] = new JArray(material.DiffuseColor.R, material.DiffuseColor.G, material.DiffuseColor.B, material.DiffuseColor.A),
                    ["emissive_color"] = Vector(material.EmissiveColor.X, material.EmissiveColor.Y, material.EmissiveColor.Z),
                    ["specular_color"] = Vector(material.SpecularColor.X, material.SpecularColor.Y, material.SpecularColor.Z),
                    ["specular_power"] = material.SpecularPower,
                    ["metallic_factor"] = material.MetallicFactor,
                    ["roughness_factor"] = material.RoughnessFactor,
                    ["normal_scale"] = material.NormalScale,
                    ["occlusion_strength"] = material.OcclusionStrength,
                    ["clear_coat_factor"] = material.ClearCoatFactor,
                    ["clear_coat_roughness_factor"] = material.ClearCoatRoughnessFactor,
                    ["alpha_mode"] = material.AlphaMode.ToString(),
                    ["alpha_cutoff"] = material.AlphaCutoff,
                    ["double_sided"] = material.DoubleSided,
                });
            }

            root["materials"] = materials;

            // Written only when the source embeds images its materials use (ADR-0295): the references of the sources without
            // any stay as the former static reader made them.
            if (result.EmbeddedImages.Count > 0)
            {
                var images = new JArray();
                foreach (var (path, image) in result.EmbeddedImages.OrderBy(entry => entry.Key, StringComparer.Ordinal))
                {
                    images.Add(new JObject
                    {
                        ["path"] = TexturePath(result, path, probeDirectory),
                        ["image_index"] = image.ImageIndex,
                        ["extension"] = image.Extension,
                        ["byte_count"] = image.Content.Length,
                    });
                }

                root["embedded_images"] = images;
            }
        }

        return root.ToString(Formatting.Indented).Replace("\r\n", "\n") + "\n";
    }

    private static JArray Vector(params float[] values) => new(values.Cast<object>().ToArray());

    // An embedded image is named after the file the model was read from, which is a temporary file for a converted source: the
    // dump names it by its image index.
    private static string? TexturePath(StaticModelImportResult result, string? path, string probeDirectory)
        => path != null && result.EmbeddedImages.TryGetValue(path, out var image)
            ? $"<embedded image {image.ImageIndex}>{image.Extension}"
            : Relative(path, probeDirectory);

    private static string? Relative(string? path, string probeDirectory)
    {
        return string.IsNullOrEmpty(path) ? path : Path.GetRelativePath(probeDirectory, path).Replace('\\', '/');
    }

    private static string FindReferenceDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.Tests.csproj")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!.FullName, "Graphics", "StaticModelImportReferences");
    }

    // ------------------------------------------------------------------
    //  Sources
    // ------------------------------------------------------------------

    private static string WriteProbe(string probe, string directory)
    {
        switch (probe)
        {
            case "plain":
                return WriteGltf(directory, probe, """
                    "nodes": [ { "mesh": 0, "name": "QuadNode", "translation": [ 0.5, -2.0, 3.25 ] } ],
                    "meshes": [ { "name": "Quad", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 4 } ] } ]
                    """);

            case "no-normals":
                return WriteGltf(directory, probe, """
                    "nodes": [ { "mesh": 0, "name": "Bare" } ],
                    "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 4 } ] } ]
                    """);

            case "tangents":
                return WriteGltf(directory, probe, """
                    "nodes": [ { "mesh": 0, "name": "Tangent_Node" } ],
                    "meshes": [ { "name": "Quad", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2, "TANGENT": 3 }, "indices": 4, "material": 0 } ] } ],
                    "materials": [ { "name": "Plain" } ]
                    """);

            case "pbr-external-textures":
                foreach (string image in new[] { "base.png", "normal.png", "mr.png", "occlusion.png", "emissive.png" })
                {
                    File.WriteAllBytes(Path.Combine(directory, image), Convert.FromBase64String(PngBase64));
                }

                return WriteGltf(directory, probe, """
                    "nodes": [ { "mesh": 0, "name": "Stone" } ],
                    "meshes": [ { "name": "Quad", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 4, "material": 0 } ] } ],
                    "images": [ { "uri": "base.png" }, { "uri": "normal.png" }, { "uri": "mr.png" }, { "uri": "occlusion.png" }, { "uri": "emissive.png" } ],
                    "textures": [ { "source": 0 }, { "source": 1 }, { "source": 2 }, { "source": 3 }, { "source": 4 } ],
                    "materials": [
                      {
                        "name": "Material_01_Stone_Sub2",
                        "pbrMetallicRoughness": {
                          "baseColorFactor": [ 0.8, 0.6, 0.4, 0.9 ],
                          "baseColorTexture": { "index": 0 },
                          "metallicFactor": 0.3,
                          "roughnessFactor": 0.45,
                          "metallicRoughnessTexture": { "index": 2 }
                        },
                        "normalTexture": { "index": 1, "scale": 0.7 },
                        "occlusionTexture": { "index": 3, "strength": 0.6 },
                        "emissiveTexture": { "index": 4 },
                        "emissiveFactor": [ 0.1, 0.2, 0.3 ],
                        "alphaMode": "MASK",
                        "alphaCutoff": 0.35,
                        "doubleSided": true
                      }
                    ]
                    """);

            case "clearcoat":
                return WriteGltf(directory, probe, """
                    "extensionsUsed": [ "KHR_materials_clearcoat" ],
                    "nodes": [ { "mesh": 0, "name": "Coat" } ],
                    "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4, "material": 0 } ] } ],
                    "materials": [
                      {
                        "name": "Lacquer",
                        "pbrMetallicRoughness": { "metallicFactor": 0.0, "roughnessFactor": 0.2 },
                        "extensions": { "KHR_materials_clearcoat": { "clearcoatFactor": 0.75, "clearcoatRoughnessFactor": 0.15 } },
                        "alphaMode": "BLEND"
                      }
                    ]
                    """);

            case "unlit":
                return WriteGltf(directory, probe, """
                    "extensionsUsed": [ "KHR_materials_unlit" ],
                    "nodes": [ { "mesh": 0, "name": "Flat" } ],
                    "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "TEXCOORD_0": 2 }, "indices": 4, "material": 0 } ] } ],
                    "materials": [ { "extensions": { "KHR_materials_unlit": { } } } ]
                    """);

            case "matrix-node":
                return WriteGltf(directory, probe, """
                    "nodes": [
                      { "name": "Parent", "matrix": [ 0, 0, -2, 0, 0, 2, 0, 0, 2, 0, 0, 0, 1, 2, 3, 1 ], "children": [ 1 ] },
                      { "name": "Child", "mesh": 0, "rotation": [ 0.0, 0.38268343, 0.0, 0.92387953 ], "scale": [ 1.5, 0.5, 1.0 ] }
                    ],
                    "meshes": [ { "name": "Quad", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4 } ] } ]
                    """);

            case "two-roots-two-primitives":
                return WriteGltf(directory, probe, """
                    "nodes": [ { "mesh": 0, "name": "Left" }, { "mesh": 1, "name": "Right_mesh1", "translation": [ 2, 0, 0 ] } ],
                    "meshes": [
                      { "name": "Split", "primitives": [
                        { "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4, "material": 0 },
                        { "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4, "material": 1 } ] },
                      { "name": "Other", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4, "material": 1 } ] }
                    ],
                    "materials": [ { "name": "Red", "pbrMetallicRoughness": { "baseColorFactor": [ 1, 0, 0, 1 ] } }, { "name": "Blue", "pbrMetallicRoughness": { "baseColorFactor": [ 0, 0, 1, 1 ] } } ]
                    """, scene: "[ 0, 1 ]");

            case "instanced-mesh":
                return WriteGltf(directory, probe, """
                    "nodes": [ { "name": "Group", "children": [ 1, 2 ] }, { "mesh": 0, "name": "First" }, { "mesh": 0, "name": "Second", "translation": [ 0, 0, 4 ] } ],
                    "meshes": [ { "name": "Shared", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4, "material": 0 } ] } ],
                    "materials": [ { "name": "Wood" } ]
                    """);

            case "unused-material":
                return WriteGltf(directory, probe, """
                    "nodes": [ { "mesh": 0, "name": "Used" } ],
                    "meshes": [
                      { "name": "Shown", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4, "material": 1 } ] },
                      { "name": "NoNode", "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 4, "material": 0 } ] }
                    ],
                    "materials": [ { "name": "OnlyOnTheMeshWithoutNode" }, { "name": "Used" }, { "name": "NeverUsed", "pbrMetallicRoughness": { "roughnessFactor": 0.5 } } ]
                    """);

            case "unnamed-nodes":
                return WriteGltf(directory, probe, """
                    "nodes": [ { "children": [ 1 ] }, { "mesh": 0 } ],
                    "meshes": [ { "name": "Named_Mesh", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4 } ] } ]
                    """);

            case "embedded-png":
                return WriteGltf(directory, probe, $$"""
                    "nodes": [ { "mesh": 0, "name": "Painted" } ],
                    "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 4, "material": 0 } ] } ],
                    "images": [ { "uri": "data:image/png;base64,{{PngBase64}}" } ],
                    "samplers": [ { "magFilter": 9728, "minFilter": 9728 } ],
                    "textures": [ { "source": 0, "sampler": 0 } ],
                    "materials": [ { "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } } } ]
                    """);

            case "vertex-colors":
                return WriteGltf(directory, probe, """
                    "nodes": [ { "mesh": 0, "name": "Painted" } ],
                    "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "COLOR_0": 5 }, "indices": 4 } ] } ]
                    """);

            case "refused-required-texture-transform":
                return WriteGltf(directory, probe, """
                    "extensionsUsed": [ "KHR_texture_transform" ],
                    "extensionsRequired": [ "KHR_texture_transform" ],
                    "nodes": [ { "mesh": 0, "name": "Moved" } ],
                    "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 4, "material": 0 } ] } ],
                    "materials": [ { "name": "Shifted" } ]
                    """);

            case "unreadable-embedded-bmp":
                return WriteGltf(directory, probe, $$"""
                    "nodes": [ { "mesh": 0, "name": "Bitmap" } ],
                    "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 4, "material": 0 } ] } ],
                    "images": [ { "uri": "data:image/bmp;base64,{{Convert.ToBase64String(CreateBmp())}}" } ],
                    "textures": [ { "source": 0 } ],
                    "materials": [ { "name": "Bmp", "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } } } ]
                    """);

            case "refused-external-dds":
                File.WriteAllBytes(Path.Combine(directory, "stone.dds"), CreateDds());
                return WriteGltf(directory, probe, """
                    "nodes": [ { "mesh": 0, "name": "Dds" } ],
                    "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2 }, "indices": 4, "material": 0 } ] } ],
                    "images": [ { "uri": "stone.dds" } ],
                    "textures": [ { "source": 0 } ],
                    "materials": [ { "name": "DdsStone", "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } } } ]
                    """);

            case "obj-triangle":
            {
                string path = Path.Combine(directory, "triangle.obj");
                File.WriteAllText(path, "o Tri\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvn 0 0 1\nf 1//1 2//1 3//1\n");
                return path;
            }

            case "obj-textured-quad":
            {
                File.WriteAllBytes(Path.Combine(directory, "tex.png"), Convert.FromBase64String(PngBase64));
                File.WriteAllText(Path.Combine(directory, "quad.mtl"), "newmtl Mat\nKd 1 1 1\nKs 0.4 0.3 0.2\nmap_Kd tex.png\n");
                string path = Path.Combine(directory, "quad.obj");
                File.WriteAllText(path,
                    "mtllib quad.mtl\no Quad\nv 0 0 0\nv 1 0 0\nv 1 1 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 1 1\nvt 0 1\nvn 0 0 1\nusemtl Mat\nf 1/1/1 2/2/1 3/3/1\nf 1/1/1 3/3/1 4/4/1\n");
                return path;
            }

            default:
                throw new ArgumentOutOfRangeException(nameof(probe), probe, null);
        }
    }

    // A quad: accessor 0 POSITION, 1 NORMAL, 2 TEXCOORD_0, 3 TANGENT, 4 indices.
    internal static string WriteGltf(string directory, string name, string body, string scene = "[ 0 ]")
    {
        float[] positions = [0f, 0f, 0f, 1f, 0f, 0f, 1f, 1.5f, 0f, 0f, 1.5f, 0.25f];
        float[] normals = [0f, 0f, 1f, 0f, 0f, 1f, 0f, 0.6f, 0.8f, 0f, 0.6f, 0.8f];
        float[] uvs = [0f, 1f, 1f, 1f, 1f, 0f, 0f, 0f];
        float[] tangents = [1f, 0f, 0f, 1f, 1f, 0f, 0f, -1f, 2f, 0f, 0f, 1f, 1f, 0f, 0f, -1f];
        ushort[] indices = [0, 1, 2, 0, 2, 3];
        // COLOR_0 (accessor 5, linear RGBA), after the indices; only the vertex-colors probe uses it.
        float[] colors = [1f, 0f, 0f, 1f, 0f, 1f, 0f, 0.5f, 0f, 0f, 1f, 1f, 0.2140411f, 0.2140411f, 0.2140411f, 0f];

        var buffer = new List<byte>();
        foreach (float value in positions.Concat(normals).Concat(uvs).Concat(tangents))
        {
            buffer.AddRange(BitConverter.GetBytes(value));
        }

        foreach (ushort index in indices)
        {
            buffer.AddRange(BitConverter.GetBytes(index));
        }

        foreach (float value in colors)
        {
            buffer.AddRange(BitConverter.GetBytes(value));
        }

        string json = $$"""
            {
              "asset": { "version": "2.0" },
              "scene": 0,
              "scenes": [ { "nodes": {{scene}} } ],
              {{body}},
              "buffers": [ { "uri": "data:application/octet-stream;base64,{{Convert.ToBase64String(buffer.ToArray())}}", "byteLength": {{buffer.Count}} } ],
              "bufferViews": [
                { "buffer": 0, "byteOffset": 0, "byteLength": 48 },
                { "buffer": 0, "byteOffset": 48, "byteLength": 48 },
                { "buffer": 0, "byteOffset": 96, "byteLength": 32 },
                { "buffer": 0, "byteOffset": 128, "byteLength": 64 },
                { "buffer": 0, "byteOffset": 192, "byteLength": 12 },
                { "buffer": 0, "byteOffset": 204, "byteLength": 64 }
              ],
              "accessors": [
                { "bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3", "min": [ 0, 0, 0 ], "max": [ 1, 1.5, 0.25 ] },
                { "bufferView": 1, "componentType": 5126, "count": 4, "type": "VEC3" },
                { "bufferView": 2, "componentType": 5126, "count": 4, "type": "VEC2" },
                { "bufferView": 3, "componentType": 5126, "count": 4, "type": "VEC4" },
                { "bufferView": 4, "componentType": 5123, "count": 6, "type": "SCALAR" },
                { "bufferView": 5, "componentType": 5126, "count": 4, "type": "VEC4" }
              ]
            }
            """;

        string path = Path.Combine(directory, name + ".gltf");
        File.WriteAllText(path, json);
        return path;
    }

    // A DDS header (4x4, DXT1) and one block: neither PNG nor JPEG.
    private static byte[] CreateDds()
    {
        var bytes = new byte[128 + 8];
        "DDS "u8.ToArray().CopyTo(bytes, 0);
        BitConverter.GetBytes(124).CopyTo(bytes, 4);
        BitConverter.GetBytes(0x1007).CopyTo(bytes, 8);
        BitConverter.GetBytes(4).CopyTo(bytes, 12);
        BitConverter.GetBytes(4).CopyTo(bytes, 16);
        BitConverter.GetBytes(32).CopyTo(bytes, 76);
        BitConverter.GetBytes(0x4).CopyTo(bytes, 80);
        "DXT1"u8.ToArray().CopyTo(bytes, 84);
        BitConverter.GetBytes(0x1000).CopyTo(bytes, 108);
        return bytes;
    }

    // A 1x1 24-bit BMP.
    private static byte[] CreateBmp()
    {
        var bytes = new List<byte>();
        bytes.AddRange("BM"u8.ToArray());
        bytes.AddRange(BitConverter.GetBytes(58));
        bytes.AddRange(BitConverter.GetBytes(0));
        bytes.AddRange(BitConverter.GetBytes(54));
        bytes.AddRange(BitConverter.GetBytes(40));
        bytes.AddRange(BitConverter.GetBytes(1));
        bytes.AddRange(BitConverter.GetBytes(1));
        bytes.AddRange(BitConverter.GetBytes((short)1));
        bytes.AddRange(BitConverter.GetBytes((short)24));
        bytes.AddRange(BitConverter.GetBytes(0));
        bytes.AddRange(BitConverter.GetBytes(4));
        bytes.AddRange(BitConverter.GetBytes(2835));
        bytes.AddRange(BitConverter.GetBytes(2835));
        bytes.AddRange(BitConverter.GetBytes(0));
        bytes.AddRange(BitConverter.GetBytes(0));
        bytes.AddRange(new byte[] { 0, 0, 255, 0 });
        return bytes.ToArray();
    }
}
