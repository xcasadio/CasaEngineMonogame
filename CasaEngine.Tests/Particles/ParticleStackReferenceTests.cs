using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Particles;

/// <summary>
/// Existing <c>.particle</c> files play the same, bit for bit, whatever the emitter model becomes (ADR-0656). The references of
/// <c>ParticleStackReferences.txt</c> were captured from the fixed setting groups, before any change. To capture them again, set
/// <c>CASA_PARTICLE_CAPTURE</c> to a folder: the test rewrites the file, writes one hash per document in that folder for a
/// comparison, and fails on purpose. A line carries the number of its documents that the reader refuses, which play nothing.
/// To find the document that changed, set <c>CASA_PARTICLE_DETAILS</c> to a folder at a commit that passes and again at the one
/// that fails: the run writes one line per document there, its hash or <c>refused</c>, without touching the references.
/// </summary>
public sealed class ParticleStackReferenceTests
{
    private static readonly string ReferenceFile = Path.Combine(Root(), "CasaEngine.Tests", "Particles", "ParticleStackReferences.txt");

    private static string CaptureFolder => Environment.GetEnvironmentVariable("CASA_PARTICLE_CAPTURE");

    private static string DetailsFolder => Environment.GetEnvironmentVariable("CASA_PARTICLE_DETAILS");

    [Fact]
    public void ProjectFiles_PlayAsTheCapturedReference()
    {
        var actual = new List<(string Key, ulong Hash)>();
        var details = new StringBuilder();
        var reference = new ParticleStackReference();
        foreach (string path in Directory.EnumerateFiles(Path.Combine(Root(), "Projects"), "*.particle", SearchOption.AllDirectories)
                     .OrderBy(p => p.Replace('\\', '/'), StringComparer.Ordinal))
        {
            string name = "project:" + Path.GetRelativePath(Path.Combine(Root(), "Projects"), path).Replace('\\', '/');
            JObject file = JObject.Parse(File.ReadAllText(path));
            // A model of the project is not loaded here: the mesh emitters keep their particles and rotations.
            ulong hash = reference.Play(file.ToString());
            Assert.True(hash != ParticleStackReference.Refused, name + " is not played.");
            actual.Add((name, hash));
            details.AppendLine($"{name} {hash:X16}");
        }

        Check("project:", actual, details);
    }

    public static IEnumerable<object[]> ProfileNames() => ParticleStackReferenceDocuments.Profiles.Select(p => new object[] { p.Name });

    [Theory]
    [MemberData(nameof(ProfileNames))]
    public void WrittenDocuments_PlayAsTheCapturedReference(string name)
    {
        ParticleStackReferenceDocuments.Profile profile = ParticleStackReferenceDocuments.Profiles.Single(p => p.Name == name);
        var actual = new List<(string Key, ulong Hash)>();
        var details = new StringBuilder();
        var reference = new ParticleStackReference();
        foreach (int? version in Versions())
        {
            ulong combined = 14695981039346656037UL;
            int count = 0;
            int refused = 0;
            foreach (ParticleStackReferenceDocuments.Document document in ParticleStackReferenceDocuments.Create(profile, version))
            {
                ulong hash = reference.Play(document.Json);
                Assert.True(document.Variant != "full" || hash != ParticleStackReference.Refused,
                    $"The full document of {name} at version {version?.ToString() ?? "none"} is refused: {reference.LastError}");
                combined = (combined ^ hash) * 1099511628211UL;
                count++;
                refused += hash == ParticleStackReference.Refused ? 1 : 0;
                details.AppendLine($"{name}@{version?.ToString() ?? "none"} {Describe(hash)} {document.Variant}");
            }

            if (count > 0)
            {
                actual.Add(($"written:{name}@{version?.ToString() ?? "none"}:{count}:refused={refused}", combined));
            }
        }

        Assert.True(reference.Observations > 0);
        Check($"written:{name}@", actual, details);
    }

    /// <summary>
    /// A file of any earlier version, opened and saved, plays as before: the saved document is read again and compared with the
    /// original, and saving it once more gives the same text.
    /// </summary>
    [Fact]
    public void ProjectFiles_SavedInTheStackFormat_PlayAsTheOriginal()
    {
        var reference = new ParticleStackReference();
        foreach (string path in Directory.EnumerateFiles(Path.Combine(Root(), "Projects"), "*.particle", SearchOption.AllDirectories))
        {
            string json = File.ReadAllText(path);
            string saved = Save(json);

            Assert.True(saved != null, path + " is not read.");
            Assert.Equal(11, (int)JObject.Parse(saved)["version"]);
            Assert.True(reference.Play(json) == reference.Play(saved), path + " plays differently once saved.");
            Assert.Equal(saved, Save(saved));
        }
    }

    [Theory]
    [MemberData(nameof(ProfileNames))]
    public void WrittenDocuments_SavedInTheStackFormat_PlayAsTheOriginal(string name)
    {
        ParticleStackReferenceDocuments.Profile profile = ParticleStackReferenceDocuments.Profiles.Single(p => p.Name == name);
        var reference = new ParticleStackReference();
        var different = new List<string>();
        int compared = 0;
        foreach (int? version in Versions())
        {
            foreach (ParticleStackReferenceDocuments.Document document in ParticleStackReferenceDocuments.Create(profile, version))
            {
                if (Save(document.Json) is not { } saved)
                {
                    continue;
                }

                ulong original = reference.Play(document.Json);
                ulong again = reference.Play(saved);
                compared++;
                if (original != again || saved != Save(saved))
                {
                    different.Add($"{version?.ToString() ?? "none"} {document.Variant} {Describe(original)} {Describe(again)} {reference.LastError}");
                }
            }
        }

        Assert.True(compared > 0);
        Assert.True(different.Count == 0, $"{different.Count} of {compared} documents differ once saved:\n" + string.Join('\n', different.Take(20)));
    }

    // The text the editor saves for a document, or null when the reader does not accept it.
    private static string Save(string json)
    {
        var asset = new ParticleEffectAsset();
        try
        {
            asset.Load(JObject.Parse(json));
        }
        catch (Exception)
        {
            return null;
        }

        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node);
        return node.ToString();
    }

    [GpuTheory]
    [InlineData("mesh", 3)]
    [InlineData("mesh", 10)]
    [InlineData("mesh", 10)]
    [InlineData("mesh_forces", 10)]
    public void WrittenMeshDocuments_DrawAsTheCapturedReference(string name, int version)
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var assets = new AssetContentManager();
            assets.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
            StaticModel model = CreateModel();
            var info = new AssetInfo(ParticleStackReference.ModelId) { Name = "Reference", FileName = "reference.staticModel" };
            assets.RuntimeContext = new EngineRuntimeContext(null, Path.GetTempPath(), id => id == ParticleStackReference.ModelId ? info : null);
            assets.RegisterAssetLoader(typeof(StaticModel), new ModelLoader(model));
            var owned = new List<ParticleMeshResources>();
            try
            {
                var reference = new ParticleStackReference
                {
                    PrepareMeshes = instance =>
                    {
                        foreach (ParticleEmitterRuntime emitter in instance.Emitters)
                        {
                            if (emitter.Definition.FindModule<DrawModule>().RenderMode == ParticleRenderMode.Mesh)
                            {
                                var resources = new ParticleMeshResources(emitter.Definition, assets);
                                owned.Add(resources);
                                emitter.MeshResources = resources;
                            }
                        }
                    },
                };
                ParticleStackReferenceDocuments.Profile mesh = ParticleStackReferenceDocuments.Profiles.Single(p => p.Name == name);
                ulong combined = 14695981039346656037UL;
                var details = new StringBuilder();
                foreach (ParticleStackReferenceDocuments.Document document in ParticleStackReferenceDocuments.Create(mesh, version))
                {
                    ulong hash = reference.Play(document.Json);
                    combined = (combined ^ hash) * 1099511628211UL;
                    details.AppendLine($"{name}-drawn@{version} {Describe(hash)} {document.Variant}");
                }

                Check($"drawn:{name}@{version}:", [($"drawn:{name}@{version}:", combined)], details);
            }
            finally
            {
                foreach (ParticleMeshResources resources in owned)
                {
                    resources.Dispose();
                }

                model.Meshes[0].VertexBuffer?.Dispose();
                model.Meshes[0].IndexBuffer?.Dispose();
            }
        });
    }

    /// <summary>Every key the reader knows appears in a written document, so that a new one cannot be left out of the set.</summary>
    [Fact]
    public void WrittenDocuments_CoverEveryKeyOfTheReader()
    {
        string source = File.ReadAllText(Path.Combine(Root(), "CasaEngine", "Framework", "Particles", "Serialization", "ParticleEffectAssetJsonSerializer.cs"));
        var read = Regex.Matches(source, "(?:\\[|Read(?:Float|Bool|StretchKey|Channel)\\()\"([a-z0-9_]+)\"")
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
        var written = new HashSet<string>(StringComparer.Ordinal);
        foreach (ParticleStackReferenceDocuments.Profile profile in ParticleStackReferenceDocuments.Profiles)
        {
            ParticleStackReferenceDocuments.Document full = ParticleStackReferenceDocuments
                .Create(profile, ParticleStackReferenceDocuments.LastFixedVersion)
                .First();
            written.UnionWith(JObject.Parse(full.Json).Descendants().OfType<JProperty>().Select(property => property.Name));
        }

        Assert.True(read.Count > 80, $"The keys of the reader are no longer found: {read.Count}.");
        // "modules" is the key of version 11, which these documents do not reach.
        string[] missing = read.Except(written).Except(["modules"]).Order(StringComparer.Ordinal).ToArray();
        Assert.True(missing.Length == 0, "Keys of the reader that no written document sets: " + string.Join(", ", missing));
    }

    private static IEnumerable<int?> Versions()
    {
        yield return null;
        for (int version = 1; version <= ParticleStackReferenceDocuments.LastFixedVersion; version++)
        {
            yield return version;
        }
    }

    private static string Describe(ulong hash)
        => hash == ParticleStackReference.Refused ? "refused" : hash.ToString("X16", CultureInfo.InvariantCulture);

    private static void WriteDetails(string folder, string prefix, StringBuilder details)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, prefix.Replace(':', '_').Replace('@', '_') + ".txt"), details.ToString());
    }

    private static void Check(string prefix, IReadOnlyList<(string Key, ulong Hash)> actual, StringBuilder details)
    {
        var lines = File.Exists(ReferenceFile)
            ? File.ReadAllLines(ReferenceFile).Where(line => line.Length != 0 && line[0] != '#').ToList()
            : new List<string>();
        if (CaptureFolder is { Length: > 0 } folder)
        {
            lines.RemoveAll(line => line.StartsWith(prefix, StringComparison.Ordinal));
            lines.AddRange(actual.Select(entry => $"{entry.Key} {entry.Hash.ToString("X16", CultureInfo.InvariantCulture)}"));
            lines.Sort(StringComparer.Ordinal);
            lines.Insert(0, "# Captured by ParticleStackReferenceTests; x64 and .NET 9.");
            File.WriteAllText(ReferenceFile, string.Join('\n', lines) + '\n');
            WriteDetails(folder, prefix, details);
            Assert.Fail($"Captured {actual.Count} references with prefix {prefix}.");
        }

        if (DetailsFolder is { Length: > 0 } detailsFolder)
        {
            WriteDetails(detailsFolder, prefix, details);
        }

        var expected = lines.Where(line => line.StartsWith(prefix, StringComparison.Ordinal)).ToList();
        var got = actual.Select(entry => $"{entry.Key} {entry.Hash:X16}").Order(StringComparer.Ordinal).ToList();
        Assert.NotEmpty(expected);
        string[] differences = expected.Except(got).Select(line => "expected " + line)
            .Concat(got.Except(expected).Select(line => "actual   " + line))
            .ToArray();
        Assert.True(differences.Length == 0, "The playback differs from the captured reference (CASA_PARTICLE_DETAILS names the documents):\n" + string.Join('\n', differences));
    }

    private static StaticModel CreateModel()
    {
        var mesh = new StaticModelMesh { Material = new LitDiffuseMaterial { DiffuseColor = Color.White } };
        mesh.SetData(
        [
            new VertexPositionNormalTexture(new Vector3(-0.5f, 0f, -0.25f), Vector3.Up, Vector2.Zero),
            new VertexPositionNormalTexture(new Vector3(0.75f, 0f, -0.5f), Vector3.Up, Vector2.UnitX),
            new VertexPositionNormalTexture(new Vector3(0.4f, 0.3f, 0.5f), Vector3.Up, Vector2.One),
        ], [0, 1, 2]);
        var model = new StaticModel { RootNode = new StaticModelNode() };
        model.RootNode.Children.Add(new StaticModelNode { MeshIndex = 0 });
        model.Meshes.Add(mesh);
        return model;
    }

    private static string Root()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }

    private sealed class ModelLoader(StaticModel model) : IAssetLoader
    {
        public bool IsFileSupported(string fileName) => true;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => model;
    }
}
