using System;
using System.Collections.Generic;
using CasaEngine.Editor.History;
using Xunit;

namespace CasaEngine.Tests.Editor;

public class ScreenOverwriteQuestionsTests
{
    [Fact]
    public void Run_AsksOneScreenAtATime_AndProceedsAfterTheLastAnswer()
    {
        var accepted = new HashSet<string>();
        var pending = new List<(string Screen, Action<bool> Answer)>();
        int proceeded = 0;

        ScreenOverwriteQuestions.Run(new[] { "a", "clean", "b" }, screen => screen != "clean" && !accepted.Contains(screen),
            (screen, answered) => pending.Add((screen, answered)), () => proceeded++);

        Assert.Equal("a", Assert.Single(pending).Screen);
        pending[0].Answer(false);
        Assert.Equal("b", pending[1].Screen);
        Assert.Equal(0, proceeded);

        accepted.Add("b");
        pending[1].Answer(true);

        Assert.Equal(2, pending.Count);
        Assert.Equal(1, proceeded);
    }

    [Fact]
    public void Run_WhenAScreenIsStillInConflictAfterYes_AsksAboutItAgain()
    {
        var asked = new List<string>();
        bool proceeded = false;

        // The first "Yes" is about a version that is no longer on disk.
        ScreenOverwriteQuestions.Run(new[] { "a" }, _ => asked.Count < 2,
            (screen, answered) =>
            {
                asked.Add(screen);
                answered(true);
            },
            () => proceeded = true);

        Assert.Equal(new[] { "a", "a" }, asked);
        Assert.True(proceeded);
    }

    [Fact]
    public void DescribeUnsaved_NamesEveryScreen()
    {
        string message = ScreenOverwriteQuestions.DescribeUnsaved(new[] { "Title", "Hud" });

        Assert.Contains("Title, Hud", message);
    }

    [Theory]
    [InlineData("Cutscene: Intro")]
    [InlineData("Material: Wall")]
    [InlineData("Sound: Door")]
    public void ADocumentOfAnyKindStillModified_RefusesTheRemoteSave(string document)
    {
        string refusal = ModifiedDocuments.DescribeSaveRefusal(saved: true, new[] { document });

        Assert.Contains(document, refusal);
    }

    [Fact]
    public void TheRemoteSave_SucceedsOnlyWhenSavedAndNothingIsModified()
    {
        Assert.Null(ModifiedDocuments.DescribeSaveRefusal(saved: true, Array.Empty<string>()));
        Assert.NotNull(ModifiedDocuments.DescribeSaveRefusal(saved: false, Array.Empty<string>()));
    }

    [Fact]
    public void DescribeUnsaved_WithNoScreen_SaysNothing()
        => Assert.Null(ScreenOverwriteQuestions.DescribeUnsaved(Array.Empty<string>()));
}
