using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.MaterialGraphs;
using MGUI.Core.UI.Graph;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The wires the graph view accepts: the ones the validation of a material graph accepts, so that the view and the
/// translator have one rule. The type of a computing node depends on what feeds it, so the whole graph is read.
/// </summary>
internal sealed class MaterialGraphCompatibility : GraphTypeCompatibilityService
{
    private readonly MaterialGraphDocumentMapper _mapper;

    public MaterialGraphCompatibility(MaterialGraphDocumentMapper mapper)
    {
        _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
    }

    public override bool AreTypesCompatible(GraphDocument document, GraphPortModel sourcePort, GraphPortModel targetPort)
    {
        var source = document.TryGetNode(sourcePort.NodeId);
        var target = document.TryGetNode(targetPort.NodeId);
        if (source == null || target == null)
        {
            // A node of the palette, not in the graph yet: only the types of the two ports are known.
            return sourcePort.ValueType is GraphValueType.Wildcard or GraphValueType.Float
                   || targetPort.ValueType == GraphValueType.Wildcard
                   || sourcePort.ValueType == targetPort.ValueType;
        }

        string output = MaterialGraphDocumentMapper.PortName(source, sourcePort.Id);
        string input = MaterialGraphDocumentMapper.PortName(target, targetPort.Id);
        if (output == null || input == null)
        {
            return false;
        }

        var graph = _mapper.ToGraph(document);
        string targetId = _mapper.NodeIdOf(target.Id);
        graph.Links.RemoveAll(link => link.To == targetId && link.Input == input);
        var before = TypeProblems(graph);
        graph.Links.Add(new MaterialGraphLink(_mapper.NodeIdOf(source.Id), output, targetId, input));
        var after = TypeProblems(graph);
        after.ExceptWith(before);
        return after.Count == 0;
    }

    // The problems of one port are the ones of the types and of the links; the limits of a graph name no port.
    private static HashSet<(string, string, string)> TypeProblems(MaterialGraph graph)
    {
        var problems = new HashSet<(string, string, string)>();
        foreach (var problem in MaterialGraphValidation.Validate(graph).Problems)
        {
            if (problem.Blocks && problem.Port != null)
            {
                problems.Add((problem.NodeId, problem.Port, problem.Message));
            }
        }

        return problems;
    }
}
