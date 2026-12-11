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
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Containers.Grids;
using MGUI.Core.UI.Inspector;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The details of one component, as sections of an <see cref="MGInspector"/> (ADR-0301): the generic sections list the
/// properties the editor edits (<see cref="EditorInspectorOptions"/>), the specialised editors add their own sections. Every
/// change goes through the editor history.
/// </summary>
public abstract class ComponentEditorBase
{
    private static readonly EditorHistoryContext DefaultHistoryContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    private EditorInspectorValueWriter _writer;
    private MGInspector _inspector;

    protected MGWindow Window { get; }
    protected EntityComponent Component { get; }
    protected Action RefreshRequested { get; }
    public EditorHistoryContext HistoryContext { get; set; } = DefaultHistoryContext;

    protected ComponentEditorBase(MGWindow window, EntityComponent component, Action refreshRequested = null)
    {
        Window = window;
        Component = component;
        RefreshRequested = refreshRequested;
    }

    /// <summary>An inspector showing <see cref="BuildTree"/>; <see cref="TryRefreshFromComponent"/> refreshes its values.</summary>
    public MGElement CreateView()
    {
        _inspector = new MGInspector(Window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            EditorRegistry = EditorInspectorOptions.CreateEditorRegistry(),
        };
        _inspector.Tree = BuildTree();
        return _inspector;
    }

    /// <summary>The sections of the component, one category each.</summary>
    public InspectorTree BuildTree()
    {
        var builder = new InspectorBuilder();
        BuildInspector(builder);
        return builder.Build();
    }

    /// <summary>Shows the current values of the component. False when no view was created.</summary>
    public virtual bool TryRefreshFromComponent()
    {
        if (_inspector == null)
        {
            return false;
        }

        _inspector.RefreshValues();
        return true;
    }

    protected abstract void BuildInspector(InspectorBuilder builder);

    /// <summary>Called after a property written by a generic section is applied, undone or redone.</summary>
    protected virtual void OnPropertyApplied(string propertyName)
    {
    }

    protected MGTextBlock CreateMessage(string text)
    {
        return new MGTextBlock(Window, text)
        {
            WrapText = true,
        };
    }

    protected MGTextBlock CreateReadOnlyValue(string text)
    {
        return new MGTextBlock(Window, string.IsNullOrWhiteSpace(text) ? "<none>" : text)
        {
            WrapText = true,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    /// <summary>A section whose content is built by hand; <see cref="AddSection"/> shows it as one row of its category.</summary>
    protected ComponentSection CreateSection(string headerText, bool isExpanded = true) => new(headerText, isExpanded);

    /// <summary>Adds a section built by hand as a category holding one row across both columns.</summary>
    protected static void AddSection(InspectorBuilder builder, ComponentSection section)
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (section?.Content == null)
        {
            return;
        }

        builder.Category(section.HeaderText)
            .ExpandedByDefault(section.IsExpanded)
            .CustomRow("Content", section.Content, spansRow: true);
    }

    protected MGGrid CreatePropertyGrid()
    {
        var grid = new MGGrid(Window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            ColumnSpacing = 8,
            RowSpacing = 6,
        };

        grid.AddColumn(GridLength.CreatePixelLength(160));
        grid.AddColumn(GridLength.CreateWeightedLength(1));
        return grid;
    }

    protected int AddPropertyRow(MGGrid grid, int rowIndex, string label, MGElement editor)
    {
        grid.AddRow(GridLength.Auto);

        grid.TryAddChild(rowIndex, 0, new MGTextBlock(Window, label)
        {
            VerticalAlignment = VerticalAlignment.Center,
        });

        editor.HorizontalAlignment = HorizontalAlignment.Stretch;
        grid.TryAddChild(rowIndex, 1, editor);
        return rowIndex + 1;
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
    protected InspectorProperty<T> CreateProperty<T>(string subject, Func<T> getter, Action<T> setter, Action afterApply = null)
    {
        ArgumentNullException.ThrowIfNull(getter);
        ArgumentNullException.ThrowIfNull(setter);
        string description = BuildComponentCommandDescription(subject);
        return new InspectorProperty<T>(getter, value =>
        {
            if (EditorHistoryService.Current.IsSuspended)
            {
                return false;
            }

            ApplyValueChange(description, getter, setter, value, afterApply);
            return true;
        });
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
            button.SetContent(item);
            return button;
        };

        combo.SelectedItemTemplate = item => new MGTextBlock(Window, item)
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

    private EditorHistoryContext EffectiveHistoryContext => HistoryContext.IsEmpty ? DefaultHistoryContext : HistoryContext;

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
            new EditorDelegateCommand(description, execute, undo));
    }
}

/// <summary>A section of a component editor whose content is built by hand (a grid, a list of fixtures...).</summary>
public sealed class ComponentSection
{
    internal ComponentSection(string headerText, bool isExpanded)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(headerText);
        HeaderText = headerText;
        IsExpanded = isExpanded;
    }

    public string HeaderText { get; }

    public bool IsExpanded { get; }

    public MGElement Content { get; private set; }

    public void SetContent(MGElement content) => Content = content;
}
