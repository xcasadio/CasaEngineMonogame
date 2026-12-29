using System;
using System.Collections.Generic;
using CasaEngine.Editor.History;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Editor unsaved documents plan, T1.1: the pure helpers over a list of savable documents.</summary>
public class ModifiedDocumentsTests
{
    private sealed class Doc
    {
        public bool Modified;
        public bool SaveSucceeds = true;
        public int SaveCount;
        public EditorSavableDocument Document { get; }

        public Doc(string kind, string title, bool modified)
        {
            Modified = modified;
            Document = new EditorSavableDocument("panel-" + title, kind, title,
                () => Modified,
                () =>
                {
                    SaveCount++;
                    if (SaveSucceeds)
                    {
                        Modified = false;
                    }

                    return SaveSucceeds;
                });
        }
    }

    private static (bool Saved, List<string> Warnings, List<(string Title, string Message)> Boxes) SaveOrReport(
        bool canShowMessage, params Doc[] docs)
    {
        var warnings = new List<string>();
        var boxes = new List<(string, string)>();
        bool saved = ModifiedDocuments.TrySaveAllOrReport(All(docs), "Exit cancelled.", "The editor stays open.",
            canShowMessage, warnings.Add, (title, message) => boxes.Add((title, message)));
        return (saved, warnings, boxes);
    }

    [Fact]
    public void TrySaveAllOrReport_WithADocumentThatStaysModified_LogsAndShowsABoxThatNamesThem()
    {
        var saved = new Doc("World", "Level", modified: true);
        var material = new Doc("Material", "Stone", modified: true) { SaveSucceeds = false };
        var particle = new Doc("Particle", "Fire", modified: true) { SaveSucceeds = false };

        var result = SaveOrReport(canShowMessage: true, saved, material, particle);

        Assert.False(result.Saved);
        Assert.Equal("Exit cancelled.", Assert.Single(result.Warnings));
        var box = Assert.Single(result.Boxes);
        Assert.Equal("Save failed", box.Title);
        Assert.StartsWith("The editor stays open.", box.Message);
        Assert.Contains("- Material: Stone\n- Particle: Fire", box.Message);
        Assert.DoesNotContain("Level", box.Message);
        Assert.Contains("restore it", box.Message);
        Assert.Contains("close its tab without saving", box.Message);
        Assert.Contains("read-only", box.Message);
    }

    [Fact]
    public void TrySaveAllOrReport_UnderAutomation_OnlyLogs()
    {
        var result = SaveOrReport(canShowMessage: false, new Doc("Material", "Stone", modified: true) { SaveSucceeds = false });

        Assert.False(result.Saved);
        Assert.Single(result.Warnings);
        Assert.Empty(result.Boxes);
    }

    [Fact]
    public void TrySaveAllOrReport_WithEverythingSaved_SaysNothing()
    {
        var result = SaveOrReport(canShowMessage: true, new Doc("Material", "Stone", modified: true));

        Assert.True(result.Saved);
        Assert.Empty(result.Warnings);
        Assert.Empty(result.Boxes);
    }

    private static EditorSavableDocument[] All(params Doc[] docs)
    {
        List<EditorSavableDocument> list = new();
        foreach (Doc doc in docs)
        {
            list.Add(doc.Document);
        }

        return list.ToArray();
    }

    [Fact]
    public void GetModifiedTitles_ListsModifiedDocuments_InOrder_WithTheirKind()
    {
        Doc a = new("Screen", "Menu", true);
        Doc b = new("Material", "Steel", false);
        Doc c = new("World", "Level1", true);

        Assert.Equal(new[] { "Screen: Menu", "World: Level1" }, ModifiedDocuments.GetModifiedTitles(All(a, b, c)));
    }

    [Fact]
    public void GetModifiedTitles_EmptyList_IsEmpty()
    {
        Assert.Empty(ModifiedDocuments.GetModifiedTitles(Array.Empty<EditorSavableDocument>()));
    }

    [Fact]
    public void TrySaveAll_SavesOnlyTheModifiedDocuments_AndReturnsTrue()
    {
        Doc a = new("Screen", "A", true);
        Doc b = new("Sound", "B", false);

        Assert.True(ModifiedDocuments.TrySaveAll(All(a, b)));
        Assert.Equal(1, a.SaveCount);
        Assert.Equal(0, b.SaveCount);
    }

    [Fact]
    public void TrySaveAll_GoesOnAfterAFailure_AndReturnsFalse()
    {
        Doc a = new("Screen", "A", true) { SaveSucceeds = false };
        Doc b = new("Sprite", "B", true);

        Assert.False(ModifiedDocuments.TrySaveAll(All(a, b)));
        Assert.Equal(1, a.SaveCount);
        Assert.Equal(1, b.SaveCount);
        Assert.False(b.Modified);
    }

    [Fact]
    public void TrySaveAll_EmptyList_ReturnsTrue()
    {
        Assert.True(ModifiedDocuments.TrySaveAll(Array.Empty<EditorSavableDocument>()));
    }

    [Fact]
    public void NullArguments_FailEarly()
    {
        Assert.Throws<ArgumentNullException>(() => ModifiedDocuments.GetModifiedTitles(null));
        Assert.Throws<ArgumentNullException>(() => ModifiedDocuments.TrySaveAll(null));
        Assert.Throws<ArgumentNullException>(() => new EditorSavableDocument(null, "k", "t", () => false, () => true));
        Assert.Throws<ArgumentNullException>(() => new EditorSavableDocument("p", null, "t", () => false, () => true));
        Assert.Throws<ArgumentNullException>(() => new EditorSavableDocument("p", "k", null, () => false, () => true));
        Assert.Throws<ArgumentNullException>(() => new EditorSavableDocument("p", "k", "t", null, () => true));
        Assert.Throws<ArgumentNullException>(() => new EditorSavableDocument("p", "k", "t", () => false, null));
    }

    [Fact]
    public void DescribeProjectSave_WithNothingLeftModified_SaysTheProjectIsSaved()
    {
        var report = ModifiedDocuments.DescribeProjectSave("game.json", []);

        Assert.True(report.Complete);
        Assert.Equal("Project saved: game.json", report.Message);
    }

    [Fact]
    public void DescribeProjectSave_WithADocumentLeftModified_NamesItInsteadOfSayingSaved()
    {
        var report = ModifiedDocuments.DescribeProjectSave("game.json", ["Screen: Menu", "World: Town"]);

        Assert.False(report.Complete);
        Assert.DoesNotContain("Project saved:", report.Message);
        Assert.Contains("Screen: Menu, World: Town", report.Message);
    }
}
