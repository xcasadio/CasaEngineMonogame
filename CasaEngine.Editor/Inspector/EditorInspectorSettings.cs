using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Core.Logging;
using MGUI.Core.UI.Inspector;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The editor-side memory of the inspectors (ADR-0308): for each inspector, named by a key ("entity", "material"...), the
/// expanded state of its groups and the width of its label column. Kept per project in
/// <c>.casaeditor/inspector.editor.json</c>; never part of an asset.
/// </summary>
public sealed class EditorInspectorSettings
{
    /// <summary>Name of the settings file inside the project's <c>.casaeditor</c> folder.</summary>
    public const string FileName = "inspector.editor.json";

    private const string InspectorsKey = "inspectors";
    private const string LabelColumnWidthKey = "label_column_width";
    private const string ExpandedKey = "expanded";

    private readonly Dictionary<string, InspectorState> _inspectors = new(StringComparer.Ordinal);

    /// <summary>True when a value changed since the settings were loaded or saved.</summary>
    public bool IsDirty { get; private set; }

    /// <summary>Counts the changes, so a host can wait until the values stop changing (a dragged splitter) before it saves.</summary>
    public long Revision { get; private set; }

    private void MarkChanged()
    {
        IsDirty = true;
        Revision++;
    }

    /// <summary>The expanded states of the inspector <paramref name="inspectorKey"/>, to give to <see cref="MGInspector.ExpansionStore"/>.</summary>
    public IInspectorExpansionStore GetExpansionStore(string inspectorKey) => GetState(inspectorKey);

    /// <summary>The label column width remembered for an inspector; false when none.</summary>
    public bool TryGetLabelColumnWidth(string inspectorKey, out int width)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inspectorKey);
        if (_inspectors.TryGetValue(inspectorKey, out InspectorState state) && state.LabelColumnWidth.HasValue)
        {
            width = state.LabelColumnWidth.Value;
            return true;
        }

        width = 0;
        return false;
    }

    /// <summary>Remembers the label column width of an inspector (a positive number of pixels).</summary>
    public void SetLabelColumnWidth(string inspectorKey, int width)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        InspectorState state = GetState(inspectorKey);
        if (state.LabelColumnWidth != width)
        {
            state.LabelColumnWidth = width;
            MarkChanged();
        }
    }

    /// <summary>The path of the settings file of a project folder.</summary>
    public static string GetPath(string projectDirectory)
        => Path.Combine(projectDirectory, ".casaeditor", FileName);

    /// <summary>
    /// Loads the settings of a project folder. A missing file gives empty settings; an unreadable one gives empty settings and a
    /// warning in the log. Invalid entries are skipped.
    /// </summary>
    public static EditorInspectorSettings Load(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        string path = GetPath(projectDirectory);
        var settings = new EditorInspectorSettings();
        if (!File.Exists(path))
        {
            return settings;
        }

        try
        {
            var root = JsonHelper.ParseObject(File.ReadAllText(path));
            if (root[InspectorsKey] is JObject inspectors)
            {
                foreach (JProperty inspector in inspectors.Properties())
                {
                    if (string.IsNullOrWhiteSpace(inspector.Name) || inspector.Value is not JObject values)
                    {
                        continue;
                    }

                    InspectorState state = settings.GetState(inspector.Name);
                    // A number beyond Int64 is read as a BigInteger: only a long in range is kept.
                    if (values[LabelColumnWidthKey] is JValue { Value: long width } && width > 0 && width <= int.MaxValue)
                    {
                        state.LabelColumnWidth = (int)width;
                    }

                    if (values[ExpandedKey] is JObject expanded)
                    {
                        foreach (JProperty node in expanded.Properties())
                        {
                            if (node.Value.Type == JTokenType.Boolean)
                            {
                                state.Expanded[node.Name] = (bool)node.Value;
                            }
                        }
                    }
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            Logs.WriteWarning($"Inspector: the settings file '{path}' could not be read, empty settings are used: {exception.Message}");
            return new EditorInspectorSettings();
        }

        settings.IsDirty = false;
        return settings;
    }

    /// <summary>Writes the settings in the <c>.casaeditor</c> folder of a project, creating it when needed, in a stable order.</summary>
    public void Save(string projectDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        string path = GetPath(projectDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        var inspectors = new JObject();
        foreach (KeyValuePair<string, InspectorState> pair in _inspectors.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            var values = new JObject();
            if (pair.Value.LabelColumnWidth.HasValue)
            {
                values[LabelColumnWidthKey] = pair.Value.LabelColumnWidth.Value;
            }

            var expanded = new JObject();
            foreach (KeyValuePair<string, bool> node in pair.Value.Expanded.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                expanded[node.Key] = node.Value;
            }

            values[ExpandedKey] = expanded;
            inspectors[pair.Key] = values;
        }

        File.WriteAllText(path, new JObject { [InspectorsKey] = inspectors }.ToString(Formatting.Indented));
        IsDirty = false;
    }

    /// <summary>Saves when <see cref="IsDirty"/> and a project folder is given; logs a warning, without throwing, when the file cannot be written.</summary>
    public void SaveIfDirty(string projectDirectory)
    {
        if (!IsDirty || string.IsNullOrWhiteSpace(projectDirectory))
        {
            return;
        }

        try
        {
            Save(projectDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"Inspector: the settings could not be saved in '{GetPath(projectDirectory)}': {exception.Message}");
        }
    }

    private InspectorState GetState(string inspectorKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inspectorKey);
        if (!_inspectors.TryGetValue(inspectorKey, out InspectorState state))
        {
            state = new InspectorState(this);
            _inspectors.Add(inspectorKey, state);
        }

        return state;
    }

    private sealed class InspectorState : IInspectorExpansionStore
    {
        private readonly EditorInspectorSettings _owner;

        public InspectorState(EditorInspectorSettings owner) => _owner = owner;

        public Dictionary<string, bool> Expanded { get; } = new(StringComparer.Ordinal);

        public int? LabelColumnWidth { get; set; }

        public bool TryGetIsExpanded(string nodeId, out bool isExpanded)
        {
            if (nodeId == null)
            {
                isExpanded = false;
                return false;
            }

            return Expanded.TryGetValue(nodeId, out isExpanded);
        }

        public void SetIsExpanded(string nodeId, bool isExpanded)
        {
            ArgumentNullException.ThrowIfNull(nodeId);
            if (!Expanded.TryGetValue(nodeId, out bool current) || current != isExpanded)
            {
                Expanded[nodeId] = isExpanded;
                _owner.MarkChanged();
            }
        }
    }
}
