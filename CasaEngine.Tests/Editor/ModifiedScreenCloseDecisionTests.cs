using System;
using CasaEngine.Editor.History;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Bound screens program, phase 8, T4.5 (D17): every case of <see cref="ModifiedScreenCloseDecision"/>.</summary>
public class ModifiedScreenCloseDecisionTests
{
    private static Func<bool> SaveThrows()
        => () => throw new InvalidOperationException("trySave must not be called.");

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    public void NeedsAnswer_OnlyForAModifiedDocument_OutsideAutomation(bool isModified, bool isAutomationActive, bool expected)
        => Assert.Equal(expected, ModifiedScreenCloseDecision.NeedsAnswer(isModified, isAutomationActive));

    [Fact]
    public void ApplyAnswer_YesAndSaved_Proceeds_AfterSavingOnce()
    {
        int saveCount = 0;
        var result = ModifiedScreenCloseDecision.ApplyAnswer(ModifiedScreenCloseDecision.Answer.Yes, () => { saveCount++; return true; });

        Assert.True(result.ShouldProceed);
        Assert.True(result.SaveAttempted);
        Assert.Equal(1, saveCount);
    }

    [Fact]
    public void ApplyAnswer_YesButSaveFails_Cancels()
    {
        var result = ModifiedScreenCloseDecision.ApplyAnswer(ModifiedScreenCloseDecision.Answer.Yes, () => false);

        Assert.False(result.ShouldProceed);
        Assert.True(result.SaveAttempted);
    }

    [Fact]
    public void ApplyAnswer_No_Proceeds_WithoutSaving()
    {
        var result = ModifiedScreenCloseDecision.ApplyAnswer(ModifiedScreenCloseDecision.Answer.No, SaveThrows());

        Assert.True(result.ShouldProceed);
        Assert.False(result.SaveAttempted);
    }

    [Fact]
    public void ApplyAnswer_Cancel_Cancels_WithoutSaving()
    {
        var result = ModifiedScreenCloseDecision.ApplyAnswer(ModifiedScreenCloseDecision.Answer.Cancel, SaveThrows());

        Assert.False(result.ShouldProceed);
        Assert.False(result.SaveAttempted);
    }

    [Fact]
    public void ApplyAnswer_Yes_WithoutASaveFunction_FailsEarly()
        => Assert.Throws<ArgumentNullException>(() => ModifiedScreenCloseDecision.ApplyAnswer(ModifiedScreenCloseDecision.Answer.Yes, null));
}
