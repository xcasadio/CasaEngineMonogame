using System;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.History;

namespace CasaEngine.Editor.Extensibility;

/// <summary>
/// A command of a plugin in a history of the editor. Its first execution throws to its caller, and is then not recorded; undo and
/// redo are run by the editor, which only logs their exceptions.
/// </summary>
internal sealed class GuardedPluginCommand : IEditorCommand, IDisposable
{
    private readonly IEditorCommand _command;
    private bool _isRecorded;

    public GuardedPluginCommand(IEditorCommand command)
    {
        _command = command ?? throw new ArgumentNullException(nameof(command));
        Description = command.Description;
    }

    public string Description { get; }

    public void Execute()
    {
        if (_isRecorded)
        {
            Run("redone", _command.Execute);
            return;
        }

        _command.Execute();
        _isRecorded = true;
    }

    public void Undo() => Run("undone", _command.Undo);

    public void Dispose()
    {
        if (_command is IDisposable disposable)
        {
            Run("released", disposable.Dispose);
        }
    }

    private void Run(string step, Action action)
    {
        try
        {
            action();
        }
        catch (Exception exception)
        {
            Logs.WriteError($"The plugin command '{Description}' could not be {step}: {exception}");
        }
    }
}
