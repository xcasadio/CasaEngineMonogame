using System;
using System.Collections.Generic;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The 3D view of a graph being edited (ADR-0659, design D9): it draws the effect of the last Apply and never writes a file.
/// </summary>
internal sealed class MaterialGraphPreview : IDisposable
{
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly WorldViewportPanel _viewport;
    private readonly MaterialPreviewViewport _scene;
    // The effect of the preview lives under this id only, in the asset manager of the editor.
    private readonly Guid _effectId = Guid.NewGuid();
    // The current effect and the one it replaced, which a wrapper of the renderer holds until the next draw.
    private readonly List<Effect> _effects = new();
    private byte[] _byteCode;
    private ProjectMaterialDefinition _type;
    private ParameterMaterial _material;
    private MGElement _content;

    public MaterialGraphPreview(MGWindow window, GraphicsDevice graphicsDevice, HostedEditorGameAdapter editorRuntime,
        FrameCachedWindowInputSource input)
    {
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _scene = new MaterialPreviewViewport(graphicsDevice, editorRuntime);
        _viewport = new WorldViewportPanel(window, graphicsDevice, editorRuntime, input);
    }

    public MaterialPreviewShape Shape
    {
        get => _scene.Shape;
        set => _scene.Shape = value;
    }

    public MGElement CreateContent()
    {
        if (_content == null)
        {
            _content = _viewport.CreateContent();
            _viewport.SetWorldOverride(_scene.GetOrCreatePreviewWorld());
            _viewport.SetEnvironmentOverride(PreviewEnvironmentFactory.CreateNeutralPreview(Color.DimGray));
        }

        return _content;
    }

    public void Show(ProjectMaterialDefinition type, byte[] byteCode)
    {
        _type = type;
        _byteCode = byteCode;
        StoreEffect();
        _material = MaterialGraphPreviewMaterial.Create(type, _effectId);
        _scene.SetRuntimeMaterial(_material);
    }

    /// <summary>Gives the settings of the graph to the preview, by their keys; no compilation.</summary>
    public void SetValues(MaterialGraph graph)
    {
        if (_material != null)
        {
            MaterialGraphPreviewMaterial.SetValues(_material, _type, graph);
        }
    }

    public void Update(GameTime gameTime)
    {
        // A change of world frees what nothing holds.
        if (_byteCode != null && !MaterialGraphPreviewMaterial.HasEffect(_editorRuntime.AssetContentManager, _effectId))
        {
            StoreEffect();
        }

        _scene.Update(gameTime);
    }

    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard, bool editorShellBlocksPointer)
        => _viewport.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksPointer);

    public void ReleaseInputIfOutside(Point position) => _viewport.ReleaseInputIfOutside(position);

    public void DrawViewport(GameTime gameTime) => _viewport.DrawViewport(gameTime);

    public void Dispose()
    {
        _viewport.Dispose();
        _scene.Dispose();
        foreach (var effect in _effects)
        {
            effect.Dispose();
        }

        _effects.Clear();
    }

    private void StoreEffect()
    {
        var effect = new Effect(_graphicsDevice, _byteCode);
        _effects.Add(effect);
        _editorRuntime.AssetContentManager.Replace(_effectId, effect);
        while (_effects.Count > 2)
        {
            _effects[0].Dispose();
            _effects.RemoveAt(0);
        }
    }
}
