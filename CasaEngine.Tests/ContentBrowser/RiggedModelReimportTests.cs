using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>A reimport of a rigged model keeps its asset ids and what the author added to it (ADR-0514, ADR-0517).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class RiggedModelReimportTests : IDisposable
{
    private const string PngA = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";
    private const string PngB = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineRiggedReimport", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _errors = new();

    public RiggedModelReimportTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));
        _service.ErrorOccurred += _errors.Add;
    }

    public void Dispose()
    {
        _service.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_root, true);
    }

    [Fact]
    public void Reimport_OfAChangedMovement_UpdatesTheClipAndKeepsItsEventsAndEveryId()
    {
        string original = Import();
        Edit("hero_walk.skeletonAnim", clip => clip["events"] = new JArray(new JObject { ["time_seconds"] = 0.5f, ["event_name"] = "Step" }));
        Edit("hero.model", model => model["animation_events"] = new JObject
        {
            ["walk"] = new JArray(new JObject { ["time_seconds"] = 0.25f, ["event_name"] = "Added" }),
        });
        var ids = Ids();
        byte[] modelFile = File.ReadAllBytes(Full("hero.model"));
        Write(original, clips: [("walk", 3f)]);

        var plan = Plan(original);
        Assert.Contains("hero_walk.skeletonAnim", plan.Report.Updated);
        Assert.Empty(plan.AddedEntries);
        Apply(plan);

        Assert.Equal(ids, Ids());
        Assert.Equal(modelFile, File.ReadAllBytes(Full("hero.model")));
        var walk = Json("hero_walk.skeletonAnim");
        Assert.Equal("Step", (string)walk["events"]![0]!["event_name"]!);
        Assert.Contains("\"x\": 3", walk.ToString());
    }

    [Fact]
    public void Reimport_OfAnUnchangedSource_ChangesNothing()
    {
        string original = Import();

        var plan = Plan(original);

        Assert.Empty(plan.Files);
        Assert.Empty(plan.AddedEntries);
        Assert.True(FileReplacement.TryApply(_project, plan.Files, plan.AddedEntries, plan.Record, out var replacement, out _));
        Assert.False(replacement!.HasChanges);
    }

    [Fact]
    public void Reimport_WithANewClip_AddsItAtTheEnd_AndKeepsTheDefaultOne()
    {
        string original = Import();
        string defaultClip = (string)Json("hero.model")["default_animation_clip_asset_id"]!;
        Write(original, clips: [("jump", 2f), ("walk", 1f)]);

        var plan = Plan(original);
        Apply(plan);

        var model = Json("hero.model");
        Assert.Equal(defaultClip, (string)model["default_animation_clip_asset_id"]!);
        Assert.Equal(new[] { defaultClip, IdOf("hero_jump.skeletonAnim") }, ClipIds(model));
    }

    [Fact]
    public void Reimport_WithARenamedClip_KeepsTheOldOneWhileItLoads()
    {
        string original = Import();
        string walk = IdOf("hero_walk.skeletonAnim");
        Write(original, clips: [("stride", 1f)]);

        var plan = Plan(original);
        Apply(plan);

        Assert.True(File.Exists(Full("hero_walk.skeletonAnim")));
        Assert.Contains("hero_walk.skeletonAnim", plan.Report.Unused);
        Assert.Equal(new[] { walk, IdOf("hero_stride.skeletonAnim") }, ClipIds(Json("hero.model")));
    }

    [Fact]
    public void Reimport_WithARenamedBone_ListsIt_AndTakesOutTheClipThatNoLongerLoads()
    {
        string original = Import();
        Write(original, bone: "Hand", clips: [("stride", 1f)]);

        var plan = Plan(original);
        Apply(plan);

        Assert.Contains(plan.Report.Notes, note => note.Contains("Arm"));
        Assert.Contains(plan.Report.Notes, note => note.Contains("hero_walk.skeletonAnim"));
        Assert.True(File.Exists(Full("hero_walk.skeletonAnim")));
        var model = Json("hero.model");
        Assert.Equal(new[] { IdOf("hero_stride.skeletonAnim") }, ClipIds(model));
        Assert.Equal(IdOf("hero_stride.skeletonAnim"), (string)model["default_animation_clip_asset_id"]!);
    }

    [Fact]
    public void Reimport_WithASoundOnABoneThatIsGone_IsRefusedAndWritesNothing()
    {
        string original = Import();
        Edit("hero_walk.skeletonAnim", clip => clip["events"] = new JArray(new JObject
        {
            ["time_seconds"] = 0.5f,
            ["event_name"] = "Step",
            ["sound"] = new JObject { ["sound_asset_id"] = Guid.NewGuid().ToString(), ["bone"] = "Arm", ["follow"] = true },
        }));
        Write(original, bone: "Hand");

        Assert.Null(EditorAssetImportService.PlanRiggedModelReimport(SourceId("hero.gltf"), original, out string? error));

        Assert.StartsWith("'hero.gltf' is not imported:", error);
        Assert.Contains("walk", error);
        Assert.Contains("Arm", error);
    }

    [Fact]
    public void Reimport_OfASourceThatIsNoLongerRigged_IsRefused()
    {
        string original = Import();
        Write(original, clips: [], skinned: false);

        Assert.Null(EditorAssetImportService.PlanRiggedModelReimport(SourceId("hero.gltf"), original, out string? error));

        Assert.StartsWith("'hero.gltf' is not imported: it no longer has a skeleton", error);
    }

    [Fact]
    public void Reimport_OfAGltfThatCitesABuffer_UpdatesItsGlbWhenOnlyTheBufferChanged()
    {
        string original = Import(externalBuffer: true);
        var ids = Ids();
        byte[] gltf = File.ReadAllBytes(original);
        Write(original, externalBuffer: true, clips: [("walk", 3f)]);
        Assert.Equal(gltf, File.ReadAllBytes(original));

        var plan = Plan(original);
        Apply(plan);

        Assert.Contains("hero.glb", plan.Report.Updated);
        Assert.Equal(ids, Ids());
    }

    [Fact]
    public void Reimport_OfAModelWhoseGeometryIsTheGltfCopy_GivesItAGlbAndOverwritesNoOtherOne()
    {
        string original = Import();
        Write(original, externalBuffer: true, clips: [("walk", 3f)]);
        File.WriteAllText(Full("hero.glb"), "the author's file");
        string model = IdOf("hero.model");

        Apply(Plan(original));

        Assert.Equal("the author's file", File.ReadAllText(Full("hero.glb")));
        Assert.Equal(model, IdOf("hero.model"));
        Assert.Equal(IdOf("hero_2.glb"), (string)Json("hero.model")["geometry_asset_id"]!);
    }

    [Fact]
    public void Reimport_OfAModelTheAuthorGaveAnotherGeometry_LeavesThatFileAndUsesItsOwnGlbAgain()
    {
        string original = Import(externalBuffer: true);
        byte[] mine = File.ReadAllBytes(Full("hero.glb"));
        File.WriteAllBytes(Full("mine.glb"), mine);
        EditorAssetCatalogService.Add(new AssetInfo(Guid.NewGuid()) { Name = "mine", FileName = "mine.glb", AssetType = AssetInfo.InferAssetType("mine.glb") });
        Edit("hero.model", model => model["geometry_asset_id"] = IdOf("mine.glb"));
        Write(original, externalBuffer: true, clips: [("walk", 3f)]);

        var plan = Plan(original);
        Apply(plan);

        Assert.Empty(plan.AddedEntries);
        Assert.Equal(mine, File.ReadAllBytes(Full("mine.glb")));
        Assert.Equal(IdOf("hero.glb"), (string)Json("hero.model")["geometry_asset_id"]!);
        Assert.Contains(plan.Report.Notes, note => note.Contains("mine.glb"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reimport_WithACitedFileMissingOrCutShort_IsRefusedAndNamesIt(bool missing)
    {
        string original = Import(externalBuffer: true);
        string buffer = Path.Combine(_source, "hero.bin");
        if (missing)
        {
            File.Delete(buffer);
        }
        else
        {
            File.WriteAllBytes(buffer, File.ReadAllBytes(buffer)[..10]);
        }

        Assert.Null(EditorAssetImportService.PlanRiggedModelReimport(SourceId("hero.gltf"), original, out string? error));

        Assert.Contains("hero.bin", error);
    }

    [Fact]
    public void Reimport_AfterAnInterruptedOne_RenewsTheRecordedHashes()
    {
        string original = Import();
        byte[] oldRecords = File.ReadAllBytes(ImportSourceStore.GetPath(_project));
        Write(original, clips: [("walk", 3f)]);
        var interrupted = Plan(original);
        Assert.Equal(Full("hero.gltf"), interrupted.Files[^1].Path);
        Apply(interrupted);
        File.WriteAllBytes(ImportSourceStore.GetPath(_project), oldRecords);

        var plan = Plan(original);

        Assert.Empty(plan.Files);
        Assert.Equal(interrupted.Record.Products.ToHashSet(), plan.Record.Products.ToHashSet());
    }

    [Fact]
    public void Reimport_OfAConvertedSource_UpdatesTheSameGlb_AndKeepsItWhenTheSourceDidNotChange()
    {
        string original = Path.Combine(_source, "hero.dae");
        WriteCollada(original, 1f);
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        var ids = Ids();

        var unchanged = PlanOf("hero.dae", original);
        Assert.Empty(unchanged.Files);

        WriteCollada(original, 3f);
        var plan = PlanOf("hero.dae", original);
        Apply(plan);

        Assert.Contains("hero.glb", plan.Report.Updated);
        Assert.Equal(ids, Ids());
    }

    [Fact]
    public void Reimport_OfFilesTheImportDidNotMake_LeavesThemAndMakesOthers()
    {
        string original = Import(externalBuffer: true);
        string records = ImportSourceStore.GetPath(_project);
        File.WriteAllText(records, File.ReadAllText(records).Replace("\"created\": true", "\"created\": false"));
        var before = Directory.GetFiles(_project).Where(path => !path.EndsWith(".json") && !path.EndsWith("hero.gltf"))
            .ToDictionary(path => path, File.ReadAllBytes);
        Write(original, bone: "Hand", externalBuffer: true, clips: [("walk", 3f)]);

        var plan = Plan(original);
        Apply(plan);

        Assert.All(before, file => Assert.Equal(file.Value, File.ReadAllBytes(file.Key)));
        Assert.Contains("hero_2.model", plan.AddedEntries.Select(entry => entry.FileName));
        Assert.Contains(plan.Report.Notes, note => note.Contains("hero_2.model") && note.Contains("hero.model"));
        Assert.Contains(plan.Report.Notes, note => note.Contains("worlds") && note.Contains("hero.model"));
    }

    [Theory]
    [InlineData("hero.ply")]
    [InlineData("hero.obj")]
    public void Reimport_WithoutARecord_OfARiggedModelAnotherSourceMayHaveMade_IsRefusedAndNamesIt(string other)
    {
        string original = Import();
        File.Delete(ImportSourceStore.GetPath(_project));
        File.WriteAllText(Full(other), "another source");

        Assert.Null(EditorAssetImportService.PlanRiggedModelReimport(SourceId("hero.gltf"), original, out string? error));

        Assert.Contains(other, error);
    }

    // The game reads that .gltf itself: it made the model, not the other source.
    [Fact]
    public void Reimport_WithoutARecord_OfAModelWhoseGeometryIsAnotherSource_IsRefusedAndNamesIt()
    {
        Import();
        File.Delete(ImportSourceStore.GetPath(_project));
        File.WriteAllText(Full("hero.dae"), "another source");
        EditorAssetCatalogService.Add(new AssetInfo(Guid.NewGuid()) { Name = "hero.dae", FileName = "hero.dae", AssetType = "dae" });
        string original = Path.Combine(_source, "hero.dae");
        WriteCollada(original, 1f);

        Assert.Null(EditorAssetImportService.PlanRiggedModelReimport(SourceId("hero.dae"), original, out string? error));

        Assert.Contains("'hero.gltf'", error);
    }

    [Fact]
    public void Reimport_RunAgainAfterAStopThatLeftTheNewGlb_TakesItBack()
    {
        string original = Import();
        Write(original, externalBuffer: true, clips: [("walk", 3f)]);
        var stopped = Plan(original);
        FileReplacement.BeforeExchange = path =>
        {
            if (Path.GetFileName(path) == "AssetInfos.json")
            {
                throw new OperationCanceledException("stopped");
            }
        };
        try
        {
            Assert.Throws<OperationCanceledException>(() => FileReplacement.TryApply(_project, stopped.Files, stopped.AddedEntries, stopped.Record, out _, out _));
        }
        finally
        {
            FileReplacement.BeforeExchange = null;
        }

        Apply(Plan(original));

        Assert.Empty(Directory.GetFiles(_project, "*_2.*"));
        Assert.Equal(IdOf("hero.glb"), (string)Json("hero.model")["geometry_asset_id"]!);
    }

    // ---- helpers ----

    private string Import(bool externalBuffer = false)
    {
        string original = Path.Combine(_source, "hero.gltf");
        Write(original, externalBuffer: externalBuffer);
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        Assert.Empty(_errors);
        return original;
    }

    private ModelReimportPlan Plan(string original) => PlanOf("hero.gltf", original);

    private ModelReimportPlan PlanOf(string copy, string original)
    {
        var plan = EditorAssetImportService.PlanRiggedModelReimport(SourceId(copy), original, out string? error);
        Assert.True(plan != null, error);
        return plan!;
    }

    // Applied, the model loads the way the game loads it.
    private void Apply(ModelReimportPlan plan, string model = "hero.model")
    {
        Assert.True(FileReplacement.TryApply(_project, plan.Files, plan.AddedEntries, plan.Record, out _, out string? error), error);
        var manager = new AssetContentManager();
        AssetLoaderRegistry.RegisterLoaders(manager);
        var mesh = manager.LoadCopy<SkinnedMesh>(plan.Record.Products.Single(product => product.Role == ImportedProductRole.Model).AssetId);
        mesh.Initialize(manager);
        Assert.NotNull(mesh.RiggedModel);
        Assert.Equal(ClipIds(Json(AssetCatalog.Get(mesh.Id)?.FileName ?? model)).Length, mesh.AnimationClips.Count);
    }

    private string Full(string relative) => Path.Combine(_project, relative);

    private static Guid SourceId(string relative) => AssetCatalog.GetByFileName(relative)!.Id;

    private static string IdOf(string relative) => SourceId(relative).ToString();

    private JObject Json(string relative) => JObject.Parse(File.ReadAllText(Full(relative)));

    private void Edit(string relative, Action<JObject> change)
    {
        var document = Json(relative);
        change(document);
        File.WriteAllText(Full(relative), document.ToString());
    }

    private static string[] ClipIds(JObject model) => model["animation_clip_asset_ids"]!.Select(id => (string)id!).ToArray();

    private static List<(string, Guid)> Ids()
        => AssetCatalog.AssetInfos.Select(info => (info.FileName, info.Id)).OrderBy(info => info.FileName).ToList();

    // A triangle bound to one bone; each clip moves the bone along x by its distance.
    private void Write(string path, string bone = "Arm", (string Name, float Distance)[]? clips = null, bool externalBuffer = false,
        bool skinned = true)
    {
        clips ??= [("walk", 1f)];
        using var stream = new MemoryStream();
        var views = new JArray();
        var accessors = new JArray();
        using var writer = new BinaryWriter(stream);
        int Accessor(string type, int componentType, int count, float[]? floats, byte[]? bytes = null, JArray? min = null, JArray? max = null)
        {
            int offset = (int)stream.Length;
            foreach (float value in floats ?? [])
            {
                writer.Write(value);
            }

            writer.Write(bytes ?? []);
            writer.Flush();
            views.Add(new JObject { ["buffer"] = 0, ["byteOffset"] = offset, ["byteLength"] = (int)stream.Length - offset });
            var accessor = new JObject { ["bufferView"] = views.Count - 1, ["componentType"] = componentType, ["count"] = count, ["type"] = type };
            if (min != null)
            {
                accessor["min"] = min;
                accessor["max"] = max;
            }

            accessors.Add(accessor);
            return accessors.Count - 1;
        }

        var attributes = new JObject
        {
            ["POSITION"] = Accessor("VEC3", 5126, 3, [0, 0, 0, 1, 0, 0, 0, 1, 0], min: new JArray(0, 0, 0), max: new JArray(1, 1, 0)),
        };
        if (skinned)
        {
            attributes["WEIGHTS_0"] = Accessor("VEC4", 5126, 3, [1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0]);
            attributes["JOINTS_0"] = Accessor("VEC4", 5121, 3, null, new byte[12]);
        }

        var animations = new JArray();
        foreach (var (name, distance) in clips)
        {
            int times = Accessor("SCALAR", 5126, 2, [0, 1], min: new JArray(0), max: new JArray(1));
            int values = Accessor("VEC3", 5126, 2, [0, 0, 0, distance, 0, 0]);
            animations.Add(new JObject
            {
                ["name"] = name,
                ["samplers"] = new JArray(new JObject { ["input"] = times, ["output"] = values }),
                ["channels"] = new JArray(new JObject { ["sampler"] = 0, ["target"] = new JObject { ["node"] = 1, ["path"] = "translation" } }),
            });
        }

        byte[] buffer = stream.ToArray();
        string uri = "data:application/octet-stream;base64," + Convert.ToBase64String(buffer);
        if (externalBuffer)
        {
            uri = "hero.bin";
            File.WriteAllBytes(Path.Combine(_source, uri), buffer);
        }

        var root = new JObject
        {
            ["asset"] = new JObject { ["version"] = "2.0" },
            ["scene"] = 0,
            ["scenes"] = new JArray(new JObject { ["nodes"] = skinned ? new JArray(0, 1) : new JArray(0) }),
            ["nodes"] = new JArray(new JObject { ["name"] = "Body", ["mesh"] = 0 }),
            ["meshes"] = new JArray(new JObject { ["primitives"] = new JArray(new JObject { ["attributes"] = attributes }) }),
            ["buffers"] = new JArray(new JObject { ["uri"] = uri, ["byteLength"] = buffer.Length }),
            ["bufferViews"] = views,
            ["accessors"] = accessors,
        };
        if (skinned)
        {
            root["nodes"]![0]!["skin"] = 0;
            ((JArray)root["nodes"]!).Add(new JObject { ["name"] = bone });
            root["skins"] = new JArray(new JObject { ["joints"] = new JArray(1) });
        }

        if (animations.Count > 0)
        {
            root["animations"] = animations;
        }

        File.WriteAllText(path, root.ToString());
    }

    [Fact]
    public void Reimport_OfAConvertedSource_WhoseImageChangedAlone_UpdatesTheGlbThatHoldsIt()
    {
        string original = Path.Combine(_source, "hero.dae");
        string image = Path.Combine(_source, "skin.png");
        File.WriteAllBytes(image, Convert.FromBase64String(PngA));
        WriteCollada(original, 1f, "skin.png");
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        Assert.Empty(PlanOf("hero.dae", original).Files);
        File.WriteAllBytes(image, Convert.FromBase64String(PngB));

        var plan = PlanOf("hero.dae", original);
        Apply(plan);

        Assert.Contains("hero.glb", plan.Report.Updated);
        var images = SharpGLTF.Schema2.ModelRoot.Load(Full("hero.glb")).LogicalImages;
        Assert.Equal(Convert.FromBase64String(PngB), Assert.Single(images).Content.Content.ToArray());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reimport_KeepsTheSkeletonTheAuthorGaveTheModel(bool remembered)
    {
        string original = Import();
        Guid skeletonId = GiveAnotherSkeleton();
        byte[] chosen = File.ReadAllBytes(Full("custom.skeleton"));
        if (!remembered)
        {
            File.Delete(ImportSourceStore.GetPath(_project));
        }

        Write(original, clips: [("walk", 3f)]);

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(skeletonId.ToString(), (string)Json("hero.model")["skeleton_asset_id"]!);
        Assert.Equal(chosen, File.ReadAllBytes(Full("custom.skeleton")));
        Assert.Contains(plan.Report.Notes, note => note.Contains("custom.skeleton"));
    }

    [Fact]
    public void Reimport_WhenTheSkeletonOfTheAuthorDoesNotFitTheSource_IsRefusedAndNamesIt()
    {
        string original = Import();
        GiveAnotherSkeleton();
        Write(original, bone: "Hand", clips: [("walk", 1f)]);

        Assert.Null(EditorAssetImportService.PlanRiggedModelReimport(SourceId("hero.gltf"), original, out string? error));

        Assert.Contains("custom.skeleton", error);
    }

    // A copy of the skeleton of the import, that the author made the model and its clip use (the game wants the same one).
    private Guid GiveAnotherSkeleton()
    {
        var entry = new AssetInfo(Guid.NewGuid()) { Name = "custom", FileName = "custom.skeleton", AssetType = AssetInfo.InferAssetType("custom.skeleton") };
        var document = Json("hero.skeleton");
        document["id"] = entry.Id.ToString();
        File.WriteAllText(Full("custom.skeleton"), document.ToString());
        EditorAssetCatalogService.Add(entry);
        Edit("hero.model", model => model["skeleton_asset_id"] = entry.Id.ToString());
        Edit("hero_walk.skeletonAnim", clip => clip["skeleton_asset_id"] = entry.Id.ToString());
        return entry.Id;
    }

    [Theory]
    [InlineData("ImportSources.json")]
    [InlineData("AssetInfos.json")]
    public void Reimport_RunAgainAfterAStoppedEditor_DoublesNothing(string stoppedBefore)
    {
        string original = Import();
        Write(original, clips: [("jump", 2f), ("walk", 1f)]);
        var stopped = Plan(original);
        FileReplacement.BeforeExchange = path =>
        {
            if (Path.GetFileName(path) == stoppedBefore)
            {
                throw new OperationCanceledException("stopped");
            }
        };
        try
        {
            Assert.Throws<OperationCanceledException>(() => FileReplacement.TryApply(_project, stopped.Files, stopped.AddedEntries, stopped.Record, out _, out _));
        }
        finally
        {
            FileReplacement.BeforeExchange = null;
        }

        var plan = Plan(original);
        Apply(plan);

        Assert.Empty(Directory.GetFiles(_project, "*_2.*"));
        Assert.Equal(new[] { IdOf("hero_walk.skeletonAnim"), IdOf("hero_jump.skeletonAnim") }, ClipIds(Json("hero.model")));
        Assert.DoesNotContain(plan.Report.Notes, note => note.Contains("taken out"));
    }

    [Fact]
    public void Reimport_OfAConvertedSourceWhoseImageIsGone_IsRefusedAndNamesIt()
    {
        string original = Path.Combine(_source, "hero.dae");
        string image = Path.Combine(_source, "skin.png");
        File.WriteAllBytes(image, Convert.FromBase64String(PngA));
        WriteCollada(original, 1f, "skin.png");
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        File.Delete(image);

        Assert.Null(EditorAssetImportService.PlanRiggedModelReimport(SourceId("hero.dae"), original, out string? error));

        Assert.Contains("skin.png", error);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reimport_OfAClipCorrectedByHand_SaysThatItsMovementIsReplaced(bool remembered)
    {
        string original = Import();
        Edit("hero_walk.skeletonAnim", clip => clip["joint_tracks"]![0]!["translation_keyframes"]![1]!["value"]!["x"] = 7f);
        if (!remembered)
        {
            File.Delete(ImportSourceStore.GetPath(_project));
        }

        var plan = Plan(original);
        Apply(plan);

        Assert.DoesNotContain("\"x\": 7", Json("hero_walk.skeletonAnim").ToString());
        Assert.Contains(plan.Report.Notes, note => note.Contains("hero_walk.skeletonAnim") && note.Contains("movement"));
    }

    [Theory]
    [InlineData("hero.skeleton")]
    [InlineData("hero_walk.skeletonAnim")]
    [InlineData("hero.glb")]
    public void Reimport_OfAFileAnotherSourceHolds_LeavesItAndMakesAnotherOne(string shared)
    {
        string original = Import(externalBuffer: true);
        var record = Assert.Single(ImportSourceStore.FindRecords(_project, SourceId("hero.gltf")));
        var other = record with { SourceId = Guid.NewGuid(), Products = [record.Products.Single(product => product.AssetId == SourceId(shared))] };
        Assert.True(FileReplacement.TryApply(_project, Array.Empty<FileContent>(), Array.Empty<AssetInfo>(), other, out _, out _));
        byte[] held = File.ReadAllBytes(Full(shared));
        Write(original, bone: "Hand", externalBuffer: true, clips: [("walk", 3f)]);

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(held, File.ReadAllBytes(Full(shared)));
        Assert.Contains(plan.Report.Notes, note => note.Contains($"'{shared}' is used by another"));
    }

    [Fact]
    public void Reimport_OfAnUnchangedConvertedSource_KeepsAGlbThatHoldsTheSameImagesInOtherBytes()
    {
        string original = Path.Combine(_source, "hero.dae");
        File.WriteAllBytes(Path.Combine(_source, "skin.png"), Convert.FromBase64String(PngA));
        WriteCollada(original, 1f, "skin.png");
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        // Stands for a conversion that gives other bytes for the same source.
        var converted = SharpGLTF.Schema2.ModelRoot.Load(Full("hero.glb"));
        converted.Asset.Generator = "another conversion";
        converted.SaveGLB(Full("hero.glb"), new SharpGLTF.Schema2.WriteSettings { Validation = SharpGLTF.Validation.ValidationMode.Skip });

        var plan = PlanOf("hero.dae", original);

        Assert.Empty(plan.Files);
    }

    [Fact]
    public void Reimport_WithoutARecord_OfAModelOnAGeometryWithAnotherName_LeavesThatFile()
    {
        string original = Import(externalBuffer: true);
        byte[] mine = File.ReadAllBytes(Full("hero.glb"));
        File.Move(Full("hero.glb"), Full("mine.glb"));
        Assert.True(EditorAssetCatalogService.TryRemoveEntry(SourceId("hero.glb"), out _));
        var entry = new AssetInfo(Guid.NewGuid()) { Name = "mine", FileName = "mine.glb", AssetType = AssetInfo.InferAssetType("mine.glb") };
        EditorAssetCatalogService.Add(entry);
        Edit("hero.model", model => model["geometry_asset_id"] = entry.Id.ToString());
        File.Delete(ImportSourceStore.GetPath(_project));
        Write(original, externalBuffer: true, clips: [("walk", 3f)]);

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(mine, File.ReadAllBytes(Full("mine.glb")));
        Assert.NotEqual(entry.Id.ToString(), (string)Json("hero.model")["geometry_asset_id"]!);
    }

    // What the menu of the Content Browser asks: it never throws on what the file of a model holds.
    [Theory]
    [InlineData("{ \"id\": 1 }")]
    [InlineData("[ 1 ]")]
    [InlineData("12")]
    [InlineData("null")]
    public void FindingTheTarget_OfAModelWithAnAbnormalGeometryId_DoesNotThrow(string value)
    {
        Import(externalBuffer: true);
        Edit("hero.model", model => model["geometry_asset_id"] = JToken.Parse(value));
        File.Delete(ImportSourceStore.GetPath(_project));

        Assert.Null(Record.Exception(() => ModelReimportTarget.Find(Full("hero.model"))));
    }

    [Theory]
    [InlineData("hero.gltf", true)]
    [InlineData("hero.gltf", false)]
    [InlineData("hero.dae", true)]
    [InlineData("hero.dae", false)]
    public void Reimport_WithoutARecord_NextToAGlbImportedAsASource_IsRefusedAndWritesNothing(string second, bool hasItsOwnModel)
    {
        string glb = Path.Combine(_source, "hero.glb");
        string draft = Path.Combine(_source, "draft.gltf");
        Write(draft);
        SharpGLTF.Schema2.ModelRoot.Load(draft).SaveGLB(glb);
        Assert.True(_service.TryImportOperation(new[] { glb }, _project, out _), string.Join("|", _errors));
        string original = Path.Combine(_source, second);
        if (second.EndsWith(".dae", StringComparison.Ordinal))
        {
            WriteCollada(original, 1f);
        }
        else
        {
            Write(original);
        }

        if (hasItsOwnModel)
        {
            Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        }
        else
        {
            File.Copy(original, Full(second));
            EditorAssetCatalogService.Add(new AssetInfo(Guid.NewGuid()) { Name = second, FileName = second, AssetType = AssetInfo.InferAssetType(second) });
        }

        File.Delete(ImportSourceStore.GetPath(_project));

        AssertRefusedForTheGlb(second, original);
    }

    // The .glb packed from an animated .gltf carries no mark of the import: it cannot be told from a file of the author.
    [Fact]
    public void Reimport_WithoutARecord_OfAPackedGltf_IsRefusedAndSaysToImportAgain()
    {
        string original = Import(externalBuffer: true);
        File.Delete(ImportSourceStore.GetPath(_project));

        AssertRefusedForTheGlb("hero.gltf", original);
    }

    [Fact]
    public void Reimport_WithoutARecord_OfAnAssimpConversion_WritesItsGlbAgain()
    {
        string original = ImportCollada();
        File.Delete(ImportSourceStore.GetPath(_project));
        byte[] before = File.ReadAllBytes(Full("hero.glb"));
        WriteCollada(original, 3f);

        var plan = PlanOf("hero.dae", original);
        Apply(plan);

        Assert.NotEqual(before, File.ReadAllBytes(Full("hero.glb")));
        Assert.Equal(IdOf("hero.glb"), (string)Json("hero.model")["geometry_asset_id"]!);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reimport_WithoutARecord_OfAGlbWithoutTheMarkOfTheConversion_IsRefused(bool readable)
    {
        string original = ImportCollada();
        File.Delete(ImportSourceStore.GetPath(_project));
        if (readable)
        {
            var converted = SharpGLTF.Schema2.ModelRoot.Load(Full("hero.glb"));
            converted.Asset.Generator = "a 3D software";
            converted.SaveGLB(Full("hero.glb"), new SharpGLTF.Schema2.WriteSettings { Validation = SharpGLTF.Validation.ValidationMode.Skip });
        }
        else
        {
            File.WriteAllText(Full("hero.glb"), "not a glb");
        }

        AssertRefusedForTheGlb("hero.dae", original);
    }

    [Fact]
    public void Reimport_WithoutARecord_OfAMarkedGlbThatAnotherRecordHoldsAsItsSource_IsRefused()
    {
        string original = ImportCollada();
        var record = Assert.Single(ImportSourceStore.FindRecords(_project, SourceId("hero.dae")));
        File.Delete(ImportSourceStore.GetPath(_project));
        var other = record with { SourceId = SourceId("hero.glb"), Products = [record.Products.Single(product => product.AssetId == SourceId("hero.glb"))] };
        Assert.True(FileReplacement.TryApply(_project, Array.Empty<FileContent>(), Array.Empty<AssetInfo>(), other, out _, out _));

        AssertRefusedForTheGlb("hero.dae", original);
    }

    [Fact]
    public void Reimport_WithoutARecord_OfAGlbSourceNextToAGltf_IsRefused()
    {
        string original = Path.Combine(_source, "hero.glb");
        string draft = Path.Combine(_source, "draft.gltf");
        Write(draft);
        SharpGLTF.Schema2.ModelRoot.Load(draft).SaveGLB(original);
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        File.Delete(ImportSourceStore.GetPath(_project));
        Write(Full("hero.gltf"));

        Assert.Null(EditorAssetImportService.PlanRiggedModelReimport(SourceId("hero.glb"), original, out string? error));

        Assert.Contains("'hero.gltf'", error);
    }

    private string ImportCollada()
    {
        string original = Path.Combine(_source, "hero.dae");
        WriteCollada(original, 1f);
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        return original;
    }

    private void AssertRefusedForTheGlb(string copy, string original)
    {
        string[] files = ["hero.glb", "hero.model", "hero.skeleton"];
        var before = files.Select(file => File.ReadAllBytes(Full(file))).ToArray();

        Assert.Null(EditorAssetImportService.PlanRiggedModelReimport(SourceId(copy), original, out string? error));

        Assert.Contains($"'{copy}'", error);
        Assert.Contains("'hero.glb'", error);
        Assert.Contains("again", error);
        Assert.Equal(before, files.Select(file => File.ReadAllBytes(Full(file))).ToArray());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AConvertedGlbRetouchedByHand_IsNotedWhenTheChangedSourceWritesItAgain(bool retouched)
    {
        string original = Import(externalBuffer: true);
        if (retouched)
        {
            var converted = SharpGLTF.Schema2.ModelRoot.Load(Full("hero.glb"));
            converted.Asset.Copyright = "retouched";
            converted.SaveGLB(Full("hero.glb"));
        }

        Write(original, externalBuffer: true, clips: [("walk", 3f)]);

        var plan = Plan(original);

        Assert.Equal(retouched, plan.Report.Notes.Any(note => note.Contains("'hero.glb' was changed by hand")));
    }

    // One node that holds a triangle and moves along x.
    private static void WriteCollada(string path, float distance, string? image = null)
    {
        string uvSource = image == null ? "" : """<source id="u"><float_array id="ua" count="6">0 0 1 0 0 1</float_array><technique_common><accessor source="#ua" count="3" stride="2"><param name="S" type="float"/><param name="T" type="float"/></accessor></technique_common></source>""";
        string triangles = image == null
            ? """<triangles count="1"><input semantic="VERTEX" source="#v" offset="0"/><p>0 1 2</p></triangles>"""
            : """<triangles count="1" material="m"><input semantic="VERTEX" source="#v" offset="0"/><input semantic="TEXCOORD" source="#u" offset="0"/><p>0 1 2</p></triangles>""";
        string materials = image == null ? "" : $"""
              <library_images><image id="img" name="img"><init_from>{image}</init_from></image></library_images>
              <library_effects><effect id="fx"><profile_COMMON>
                <newparam sid="surface"><surface type="2D"><init_from>img</init_from></surface></newparam>
                <newparam sid="sampler"><sampler2D><source>surface</source></sampler2D></newparam>
                <technique sid="common"><lambert><diffuse><texture texture="sampler" texcoord="UV"/></diffuse></lambert></technique>
              </profile_COMMON></effect></library_effects>
              <library_materials><material id="mat" name="Skin"><instance_effect url="#fx"/></material></library_materials>
            """;
        string binding = image == null
            ? """<instance_geometry url="#g"/>"""
            : """<instance_geometry url="#g"><bind_material><technique_common><instance_material symbol="m" target="#mat"/></technique_common></bind_material></instance_geometry>""";
        File.WriteAllText(path, $"""
            <?xml version="1.0" encoding="utf-8"?>
            <COLLADA xmlns="http://www.collada.org/2005/11/COLLADASchema" version="1.4.1">
              <asset><up_axis>Y_UP</up_axis></asset>
              {materials}
              <library_geometries><geometry id="g" name="g"><mesh>
                <source id="p"><float_array id="pa" count="9">0 0 0 1 0 0 0 1 0</float_array>
                  <technique_common><accessor source="#pa" count="3" stride="3"><param name="X" type="float"/><param name="Y" type="float"/><param name="Z" type="float"/></accessor></technique_common></source>
                {uvSource}
                <vertices id="v"><input semantic="POSITION" source="#p"/></vertices>
                {triangles}
              </mesh></geometry></library_geometries>
              <library_animations><animation id="walk" name="walk">
                <source id="t"><float_array id="ta" count="2">0 1</float_array><technique_common><accessor source="#ta" count="2"><param name="TIME" type="float"/></accessor></technique_common></source>
                <source id="o"><float_array id="oa" count="2">0 {distance}</float_array><technique_common><accessor source="#oa" count="2"><param name="X" type="float"/></accessor></technique_common></source>
                <source id="i"><Name_array id="ia" count="2">LINEAR LINEAR</Name_array><technique_common><accessor source="#ia" count="2"><param name="INTERPOLATION" type="name"/></accessor></technique_common></source>
                <sampler id="s"><input semantic="INPUT" source="#t"/><input semantic="OUTPUT" source="#o"/><input semantic="INTERPOLATION" source="#i"/></sampler>
                <channel source="#s" target="Body/location.X"/>
              </animation></library_animations>
              <library_visual_scenes><visual_scene id="S">
                <node id="Body" name="Body"><translate sid="location">0 0 0</translate>{binding}</node>
              </visual_scene></library_visual_scenes>
              <scene><instance_visual_scene url="#S"/></scene>
            </COLLADA>
            """);
    }
}
