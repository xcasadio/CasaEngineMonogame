using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>A reimport of a static model keeps its asset ids and what the author changed (ADR-0514).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class StaticModelReimportTests : IDisposable
{
    private const string PngA = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";
    private const string PngB = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private sealed record Part(string Name, string Material, float Red = 0.5f, string? Image = null);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineStaticReimport", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _errors = new();

    public StaticModelReimportTests()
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
    public void Reimport_OfAChangedGeometry_UpdatesTheModelAndKeepsEveryId()
    {
        string original = Import(new[] { new Part("Body", "Paint") });
        var ids = Ids();
        Write(original, new[] { new Part("Body", "Paint") }, height: 3);

        var plan = Plan(original);

        Assert.Contains("hero.staticModel", plan.Report.Updated);
        Assert.Contains("hero.gltf", plan.Report.Updated);
        Assert.Empty(plan.AddedEntries);
        Apply(plan);
        Assert.Equal(ids, Ids());
        Assert.Equal(File.ReadAllBytes(original), File.ReadAllBytes(Full("hero.gltf")));
        Assert.Equal(3f, (float)Model()["meshes"]![0]!["vertices"]![2]!["position"]!["y"]!);
    }

    [Fact]
    public void Reimport_OfAnUnchangedSource_ChangesNothing()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: PngA) });

        var plan = Plan(original);

        Assert.Empty(plan.Files);
        Assert.Empty(plan.AddedEntries);
        Assert.Empty(plan.Report.Kept);
        Assert.True(FileReplacement.TryApply(_project, plan.Files, plan.AddedEntries, plan.Record, out var replacement, out _));
        Assert.False(replacement!.HasChanges);
    }

    [Fact]
    public void Reimport_KeepsTheRetouchedMaterial_AndUpdatesTheOtherOne()
    {
        var parts = new[] { new Part("Body", "Paint", 0.2f), new Part("Wheel", "Rubber", 0.2f) };
        string original = Import(parts);
        var paint = Full("Paint.material");
        File.WriteAllText(paint, File.ReadAllText(paint).Replace("\"name\"", "\"note\": 1,\n  \"name\""));
        byte[] retouched = File.ReadAllBytes(paint);
        byte[] rubber = File.ReadAllBytes(Full("Rubber.material"));
        Write(original, new[] { new Part("Body", "Paint", 0.9f), new Part("Wheel", "Rubber", 0.9f) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(retouched, File.ReadAllBytes(paint));
        Assert.NotEqual(rubber, File.ReadAllBytes(Full("Rubber.material")));
        Assert.Equal(new[] { "Paint.material" }, plan.Report.Kept);
    }

    [Fact]
    public void Reimport_KeepsTheMaterialTheAuthorChoseForAPart()
    {
        var parts = new[] { new Part("Body", "Paint"), new Part("Wheel", "Rubber") };
        string original = Import(parts);
        var model = Model();
        model["meshes"]![0]!["material_asset_id"] = (string)model["meshes"]![1]!["material_asset_id"]!;
        File.WriteAllText(Full("hero.staticModel"), model.ToString());
        Write(original, parts, height: 2);

        Apply(Plan(original));

        var meshes = (JArray)Model()["meshes"]!;
        Assert.Equal((string)meshes[1]!["material_asset_id"]!, (string)meshes[0]!["material_asset_id"]!);
    }

    [Fact]
    public void Reimport_WithANewPart_KeepsTheNumbersOfTheOthers_AndNeverGivesBackANumber()
    {
        var parts = new[] { new Part("Body", "Paint"), new Part("Wheel", "Paint") };
        string original = Import(parts);
        var before = SlotNumbers();

        // Wheel goes, then another part comes.
        Write(original, new[] { new Part("Body", "Paint") });
        var removed = Plan(original);
        Apply(removed);
        Assert.Equal(before.Values.Max() + 1, removed.Record.NextSlotIndex);

        Write(original, new[] { new Part("Wing", "Paint"), new Part("Body", "Paint") });
        Apply(Plan(original));

        var after = SlotNumbers();
        var body = before.Keys.Single(name => name.Contains("Body"));
        Assert.Equal(before[body], after[body]);
        Assert.Equal(before.Values.Max() + 1, after.Single(pair => pair.Key.Contains("Wing")).Value);
    }

    [Fact]
    public void Reimport_WithAnImageInsertedBeforeAnother_DoesNotSwapThem()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: DataUri(PngA)) });
        var image = Single("hero-image-0.png");
        var imageId = AssetCatalog.GetByFileName(image)!.Id;
        Write(original, new[] { new Part("Wheel", "Rubber", Image: DataUri(PngB)), new Part("Body", "Paint", Image: DataUri(PngA)) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(Convert.FromBase64String(PngA), File.ReadAllBytes(Full(image)));
        Assert.Equal(imageId, AssetCatalog.GetByFileName(image)!.Id);
        var added = plan.AddedEntries.Single(entry => entry.FileName.EndsWith(".png"));
        Assert.Equal(Convert.FromBase64String(PngB), File.ReadAllBytes(Full(added.FileName)));
        Assert.Contains(imageId.ToString(), File.ReadAllText(Full("hero-image-0.texture")));
    }

    [Fact]
    public void Reimport_WithoutAMaterialOfBefore_KeepsItsFile()
    {
        string original = Import(new[] { new Part("Body", "Paint"), new Part("Wheel", "Rubber") });
        Write(original, new[] { new Part("Body", "Paint") });

        var plan = Plan(original);
        Apply(plan);

        Assert.True(File.Exists(Full("Rubber.material")));
        Assert.Contains("Rubber.material", plan.Report.Unused);
    }

    [Fact]
    public void Reimport_WithoutARecord_KeepsEveryMaterialThatIsThere()
    {
        var parts = new[] { new Part("Body", "Paint", 0.2f) };
        string original = Import(parts);
        File.Delete(ImportSourceStore.GetPath(_project));
        byte[] paint = File.ReadAllBytes(Full("Paint.material"));
        Write(original, new[] { new Part("Body", "Paint", 0.9f) }, height: 2);

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(paint, File.ReadAllBytes(Full("Paint.material")));
        Assert.Equal(new[] { "Paint.material" }, plan.Report.Kept);
        Assert.Contains("hero.staticModel", plan.Report.Updated);
        Assert.Single(Directory.GetFiles(_project, "*.material"));
    }

    [Fact]
    public void Reimport_OfAMaterialAnotherSourceAlsoUses_LeavesItAndSaysWhichFileWasMade()
    {
        string original = Import(new[] { new Part("Body", "Paint", 0.2f) });
        var record = Assert.Single(ImportSourceStore.FindRecords(_project, AssetCatalog.GetByFileName("hero.gltf")!.Id));
        var other = record with { SourceId = Guid.NewGuid() };
        Assert.True(FileReplacement.TryApply(_project, Array.Empty<FileContent>(), Array.Empty<AssetInfo>(), other, out _, out _));
        byte[] paint = File.ReadAllBytes(Full("Paint.material"));
        Write(original, new[] { new Part("Body", "Paint", 0.9f) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(paint, File.ReadAllBytes(Full("Paint.material")));
        Assert.True(File.Exists(Full("Paint_2.material")));
        Assert.Contains(plan.Report.Notes, note => note.Contains("Paint_2.material") && note.Contains("Paint.material"));
        Assert.Equal(AssetCatalog.GetByFileName("Paint_2.material")!.Id.ToString(), (string)Model()["meshes"]![0]!["material_asset_id"]!);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reimport_OfAPartWhoseMaterialChanged_KeepsItsNumber_AndTheChoiceOfTheAuthor(bool authorChose)
    {
        var parts = new[] { new Part("Body", "Paint"), new Part("Wheel", "Rubber") };
        string original = Import(parts);
        var before = SlotNumbers();
        var body = before.Keys.Single(name => name.Contains("Body"));
        var rubber = AssetCatalog.GetByFileName("Rubber.material")!.Id;
        if (authorChose)
        {
            var model = Model();
            model["meshes"]!.Single(mesh => (string)mesh["slot_name"]! == body)["material_asset_id"] = rubber.ToString();
            File.WriteAllText(Full("hero.staticModel"), model.ToString());
        }

        Write(original, new[] { new Part("Body", "Gold"), new Part("Wheel", "Rubber") });

        var plan = Plan(original);
        Apply(plan);

        var renamed = Model()["meshes"]!.Single(mesh => ((string)mesh["slot_name"]!).Contains("Body"));
        var name = (string)renamed["slot_name"]!;
        Assert.NotEqual(body, name);
        Assert.Equal(before[body], (int)renamed["material_slot_index"]!);
        var expected = authorChose ? rubber : AssetCatalog.GetByFileName("Gold.material")!.Id;
        Assert.Equal(expected.ToString(), (string)renamed["material_asset_id"]!);
        Assert.Contains(plan.Report.Notes, note => note.Contains(body) && note.Contains(name));
        Assert.Equal(authorChose, plan.Report.Notes.Any(note => note.Contains("Gold.material") && note.Contains("Rubber.material")));

        // What a world chose for the part follows: its name is gone, its number is not.
        var chosenByAWorld = new MaterialSlotOverride { SlotName = body, SlotIndex = before[body], MaterialAssetId = Guid.NewGuid() };
        var slot = new StaticModelMaterialSlot(before[body], name, 0, -1, new StaticModelMesh(), null);
        Assert.Same(chosenByAWorld, StaticModelMaterialSlots.FindMatchingOverride(new[] { chosenByAWorld }, slot));
    }

    [Fact]
    public void Reimport_WhenSeveralPartsCouldBeTheRenamedOne_GuessesNothingAndNamesThem()
    {
        // A node named after its material gets no suffix: two parts then have the same name apart from the material.
        var parts = new[] { new Part("Body [Paint]", "Paint"), new Part("Body [Rubber]", "Rubber") };
        string original = Import(parts);
        var before = SlotNumbers();
        var chosen = before.Keys.First();
        var model = Model();
        model["meshes"]![0]!["material_asset_id"] = (string)model["meshes"]![1]!["material_asset_id"]!;
        File.WriteAllText(Full("hero.staticModel"), model.ToString());
        Write(original, new[] { new Part("Body [Gold]", "Gold"), new Part("Body [Steel]", "Steel") });

        var plan = Plan(original);
        Apply(plan);

        var after = SlotNumbers();
        Assert.True(after.Values.Min() > before.Values.Max());
        Assert.All(before.Keys, name => Assert.Contains(plan.Report.Notes, note => note.Contains($"'{name}' is not in the source")));
        Assert.All(after.Keys, name => Assert.Contains(plan.Report.Notes, note => note.Contains($"'{name}' is new")));
        Assert.Contains(plan.Report.Notes, note => note.Contains($"'{chosen}'") && note.Contains("Rubber.material"));
    }

    [Fact]
    public void Reimport_KeepsTheImageTheAuthorGaveATexture()
    {
        string original = Import(new[] { new Part("Body", "Paint", 0.2f, PngA) });
        var other = new AssetInfo(Guid.NewGuid()) { Name = "other", FileName = "other.png", AssetType = AssetInfo.InferAssetType("other.png") };
        File.WriteAllBytes(Full("other.png"), Convert.FromBase64String(PngB));
        EditorAssetCatalogService.Add(other);
        var wrapper = JObject.Parse(File.ReadAllText(Full("Paint.texture")));
        wrapper["texture_asset_id"] = other.Id.ToString();
        File.WriteAllText(Full("Paint.texture"), wrapper.ToString());
        byte[] retouched = File.ReadAllBytes(Full("Paint.texture"));
        var wrapperId = AssetCatalog.GetByFileName("Paint.texture")!.Id;
        Write(original, new[] { new Part("Body", "Paint", 0.9f, PngA) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Empty(plan.AddedEntries);
        Assert.Equal(retouched, File.ReadAllBytes(Full("Paint.texture")));
        Assert.Contains(wrapperId.ToString(), File.ReadAllText(Full("Paint.material")));
        Assert.Contains(plan.Report.Notes, note => note.Contains("Paint.texture"));
    }

    [Fact]
    public void Reimport_OfARetouchedFileAnotherSourceAlsoUses_KeepsItAndMakesNoOther()
    {
        string original = Import(new[] { new Part("Body", "Paint", 0.2f, PngA) });
        var record = Assert.Single(ImportSourceStore.FindRecords(_project, AssetCatalog.GetByFileName("hero.gltf")!.Id));
        Assert.True(FileReplacement.TryApply(_project, Array.Empty<FileContent>(), Array.Empty<AssetInfo>(), record with { SourceId = Guid.NewGuid() }, out _, out _));
        File.WriteAllText(Full("Paint.material"), File.ReadAllText(Full("Paint.material")).Replace("\"name\"", "\"note\": 1,\n  \"name\""));
        File.WriteAllBytes(Full("Paint.png"), Convert.FromBase64String(PngB));
        byte[] paint = File.ReadAllBytes(Full("Paint.material"));
        Write(original, new[] { new Part("Body", "Paint", 0.9f, PngA) });
        File.WriteAllBytes(Path.Combine(_source, "Paint.png"), [.. Convert.FromBase64String(PngA), 0]);

        var plan = Plan(original);
        Apply(plan);

        Assert.Empty(plan.AddedEntries);
        Assert.Equal(paint, File.ReadAllBytes(Full("Paint.material")));
        Assert.Equal(Convert.FromBase64String(PngB), File.ReadAllBytes(Full("Paint.png")));
        Assert.Contains("Paint.material", plan.Report.Kept);
        Assert.Contains("Paint.png", plan.Report.Kept);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reimport_WithoutARecord_OfAModelAnotherSourceMayHaveMade_IsRefusedAndNamesIt(bool otherIsRemembered)
    {
        string obj = Path.Combine(_source, "hero.obj");
        File.WriteAllText(obj, "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n");
        Assert.True(_service.TryImportOperation(new[] { obj }, _project, out _), string.Join("|", _errors));
        string original = Import(new[] { new Part("Body", "Paint") });
        var record = JObject.Parse(File.ReadAllText(ImportSourceStore.GetPath(_project)));
        if (!otherIsRemembered)
        {
            File.Delete(ImportSourceStore.GetPath(_project));
        }
        else
        {
            var mine = AssetCatalog.GetByFileName("hero.gltf")!.Id.ToString();
            record["sources"]!.Children<JObject>().Single(source => (string)source["id"]! == mine).Remove();
            File.WriteAllText(ImportSourceStore.GetPath(_project), record.ToString());
        }

        byte[] model = File.ReadAllBytes(Full("hero.staticModel"));

        Assert.Null(EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("hero.gltf")!.Id, original, out string? error));

        Assert.Contains("hero.obj", error);
        Assert.Equal(model, File.ReadAllBytes(Full("hero.staticModel")));
    }

    [Theory]
    [InlineData("ImportSources.json")]
    [InlineData("AssetInfos.json")]
    public void Reimport_RunAgainAfterAStoppedEditor_DoublesNothing_AndNeverGivesBackANumber(string stoppedBefore)
    {
        var parts = new[] { new Part("Body", "Paint"), new Part("Wheel", "Paint") };
        string original = Import(parts);
        var before = SlotNumbers();
        Write(original, new[] { new Part("Body", "Gold", Image: DataUri(PngA)) });

        // The editor is killed: the files are written, the named file and what follows are not.
        ApplyStoppedBefore(Plan(original), stoppedBefore);

        Apply(Plan(original));

        Assert.Empty(Directory.GetFiles(_project, "*_2.*"));
        var mesh = Assert.Single(Model()["meshes"]!);
        Assert.NotNull(AssetCatalog.Get(Guid.Parse((string)mesh["material_asset_id"]!)));
        Assert.Equal(AssetCatalog.GetByFileName("Gold.material")!.Id.ToString(), (string)mesh["material_asset_id"]!);
        Assert.NotNull(AssetCatalog.GetByFileName("hero-image-0.png"));
        Assert.NotNull(AssetCatalog.GetByFileName("hero-image-0.texture"));

        Write(original, new[] { new Part("Body", "Gold", Image: DataUri(PngA)), new Part("Wing", "Paint") });
        Apply(Plan(original));

        Assert.Equal(before.Values.Max() + 1, SlotNumbers().Single(pair => pair.Key.Contains("Wing")).Value);
    }

    // As a killed editor leaves it: nothing is put back.
    private void ApplyStoppedBefore(ModelReimportPlan plan, string fileName)
    {
        FileReplacement.BeforeExchange = path =>
        {
            // ImportSources.json is also written before the files, to reserve the numbers: stop at the write that follows them.
            if (Path.GetFileName(path) == fileName && File.Exists(Full("Gold.material")))
            {
                throw new OperationCanceledException("stopped");
            }
        };
        try
        {
            Assert.Throws<OperationCanceledException>(() => FileReplacement.TryApply(_project, plan.Files, plan.AddedEntries, plan.Record, out _, out _));
        }
        finally
        {
            FileReplacement.BeforeExchange = null;
        }
    }

    [Theory]
    [InlineData("skin.png")]
    [InlineData("crate.mtl")]
    public void Reimport_OfAConvertedSourceMissingAFileItCites_IsRefusedAndNamesIt(string missing)
    {
        string original = Path.Combine(_source, "crate.obj");
        File.WriteAllText(original, "mtllib crate.mtl\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvt 0 0\nvt 1 0\nvt 0 1\nusemtl skin\nf 1/1 2/2 3/3\n");
        File.WriteAllText(Path.Combine(_source, "crate.mtl"), "newmtl skin\nmap_Kd skin.png\n");
        File.WriteAllBytes(Path.Combine(_source, "skin.png"), Convert.FromBase64String(PngA));
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        File.Delete(Path.Combine(_source, missing));

        Assert.Null(EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("crate.obj")!.Id, original, out string? error));

        Assert.Contains(missing, error);
    }

    [Fact]
    public void Reimport_KeepsARetouchedImage()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: PngA) });
        byte[] retouched = [.. Convert.FromBase64String(PngA), 0];
        File.WriteAllBytes(Full("Paint.png"), retouched);
        Write(original, new[] { new Part("Body", "Paint", Image: PngB) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(retouched, File.ReadAllBytes(Full("Paint.png")));
        Assert.Contains("Paint.png", plan.Report.Kept);
    }

    [Fact]
    public void Reimport_OfAnImageAnotherSourceHolds_LeavesItAndMakesAnotherOne()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: PngA) });
        var record = Assert.Single(ImportSourceStore.FindRecords(_project, AssetCatalog.GetByFileName("hero.gltf")!.Id));
        Assert.True(FileReplacement.TryApply(_project, Array.Empty<FileContent>(), Array.Empty<AssetInfo>(), record with { SourceId = Guid.NewGuid() }, out _, out _));
        Write(original, new[] { new Part("Body", "Paint", Image: PngB) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(Convert.FromBase64String(PngA), File.ReadAllBytes(Full("Paint.png")));
        Assert.Equal(Convert.FromBase64String(PngB), File.ReadAllBytes(Full("Paint_2.png")));
    }

    [Fact]
    public void Reimport_OfAMaterialTheImportDidNotMake_LeavesItAndMakesAnotherOne()
    {
        string original = Import(new[] { new Part("Body", "Paint", 0.2f) });
        NothingWasCreated();
        byte[] paint = File.ReadAllBytes(Full("Paint.material"));
        Write(original, new[] { new Part("Body", "Paint", 0.9f) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(paint, File.ReadAllBytes(Full("Paint.material")));
        Assert.True(File.Exists(Full("Paint_2.material")));
    }

    [Fact]
    public void Reimport_FromAFileWithAnotherExtension_IsRefused()
    {
        Import(new[] { new Part("Body", "Paint") });
        string other = Path.Combine(_source, "hero.obj");
        File.WriteAllText(other, "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n");

        Assert.Null(EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("hero.gltf")!.Id, other, out string? error));

        Assert.Contains("extension", error);
    }

    [Fact]
    public void Reimport_OfAChangedImage_RenewsItsHash_AndFollowsTheNextChange()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: PngA) });
        Write(original, new[] { new Part("Body", "Paint", Image: PngB) });
        Apply(Plan(original));
        Write(original, new[] { new Part("Body", "Paint", Image: PngA) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(Convert.FromBase64String(PngA), File.ReadAllBytes(Full("Paint.png")));
        Assert.Empty(plan.Report.Kept);
    }

    [Fact]
    public void Reimport_OfASourceThatBecameRigged_IsRefused()
    {
        string original = Import(new[] { new Part("Body", "Paint") });
        Write(original, new[] { new Part("Body", "Paint") }, animated: true);

        Assert.Null(EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("hero.gltf")!.Id, original, out string? error));

        Assert.StartsWith("'hero.gltf' is not imported: it now has a skeleton", error);
    }

    [Fact]
    public void Reimport_AfterAnInterruptedOne_RenewsTheRecordedHashes_AndFollowsTheNextChange()
    {
        string original = Import(new[] { new Part("Body", "Paint", 0.2f) });
        byte[] oldRecords = File.ReadAllBytes(ImportSourceStore.GetPath(_project));
        Write(original, new[] { new Part("Body", "Paint", 0.5f) });
        var interrupted = Plan(original);
        Assert.Equal(Full("hero.gltf"), interrupted.Files[^1].Path);
        Apply(interrupted);
        File.WriteAllBytes(ImportSourceStore.GetPath(_project), oldRecords);

        var plan = Plan(original);
        Apply(plan);

        Assert.Empty(plan.Files);
        Assert.Empty(plan.Report.Kept);
        Write(original, new[] { new Part("Body", "Paint", 0.9f) });
        var next = Plan(original);
        Assert.Contains("Paint.material", next.Report.Updated);
        Assert.Empty(next.Report.Kept);
    }

    [Fact]
    public void Reimport_OfAnUnchangedConvertedSource_DoesNotTrustTheNewConversion()
    {
        string original = Path.Combine(_source, "crate.obj");
        File.WriteAllText(original, "v 0 0 0\nv 1 0 0\nv 0 1 0\nf 1 2 3\n");
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        var model = JObject.Parse(File.ReadAllText(Full("crate.staticModel")));
        // Stands for a conversion that gives other bytes for the same source.
        File.WriteAllText(Full("crate.staticModel"), model.ToString(Newtonsoft.Json.Formatting.None));

        var plan = EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("crate.obj")!.Id, original, out string? error);

        Assert.True(plan != null, error);
        Assert.Empty(plan!.Files);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reimport_OfASecondImport_NeverWritesOverAnImageTheFirstOneMade(bool firstIsRemembered)
    {
        var parts = new[] { new Part("Body", "Paint", Image: PngA) };
        string original = Import(parts);
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        var image = Single("Paint.png");
        if (!firstIsRemembered)
        {
            // Only what the second import says of itself protects the files of the first one.
            var records = JObject.Parse(File.ReadAllText(ImportSourceStore.GetPath(_project)));
            ((JArray)records["sources"]!).Single(source => (string)source["id"]! == AssetCatalog.GetByFileName("hero.gltf")!.Id.ToString()).Remove();
            File.WriteAllText(ImportSourceStore.GetPath(_project), records.ToString());
        }

        Write(original, new[] { new Part("Body", "Paint", Image: PngB) });
        var plan = EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("hero (1).gltf")!.Id, original, out string? error);
        Assert.True(plan != null, error);
        Apply(plan!);

        Assert.Equal(Convert.FromBase64String(PngA), File.ReadAllBytes(Full(image)));
        var added = plan!.AddedEntries.Single(entry => entry.FileName.EndsWith(".png"));
        Assert.Equal(Convert.FromBase64String(PngB), File.ReadAllBytes(Full(added.FileName)));
        Assert.True(Assert.Single(plan.Record.Products, product => product.AssetId == added.Id).Created);
    }

    [Fact]
    public void Reimport_OfAModelTheImportDidNotMake_LeavesItAndMakesAnotherOne()
    {
        string original = Import(new[] { new Part("Body", "Paint") });
        NothingWasCreated();
        byte[] model = File.ReadAllBytes(Full("hero.staticModel"));
        Write(original, new[] { new Part("Body", "Paint") }, height: 3);

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(model, File.ReadAllBytes(Full("hero.staticModel")));
        Assert.Contains("3", File.ReadAllText(Full("hero_2.staticModel")));
        Assert.Contains(plan.Report.Notes, note => note.Contains("hero_2.staticModel") && note.Contains("hero.staticModel"));
        Assert.Contains(plan.Report.Notes, note => note.Contains("worlds") && note.Contains("hero.staticModel"));
    }

    [Fact]
    public void Reimport_OfFilesCheckedOutWithOtherLineEndings_ChangesNothing()
    {
        string original = Import(new[] { new Part("Body", "Paint") });
        foreach (var path in new[] { Full("Paint.material"), Full("hero.staticModel") })
        {
            string text = File.ReadAllText(path).Replace("\r\n", "\n");
            File.WriteAllText(path, File.ReadAllText(path).Contains('\r') ? text : text.Replace("\n", "\r\n"));
        }

        var plan = Plan(original);

        Assert.Empty(plan.Files);
        Assert.Empty(plan.Report.Kept);
    }

    [Fact]
    public void Reimport_WithAChangedEmbeddedImage_FindsItByTheMaterialThatSamplesIt()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: DataUri(PngA)) });
        var image = Single("hero-image-0.png");
        var ids = Ids();
        Write(original, new[] { new Part("Body", "Paint", Image: DataUri(PngB)) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(ids, Ids());
        Assert.Equal(Convert.FromBase64String(PngB), File.ReadAllBytes(Full(image)));
        Assert.Contains(image, plan.Report.Updated);
    }

    [Fact]
    public void Reimport_WithoutARecord_KeepsThePresentImageAndItsTexture()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: DataUri(PngA)) });
        File.Delete(ImportSourceStore.GetPath(_project));
        var image = Single("hero-image-0.png");
        var ids = Ids();
        Write(original, new[] { new Part("Body", "Paint", Image: DataUri(PngB)) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(ids, Ids());
        Assert.Equal(Convert.FromBase64String(PngA), File.ReadAllBytes(Full(image)));
        Assert.Contains(image, plan.Report.Kept);
    }

    [Fact]
    public void Reimport_OfAModelThatCannotBeRead_IsAnErrorAndWritesNothing()
    {
        string original = Import(new[] { new Part("Body", "Paint") });
        var model = Model();
        model["meshes"]![0]!["material_slot_index"] = "not a number";
        File.WriteAllText(Full("hero.staticModel"), model.ToString());

        var plan = EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("hero.gltf")!.Id, original, out string? error);

        Assert.Null(plan);
        Assert.StartsWith("'hero.gltf' is not reimported:", error);
    }

    [Fact]
    public void Reimport_OfATextureGivenAnotherImageOfTheImport_ChangesNothing_AndEveryMaterialKeepsItsTexture()
    {
        var parts = new[] { new Part("Body", "Paint", Image: PngA), new Part("Wheel", "Rubber", Image: PngB) };
        string original = Import(parts);
        Retarget("Paint.texture", "Rubber.png");

        var plan = Plan(original);

        Assert.Empty(plan.Files);
        Assert.Empty(plan.AddedEntries);
        Assert.Contains(plan.Report.Notes, note => note.Contains("'Paint.texture'"));
        Assert.DoesNotContain(plan.Report.Notes, note => note.Contains("'Rubber.texture'"));

        Write(original, new[] { parts[0] with { Red = 0.9f }, parts[1] with { Red = 0.9f } });
        Apply(Plan(original));

        AssertUses("Paint.material", "Paint.texture");
        AssertUses("Rubber.material", "Rubber.texture");
    }

    [Fact]
    public void Reimport_WithARetargetedTexture_AndAnImageInsertedBefore_LeavesTheLinkWhereItWas()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: DataUri(PngA)) });
        AddImageAsset("mine.png", PngB);
        Retarget("hero-image-0.texture", "mine.png");
        byte[] retouched = File.ReadAllBytes(Full("hero-image-0.texture"));
        Write(original, new[] { new Part("Wheel", "Rubber", Image: DataUri(Png(1))), new Part("Body", "Paint", Image: DataUri(PngA)) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(retouched, File.ReadAllBytes(Full("hero-image-0.texture")));
        AssertUses("Paint.material", "hero-image-0.texture");
        Assert.DoesNotContain(IdOf("hero-image-0.texture"), File.ReadAllText(Full("Rubber.material")));
        Assert.Contains(plan.Report.Notes, note => note.Contains("'hero-image-0.texture'"));
    }

    [Fact]
    public void Reimport_WithARetargetedTexture_AndARenamedImage_KeepsTheLink()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: PngA) });
        AddImageAsset("mine.png", PngB);
        Retarget("Paint.texture", "mine.png");
        File.Move(Path.Combine(_source, "Paint.png"), Path.Combine(_source, "skin.png"));
        File.WriteAllText(original, File.ReadAllText(original).Replace("Paint.png", "skin.png"));

        var plan = Plan(original);
        Apply(plan);

        AssertUses("Paint.material", "Paint.texture");
        Assert.Contains(plan.Report.Notes, note => note.Contains("'Paint.texture'"));
    }

    [Fact]
    public void Reimport_OfAChangedEmbeddedImage_UnderATextureGivenAnotherImage_NeverWritesOverThatImage()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: DataUri(PngA)), new Part("Wheel", "Rubber", Image: DataUri(PngB)) });
        Retarget("hero-image-0.texture", "hero-image-1.png");
        Write(original, new[] { new Part("Body", "Paint", Image: DataUri(Png(1))), new Part("Wheel", "Rubber", Image: DataUri(PngB)) });

        Apply(Plan(original));

        Assert.Equal(Convert.FromBase64String(Png(1)), File.ReadAllBytes(Full("hero-image-0.png")));
        Assert.Equal(Convert.FromBase64String(PngB), File.ReadAllBytes(Full("hero-image-1.png")));
        AssertUses("Paint.material", "hero-image-0.texture");
        AssertUses("Rubber.material", "hero-image-1.texture");
    }

    [Fact]
    public void Reimport_WhenAMaterialTheAuthorChangedSamplesAnotherTexture_DoesNotGiveItThatImage()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: DataUri(PngA)), new Part("Wheel", "Rubber", Image: DataUri(PngB)) });
        File.WriteAllText(Full("Paint.material"),
            File.ReadAllText(Full("Paint.material")).Replace(IdOf("hero-image-0.texture"), IdOf("hero-image-1.texture")));
        Write(original, new[] { new Part("Body", "Paint", Image: DataUri(Png(1))), new Part("Wheel", "Rubber", Image: DataUri(Png(2))) });

        Apply(Plan(original));

        Assert.Equal(Convert.FromBase64String(Png(2)), File.ReadAllBytes(Full("hero-image-1.png")));
        AssertUses("Rubber.material", "hero-image-1.texture");
    }

    [Fact]
    public void Reimport_OfATextureWithAnotherSampler_StillFollowsTheImage_WithoutSayingItIsAnother()
    {
        string original = Import(new[] { new Part("Body", "Paint", Image: PngA) });
        var wrapper = JObject.Parse(File.ReadAllText(Full("Paint.texture")));
        wrapper["note"] = 1;
        File.WriteAllText(Full("Paint.texture"), wrapper.ToString());
        Write(original, new[] { new Part("Body", "Paint", Image: PngB) });

        var plan = Plan(original);
        Apply(plan);

        Assert.Equal(Convert.FromBase64String(PngB), File.ReadAllBytes(Full("Paint.png")));
        AssertUses("Paint.material", "Paint.texture");
        Assert.DoesNotContain(plan.Report.Notes, note => note.Contains("another image"));
    }

    [Fact]
    public void Reimport_WithoutARecord_KeepsTheImageATextureWasGiven_AndTheNextOneToo()
    {
        var parts = new[] { new Part("Body", "Paint", Image: PngA), new Part("Wheel", "Rubber", Image: PngB) };
        string original = Import(parts);
        File.Delete(ImportSourceStore.GetPath(_project));
        Retarget("Paint.texture", "Rubber.png");

        Apply(Plan(original));
        var second = Plan(original);
        Apply(second);

        AssertUses("Paint.material", "Paint.texture");
        AssertUses("Rubber.material", "Rubber.texture");
        Assert.Empty(second.AddedEntries);
    }

    [Fact]
    public void Reimport_WithoutARecord_OfATextureGivenAnotherImage_MakesNoOtherTexture()
    {
        var parts = new[] { new Part("Body", "Paint", Image: PngA), new Part("Wheel", "Rubber", Image: PngB) };
        string original = Import(parts);
        File.Delete(ImportSourceStore.GetPath(_project));
        Retarget("Paint.texture", "Rubber.png");

        var plan = Plan(original);

        Assert.DoesNotContain(plan.AddedEntries, entry => entry.FileName.EndsWith(".texture", StringComparison.Ordinal));
        Assert.Contains(plan.Report.Kept, name => name == "Paint.texture");
    }

    [Fact]
    public void Reimport_WithANewMaterial_NeverGivesItTheTextureTheAuthorGaveItsImage()
    {
        var body = new Part("Body", "Paint", Image: DataUri(PngA));
        string original = Import(new[] { body, new Part("Wheel", "Rubber", Image: DataUri(PngB)) });
        Retarget("hero-image-0.texture", "hero-image-1.png");
        // The author deleted the .texture of the second image: the redirected one is the only one that samples it.
        Assert.True(EditorAssetCatalogService.TryRemoveEntry(AssetCatalog.GetByFileName("hero-image-1.texture")!.Id, out _));
        File.Delete(Full("hero-image-1.texture"));
        Write(original, new[] { body, new Part("Wheel", "Glass", Image: DataUri(PngB)) });

        Apply(Plan(original));

        Assert.DoesNotContain(IdOf("hero-image-0.texture"), File.ReadAllText(Full("Glass.material")));
    }

    [Theory]
    [InlineData("hero.ply")]
    [InlineData("hero.stl")]
    [InlineData("HERO.PLY")]
    public void Reimport_WithoutARecord_TakesEveryFormatTheImportReadsForAPossibleSource(string other)
    {
        string original = Import(new[] { new Part("Body", "Paint") });
        File.Delete(ImportSourceStore.GetPath(_project));
        File.WriteAllText(Full(other), "another source");

        Assert.Null(EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("hero.gltf")!.Id, original, out string? error));

        Assert.Contains(other, error);
    }

    // Stopped before the catalog was written: the material cites a .texture that is nowhere; the source then changes again.
    [Fact]
    public void Reimport_OfAMaterialThatCitesAnUnknownTexture_RepairsTheLink_AndKeepsTheRest()
    {
        string original = Import(new[] { new Part("Body", "Paint") });
        Write(original, new[] { new Part("Body", "Paint", Image: PngA) });
        var stopped = Plan(original);
        foreach (var file in stopped.Files)
        {
            File.WriteAllBytes(file.Path, file.Content);
        }

        var retouched = JObject.Parse(File.ReadAllText(Full("Paint.material")));
        retouched["note"] = 1;
        retouched["properties"]!["reflection_texture"] = Guid.NewGuid().ToString();
        File.WriteAllText(Full("Paint.material"), retouched.ToString());
        Write(original, new[] { new Part("Body", "Paint", Image: PngB) });

        var plan = Plan(original);
        Apply(plan);

        var material = JObject.Parse(File.ReadAllText(Full("Paint.material")));
        Assert.Equal(1, (int)material["note"]!);
        Assert.Null(material["properties"]!["reflection_texture"]);
        Assert.NotNull(AssetCatalog.Get(Guid.Parse((string)material["properties"]!["base_color_texture"]!)));
        Assert.Contains("Paint.material", plan.Report.Kept);
        Assert.Contains(plan.Report.Notes, note => note.Contains("'Paint.material'") && note.Contains("repaired"));
    }

    [Theory]
    [InlineData("mtllib\tlib.mtl", "lib.mtl")]
    [InlineData("mtllib   lib.mtl", "lib.mtl")]
    [InlineData("mtllib \t lib.mtl", "lib.mtl")]
    [InlineData("mtllib my lib.mtl", "my lib.mtl")]
    public void Reimport_OfAnObj_MissingTheLibraryItCites_IsRefused(string line, string library)
    {
        string original = ImportObj(line, library);
        File.Delete(Path.Combine(_source, library));

        Assert.Null(EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("crate.obj")!.Id, original, out string? error));

        Assert.Contains($"'{library}'", error);
    }

    // Lines Assimp does not read, and a missing library it replaces by the one with the name of the .obj.
    [Theory]
    [InlineData("MTLLIB gone.mtl", "lib.mtl")]
    [InlineData(" mtllib gone.mtl", "lib.mtl")]
    [InlineData("mtllib gone.mtl", "crate.mtl")]
    [InlineData("mtllib lib.mtl two.mtl", "lib.mtl")]
    public void Reimport_OfAnObj_WhoseLineAssimpReadsNoMissingFileFrom_IsNotRefused(string line, string library)
    {
        File.WriteAllText(Path.Combine(_source, "two.mtl"), "newmtl other\n");
        string original = ImportObj(line, library);

        Assert.NotNull(EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("crate.obj")!.Id, original, out string? error));
        Assert.Null(error);
    }

    [Fact]
    public void Reimport_OfAPartThatCitesAnUnknownMaterial_GivesItTheOneOfTheSource()
    {
        string original = Import(new[] { new Part("Body", "Paint") });
        var model = Model();
        model["meshes"]![0]!["material_asset_id"] = Guid.NewGuid().ToString();
        File.WriteAllText(Full("hero.staticModel"), model.ToString());

        Apply(Plan(original));

        Assert.Equal(IdOf("Paint.material"), (string)Model()["meshes"]![0]!["material_asset_id"]!);
    }

    [Theory]
    [InlineData("Body [Paint]|Body [Rubber]", "Body [Gold]")]
    [InlineData("Body [Paint]", "Body [Gold]|Body [Steel]")]
    public void Reimport_WhenOnlyOneSideOfTheRenameIsSingle_GuessesNothing(string before, string after)
    {
        static Part[] Parts(string names) => names.Split('|').Select(name => new Part(name, name[6..^1])).ToArray();
        string original = Import(Parts(before));
        int highest = SlotNumbers().Values.Max();
        Write(original, Parts(after));

        var plan = Plan(original);
        Apply(plan);

        Assert.True(SlotNumbers().Values.Min() > highest);
        Assert.DoesNotContain(plan.Report.Notes, note => note.Contains("keeps its number"));
    }

    // Without its .texture nothing says the import wrote the image that was found: it may be the author's.
    [Fact]
    public void Reimport_TakingBackAnImageWithoutItsTexture_NeverSaysTheImportCreatedIt()
    {
        string original = Import(new[] { new Part("Body", "Paint") });
        File.WriteAllBytes(Full("Paint.png"), Convert.FromBase64String(PngA));
        Write(original, new[] { new Part("Body", "Paint", Image: PngA) });

        Apply(Plan(original));

        var record = Assert.Single(ImportSourceStore.FindRecords(_project, AssetCatalog.GetByFileName("hero.gltf")!.Id));
        Assert.False(Assert.Single(record.Products, product => product.Role == ImportedProductRole.Image).Created);
    }

    // ---- helpers ----

    private static string Png(int variant) => Convert.ToBase64String([.. Convert.FromBase64String(PngA), (byte)variant]);

    private static string IdOf(string relative) => AssetCatalog.GetByFileName(relative)!.Id.ToString();

    private void AssertUses(string material, string wrapper)
        => Assert.Equal(IdOf(wrapper), (string)JObject.Parse(File.ReadAllText(Full(material)))["properties"]!["base_color_texture"]!);

    private void AddImageAsset(string fileName, string png)
    {
        File.WriteAllBytes(Full(fileName), Convert.FromBase64String(png));
        EditorAssetCatalogService.Add(new AssetInfo(Guid.NewGuid()) { Name = fileName, FileName = fileName, AssetType = AssetInfo.InferAssetType(fileName) });
    }

    private void Retarget(string wrapper, string image)
    {
        var document = JObject.Parse(File.ReadAllText(Full(wrapper)));
        document["texture_asset_id"] = IdOf(image);
        File.WriteAllText(Full(wrapper), document.ToString());
    }

    private string ImportObj(string mtllibLine, string library)
    {
        string original = Path.Combine(_source, "crate.obj");
        File.WriteAllText(original, mtllibLine + "\nv 0 0 0\nv 1 0 0\nv 0 1 0\nusemtl red\nf 1 2 3\n");
        File.WriteAllText(Path.Combine(_source, library), "newmtl red\nKd 1 0 0\n");
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        return original;
    }


    private string Import(Part[] parts)
    {
        string original = Path.Combine(_source, "hero.gltf");
        Write(original, parts);
        Assert.True(_service.TryImportOperation(new[] { original }, _project, out _), string.Join("|", _errors));
        Assert.Empty(_errors);
        return original;
    }

    private ModelReimportPlan Plan(string original)
    {
        var plan = EditorAssetImportService.PlanStaticModelReimport(AssetCatalog.GetByFileName("hero.gltf")!.Id, original, out string? error);
        Assert.True(plan != null, error);
        return plan!;
    }

    private void Apply(ModelReimportPlan plan)
    {
        Assert.True(FileReplacement.TryApply(_project, plan.Files, plan.AddedEntries, plan.Record, out _, out string? error), error);
    }

    private string Full(string relative) => Path.Combine(_project, relative);

    // As if every file had been there before the import.
    private void NothingWasCreated()
    {
        string path = ImportSourceStore.GetPath(_project);
        File.WriteAllText(path, File.ReadAllText(path).Replace("\"created\": true", "\"created\": false"));
    }

    private string Single(string name) => Path.GetRelativePath(_project, Assert.Single(Directory.GetFiles(_project, name)));

    private JObject Model() => JObject.Parse(File.ReadAllText(Full("hero.staticModel")));

    private Dictionary<string, int> SlotNumbers()
        => Model()["meshes"]!.ToDictionary(mesh => (string)mesh["slot_name"]!, mesh => (int)mesh["material_slot_index"]!);

    private List<(string, Guid)> Ids()
        => AssetCatalog.AssetInfos.Select(info => (info.FileName, info.Id)).OrderBy(info => info.FileName).ToList();

    private static string DataUri(string png) => "data:image/png;base64," + png;

    // One node, mesh and material a part; an image is a data URI (embedded) or the base64 of a file beside the .gltf.
    private void Write(string path, Part[] parts, float height = 1, bool animated = false)
    {
        var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            foreach (float value in new[] { 0f, 0, 0, 1, 0, 0, 0, height, 0, 0, 0, 1, 0, 0, 1 })
            {
                writer.Write(value);
            }

            writer.Write(0f);
            writer.Write(1f);
        }

        var images = new JArray();
        var textures = new JArray();
        var materials = new JArray();
        var names = new List<string>();
        foreach (var part in parts)
        {
            if (names.Contains(part.Material))
            {
                continue;
            }

            names.Add(part.Material);
            var pbr = new JObject { ["baseColorFactor"] = new JArray(part.Red, 0.5f, 0.5f, 1f) };
            if (part.Image != null)
            {
                string uri = part.Image;
                if (!uri.StartsWith("data:", StringComparison.Ordinal))
                {
                    uri = part.Material + ".png";
                    File.WriteAllBytes(Path.Combine(_source, uri), Convert.FromBase64String(part.Image));
                }

                pbr["baseColorTexture"] = new JObject { ["index"] = textures.Count };
                textures.Add(new JObject { ["source"] = images.Count });
                images.Add(new JObject { ["uri"] = uri });
            }

            materials.Add(new JObject { ["name"] = part.Material, ["pbrMetallicRoughness"] = pbr });
        }

        var meshes = new JArray(parts.Select(part => new JObject
        {
            ["name"] = part.Name,
            ["primitives"] = new JArray(new JObject
            {
                ["attributes"] = new JObject { ["POSITION"] = 0, ["TEXCOORD_0"] = 1 },
                ["material"] = names.IndexOf(part.Material),
            }),
        }));
        var nodes = new JArray(parts.Select((part, i) => new JObject { ["name"] = part.Name, ["mesh"] = i }));
        var root = new JObject
        {
            ["asset"] = new JObject { ["version"] = "2.0" },
            ["scene"] = 0,
            ["scenes"] = new JArray(new JObject { ["nodes"] = new JArray(Enumerable.Range(0, parts.Length)) }),
            ["nodes"] = nodes,
            ["meshes"] = meshes,
            ["materials"] = materials,
            ["buffers"] = new JArray(new JObject
            {
                ["byteLength"] = buffer.Length,
                ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(buffer.ToArray()),
            }),
            ["bufferViews"] = new JArray(
                new JObject { ["buffer"] = 0, ["byteOffset"] = 0, ["byteLength"] = 36 },
                new JObject { ["buffer"] = 0, ["byteOffset"] = 36, ["byteLength"] = 24 }),
            ["accessors"] = new JArray(
                new JObject { ["bufferView"] = 0, ["componentType"] = 5126, ["count"] = 3, ["type"] = "VEC3", ["min"] = new JArray(0, 0, 0), ["max"] = new JArray(1, height, 0) },
                new JObject { ["bufferView"] = 1, ["componentType"] = 5126, ["count"] = 3, ["type"] = "VEC2" }),
        };
        if (images.Count > 0)
        {
            root["images"] = images;
            root["textures"] = textures;
        }

        if (animated)
        {
            var time = new MemoryStream();
            using (var writer = new BinaryWriter(time, System.Text.Encoding.UTF8, leaveOpen: true))
            {
                foreach (float value in new[] { 0f, 1, 0, 0, 0, 1, 0, 0 })
                {
                    writer.Write(value);
                }
            }

            ((JArray)root["buffers"]!).Add(new JObject
            {
                ["byteLength"] = time.Length,
                ["uri"] = "data:application/octet-stream;base64," + Convert.ToBase64String(time.ToArray()),
            });
            ((JArray)root["bufferViews"]!).Add(new JObject { ["buffer"] = 1, ["byteOffset"] = 0, ["byteLength"] = 8 });
            ((JArray)root["bufferViews"]!).Add(new JObject { ["buffer"] = 1, ["byteOffset"] = 8, ["byteLength"] = 24 });
            ((JArray)root["accessors"]!).Add(new JObject { ["bufferView"] = 2, ["componentType"] = 5126, ["count"] = 2, ["type"] = "SCALAR", ["min"] = new JArray(0), ["max"] = new JArray(1) });
            ((JArray)root["accessors"]!).Add(new JObject { ["bufferView"] = 3, ["componentType"] = 5126, ["count"] = 2, ["type"] = "VEC3" });
            root["animations"] = new JArray(new JObject
            {
                ["name"] = "Move",
                ["samplers"] = new JArray(new JObject { ["input"] = 2, ["output"] = 3 }),
                ["channels"] = new JArray(new JObject { ["sampler"] = 0, ["target"] = new JObject { ["node"] = 0, ["path"] = "translation" } }),
            });
        }

        File.WriteAllText(path, root.ToString());
    }
}
