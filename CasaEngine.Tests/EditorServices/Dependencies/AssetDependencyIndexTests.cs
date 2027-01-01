using System.Buffers.Binary;
using System.Text;
using CasaEngine.EditorServices.Dependencies;
using CasaEngine.EditorServices.Publishing;
using CasaEngine.Framework.Configuration;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Dependencies;

public sealed class AssetDependencyIndexTests : IDisposable
{
    // Found in the strings of this very assembly, as a script would hold it.
    private const string NameWrittenInCode = "weapon_sword_of_the_dependency_tests";

    private readonly DependencyProject _project = new();

    public void Dispose() => _project.Dispose();

    private static string[] Paths(IReadOnlyList<AssetUser> users) => users.Select(user => user.Path).ToArray();

    [Theory]
    [InlineData("Box & Co", "Box &amp; Co")]
    [InlineData("<none>", "&lt;none&gt;")]
    [InlineData("the \"big\" one", "the &quot;big&quot; one")]
    [InlineData("Bob's", "Bob&apos;s")]
    [InlineData("a&b", "a&#38;b")]
    public void AName_WrittenWithXmlEntitiesInAXaml_IsFound(string name, string written)
    {
        var box = _project.Asset("Sprites/box.sprite", name: name);
        _project.Write("Screens/hud.xaml", $"<Image Source=\"{written}\" />");

        var user = Assert.Single(_project.Compute().UsersOf(box.Id));

        Assert.Equal(new AssetUser("Screens/hud.xaml", AssetCitationKind.Probable, false), user);
    }

    [Fact]
    public void A_world_that_writes_the_id_of_an_entity_is_a_certain_user()
    {
        var entity = _project.Asset("Entities/hero.entity", "{}");
        _project.Write("Main.world", $$"""{ "entity": "{{entity.Id}}" }""");

        var user = Assert.Single(_project.Compute().UsersOf(entity.Id));

        Assert.Equal(new AssetUser("Main.world", AssetCitationKind.Certain, false), user);
    }

    [Fact]
    public void A_name_written_in_an_assembly_makes_it_a_probable_user()
    {
        var sword = _project.Asset("Entities/sword.entity", "{}", NameWrittenInCode);
        var assembly = typeof(AssetDependencyIndexTests).Assembly.Location;
        var looked = NameWrittenInCode;

        var user = Assert.Single(_project.Compute(assembly).UsersOf(sword.Id));

        Assert.Equal(new AssetUser(assembly, AssetCitationKind.Probable, true), user);
        Assert.NotEmpty(looked);
    }

    [Fact]
    public void A_file_of_a_type_the_index_does_not_know_is_read_as_text()
    {
        var sprite = _project.Asset("Images/coin.sprite", "{}");
        _project.Write("Loot/chest.lootTable", """{ "gives": "coin" }""");

        Assert.Equal(["Loot/chest.lootTable"], Paths(_project.Compute().UsersOf(sprite.Id)));
    }

    [Fact]
    public void A_binary_file_of_an_unknown_type_is_not_searched()
    {
        var sprite = _project.Asset("Images/coin.sprite", "{}");
        _project.Write("blob.data", [0, .. Encoding.ASCII.GetBytes("\"coin\"")]);

        Assert.Empty(_project.Compute().UsersOf(sprite.Id));
    }

    [Theory]
    [InlineData("coin")]
    [InlineData("COIN.SPRITE")]
    [InlineData("Images/coin")]
    [InlineData(@"Images\\coin.sprite")]
    public void A_name_or_a_file_name_is_matched_whatever_the_case_the_slashes_and_the_extension(string written)
    {
        var sprite = _project.Asset("Images/coin.sprite", "{}");
        _project.Write("Main.world", $$"""{ "sprite": "{{written}}" }""");

        var user = Assert.Single(_project.Compute().UsersOf(sprite.Id));

        Assert.Equal(AssetCitationKind.Probable, user.Kind);
    }

    [Fact]
    public void A_screen_uses_the_texture_its_xaml_names()
    {
        var texture = _project.Asset("Images/logo.texture", "{}");
        _project.Asset("Screens/Title/title.uiscreen", """{ "source_xaml_file": "title.xaml" }""");
        _project.Write("Screens/Title/title.xaml", """<Image Source="logo"/>""");

        var user = Assert.Single(_project.Compute().UsersOf(texture.Id));

        Assert.Equal(new AssetUser("Screens/Title/title.uiscreen", AssetCitationKind.Probable, false), user);
    }

    [Fact]
    public void A_xaml_that_no_screen_names_is_reported_itself()
    {
        var texture = _project.Asset("Images/logo.texture", "{}");
        _project.Write("MainWindow.xaml", """<Image Source="logo"/>""");

        Assert.Equal(["MainWindow.xaml"], Paths(_project.Compute().UsersOf(texture.Id)));
    }

    [Fact]
    public void The_files_beside_a_font_a_gltf_and_an_effect_are_followed()
    {
        var page = _project.Asset("Fonts/font page.png");
        var buffer = _project.Asset("Models/hero data.bin");
        var include = _project.Asset("Shaders/common.fxh", "float x;");
        var font = _project.Asset("Fonts/font.fnt", "page id=0 file=\"font page.png\"");
        var model = _project.Asset("Models/hero.gltf", """{ "buffers": [ { "uri": "hero%20data.bin" } ] }""");
        var effect = _project.Asset("Shaders/water.fx", "#include \"common.fxh\"");

        var graph = _project.Compute();

        Assert.Equal(["Fonts/font.fnt"], Paths(graph.UsersOf(page.Id)));
        Assert.Equal(["Models/hero.gltf"], Paths(graph.UsersOf(buffer.Id)));
        Assert.Equal(["Shaders/water.fx"], Paths(graph.UsersOf(include.Id)));
        Assert.Equal(
            new[] { page.Id, buffer.Id, include.Id, font.Id, model.Id, effect.Id }.Order(),
            graph.Reached([], [font.Id, model.Id, effect.Id]).Order());
    }

    [Fact]
    public void The_sources_of_a_compiled_effect_are_followed()
    {
        var include = _project.Asset("Include/lights.fxh", "float x;");
        _project.Asset("Shaders/water.fx", "#include LIGHTS");

        var graph = new AssetDependencyIndex(_project.Root, source => ["Shaders/water.fx", "Include/lights.fxh"])
            .Compute(_project.Catalogue, []);

        Assert.Equal(["Shaders/water.fx"], Paths(graph.UsersOf(include.Id)));
    }

    [Fact]
    public void The_json_part_of_a_binary_gltf_is_read()
    {
        var texture = _project.Asset("Images/skin.png");
        var json = Encoding.UTF8.GetBytes("""{ "images": [ { "uri": "../Images/skin.png" } ] }""");
        var glb = new byte[20 + json.Length + 4];
        BinaryPrimitives.WriteUInt32LittleEndian(glb, 0x46546C67);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(12), (uint)json.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(16), 0x4E4F534A);
        json.CopyTo(glb, 20);
        _project.Write("Models/hero.glb", glb);

        Assert.Equal(["Models/hero.glb"], Paths(_project.Compute().UsersOf(texture.Id)));
    }

    [Fact]
    public void The_catalogue_the_editor_state_and_the_asset_itself_are_not_users()
    {
        var sprite = _project.Asset("Images/coin.sprite", null);
        _project.Write("Images/coin.sprite", $$"""{ "id": "{{sprite.Id}}", "name": "coin" }""");
        _project.Write("AssetInfos.json", $$"""{ "id": "{{sprite.Id}}", "name": "coin" }""");
        _project.Write("publish.json", """{ "Include": [ "coin" ] }""");
        _project.Write("Main.world.editor.json", """{ "selected": "coin" }""");
        _project.Write("bin/copy.world", """{ "sprite": "coin" }""");
        _project.Write(".casaeditor/state.json", """{ "sprite": "coin" }""");

        Assert.Empty(_project.Compute().UsersOf(sprite.Id));
    }

    [Fact]
    public void Two_assets_that_cite_each_other_are_not_reached()
    {
        var first = _project.Asset("first.entity", """{ "next": "second" }""");
        var second = _project.Asset("second.entity", """{ "next": "first" }""");
        var root = _project.Asset("root.entity", "{}");
        _project.Write("Main.world", """{ "entity": "root" }""");

        var graph = _project.Compute();

        Assert.Equal(["second.entity"], Paths(graph.UsersOf(first.Id)));
        Assert.Equal(["first.entity"], Paths(graph.UsersOf(second.Id)));
        Assert.Equal([root.Id], graph.Reached(["Main.world"]));
    }

    [Fact]
    public void Every_type_the_engine_reads_is_declared()
    {
        var known = typeof(Constants.FileNameExtensions).GetFields()
            .Select(field => (string)field.GetRawConstantValue()!)
            // Nothing reads it.
            .Where(extension => extension != Constants.FileNameExtensions.Screen)
            .Concat(PublishExclusions.ReadExtensions);

        var undeclared = known.Where(extension => AssetFileFormats.Of("file" + extension) == AssetFileFormat.Unknown).ToList();

        Assert.Empty(undeclared);
    }
}
