using System;
using System.Collections.Generic;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// Writes the values chosen in an <see cref="MGInspector"/> through the editor history (ADR-0308): one undoable entry per
/// committed value, none when the value does not change, and the value is refused while the history is suspended (a play
/// session).
/// </summary>
public sealed class EditorInspectorValueWriter : IInspectorValueWriter
{
    private EditorHistoryContext _context;

    public EditorInspectorValueWriter(EditorHistoryContext context, Func<object, string, string> describe = null, Action<object, string> afterApply = null)
    {
        Context = context;
        Describe = describe;
        AfterApply = afterApply;
    }

    /// <summary>The history the entries go to. Cannot be empty.</summary>
    public EditorHistoryContext Context
    {
        get => _context;
        set
        {
            if (value.IsEmpty)
            {
                throw new ArgumentException("The inspector needs a history context.", nameof(value));
            }

            _context = value;
        }
    }

    /// <summary>Optional: the description of the history entry for a target and a property name. Default: "Edit {property}".</summary>
    public Func<object, string, string> Describe { get; set; }

    /// <summary>Optional: called with the target and the property name after the value is applied, undone or redone.</summary>
    public Action<object, string> AfterApply { get; set; }

    public bool Write<T>(object target, string propertyName, T oldValue, T newValue, Action<T> apply)
    {
        ArgumentNullException.ThrowIfNull(apply);
        if (EqualityComparer<T>.Default.Equals(oldValue, newValue))
        {
            return true;
        }

        EditorHistoryService history = EditorHistoryService.Current;
        string description = Describe?.Invoke(target, propertyName) ?? $"Edit {propertyName}";
        if (history.RefuseWhileSuspended(description))
        {
            return false;
        }

        Action<object, string> afterApply = AfterApply;
        if (EditorAssetChoice.IsRefusable(target, propertyName))
        {
            apply(newValue);
            if (!EqualityComparer<object>.Default.Equals(target.GetType().GetProperty(propertyName)!.GetValue(target), newValue))
            {
                return false;
            }

            afterApply?.Invoke(target, propertyName);
            history.Execute(
                _context,
                EditorAssetChoice.Applied(
                    description,
                    target,
                    () =>
                    {
                        apply(newValue);
                        afterApply?.Invoke(target, propertyName);
                    },
                    () =>
                    {
                        apply(oldValue);
                        afterApply?.Invoke(target, propertyName);
                    }));
            return true;
        }

        history.Execute(
            _context,
            new EditorDelegateCommand(
                description,
                () =>
                {
                    apply(newValue);
                    afterApply?.Invoke(target, propertyName);
                },
                () =>
                {
                    apply(oldValue);
                    afterApply?.Invoke(target, propertyName);
                }));
        return true;
    }
}
