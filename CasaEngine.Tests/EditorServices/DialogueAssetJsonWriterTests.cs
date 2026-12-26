using CasaEngine.EditorServices.Dialogue;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Serialization;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The exact text of a dialogue asset: every key and their order.</summary>
public sealed class DialogueAssetJsonWriterTests
{
    [Fact]
    public void ADialogue_IsWrittenAsTheReferenceText()
    {
        var asset = new DialogueAsset
        {
            Name = "Greeting",
            Version = 1,
            StartNode = "Intro",
            ProgramBytes = new byte[] { 1, 2, 3, 4, 250 },
        };
        asset.LineTexts["line:hello"] = "Bonjour \"toi\".";
        asset.LineTexts["line:bye"] = string.Empty;
        var node = new JObject();

        DialogueAssetJsonWriter.Save(asset, node);

        AssertReference("dialogue.json", node.ToString().Replace(asset.Id.ToString(), "<id>"));
    }

    private static void AssertReference(string fixture, string actual)
    {
        string expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", fixture));
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));
    }
}
