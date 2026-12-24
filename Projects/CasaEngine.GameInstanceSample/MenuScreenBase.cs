using CasaEngine.Framework.UI;
using MGUI.Core.UI.XAML;

namespace CasaEngine.GameInstanceSample;

/// <summary>A modal menu written in code.</summary>
internal abstract class MenuScreenBase : XamlUIScreenBase
{
    protected MenuScreenBase(string document, string name)
        : base(XamlDocumentSource.FromString(document, name))
    {
    }

    public override UILayer Layer => UILayer.Menu;

    public override bool IsModal => true;
}
