using CasaEngine.Framework.Materials;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed partial class MaterialGraphPanelTests
{
    [Fact]
    public void SavingTheActiveGraphAgain_GeneratesEvenWhenItIsNotModified()
    {
        var panel = Generated("Graph.materialgraph");

        Assert.True(CasaEngine.Editor.GameEditor.MaterialGraphNeedsSave(false, true, panel));
        Assert.False(CasaEngine.Editor.GameEditor.MaterialGraphNeedsSave(false, false, panel));

        File.AppendAllText(panel.FullPath, " ");
        Assert.False(CasaEngine.Editor.GameEditor.MaterialGraphNeedsSave(false, true, panel));
    }

    [Fact]
    public void ASaveWhoseGenerationWritesNothing_SaysWhy()
    {
        var panel = Generated("Graph.materialgraph");
        Assert.Null(panel.GenerationFailure);
        Assert.True(panel.TrySave(out string error), error);

        File.Delete(panel.FullPath);
        panel.CompleteGeneration();

        Assert.Null(panel.LastGeneration);
        Assert.Contains("nothing was generated", panel.GenerationFailure);
    }
}
