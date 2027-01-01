using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The details of one component, as sections of an <see cref="MGInspector"/> (ADR-0308): the generic sections list the
/// properties the editor edits (<see cref="EditorInspectorOptions"/>), the specialised editors add their own sections. Every
/// change goes through the editor history.
/// </summary>
public abstract class ComponentEditorBase
{
    private static readonly EditorHistoryContext DefaultHistoryContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    private EditorInspectorValueWriter _writer;

    protected MGWindow Window { get; }
    protected EntityComponent Component { get; }
    protected Action RefreshRequested { get; }
    public EditorHistoryContext HistoryContext { get; set; } = DefaultHistoryContext;

    /// <summary>
    /// True when the rows no longer match what they show, for instance after a point was added: the details panel then builds them
    /// again. Read at every update, so it must be cheap.
    /// </summary>
    public virtual bool NeedsRebuild => false;

    protected ComponentEditorBase(MGWindow window, EntityComponent component, Action refreshRequested = null)
    {
        Window = window;
        Component = component;
        RefreshRequested = refreshRequested;
    }

    /// <summary>The sections of the component, one category each, for the inspector of the details panel.</summary>
    public virtual InspectorTree BuildTree()
    {
        var builder = new InspectorBuilder();
        BuildInspector(builder);
        return builder.Build();
    }

    protected abstract void BuildInspector(InspectorBuilder builder);

    /// <summary>The command to record for a property written through delegates.</summary>
    protected virtual IEditorCommand PrepareCommand(IEditorCommand command) => command;

    /// <summary>Called after a property written by a generic section is applied, undone or redone.</summary>
    protected virtual void OnPropertyApplied(string propertyName)
    {
    }

    protected MGTextBlock CreateMessage(string text)
    {
        return new MGTextBlock(Window, FTTokenizer.EscapeMarkdown(text))
        {
            WrapText = true,
        };
    }

    /// <summary>
    /// Adds the category <paramref name="headerText"/> with the properties of <paramref name="target"/> the editor edits, less
    /// <paramref name="excludedPropertyNames"/> and those <paramref name="includeProperty"/> refuses. Returns false, adding
    /// nothing, when no property is left.
    /// </summary>
    protected bool AddGenericSection(
        InspectorBuilder builder,
        object target,
        string headerText,
        ISet<string> excludedPropertyNames = null,
        Func<PropertyInfo, bool> includeProperty = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(target);

        Func<PropertyInfo, bool> include = property =>
            (excludedPropertyNames == null || !excludedPropertyNames.Contains(property.Name))
            && (includeProperty?.Invoke(property) ?? true);
        InspectorReflectionOptions options = EditorInspectorOptions.Create(GetWriter(), include);
        if (!HasShownProperty(target.GetType(), options.Include))
        {
            return false;
        }

        InspectorReflection.AddProperties(builder.Category(headerText), target, options);
        return true;
    }

    /// <summary>A property read and written through delegates; each written value is one history entry (<see cref="ApplyValueChange{T}"/>).</summary>
    /// <param name="accept">Refuses a value before anything is written or recorded; it says why.</param>
    protected InspectorProperty<T> CreateProperty<T>(string subject, Func<T> getter, Action<T> setter, Action afterApply = null,
        Func<T, bool> accept = null)
    {
        ArgumentNullException.ThrowIfNull(getter);
        ArgumentNullException.ThrowIfNull(setter);
        string description = BuildComponentCommandDescription(subject);
        return new InspectorProperty<T>(getter, value =>
        {
            if (EditorHistoryService.Current.RefuseWhileSuspended(description) || accept?.Invoke(value) == false)
            {
                return false;
            }

            ApplyValueChange(description, getter, setter, value, afterApply);
            return true;
        });
    }

    /// <summary>A choice of model that the component can refuse (ADR-0533): recorded only when it was taken.</summary>
    protected InspectorProperty<Guid> CreateAssetChoiceProperty(string subject, Func<Guid> getter, Action<Guid> setter, Action afterApply)
    {
        string description = BuildComponentCommandDescription(subject);
        return new InspectorProperty<Guid>(getter, value =>
        {
            if (EditorHistoryService.Current.RefuseWhileSuspended(description))
            {
                return false;
            }

            Guid previous = getter();
            if (previous == value)
            {
                return true;
            }

            setter(value);
            if (getter() != value)
            {
                return false;
            }

            afterApply?.Invoke();
            EditorHistoryService.Current.Execute(
                EffectiveHistoryContext,
                PrepareCommand(EditorAssetChoice.Applied(
                    description,
                    Component,
                    () =>
                    {
                        setter(value);
                        afterApply?.Invoke();
                    },
                    () =>
                    {
                        setter(previous);
                        afterApply?.Invoke();
                    })));
            return true;
        });
    }

    /// <summary>
    /// The rows of one material slot of a static model: the material chosen for it, which the model component keeps, and what the
    /// slot shows. Shared by the editor of the model and by those of its sub-meshes (ADR-0538).
    /// </summary>
    protected void AddMaterialSlotGroup(
        InspectorNodeBuilder category,
        string name,
        StaticModelComponent model,
        StaticModelMaterialSlot slot,
        Action afterApply)
    {
        string label = string.IsNullOrWhiteSpace(slot.SlotName) ? $"Slot {slot.SlotIndex + 1}" : slot.SlotName;
        var group = category.Group(name, label);

        group.Property(
            "Material",
            CreateMaterialOverrideProperty(label, model, slot, afterApply)
                .WithEditorKey(EntityDetailsPanel.GetAssetEditorKey("material"))
                .WithDefaultValue(Guid.Empty),
            "Override");
        group.Property("Summary", new InspectorProperty<string>(new SlotSummary(model, slot).Get), "Material");
    }

    // Not CreateProperty: writing the previous material back does not give the settings of the override back.
    private InspectorProperty<Guid> CreateMaterialOverrideProperty(
        string subject,
        StaticModelComponent model,
        StaticModelMaterialSlot slot,
        Action afterApply)
    {
        string description = BuildComponentCommandDescription(subject);
        return new InspectorProperty<Guid>(() => model.GetMaterialOverrideAssetId(slot), value =>
        {
            if (EditorHistoryService.Current.RefuseWhileSuspended(description))
            {
                return false;
            }

            if (!EditorMaterialOverrideChange.Changes(model, slot, value))
            {
                return true;
            }

            var (apply, restore) = EditorMaterialOverrideChange.Of(model, slot, value);
            ExecuteHistoryCommand(
                description,
                () =>
                {
                    apply();
                    afterApply?.Invoke();
                },
                () =>
                {
                    restore();
                    afterApply?.Invoke();
                });
            return true;
        });
    }

    /// <summary>What a slot shows: its default material, and the override when there is one. Formatted again only when the override changes (read at each refresh).</summary>
    private sealed class SlotSummary
    {
        private readonly StaticModelComponent _model;
        private readonly StaticModelMaterialSlot _slot;
        private Guid _shownOverride;
        private string _text;

        public SlotSummary(StaticModelComponent model, StaticModelMaterialSlot slot)
        {
            _model = model;
            _slot = slot;
        }

        public string Get()
        {
            Guid overrideAssetId = _model.GetMaterialOverrideAssetId(_slot);
            if (_text == null || overrideAssetId != _shownOverride)
            {
                _shownOverride = overrideAssetId;
                string defaultLabel = GetDefaultMaterialLabel(_slot);
                _text = overrideAssetId == Guid.Empty
                    ? $"Default: {defaultLabel}"
                    : $"Override: {FormatAssetReference(overrideAssetId)} | Default: {defaultLabel}";
            }

            return _text;
        }
    }

    private static string GetDefaultMaterialLabel(StaticModelMaterialSlot slot)
    {
        if (slot.SubMesh != null && slot.SubMesh.MaterialAssetId != Guid.Empty)
        {
            return $"{FormatAssetReference(slot.SubMesh.MaterialAssetId)} (slot default)";
        }

        if (slot.Mesh.MaterialAssetId != Guid.Empty)
        {
            return $"{FormatAssetReference(slot.Mesh.MaterialAssetId)} (mesh default)";
        }

        if (slot.Mesh.TextureAssetId != Guid.Empty)
        {
            return $"{FormatAssetReference(slot.Mesh.TextureAssetId)} (generated LitDiffuseMaterial)";
        }

        return "<missing material>";
    }

    protected MGComboBox<string> CreateStringCombo(IEnumerable<string> items, string selectedItem, Action<string> onChanged)
    {
        var combo = new MGComboBox<string>(Window)
        {
            MinWidth = 140,
        };

        combo.DropdownItemTemplate = item =>
        {
            var button = combo.CreateDefaultDropdownButton();
            button.SetContent(FTTokenizer.EscapeMarkdown(item));
            return button;
        };

        combo.SelectedItemTemplate = item => new MGTextBlock(Window, FTTokenizer.EscapeMarkdown(item))
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var itemList = items.ToList();
        combo.SetItemsSource(itemList);
        combo.SelectedItem = selectedItem ?? itemList.FirstOrDefault();
        combo.SelectedItemChanged += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.NewValue))
            {
                onChanged(e.NewValue);
            }
        };
        return combo;
    }

    protected static string GetDisplayName(EntityComponent component)
    {
        return component.GetType().GetCustomAttributes(typeof(DisplayNameAttribute), true)
            .OfType<DisplayNameAttribute>()
            .FirstOrDefault()?.DisplayName
            ?? component.GetType().Name;
    }

    protected static string FormatAssetReference(Guid assetId)
    {
        if (assetId == Guid.Empty)
        {
            return "<none>";
        }

        var assetInfo = AssetCatalog.Get(assetId);
        return assetInfo == null
            ? assetId.ToString()
            : assetInfo.Name;
    }

    protected string BuildComponentCommandDescription(string subject)
        => $"Edit {GetDisplayName(Component)} {subject}";

    protected void ApplyValueChange<T>(string description, Func<T> getter, Action<T> setter, T newValue, Action afterApply = null)
    {
        ArgumentNullException.ThrowIfNull(getter);
        ArgumentNullException.ThrowIfNull(setter);

        var currentValue = getter();
        if (EqualityComparer<T>.Default.Equals(currentValue, newValue))
        {
            return;
        }

        ExecuteHistoryCommand(
            description,
            () =>
            {
                setter(newValue);
                afterApply?.Invoke();
            },
            () =>
            {
                setter(currentValue);
                afterApply?.Invoke();
            });
    }

    protected EditorHistoryContext EffectiveHistoryContext => HistoryContext.IsEmpty ? DefaultHistoryContext : HistoryContext;

    private EditorInspectorValueWriter GetWriter()
    {
        _writer ??= new EditorInspectorValueWriter(
            EffectiveHistoryContext,
            (target, propertyName) => BuildComponentCommandDescription(GetPropertyDisplayName(target, propertyName)),
            (_, propertyName) => OnPropertyApplied(propertyName));
        _writer.Context = EffectiveHistoryContext;
        return _writer;
    }

    private static string GetPropertyDisplayName(object target, string propertyName)
    {
        PropertyInfo property = target?.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
        string displayName = property?.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName;
        return string.IsNullOrWhiteSpace(displayName) ? propertyName : displayName;
    }

    // Same filter as InspectorReflection: a public getter, no index, not [Browsable(false)], accepted by the options.
    private static bool HasShownProperty(Type type, Func<PropertyInfo, bool> include)
    {
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetIndexParameters().Length == 0
                && property.GetMethod is { IsPublic: true }
                && property.GetCustomAttribute<BrowsableAttribute>()?.Browsable != false
                && include(property))
            {
                return true;
            }
        }

        return false;
    }

    private void ExecuteHistoryCommand(string description, Action execute, Action undo)
    {
        EditorHistoryService.Current.Execute(
            EffectiveHistoryContext,
            PrepareCommand(new EditorDelegateCommand(description, execute, undo)));
    }
}
