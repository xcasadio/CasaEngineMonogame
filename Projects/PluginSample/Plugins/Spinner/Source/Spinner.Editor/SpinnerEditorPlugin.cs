using CasaEngine.Editor.Extensibility;

namespace Spinner.Editor;

/// <summary>What the plugin adds to the editor. The host removes all of it when the plugin stops.</summary>
public sealed class SpinnerEditorPlugin : IEditorPlugin
{
    public void Activate(IEditorPluginContext context)
    {
        var tools = new SpinnerTools(context.Session, context.History);

        context.ComponentEditors.Register(typeof(SpinnerComponent), () => new SpinnerComponentEditor());
        context.Panels.Register(new EditorPanelContribution
        {
            Id = "spinners",
            Title = "Spinners",
            CreateContent = window => new SpinnerPanel(window, context.Session, tools),
        });
        context.Menus.Register(new EditorMenuCommand
        {
            Label = "Reverse All Spinners",
            Execute = tools.ReverseAll,
            IsEnabled = () => !context.History.IsSuspended,
        });
    }

    public void Deactivate()
    {
    }
}
