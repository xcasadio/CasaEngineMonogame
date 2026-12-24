using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// Shows the sections of a plugin's component editor, whose properties write through the history like those of the editor. When the
/// plugin throws, the generic details are shown instead.
/// </summary>
internal sealed class PluginComponentEditor : ComponentEditorBase, IComponentEditorContext
{
    private readonly PluginComponentEditorEntry _entry;

    public PluginComponentEditor(MGWindow window, EntityComponent component, Action refreshRequested, PluginComponentEditorEntry entry)
        : base(window, component, refreshRequested)
    {
        _entry = entry ?? throw new ArgumentNullException(nameof(entry));
    }

    MGWindow IComponentEditorContext.Window => Window;

    EntityComponent IComponentEditorContext.Component => Component;

    public override InspectorTree BuildTree()
    {
        try
        {
            return base.BuildTree();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"{Subject} failed, the generic one is shown: {exception}");

            // From a new builder: the plugin may have added some of its sections before it failed.
            return CreateGenericEditor().BuildTree();
        }
    }

    /// <summary>What the log names.</summary>
    public string Subject => $"Plugin '{_entry.PluginId}': its editor of '{_entry.ComponentType.FullName}'";

    /// <summary>The editor to show when this one cannot go on.</summary>
    public ComponentEditorBase CreateGenericEditor() => new GenericComponentEditor(Window, Component) { HistoryContext = HistoryContext };

    protected override IEditorCommand PrepareCommand(IEditorCommand command) => new GuardedPluginCommand(command);

    protected override void BuildInspector(InspectorBuilder builder)
    {
        var editor = _entry.Factory() ?? throw new InvalidOperationException("The factory returned no editor.");
        editor.Build(builder, this);
    }

    bool IComponentEditorContext.AddProperties(InspectorBuilder builder, object target, string category, params string[] excludedPropertyNames)
        => AddGenericSection(builder, target, category, new HashSet<string>(excludedPropertyNames ?? [], StringComparer.Ordinal));

    InspectorProperty<T> IComponentEditorContext.CreateProperty<T>(string name, Func<T> getter, Action<T> setter, Action afterApply)
    {
        ArgumentNullException.ThrowIfNull(getter);
        T lastValue = default;
        var isFailing = false;

        // Writes compare with the real value and keep it for undo: when it cannot be read, the edit is refused.
        var property = CreateProperty(name, getter, setter, afterApply);
        return new InspectorProperty<T>(ReadValue, WriteValue);

        // Read at every refresh of the panel: a getter that keeps failing is logged once, and the last value stays shown.
        T ReadValue()
        {
            try
            {
                lastValue = getter();
                isFailing = false;
            }
            catch (Exception exception)
            {
                if (!isFailing)
                {
                    isFailing = true;
                    Logs.WriteError($"{Subject}: the value '{name}' could not be read: {exception}");
                }
            }

            return lastValue;
        }

        bool WriteValue(T value)
        {
            try
            {
                return property.TrySetValue(value);
            }
            catch (Exception exception)
            {
                Logs.WriteError($"{Subject}: the value '{name}' could not be written: {exception}");
                return false;
            }
        }
    }

    void IComponentEditorContext.RequestRefresh() => RefreshRequested?.Invoke();
}
