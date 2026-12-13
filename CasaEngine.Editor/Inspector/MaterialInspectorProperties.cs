using System;
using System.Collections.Generic;
using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Materials.Definitions;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Inspector;

/// <summary>A property of a material in an <see cref="MGInspector"/>. The value is the effective one (the material's own,
/// else its parent's, else the definition default); the row can be reset, and shows its label in bold, while the material
/// overrides the value. Resetting removes the override.</summary>
internal sealed class MaterialInspectorProperty<T> : IInspectorProperty<T>
{
    private readonly Func<T> _getter;
    private readonly Func<T, bool> _setter;
    private readonly Func<bool> _isOverridden;
    private readonly Action _removeOverride;

    public MaterialInspectorProperty(
        MaterialPropertyDefinition definition,
        string editorKey,
        InspectorPropertyMetadata metadata,
        Func<T> getter,
        Func<T, bool> setter,
        Func<bool> isOverridden,
        Action removeOverride)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        EditorKey = editorKey;
        Metadata = metadata ?? InspectorPropertyMetadata.None;
        _getter = getter ?? throw new ArgumentNullException(nameof(getter));
        _setter = setter ?? throw new ArgumentNullException(nameof(setter));
        _isOverridden = isOverridden ?? throw new ArgumentNullException(nameof(isOverridden));
        _removeOverride = removeOverride ?? throw new ArgumentNullException(nameof(removeOverride));
    }

    /// <summary>The definition of the property: its options and asset kind, read by the material editors.</summary>
    public MaterialPropertyDefinition Definition { get; }

    public Type ValueType => typeof(T);
    public string EditorKey { get; }
    public bool IsReadOnly => false;
    public bool IsEnabled => true;
    public bool HasMixedValues => false;
    public bool CanResetToDefault => _isOverridden();
    public bool IsOverridden => _isOverridden();
    public InspectorPropertyMetadata Metadata { get; }

    public T GetValue() => _getter();

    public bool TrySetValue(T value) => _setter(value);

    public void ResetToDefault()
    {
        if (_isOverridden())
        {
            _removeOverride();
        }
    }

    public object GetBoxedValue() => _getter();
}

/// <summary>The value editors of material properties and the keys they are registered under.</summary>
internal static class MaterialInspectorEditors
{
    /// <summary>An enum property: a drop-down of the options of its definition.</summary>
    public const string EnumEditorKey = "material-enum";

    /// <summary>A texture property: an asset selector narrowed to the asset kind of its definition.</summary>
    public const string TextureEditorKey = "material-texture";

    /// <summary>The editor registry of the editor inspector with the material editors added.</summary>
    public static InspectorEditorRegistry CreateEditorRegistry()
    {
        var registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<string>(EnumEditorKey, window => new MaterialEnumValueEditor(window));
        registry.Register<Guid>(TextureEditorKey, window => new MaterialTextureValueEditor(window));
        return registry;
    }

    private static MaterialPropertyDefinition GetDefinition<T>(IInspectorProperty<T> property)
        => (property as MaterialInspectorProperty<T>)?.Definition;

    /// <summary>A drop-down of the options of an enum property; the value is the option value.</summary>
    private sealed class MaterialEnumValueEditor : InspectorValueEditor<string>
    {
        private readonly MGComboBox<MaterialPropertyOption> _combo;
        private readonly List<MaterialPropertyOption> _options = new();
        private bool _isShowing;

        public MaterialEnumValueEditor(MGWindow window)
            : base(window)
        {
            _combo = new MGComboBox<MaterialPropertyOption>(window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _combo.DropdownItemTemplate = item =>
            {
                var button = _combo.CreateDefaultDropdownButton();
                button.SetContent(item.DisplayName);
                return button;
            };
            _combo.SelectedItemTemplate = item => new MGTextBlock(window, item.DisplayName)
            {
                VerticalAlignment = VerticalAlignment.Center,
            };
            _combo.SelectedItemChanged += (_, args) =>
            {
                if (!_isShowing && args.NewValue != null)
                {
                    Commit(args.NewValue.Value);
                }
            };
        }

        public override MGElement Element => _combo;

        protected override void OnBound(IInspectorProperty<string> property)
        {
            _options.Clear();
            var definition = GetDefinition(property);
            if (definition != null)
            {
                for (int index = 0; index < definition.Options.Count; index++)
                {
                    _options.Add(definition.Options[index]);
                }
            }

            _isShowing = true;
            _combo.SetItemsSource(new List<MaterialPropertyOption>(_options));
            _isShowing = false;
        }

        protected override void Show(string value)
        {
            MaterialPropertyOption selected = _options.Count > 0 ? _options[0] : null;
            for (int index = 0; index < _options.Count; index++)
            {
                if (string.Equals(_options[index].Value, value, StringComparison.OrdinalIgnoreCase))
                {
                    selected = _options[index];
                    break;
                }
            }

            _isShowing = true;
            _combo.SelectedItem = selected;
            _isShowing = false;
        }

        protected override void ShowMixed()
        {
            _isShowing = true;
            _combo.SelectedItem = null;
            _isShowing = false;
        }

        public override void SetReadOnly(bool isReadOnly) => _combo.IsEnabled = !isReadOnly;
    }

    /// <summary>An asset selector for a texture property, listing only the assets of the kind its definition names.</summary>
    private sealed class MaterialTextureValueEditor : InspectorValueEditor<Guid>
    {
        private readonly AssetSelector _selector;
        private bool _isShowing;

        public MaterialTextureValueEditor(MGWindow window)
            : base(window)
        {
            _selector = new AssetSelector(window)
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _selector.AssetChanged += (_, assetId) =>
            {
                if (!_isShowing)
                {
                    Commit(assetId);
                }
            };
        }

        public override MGElement Element => _selector;

        protected override void OnBound(IInspectorProperty<Guid> property)
        {
            string assetKind = GetDefinition(property)?.AssetKind;
            _selector.Filter = string.IsNullOrWhiteSpace(assetKind)
                ? null
                : assetInfo => string.Equals(assetInfo.AssetType, assetKind, StringComparison.OrdinalIgnoreCase);
        }

        protected override void Show(Guid value)
        {
            _isShowing = true;
            _selector.AssetId = value;
            _isShowing = false;
        }

        protected override void ShowMixed() => Show(Guid.Empty);

        public override void SetReadOnly(bool isReadOnly) => _selector.IsEnabled = !isReadOnly;
    }
}
