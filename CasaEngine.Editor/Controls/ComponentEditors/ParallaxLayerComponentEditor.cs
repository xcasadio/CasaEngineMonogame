using System;
using CasaEngine.EditorServices.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>The settings of a parallax layer, under a message when the entity is not made so that they act (ADR-0612).</summary>
public sealed class ParallaxLayerComponentEditor : ComponentEditorBase
{
    private string _shownProblem;

    private ParallaxLayerComponent Layer => (ParallaxLayerComponent)Component;

    /// <summary>The message shown above the settings, or null.</summary>
    internal string ShownProblem => _shownProblem;

    public ParallaxLayerComponentEditor(MGWindow window, ParallaxLayerComponent component)
        : base(window, component)
    {
    }

    public override bool NeedsRebuild
        => !string.Equals(_shownProblem, EditorParallaxLayerService.FindSetupProblem(Layer), StringComparison.Ordinal);

    protected override void BuildInspector(InspectorBuilder builder)
    {
        _shownProblem = EditorParallaxLayerService.FindSetupProblem(Layer);
        if (_shownProblem != null)
        {
            builder.Category("Setup").CustomRow("Message", CreateMessage(_shownProblem), spansRow: true);
        }

        AddGenericSection(builder, Layer, "Properties");
    }
}
