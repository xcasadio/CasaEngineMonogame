using CasaEngine.EditorServices.Dependencies;
using CasaEngine.EditorServices.Publishing;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Dependencies;

public sealed class AssetReportTests : IDisposable
{
    private readonly DependencyProject _project = new();
    private readonly string _projectFile;

    public AssetReportTests() => _projectFile = _project.Write("Game.json", """{ "ProjectName": "Game" }""");

    public void Dispose() => _project.Dispose();

    private void SaveCatalogue()
    {
        var entries = new JArray(_project.Catalogue.Select(asset => new JObject
        {
            ["id"] = asset.Id.ToString(),
            ["name"] = asset.Name,
            ["file_name"] = asset.FileName,
        }));
        _project.Write("AssetInfos.json", new JObject { ["asset_infos"] = entries }.ToString());
    }

    private AssetReport Report()
    {
        SaveCatalogue();
        return AssetReport.Create(_projectFile);
    }

    private (int Code, string Output, string Error) RunCommand()
    {
        SaveCatalogue();
        var output = new StringWriter();
        var error = new StringWriter();
        var code = AssetReportCommand.Run(_projectFile, output, error);
        return (code, output.ToString(), error.ToString());
    }

    [Fact]
    public void A_missing_file_is_listed_and_fails_the_command()
    {
        var gone = _project.Asset("Images/gone.sprite", null);

        var report = Report();

        Assert.Equal([$"Images/gone.sprite ('gone', {gone.Id})"], report.Missing);
        var (code, output, error) = RunCommand();
        Assert.Equal(1, code);
        Assert.Contains("Missing files (1):", output);
        Assert.Contains("do not exist", error);
    }

    [Fact]
    public void Duplicate_names_give_the_asset_the_lookup_finds_and_do_not_fail_the_command()
    {
        _project.Asset("b/ryu.png", name: "ryu");
        _project.Asset("a/ryu.texture", "{}", "ryu");
        _project.Asset("c/Ryu.sprite", "{}", "Ryu");

        Assert.Equal(["'ryu': a lookup finds a/ryu.texture, not b/ryu.png"], Report().Duplicates);
        Assert.Equal(0, RunCommand().Code);
    }

    [Fact]
    public void What_the_game_does_not_reach_has_no_user_found_even_assets_that_cite_each_other()
    {
        var entity = _project.Asset("hero.entity", "{}");
        _project.Asset("first.entity", """{ "next": "second" }""");
        _project.Asset("second.entity", """{ "next": "first" }""");
        _project.Asset("Main.world", $$"""{ "entity": "{{entity.Id}}" }""");

        var report = Report();

        Assert.Equal(["first.entity", "second.entity"], report.NoUserFound);
        Assert.Empty(report.FoundByNameOnly);
    }

    [Fact]
    public void An_asset_reached_only_by_its_name_is_listed_with_who_names_it()
    {
        _project.Asset("hero.entity", "{}");
        _project.Write("Main.world", """{ "entity": "hero" }""");

        Assert.Equal(["hero.entity (named by Main.world)"], Report().FoundByNameOnly);
    }

    [Fact]
    public void An_assembly_is_named_by_its_file_name()
    {
        _project.Write("Game.json", """{ "ProjectName": "Game", "GameplayDllName": "Game.Scripts.dll" }""");
        File.Copy(typeof(AssetReportTests).Assembly.Location, Path.Combine(_project.Root, "Game.Scripts.dll"));
        // Written in the code of this assembly.
        _project.Asset("report_probe.entity", "{}", "name_held_by_the_report_tests");

        Assert.Equal(["report_probe.entity (named by Game.Scripts.dll)"], Report().FoundByNameOnly);
    }

    [Fact]
    public void The_project_file_and_a_script_are_starting_points()
    {
        _project.Write("Game.json", """{ "ProjectName": "Game", "FirstScreenName": "title" }""");
        _project.Asset("title.uiscreen", "{}");
        _project.Asset("sword.entity", "{}");
        _project.Write("Scripts/Player.cs", "var weapon = AssetCatalog.Get(\"sword\");");

        Assert.Empty(Report().NoUserFound);
    }

    [Fact]
    public void AlwaysInclude_covers_the_names_a_script_builds_and_says_which_patterns_match_nothing()
    {
        _project.Asset("enemy_1.entity", "{}");
        _project.Asset("enemy_2.entity", "{}");
        _project.Asset("Bosses/last.entity", "{}");
        _project.Write("publish.json", """{ "AlwaysInclude": [ "enemy_*", "Bosses/**", "ally_*" ] }""");

        var report = Report();

        Assert.Empty(report.NoUserFound);
        Assert.Equal(["ally_*"], report.UnusedPatterns);
    }

    [Fact]
    public void Lists_are_in_ordinal_order_and_the_text_is_the_same_twice()
    {
        _project.Asset("b.entity", "{}");
        _project.Asset("a.entity", "{}");
        _project.Asset("B.entity", "{}", "Bee");

        var first = Report();

        Assert.Equal(["B.entity", "a.entity", "b.entity"], first.NoUserFound);
        Assert.Equal(first.Lines(), Report().Lines());
    }

    [Fact]
    public void An_assembly_that_is_not_built_is_named()
    {
        _project.Write("Game.json", """{ "ProjectName": "Game", "GameplayDllName": "Game.Scripts.dll" }""");

        Assert.Equal(["Game.Scripts.dll: not built, its strings are not searched"], Report().Assemblies);
    }

    [Fact]
    public void A_project_that_cannot_be_read_fails_the_command_with_a_message()
    {
        SaveCatalogue();
        _project.Write("publish.json", """{ "AlwaysInclude": "enemy_*" }""");
        var error = new StringWriter();

        var code = AssetReportCommand.Run(_projectFile, new StringWriter(), error);

        Assert.Equal(1, code);
        Assert.Contains("AlwaysInclude", error.ToString());
    }

    [Fact]
    public void The_publication_settings_keep_the_patterns()
    {
        _project.Write("publish.json", """{ "AlwaysInclude": [ "enemy_*" ] }""");

        Assert.Equal(["enemy_*"], PublishSettings.Read(_project.Root, "Game").AlwaysInclude);
    }
}
