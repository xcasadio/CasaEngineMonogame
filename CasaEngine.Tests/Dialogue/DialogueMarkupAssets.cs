using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.UI.MGUI;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Tests.Dialogue;

/// <summary>A project on disk whose dialogue box has the markup of a test.</summary>
internal static class DialogueMarkupAssets
{
    public static AssetContentManager Create(string root, Guid screenId, string markup)
    {
        var info = new AssetInfo(screenId) { Name = "Box", FileName = "Box.uiscreen" };
        File.WriteAllText(Path.Combine(root, "Box.xaml"), markup);
        File.WriteAllText(Path.Combine(root, info.FileName), $$"""{ "id": "{{screenId}}", "name": "Box", "source_xaml_file": "Box.xaml" }""");
        var assets = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(new ProjectSettings { DialogueScreenAsset = screenId.ToString() }, root, id => id == screenId ? info : null),
        };
        assets.RegisterAssetLoader(typeof(UIScreenAsset), new ScreenEnvelopeLoader());
        return assets;
    }

    private sealed class ScreenEnvelopeLoader : IAssetLoader
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            var asset = new UIScreenAsset();
            asset.Load(JObject.Parse(File.ReadAllText(fileName)));
            return asset;
        }

        public bool IsFileSupported(string fileName) => true;
    }
}
