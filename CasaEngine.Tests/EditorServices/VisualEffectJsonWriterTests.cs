using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// The text of the .vfx writer (ADR-0527): a reference holding every key a visual effect can carry is read and written back.
/// </summary>
public sealed class VisualEffectJsonWriterTests
{
    [Fact]
    public void EveryKeyOfAVisualEffectIsWrittenAsTheReferenceText()
    {
        string expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EditorServices", "Fixtures", "visual-effects.json"));
        var written = new JArray();
        foreach (JObject document in JArray.Parse(expected).Cast<JObject>())
        {
            var asset = new VisualEffectAsset();
            asset.Load(document);
            var saved = new JObject();
            VisualEffectAssetJsonWriter.Save(asset, saved);
            written.Add(saved);
        }

        string actual = written.ToString(Formatting.Indented);
        Assert.Equal(expected.ReplaceLineEndings("\n"), actual.ReplaceLineEndings("\n"));
    }
}
