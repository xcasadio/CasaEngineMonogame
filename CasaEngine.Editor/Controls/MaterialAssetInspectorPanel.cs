using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Assets;

using CasaEngine.Framework.Scene.World;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

public sealed class MaterialAssetInspectorPanel : IDisposable
{
    private readonly MGWindow _window;
    private readonly MaterialDefinitionEditorRegistry _registry;
    private readonly MaterialPreviewViewport _materialPreview;

    private MGDockPanel _root;
    private MGTextBlock _headerText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGInspector _inspector;

    private MaterialAsset _materialAsset;
    private string _loadedRelativePath;
    private Guid _loadedCatalogId;
    private string _historyContextId;
    private string _savedSnapshot;
    private bool _isDirty;
    private readonly Dictionary<Guid, MaterialAsset> _resolvedParentMaterials = new();
    private readonly Func<Guid, MaterialAsset> _resolveMaterialAsset;

    public MaterialAssetInspectorPanel(MGWindow window)
        : this(window, MaterialDefinitionEditorRegistry.Default, null, null)
    {
    }

    internal MaterialAssetInspectorPanel(MGWindow window, HostedEditorGameAdapter editorRuntime, GraphicsDevice graphicsDevice)
        : this(window, MaterialDefinitionEditorRegistry.Default, editorRuntime, graphicsDevice)
    {
    }

    public MaterialAssetInspectorPanel(MGWindow window, MaterialDefinitionEditorRegistry registry)
        : this(window, registry, null, null)
    {
    }

    internal MaterialAssetInspectorPanel(
        MGWindow window,
        MaterialDefinitionEditorRegistry registry,
        HostedEditorGameAdapter editorRuntime,
        GraphicsDevice graphicsDevice)
    {
        _window = window;
        _registry = registry;
        _resolveMaterialAsset = ResolveMaterialAsset;
        if (editorRuntime != null && graphicsDevice != null)
        {
            _materialPreview = new MaterialPreviewViewport(graphicsDevice, editorRuntime);
        }
    }

    public string LoadedRelativePath => _loadedRelativePath;

    public MaterialAsset LoadedMaterialAsset => _materialAsset;

    public bool IsDirty => _isDirty;

    public event Action<MaterialAssetInspectorPanel> DirtyStateChanged;

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _headerText = new MGTextBlock(_window, "[b]Material Inspector[/b]")
        {
            Margin = new Thickness(8, 6, 8, 4),
            WrapText = true,
        };

        _sourceText = new MGTextBlock(_window, "No material loaded.")
        {
            Margin = new Thickness(8, 0, 8, 4),
            Opacity = 0.8f,
            WrapText = true,
        };

        _statusText = new MGTextBlock(_window, "Open a .material asset from the Content Browser.")
        {
            Margin = new Thickness(8, 0, 8, 8),
            Opacity = 0.7f,
            WrapText = true,
        };

        var shapeSelector = _materialPreview == null
            ? null
            : MaterialPreviewViewport.CreateShapeSelector(_window, () => _materialPreview.Shape, shape => _materialPreview.Shape = shape);

        // The properties: one inspector, kept for the panel's lifetime, with its own scrolling and search.
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = MaterialInspectorEditors.CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };

        _root = new MGDockPanel(_window);
        _root.TryAddChild(_headerText, Dock.Top);
        _root.TryAddChild(_sourceText, Dock.Top);
        _root.TryAddChild(_statusText, Dock.Top);
        if (shapeSelector != null)
        {
            shapeSelector.Margin = new Thickness(8, 0, 8, 6);
            _root.TryAddChild(shapeSelector, Dock.Top);
        }

        _root.TryAddChild(_inspector, Dock.Top);

        RefreshInspector();
        return _root;
    }

    public void LoadAsset(MaterialAsset materialAsset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(materialAsset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        // Text typed but not committed yet belongs to the material it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _materialAsset = materialAsset;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        _savedSnapshot = SerializeMaterialAsset(materialAsset);
        _resolvedParentMaterials.Clear();
        _materialPreview?.SetMaterialAsset(materialAsset);
        SetDirty(false);
        RefreshInspector();
    }

    public void SetHistoryContextId(string historyContextId)
    {
        _historyContextId = historyContextId;
    }

    public IReadOnlyList<string> GetAutomationPropertyStateSnapshot()
    {
        if (_materialAsset == null)
        {
            return Array.Empty<string>();
        }

        _resolvedParentMaterials.Clear();

        var definition = _materialAsset.GetRequiredDefinition();
        var result = new List<string>();
        foreach (var section in _registry.GetSections(definition.Id))
        {
            for (int i = 0; i < section.Properties.Count; i++)
            {
                var descriptor = section.Properties[i];
                var propertyState = ResolvePropertyState(descriptor.Definition);
                string line = $"{descriptor.Definition.Key}: {propertyState.BadgeText}";
                if (!string.IsNullOrWhiteSpace(propertyState.SourceText))
                {
                    line += $" ({propertyState.SourceText})";
                }

                result.Add(line);
            }
        }

        return result;
    }

    public IReadOnlyList<string> GetAutomationPreviewStateSnapshot()
    {
        return _materialPreview?.GetAutomationStateSnapshot() ?? Array.Empty<string>();
    }

    public void Update(GameTime gameTime) => _materialPreview?.Update(gameTime);

    public World GetOrCreatePreviewWorld()
    {
        return _materialPreview?.GetOrCreatePreviewWorld();
    }

    public void Dispose()
    {
        _materialPreview?.Dispose();
    }

    internal Guid LoadedCatalogId => _loadedCatalogId;

    /// <summary>Applies the text being typed in the inspector, which makes it an unsaved change.</summary>
    internal void CommitPendingEdit() => _inspector?.CommitPendingEdit();

    /// <summary>
    /// The type of the loaded material was read again while the panel holds unsaved changes: the values the new type does not
    /// take are dropped, a number outside its new bounds is
    /// brought to them, and the rows are built again.
    /// </summary>
    /// <returns>True when a value was dropped or changed.</returns>
    internal bool ApplyDefinitionChange()
    {
        if (_materialAsset == null)
        {
            return false;
        }

        // Setting the type again drops the values it does not take and brings the others to its bounds.
        var before = new Dictionary<string, MaterialValue>(_materialAsset.PropertyValues);
        _materialAsset.DefinitionId = _materialAsset.DefinitionId;

        RefreshInspector();
        _materialPreview?.RefreshMaterialAsset();
        return _materialAsset.PropertyValues.Count != before.Count
            || before.Any(pair => !_materialAsset.PropertyValues.TryGetValue(pair.Key, out var value) || !value.Equals(pair.Value));
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        // Text being typed is an unsaved change: committing it first keeps it and refuses the reload, as below.
        _inspector?.CommitPendingEdit();
        if (IsDirty)
        {
            if (_statusText != null)
            {
                _statusText.Text = $"Unsaved changes kept for {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}";
            }

            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out string followError))
        {
            if (_statusText != null)
            {
                _statusText.Text = FTTokenizer.EscapeMarkdown(followError);
            }
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadMaterialAsset(fullPath, out var materialAsset))
        {
            return false;
        }

        LoadAsset(materialAsset, fullPath);
        return true;
    }

    /// <summary>One property of the loaded material, as the remote commands read it (ADR-0093).</summary>
    public readonly record struct PropertySnapshot(
        string Key,
        string DisplayName,
        MaterialPropertyType Type,
        string Value,
        bool IsLocal,
        float? MinValue,
        float? MaxValue,
        IReadOnlyList<string> Options);

    /// <summary>
    /// The render states of the loaded material, as the remote commands read and write them (ADR-0331): the four state names of
    /// <see cref="MaterialAsset"/> and the two terms of its depth bias (ADR-0329).
    /// </summary>
    public readonly record struct RenderStateSnapshot(
        string BlendState,
        string DepthStencilState,
        string RasterizerState,
        string SamplerState,
        float DepthBias,
        float SlopeScaleDepthBias);

    /// <summary>The render states of the loaded material, or null when no material is loaded.</summary>
    public RenderStateSnapshot? GetRenderStates()
        => _materialAsset == null
            ? null
            : new RenderStateSnapshot(
                _materialAsset.BlendStateName,
                _materialAsset.DepthStencilStateName,
                _materialAsset.RasterizerStateName,
                _materialAsset.SamplerStateName,
                _materialAsset.DepthBias,
                _materialAsset.SlopeScaleDepthBias);

    /// <summary>
    /// Sets every render state of the loaded material at once, through the undo history of this panel as one entry (ADR-0331).
    /// The states are checked first (allowed names, finite bias terms): when one is refused, nothing changes.
    /// </summary>
    public bool TryApplyRenderStates(RenderStateSnapshot states, out string error)
    {
        if (_materialAsset == null)
        {
            error = "No material loaded.";
            return false;
        }

        var check = new MaterialAsset(_materialAsset.DefinitionId);
        try
        {
            ApplyRenderStatesTo(check, states);
        }
        catch (ArgumentException exception)
        {
            error = exception.Message;
            return false;
        }

        // Store the canonical spelling of the names, as the asset does.
        RenderStateSnapshot next = new(
            check.BlendStateName,
            check.DepthStencilStateName,
            check.RasterizerStateName,
            check.SamplerStateName,
            check.DepthBias,
            check.SlopeScaleDepthBias);
        RenderStateSnapshot previous = GetRenderStates()!.Value;
        error = null;
        if (next == previous)
        {
            return true;
        }

        if (TryGetHistoryContext(out var historyContext))
        {
            EditorHistoryService.Current.Execute(
                historyContext,
                new EditorDelegateCommand(
                    "Set render states",
                    () => ApplyRenderStateCommand(next),
                    () => ApplyRenderStateCommand(previous)));
            return true;
        }

        ApplyRenderStateCommand(next);
        return true;
    }

    private void ApplyRenderStateCommand(RenderStateSnapshot states)
    {
        if (_materialAsset == null)
        {
            return;
        }

        ApplyRenderStatesTo(_materialAsset, states);
        UpdateDirtyStateFromCurrentMaterial();
        _resolvedParentMaterials.Clear();
        _inspector?.RefreshValues();
        _materialPreview?.RefreshMaterialAsset();
        if (_statusText != null && !string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            _statusText.Text = IsDirty
                ? $"Modified {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}"
                : $"Asset: {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}";
        }
    }

    private static void ApplyRenderStatesTo(MaterialAsset materialAsset, RenderStateSnapshot states)
    {
        materialAsset.BlendStateName = states.BlendState;
        materialAsset.DepthStencilStateName = states.DepthStencilState;
        materialAsset.RasterizerStateName = states.RasterizerState;
        materialAsset.SamplerStateName = states.SamplerState;
        materialAsset.DepthBias = states.DepthBias;
        materialAsset.SlopeScaleDepthBias = states.SlopeScaleDepthBias;
    }

    /// <summary>The properties of the material's definition with their effective value, as the inspector shows them.</summary>
    public IReadOnlyList<PropertySnapshot> GetPropertySnapshots()
    {
        var snapshots = new List<PropertySnapshot>();
        if (_materialAsset == null)
        {
            return snapshots;
        }

        foreach (var propertyDefinition in _materialAsset.GetRequiredDefinition().Properties)
        {
            PropertyDisplayState state = ResolvePropertyState(propertyDefinition);
            snapshots.Add(new PropertySnapshot(
                propertyDefinition.Key,
                propertyDefinition.DisplayName,
                propertyDefinition.ValueType,
                FormatSnapshotValue(propertyDefinition.ValueType, state.EffectiveValue),
                _materialAsset.HasLocalPropertyValue(propertyDefinition.Key),
                propertyDefinition.MinValue,
                propertyDefinition.MaxValue,
                propertyDefinition.Options.Select(option => option.Value).ToList()));
        }

        return snapshots;
    }

    /// <summary>
    /// Sets a property from its text form through the undo history of this panel, as an edit in the inspector does
    /// (ADR-0093 P5). <paramref name="validate"/> returns null when the parsed value is allowed, otherwise the reason.
    /// </summary>
    public bool TryApplyPropertyValue(string propertyKey, string rawValue, Func<MaterialPropertyDefinition, MaterialValue, string> validate, out string error)
    {
        ArgumentNullException.ThrowIfNull(validate);
        if (_materialAsset == null)
        {
            error = "No material loaded.";
            return false;
        }

        if (!TryFindPropertyDefinition(propertyKey, out var propertyDefinition))
        {
            error = $"Property '{propertyKey}' not found.";
            return false;
        }

        if (!TryCreateAutomationValue(propertyDefinition, rawValue ?? string.Empty, out var value))
        {
            error = $"Unable to parse '{rawValue}' for property '{propertyDefinition.Key}'.";
            return false;
        }

        error = validate(propertyDefinition, value);
        if (error != null)
        {
            return false;
        }

        ApplyPropertyValue(propertyDefinition, value, refreshEditorValue: true);
        return true;
    }

    /// <summary>The inspector control of the panel, created by <see cref="CreateContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    private void RefreshInspector()
    {
        if (_inspector == null || _headerText == null || _sourceText == null || _statusText == null)
        {
            return;
        }

        if (_materialAsset == null)
        {
            _headerText.Text = "[b]Material Inspector[/b]";
            _sourceText.Text = "No material loaded.";
            _statusText.Text = "Open a .material asset from the Content Browser.";
            _inspector.Tree = InspectorTree.Empty;
            _materialPreview?.SetMaterialAsset(null);
            return;
        }

        _resolvedParentMaterials.Clear();
        _materialPreview?.SetMaterialAsset(_materialAsset);

        var definition = _materialAsset.GetRequiredDefinition();
        _headerText.Text = EditorMarkup.Bold(_materialAsset.Name);
        _sourceText.Text = BuildSourceText(definition);
        _statusText.Text = string.IsNullOrWhiteSpace(_loadedRelativePath)
            ? string.Empty
            : $"Asset: {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}";

        var builder = new InspectorBuilder();
        foreach (var section in _registry.GetSections(definition.Id))
        {
            var category = builder.Category(section.Key, section.DisplayName);
            for (int i = 0; i < section.Properties.Count; i++)
            {
                AddProperty(category, section.Properties[i]);
            }
        }

        _inspector.Tree = builder.Build();
    }

    /// <summary>Adds the row of one property: the editor of its value type (a slider, a colour picker, a drop-down of options or an
    /// asset selector when its definition asks for one), its range and step, and a tooltip naming what a reset returns to.</summary>
    private void AddProperty(InspectorNodeBuilder category, MaterialPropertyDescriptor descriptor)
    {
        var definition = descriptor.Definition;
        var metadata = new InspectorPropertyMetadata
        {
            Minimum = definition.MinValue,
            Maximum = definition.MaxValue,
            Step = definition.Step,
        };
        bool isSlider = string.Equals(descriptor.EditorControlHint, "Slider", StringComparison.Ordinal);
        string sliderKey = isSlider ? EditorInspectorOptions.SliderEditorKey : null;

        IInspectorProperty property = definition.ValueType switch
        {
            MaterialPropertyType.Boolean => CreateProperty(definition, null, metadata,
                value => value != null && value.TryGetBoolean(out bool booleanValue) && booleanValue, MaterialValue.FromBoolean),
            MaterialPropertyType.Float => CreateProperty(definition, sliderKey, metadata,
                value => value != null && value.TryGetFloat(out float floatValue) ? floatValue : 0f, MaterialValue.FromFloat),
            MaterialPropertyType.Integer => CreateProperty(definition, sliderKey, metadata,
                value => value != null && value.TryGetInteger(out int integerValue) ? integerValue : 0, MaterialValue.FromInteger),
            MaterialPropertyType.Color => CreateProperty(definition, null, metadata,
                value => value != null && value.TryGetColor(out Color color) ? color : Color.White, MaterialValue.FromColor),
            MaterialPropertyType.Vector2 => CreateProperty(definition, null, metadata,
                value => value != null && value.TryGetVector2(out Vector2 vector2) ? vector2 : Vector2.Zero, MaterialValue.FromVector2),
            MaterialPropertyType.Vector3 => CreateProperty(definition,
                string.Equals(descriptor.EditorControlHint, "ColorPicker", StringComparison.Ordinal) ? InspectorEditorRegistry.ColorEditorKey : null,
                metadata,
                value => value != null && value.TryGetVector3(out Vector3 vector3) ? vector3 : Vector3.Zero, MaterialValue.FromVector3),
            MaterialPropertyType.Vector4 => CreateProperty(definition, null, metadata,
                value => value != null && value.TryGetVector4(out Vector4 vector4) ? vector4 : Vector4.Zero, MaterialValue.FromVector4),
            MaterialPropertyType.Texture => CreateProperty(definition, MaterialInspectorEditors.TextureEditorKey, metadata,
                value => value != null && value.TryGetTextureId(out Guid textureId) ? textureId : Guid.Empty, MaterialValue.FromTextureId),
            MaterialPropertyType.Enum => CreateProperty(definition, MaterialInspectorEditors.EnumEditorKey, metadata,
                value => value != null && value.TryGetEnum(out string enumValue) ? enumValue : null, MaterialValue.FromEnum),
            // As the text field did before: an empty text removes the override.
            _ => CreateProperty(definition, null, metadata,
                value => value != null && value.TryGetString(out string text) ? text ?? string.Empty : string.Empty,
                text => string.IsNullOrWhiteSpace(text) ? null : MaterialValue.FromString(text.Trim())),
        };

        category.Property(definition.Key, property, descriptor.DisplayName, BuildPropertyToolTip(definition));
    }

    private MaterialInspectorProperty<T> CreateProperty<T>(
        MaterialPropertyDefinition definition,
        string editorKey,
        InspectorPropertyMetadata metadata,
        Func<MaterialValue, T> read,
        Func<T, MaterialValue> write)
        => new(
            definition,
            editorKey,
            metadata,
            () => read(GetEffectiveValue(definition)),
            value =>
            {
                ApplyPropertyValue(definition, write(value));
                return true;
            },
            () => _materialAsset != null && _materialAsset.HasLocalPropertyValue(definition.Key),
            () => ApplyPropertyValue(definition, null, refreshEditorValue: true));

    private MaterialValue GetEffectiveValue(MaterialPropertyDefinition definition)
        => _materialAsset == null
            ? definition.GetDefaultMaterialValue()
            : _materialAsset.GetPropertyValueOrDefault(definition.Key, _resolveMaterialAsset);

    /// <summary>The description of the property, then what a reset returns to: the value of the parent that sets it, else the
    /// default of the definition.</summary>
    private string BuildPropertyToolTip(MaterialPropertyDefinition definition)
    {
        string resetText = TryGetInheritedPropertySource(definition.Key, out var sourceAsset, out _)
            ? $"Inherited from {sourceAsset.Name} unless overridden."
            : "Definition default unless overridden.";
        return string.IsNullOrWhiteSpace(definition.Description)
            ? resetText
            : $"{definition.Description}\n{resetText}";
    }

    private string BuildSourceText(MaterialDefinition definition)
    {
        string sourceText = $"Definition: {FTTokenizer.EscapeMarkdown(definition.DisplayName)}";
        sourceText += DescribeFixedStates(definition);
        if (_materialAsset == null || _materialAsset.ParentMaterialAssetId == Guid.Empty)
        {
            return sourceText;
        }

        var parentMaterial = ResolveMaterialAsset(_materialAsset.ParentMaterialAssetId);
        if (parentMaterial == null)
        {
            return sourceText + " | Parent: unresolved";
        }

        return sourceText + $" | Parent: {FTTokenizer.EscapeMarkdown(parentMaterial.Name)}";
    }

    // The states the type file fixes for all its materials: shown here, changed in the file.
    private static string DescribeFixedStates(MaterialDefinition definition)
    {
        var project = definition.Project;
        if (project?.Surface == null && project?.TwoSided == null)
        {
            return string.Empty;
        }

        var states = new List<string>(2);
        if (project.Surface != null)
        {
            states.Add($"surface {project.Surface}");
        }

        if (project.TwoSided != null)
        {
            states.Add(project.TwoSided.Value ? "two-sided" : "one-sided");
        }

        return $" | Set by the type: {string.Join(", ", states)}";
    }

    private PropertyDisplayState ResolvePropertyState(MaterialPropertyDefinition propertyDefinition)
    {
        if (_materialAsset == null)
        {
            return PropertyDisplayState.Default(propertyDefinition.GetDefaultMaterialValue());
        }

        bool hasLocalOverride = _materialAsset.HasLocalPropertyValue(propertyDefinition.Key);
        var effectiveValue = _materialAsset.GetPropertyValueOrDefault(propertyDefinition.Key, ResolveMaterialAsset);
        if (hasLocalOverride)
        {
            return PropertyDisplayState.Local(effectiveValue);
        }

        if (TryGetInheritedPropertySource(propertyDefinition.Key, out var sourceAsset, out _))
        {
            return PropertyDisplayState.Inherited(effectiveValue, $"From {sourceAsset.Name}");
        }

        return PropertyDisplayState.Default(effectiveValue);
    }

    private bool TryGetInheritedPropertySource(string propertyKey, out MaterialAsset sourceAsset, out MaterialValue value)
    {
        sourceAsset = null!;
        value = null!;

        if (_materialAsset == null || _materialAsset.ParentMaterialAssetId == Guid.Empty)
        {
            return false;
        }

        var visitedAssetIds = new HashSet<Guid> { _materialAsset.Id };
        Guid currentParentId = _materialAsset.ParentMaterialAssetId;

        while (currentParentId != Guid.Empty && visitedAssetIds.Add(currentParentId))
        {
            var parentMaterial = ResolveMaterialAsset(currentParentId);
            if (parentMaterial == null)
            {
                return false;
            }

            if (parentMaterial.TryGetPropertyValue(propertyKey, out value))
            {
                sourceAsset = parentMaterial;
                return true;
            }

            currentParentId = parentMaterial.ParentMaterialAssetId;
        }

        return false;
    }

    private MaterialAsset ResolveMaterialAsset(Guid assetId)
    {
        if (assetId == Guid.Empty)
        {
            return null;
        }

        if (_resolvedParentMaterials.TryGetValue(assetId, out var cachedMaterial))
        {
            return cachedMaterial;
        }

        var assetInfo = AssetCatalog.Get(assetId);
        if (assetInfo == null || string.IsNullOrWhiteSpace(assetInfo.FileName))
        {
            _resolvedParentMaterials[assetId] = null;
            return null;
        }

        string relativePath = assetInfo.FileName.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, relativePath);
        if (!File.Exists(fullPath))
        {
            _resolvedParentMaterials[assetId] = null;
            return null;
        }

        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            if (document["definition_id"] == null && document["type"] == null)
            {
                _resolvedParentMaterials[assetId] = null;
                return null;
            }

            var materialAsset = new MaterialAsset();
            materialAsset.Load(document);
            materialAsset.Name = assetInfo.Name;
            materialAsset.AssetId = assetInfo.Id;
            materialAsset.FileName = assetInfo.FileName;

            _resolvedParentMaterials[assetId] = materialAsset;
            return materialAsset;
        }
        catch
        {
            _resolvedParentMaterials[assetId] = null;
            return null;
        }
    }

    private void ApplyPropertyValue(MaterialPropertyDefinition propertyDefinition, MaterialValue value, bool refreshEditorValue = false)
    {
        if (_materialAsset == null)
        {
            return;
        }

        bool hadLocalOverride = _materialAsset.TryGetPropertyValue(propertyDefinition.Key, out var previousValue);
        bool hasNextLocalOverride = value != null;
        if (hadLocalOverride == hasNextLocalOverride && Equals(previousValue, value))
        {
            return;
        }

        try
        {
            ExecuteMaterialPropertyCommand(propertyDefinition, hadLocalOverride, previousValue, hasNextLocalOverride, value, refreshEditorValue);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            if (_statusText != null)
            {
                _statusText.Text = $"Failed to update '{FTTokenizer.EscapeMarkdown(propertyDefinition.DisplayName)}': {FTTokenizer.EscapeMarkdown(exception.Message)}";
            }
        }
    }

    private void RefreshEditedProperty(MaterialPropertyDefinition propertyDefinition, bool refreshEditorValue)
    {
        _resolvedParentMaterials.Clear();
        _inspector?.RefreshValues();
        _materialPreview?.RefreshMaterialAsset();
    }

    public bool TrySaveLoadedAsset(out string errorMessage)
        => TrySaveLoadedAsset(out errorMessage, force: false);

    /// <summary>Writes the asset to its file. False, with a message, when it cannot be saved. With <paramref name="force"/>
    /// false, an unmodified panel is left alone and reported saved; with true, the file is always written (the caller
    /// has decided the document is modified by a source other than this panel's own flag).</summary>
    public bool TrySaveLoadedAsset(out string errorMessage, bool force)
    {
        errorMessage = null;

        if (_materialAsset == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No material is loaded.";
            return false;
        }

        if (!force && !IsDirty)
        {
            if (_statusText != null)
            {
                _statusText.Text = $"Already saved {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}";
            }

            return true;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            return false;
        }

        try
        {
            var document = new JObject();
            MaterialAssetJsonWriter.Save(_materialAsset, document);
            EditorAssetWriterService.SaveDocument(_loadedRelativePath, document, EditorAssetSaveSource.MaterialInspectorPanel);
            _savedSnapshot = document.ToString(Formatting.None);
            SetDirty(false);

            if (_statusText != null)
            {
                _statusText.Text = $"Saved {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}";
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            if (_statusText != null)
            {
                _statusText.Text = $"Failed to save {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}: {FTTokenizer.EscapeMarkdown(exception.Message)}";
            }

            return false;
        }
    }

    private void UpdateDirtyStateFromCurrentMaterial()
    {
        if (_materialAsset == null)
        {
            SetDirty(false);
            return;
        }

        SetDirty(!string.Equals(SerializeMaterialAsset(_materialAsset), _savedSnapshot, StringComparison.Ordinal));
    }

    private void ExecuteMaterialPropertyCommand(
        MaterialPropertyDefinition propertyDefinition,
        bool hadPreviousLocalOverride,
        MaterialValue previousValue,
        bool hasNextLocalOverride,
        MaterialValue nextValue,
        bool refreshEditorValue)
    {
        if (TryGetHistoryContext(out var historyContext))
        {
            EditorHistoryService.Current.Execute(
                historyContext,
                new EditorDelegateCommand(
                    BuildMaterialCommandDescription(propertyDefinition, hasNextLocalOverride),
                    () => ApplyLocalPropertyState(propertyDefinition, hasNextLocalOverride, nextValue, refreshEditorValue: true),
                    () => ApplyLocalPropertyState(propertyDefinition, hadPreviousLocalOverride, previousValue, refreshEditorValue: true)));
            return;
        }

        ApplyLocalPropertyState(propertyDefinition, hasNextLocalOverride, nextValue, refreshEditorValue);
    }

    private void ApplyLocalPropertyState(
        MaterialPropertyDefinition propertyDefinition,
        bool hasLocalOverride,
        MaterialValue value,
        bool refreshEditorValue)
    {
        if (_materialAsset == null)
        {
            return;
        }

        if (hasLocalOverride && value != null)
        {
            _materialAsset.SetPropertyValue(propertyDefinition.Key, value);
        }
        else
        {
            _materialAsset.RemovePropertyValue(propertyDefinition.Key);
        }

        UpdateDirtyStateFromCurrentMaterial();
        RefreshEditedProperty(propertyDefinition, refreshEditorValue);
        if (_statusText != null && !string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            _statusText.Text = IsDirty
                ? $"Modified {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}"
                : $"Asset: {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}";
        }
    }

    private bool TryGetHistoryContext(out EditorHistoryContext historyContext)
    {
        if (string.IsNullOrWhiteSpace(_historyContextId))
        {
            historyContext = EditorHistoryContext.Empty;
            return false;
        }

        historyContext = new EditorHistoryContext(EditorHistoryContextKind.Material, _historyContextId);
        return true;
    }

    private static string BuildMaterialCommandDescription(MaterialPropertyDefinition propertyDefinition, bool hasLocalOverride)
        => hasLocalOverride
            ? $"Set {propertyDefinition.DisplayName}"
            : $"Reset {propertyDefinition.DisplayName}";

    private void SetDirty(bool isDirty)
    {
        if (_isDirty == isDirty)
        {
            return;
        }

        _isDirty = isDirty;
        DirtyStateChanged?.Invoke(this);
    }

    private static string SerializeMaterialAsset(MaterialAsset materialAsset)
    {
        var document = new JObject();
        MaterialAssetJsonWriter.Save(materialAsset, document);
        return document.ToString(Formatting.None);
    }

    private bool TryFindPropertyDefinition(string propertyKey, out MaterialPropertyDefinition propertyDefinition)
    {
        propertyDefinition = null!;
        if (_materialAsset == null)
        {
            return false;
        }

        var definition = _materialAsset.GetRequiredDefinition();
        for (int i = 0; i < definition.Properties.Count; i++)
        {
            if (!string.Equals(definition.Properties[i].Key, propertyKey, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            propertyDefinition = definition.Properties[i];
            return true;
        }

        return false;
    }

    private static bool TryCreateAutomationValue(MaterialPropertyDefinition propertyDefinition, string rawValue, out MaterialValue value)
    {
        value = null!;
        string trimmed = rawValue.Trim();

        switch (propertyDefinition.ValueType)
        {
            case MaterialPropertyType.Boolean:
                if (bool.TryParse(trimmed, out bool boolValue))
                {
                    value = MaterialValue.FromBoolean(boolValue);
                    return true;
                }

                break;

            case MaterialPropertyType.Float:
                if (float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out float floatValue))
                {
                    value = MaterialValue.FromFloat(floatValue);
                    return true;
                }

                break;

            case MaterialPropertyType.Integer:
                if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intValue))
                {
                    value = MaterialValue.FromInteger(intValue);
                    return true;
                }

                break;

            case MaterialPropertyType.Color:
                if (TryParseColor(trimmed, out Color colorValue))
                {
                    value = MaterialValue.FromColor(colorValue);
                    return true;
                }

                break;

            case MaterialPropertyType.Texture:
                if (Guid.TryParse(trimmed, out Guid textureAssetId))
                {
                    value = MaterialValue.FromTextureId(textureAssetId);
                    return true;
                }

                break;

            case MaterialPropertyType.Vector3:
                if (TryParseFloatComponents(trimmed, 3, out var vector3Components))
                {
                    value = MaterialValue.FromVector3(new Vector3(vector3Components[0], vector3Components[1], vector3Components[2]));
                    return true;
                }

                break;
        }

        return TryParseTextValue(propertyDefinition, trimmed, out value);
    }

    internal static bool TryLoadMaterialAsset(string fullPath, out MaterialAsset materialAsset)
    {
        materialAsset = new MaterialAsset();

        if (!File.Exists(fullPath))
        {
            return false;
        }

        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            if (document["definition_id"] == null && document["type"] == null)
            {
                return false;
            }

            materialAsset.Load(document);
            materialAsset.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(materialAsset.FileName)
                ?? AssetCatalog.GetByFileName(materialAsset.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                materialAsset.Name = assetInfo.Name;
                materialAsset.AssetId = assetInfo.Id;
                materialAsset.FileName = assetInfo.FileName;
            }
            else
            {
                materialAsset.AssetId = materialAsset.Id;
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteWarning($"Material '{fullPath}' cannot be loaded: {exception.Message}");
            return false;
        }
    }

    private static bool TryParseColor(string value, out Color color)
    {
        color = Color.White;

        string[] tokens = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length is not 3 and not 4)
        {
            return false;
        }

        byte[] channels = new byte[4] { 255, 255, 255, 255 };
        for (int i = 0; i < tokens.Length; i++)
        {
            if (!byte.TryParse(tokens[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out channels[i]))
            {
                return false;
            }
        }

        color = new Color(channels[0], channels[1], channels[2], channels[3]);
        return true;
    }

    /// <summary>
    /// The text of a value as <c>material.get</c> returns it, in the form <see cref="TryApplyPropertyValue"/> parses back:
    /// invariant numbers, <c>true</c>/<c>false</c>, <c>r,g,b,a</c> bytes for a colour, comma-separated components for a
    /// vector, the asset id for a texture. Empty when there is no value.
    /// </summary>
    internal static string FormatSnapshotValue(MaterialPropertyType type, MaterialValue value)
    {
        if (value == null)
        {
            return string.Empty;
        }

        switch (type)
        {
            case MaterialPropertyType.Float when value.TryGetFloat(out float floatValue):
                return floatValue.ToString("R", CultureInfo.InvariantCulture);
            case MaterialPropertyType.Integer when value.TryGetInteger(out int intValue):
                return intValue.ToString(CultureInfo.InvariantCulture);
            case MaterialPropertyType.Boolean when value.TryGetBoolean(out bool boolValue):
                return boolValue ? "true" : "false";
            case MaterialPropertyType.Color when value.TryGetColor(out Color color):
                return string.Create(CultureInfo.InvariantCulture, $"{color.R},{color.G},{color.B},{color.A}");
            case MaterialPropertyType.Vector2 when value.TryGetVector2(out Vector2 vector2):
                return string.Create(CultureInfo.InvariantCulture, $"{vector2.X:R},{vector2.Y:R}");
            case MaterialPropertyType.Vector3 when value.TryGetVector3(out Vector3 vector3):
                return string.Create(CultureInfo.InvariantCulture, $"{vector3.X:R},{vector3.Y:R},{vector3.Z:R}");
            case MaterialPropertyType.Vector4 when value.TryGetVector4(out Vector4 vector4):
                return string.Create(CultureInfo.InvariantCulture, $"{vector4.X:R},{vector4.Y:R},{vector4.Z:R},{vector4.W:R}");
            case MaterialPropertyType.Texture when value.TryGetTextureId(out Guid textureId):
                return textureId == Guid.Empty ? string.Empty : textureId.ToString("D");
            case MaterialPropertyType.Enum when value.TryGetEnum(out string enumValue):
                return enumValue ?? string.Empty;
            case MaterialPropertyType.String when value.TryGetString(out string text):
                return text ?? string.Empty;
            default:
                return string.Empty;
        }
    }

    private static bool TryParseTextValue(MaterialPropertyDefinition propertyDefinition, string rawValue, out MaterialValue value)
    {
        value = null;
        string trimmed = rawValue?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return true;
        }

        switch (propertyDefinition.ValueType)
        {
            case MaterialPropertyType.String:
                value = MaterialValue.FromString(trimmed);
                return true;

            case MaterialPropertyType.Enum:
                value = MaterialValue.FromEnum(trimmed);
                return true;

            case MaterialPropertyType.Vector2:
                if (TryParseFloatComponents(trimmed, 2, out var vector2Components))
                {
                    value = MaterialValue.FromVector2(new Vector2(vector2Components[0], vector2Components[1]));
                    return true;
                }

                return false;

            case MaterialPropertyType.Vector4:
                if (TryParseFloatComponents(trimmed, 4, out var vector4Components))
                {
                    value = MaterialValue.FromVector4(new Vector4(
                        vector4Components[0],
                        vector4Components[1],
                        vector4Components[2],
                        vector4Components[3]));
                    return true;
                }

                return false;

            default:
                return false;
        }
    }

    private static bool TryParseFloatComponents(string value, int expectedCount, out float[] components)
    {
        var tokens = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length != expectedCount)
        {
            components = Array.Empty<float>();
            return false;
        }

        components = new float[expectedCount];
        for (int i = 0; i < tokens.Length; i++)
        {
            if (!float.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out components[i]))
            {
                components = Array.Empty<float>();
                return false;
            }
        }

        return true;
    }

    /// <summary>Where the value of a property comes from, as the automation snapshot reports it.</summary>
    private readonly record struct PropertyDisplayState(
        MaterialValue EffectiveValue,
        bool HasLocalOverride,
        string BadgeText,
        string SourceText)
    {
        public static PropertyDisplayState Local(MaterialValue effectiveValue)
            => new(effectiveValue, true, "Override", null);

        public static PropertyDisplayState Inherited(MaterialValue effectiveValue, string sourceText)
            => new(effectiveValue, false, "Inherited", sourceText);

        public static PropertyDisplayState Default(MaterialValue effectiveValue)
            => new(effectiveValue, false, "Default", null);
    }
}