using System;
using System.Collections.Generic;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Materials.Runtime;
using MGUI.Core.UI.Graph;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Puts every gesture of a graph view in the history of the editor, under the context of its document, so that Ctrl+Z, the
/// menu and the remote command act on one stack (design D11).
/// </summary>
internal sealed class MaterialGraphCommandStack : GraphCommandStack
{
    private readonly EditorHistoryService _history;
    private readonly EditorHistoryContext _context;
    private readonly Func<bool> _isReadOnly;

    public MaterialGraphCommandStack(EditorHistoryService history, EditorHistoryContext context, Func<bool> isReadOnly)
    {
        _history = history ?? throw new ArgumentNullException(nameof(history));
        _context = context;
        _isReadOnly = isReadOnly ?? throw new ArgumentNullException(nameof(isReadOnly));
    }

    public override bool Execute(GraphDocument document, IGraphCommand command)
    {
        if (document == null || command == null || _isReadOnly() || _history.RefuseWhileSuspended(command.Name))
        {
            return false;
        }

        var nodesBefore = new HashSet<Guid>();
        foreach (var node in document.Nodes)
        {
            nodesBefore.Add(node.Id);
        }

        if (!command.Execute(document))
        {
            return false;
        }

        CompleteNewSettings(document, nodesBefore);
        _history.Execute(_context, new Entry(document, command));
        return true;
    }

    // The view and the editor both read Ctrl+Z: the editor's one undoes, and the view only keeps the key.
    public override bool Undo(GraphDocument document) => true;

    public override bool Redo(GraphDocument document) => true;

    // A new or pasted setting node gets a key of its own: materials store their values under it.
    private static void CompleteNewSettings(GraphDocument document, HashSet<Guid> nodesBefore)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in document.Nodes)
        {
            if (nodesBefore.Contains(node.Id) && node.Properties.TryGetValue(MaterialGraphDocumentMapper.KeyProperty, out var key))
            {
                keys.Add(key);
            }
        }

        foreach (var node in document.Nodes)
        {
            if (nodesBefore.Contains(node.Id) || !MaterialGraphNodeTypes.IsParameter(node.NodeType))
            {
                continue;
            }

            if (node.Properties.TryGetValue(MaterialGraphDocumentMapper.KeyProperty, out var pasted) && keys.Add(pasted))
            {
                continue;
            }

            string key = pasted ?? node.NodeType;
            for (int suffix = 2; !keys.Add(key); suffix++)
            {
                key = (pasted ?? node.NodeType) + suffix;
            }

            node.Properties[MaterialGraphDocumentMapper.KeyProperty] = key;
            if (pasted == null)
            {
                node.Properties[MaterialGraphDocumentMapper.NameProperty] = node.Title;
                if (node.NodeType == MaterialGraphNodeTypes.Number)
                {
                    node.Properties[MaterialGraphDocumentMapper.DefaultProperty] = MaterialGraphDocumentMapper.Encode(MaterialValue.FromFloat(0f));
                }
                else if (node.NodeType == MaterialGraphNodeTypes.Color)
                {
                    node.Properties[MaterialGraphDocumentMapper.DefaultProperty] = MaterialGraphDocumentMapper.Encode(MaterialValue.FromColor(Color.White));
                }
            }
        }
    }

    private sealed class Entry : IEditorCommand
    {
        private readonly GraphDocument _document;
        private readonly IGraphCommand _command;
        private bool _isApplied = true;

        public Entry(GraphDocument document, IGraphCommand command)
        {
            _document = document;
            _command = command;
        }

        public string Description => _command.Name;

        public void Execute()
        {
            if (_isApplied)
            {
                _isApplied = false;
                return;
            }

            _command.Execute(_document);
        }

        public void Undo()
        {
            _isApplied = false;
            _command.Undo(_document);
        }
    }
}
