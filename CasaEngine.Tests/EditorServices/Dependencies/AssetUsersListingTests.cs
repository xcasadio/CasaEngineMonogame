using CasaEngine.EditorServices.Dependencies;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Dependencies;

public sealed class AssetUsersListingTests : IDisposable
{
    private readonly DependencyProject _project = new();

    public void Dispose() => _project.Dispose();

    [Fact]
    public void AnAssetThatNothingUses_IsSaidSo()
    {
        _project.Asset("Sprites/hero.sprite");

        Assert.Equal(["[Find Users] Sprites/hero.sprite: no user found."], Lines());
    }

    [Fact]
    public void EveryUserIsListed_TheCertainOnesFirst()
    {
        var hero = _project.Asset("Sprites/hero.sprite");
        for (var i = 0; i < 12; i++)
        {
            _project.Asset($"Animations/walk{i:00}.anim2d", $"{{ \"sprite\": \"{hero.Id}\" }}");
        }

        _project.Write("Scripts/a.lua", "spawn(\"hero\")");

        var lines = Lines();

        Assert.Equal(14, lines.Count);
        Assert.Equal("[Find Users] Sprites/hero.sprite: 13 user(s).", lines[0]);
        Assert.Equal("[Find Users]   Animations/walk00.anim2d", lines[1]);
        Assert.Equal("[Find Users]   Scripts/a.lua (by name)", lines[13]);
    }

    [Fact]
    public void WhatTheSearchDidNotSee_IsSaid()
    {
        _project.Asset("Sprites/hero.sprite");
        var locked = _project.Write("Scripts/locked.lua", "spawn()");
        using var hold = new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None);

        var lines = Lines("level.world");

        Assert.Equal("[Find Users]   not read: Scripts/locked.lua", lines[1]);
        Assert.Equal("[Find Users]   unsaved, not searched: level.world", lines[2]);
    }

    private IReadOnlyList<string> Lines(params string[] unsaved)
        => AssetUsersListing.Lines(
            _project.Compute(), _project.Root, Path.Combine(_project.Root, "Sprites", "hero.sprite"), unsaved);
}
