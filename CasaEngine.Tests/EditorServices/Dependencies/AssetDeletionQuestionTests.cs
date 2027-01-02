using CasaEngine.EditorServices.Dependencies;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Dependencies;

public sealed class AssetDeletionQuestionTests : IDisposable
{
    private const string Question = "Delete 'hero'?";
    private readonly DependencyProject _project = new();

    public void Dispose() => _project.Dispose();

    [Fact]
    public void AnAssetThatNothingUses_LeavesTheQuestionAsItIs()
    {
        _project.Asset("Sprites/hero.sprite");

        Assert.Equal(Question, Ask("Sprites/hero.sprite"));
    }

    [Fact]
    public void TheUsersAreNamed_TheCertainOnesFirst()
    {
        var hero = _project.Asset("Sprites/hero.sprite");
        _project.Asset("Animations/walk.anim2d", $"{{ \"sprite\": \"{hero.Id}\" }}");
        _project.Write("Scripts/a.lua", "spawn(\"hero\")");

        var text = Ask("Sprites/hero.sprite");

        Assert.Equal($"{Question}\n\nUsed by:\n- Animations/walk.anim2d\n- Scripts/a.lua (by name)", text);
    }

    [Fact]
    public void AMaterialDefinitionThatAMaterialUses_IsAnnounced()
    {
        var definition = _project.Asset("Materials/shield.matdef", "{ \"version\": 1 }");
        _project.Asset("Materials/blue.material", $"{{ \"definition_id\": \"{definition.Id}\" }}");

        Assert.Contains("\n- Materials/blue.material", Ask("Materials/shield.matdef"));
    }

    [Fact]
    public void MoreThanTenUsers_AreCounted()
    {
        var hero = _project.Asset("Sprites/hero.sprite");
        for (var i = 0; i < 13; i++)
        {
            _project.Asset($"Animations/walk{i:00}.anim2d", $"{{ \"sprite\": \"{hero.Id}\" }}");
        }

        var text = Ask("Sprites/hero.sprite");

        Assert.Equal(10, text.Split('\n').Count(line => line.StartsWith("- ", StringComparison.Ordinal)));
        Assert.EndsWith("\nand 3 more", text);
    }

    [Fact]
    public void WhatGoesWithAFolder_IsNotAnnounced()
    {
        var hero = _project.Asset("Hero/hero.sprite");
        _project.Asset("Hero/walk.anim2d", $"{{ \"sprite\": \"{hero.Id}\" }}");
        _project.Asset("Level/level.world", $"{{ \"sprite\": \"{hero.Id}\" }}");
        _project.Asset("HeroOfLegend/other.anim2d", $"{{ \"sprite\": \"{hero.Id}\" }}");

        var text = Ask("Hero");

        Assert.DoesNotContain("walk.anim2d", text);
        Assert.Contains("\n- Level/level.world", text);
        Assert.Contains("\n- HeroOfLegend/other.anim2d", text);
    }

    [Fact]
    public void AFileThatIsNotCatalogued_IsAnnouncedWhenTheFileBesideItNamesIt()
    {
        _project.Write("Screens/hud.xaml", "<Window />");
        _project.Write("Screens/hud.uiscreen", "{ \"xaml\": \"hud.xaml\" }");

        Assert.Contains("\n- Screens/hud.uiscreen (by name)", Ask("Screens/hud.xaml"));
    }

    [Fact]
    public void AFileThatCouldNotBeRead_IsNamed()
    {
        _project.Asset("Sprites/hero.sprite");
        var locked = _project.Write("Scripts/locked.lua", "spawn()");
        using var hold = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None);

        var text = Ask("Sprites/hero.sprite");

        Assert.Contains("The search is incomplete", text);
        Assert.Contains("\n- Scripts/locked.lua", text);
    }

    [Fact]
    public void UnsavedDocuments_AreMentioned()
    {
        _project.Asset("Sprites/hero.sprite");

        var text = Ask("Sprites/hero.sprite", "level.world");

        Assert.Equal($"{Question}\n\nUnsaved documents are not searched:\n- level.world", text);
    }

    [Fact]
    public void ALargeSelection_IsNotComparedEntryByEntry()
    {
        for (var i = 0; i < 400; i++)
        {
            _project.Asset($"Sprites/Kept/hero{i:000}.sprite", null);
        }

        var graph = _project.Compute();
        var deleted = Enumerable.Range(0, 500).Select(i => Path.Combine(_project.Root, "Sprites", $"gone{i:000}.sprite")).ToList();

        var before = AllocationWindow.Start();
        AssetDeletionQuestion.UsersOfDeleted(graph, _project.Root, deleted);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // A string made for each asset against each deleted file would be more than 10 MB.
        Assert.True(allocated < 1_000_000, $"{allocated} bytes allocated");
    }

    private string Ask(string deleted, params string[] unsaved)
        => AssetDeletionQuestion.Build(
            Question, _project.Compute(), _project.Root, [Path.Combine(_project.Root, deleted)], unsaved);
}
