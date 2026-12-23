using CasaEngine.Editor.Extensibility;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities;

namespace Spinner.Editor;

/// <summary>What the panel and the menu command share.</summary>
public sealed class SpinnerTools
{
    private readonly IEditorSession _session;
    private readonly IEditorHistory _history;

    public SpinnerTools(IEditorSession session, IEditorHistory history)
    {
        _session = session;
        _history = history;
    }

    public List<SpinnerComponent> FindAll()
        => _session.EditWorld?.Entities.SelectMany(WithChildren).SelectMany(entity => entity.Components).OfType<SpinnerComponent>().ToList()
           ?? new List<SpinnerComponent>();

    /// <summary>Turns every spinner of the world the other way, in one history entry.</summary>
    public void ReverseAll()
    {
        var spinners = FindAll();
        if (spinners.Count == 0)
        {
            return;
        }

        void Reverse() => spinners.ForEach(spinner => spinner.DegreesPerSecond = -spinner.DegreesPerSecond);
        _history.Execute(new EditorDelegateCommand("Reverse all spinners", Reverse, Reverse));
    }

    private static IEnumerable<Entity> WithChildren(Entity entity) => entity.Children.SelectMany(WithChildren).Prepend(entity);
}
