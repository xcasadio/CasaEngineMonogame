using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// The text of the .cutscene writer (ADR-0527): a reference cutscene holding every action type is read and written back.
/// An action type added without its writing loses its keys here, and one missing from the reference fails the coverage test.
/// </summary>
public sealed class CutsceneJsonWriterTests
{
    private static string Reference()
        => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", "cutscene-actions.json"));

    [Fact]
    public void ACutsceneWithEveryActionTypeIsWrittenAsTheReferenceText()
    {
        string expected = Reference();
        var asset = new CutsceneAsset();
        asset.Load(JObject.Parse(expected));
        var saved = new JObject();
        CutsceneAssetJsonWriter.Save(asset, saved);

        string actual = saved.ToString(Formatting.Indented);
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void TheReferenceHoldsEveryActionTypeWithItsKeys()
    {
        var written = JObject.Parse(Reference()).DescendantsAndSelf().OfType<JObject>()
            .Where(node => node["type"] != null && node.Count > 1)
            .Select(node => (string)node["type"])
            .ToHashSet();
        IEnumerable<string> classes = typeof(CutsceneActionData).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(CutsceneActionData)) && !type.IsAbstract && type != typeof(UnknownCutsceneActionData))
            .Select(type => ((CutsceneActionData)Activator.CreateInstance(type)).Type);

        Assert.Empty(classes.Union(CutsceneActionCatalog.Kinds.Select(kind => kind.Type)).Where(type => !written.Contains(type)));
    }
}
