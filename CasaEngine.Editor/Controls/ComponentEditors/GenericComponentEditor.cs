using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

public sealed class GenericComponentEditor : ComponentEditorBase
{
    public GenericComponentEditor(MGUI.Core.UI.MGWindow window, EntityComponent component)
        : base(window, component)
    {
    }

    protected override void BuildInspector(InspectorBuilder builder)
    {
        if (!AddGenericSection(builder, Component, "Properties"))
        {
            builder.Category("Properties")
                .CustomRow("Message", CreateMessage("No editable properties are available yet for this component."), spansRow: true);
        }
    }
}
