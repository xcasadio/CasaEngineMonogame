namespace CasaEngine.EditorServices.Scripting;

/// <summary>One rebuild of the editor, of the scripts or of the plugins: compiled away from its thread, then loaded on it.</summary>
public abstract class ScriptBuildWork
{
    /// <summary>For any thread: reads only what the work was made with.</summary>
    /// <param name="cancellation">Cancelled when the editor closes: the compiler is then stopped.</param>
    public abstract void Compile(CancellationToken cancellation);

    /// <summary>True when the build succeeded and a source changed since it started: what it built is already old.</summary>
    public abstract bool HasSourcesChanged();

    /// <summary>On the thread of the editor: loads what was built. False when the code is not ready to be played.</summary>
    public abstract bool Load();

    /// <summary>Removes what a build that will not be loaded left. May run on any thread.</summary>
    public virtual void Discard()
    {
    }
}
