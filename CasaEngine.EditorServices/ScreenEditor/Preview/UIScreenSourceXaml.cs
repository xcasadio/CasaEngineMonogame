using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;

namespace CasaEngine.EditorServices.ScreenEditor.Preview;

/// <summary>Gives the editor the search of a screen's XAML file the runtime does, and its failure messages.</summary>
internal static class UIScreenSourceXaml
{
    public static string Resolve(UIScreenAsset asset, string assetFilePath)
        => UIScreenLoader.ResolveSourceXamlPath(asset, assetFilePath);
}
