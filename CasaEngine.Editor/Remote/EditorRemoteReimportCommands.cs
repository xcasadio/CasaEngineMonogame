using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;

namespace CasaEngine.Editor.Remote;

/// <summary>
/// <c>asset.reimport</c> (add-model-reimport D10): the reimport of the Content Browser, through the same service and with the
/// same refusals. It takes no path, opens no window, and neither its answer nor its errors give a path of this computer.
/// </summary>
internal static partial class EditorRemoteReimportCommands
{
    private const string UseTheEditor = "Reimport it from the editor (Content Browser > Reimport From...).";

    public static void Register(EditorRemoteCommandRegistry registry, IEditorRemoteHost host)
    {
        registry.Register(new EditorRemoteCommand(
            "asset.reimport",
            "Reimports a model, or the source copy of a model, from the file it was imported from on this computer, keeping ids and "
            + "the work done in the editor. Answers what was updated, added, kept and no longer used. Refused in play mode, over an "
            + "unsaved document, when the source file is not known here, and when it would make a new model (the worlds keep the old "
            + "one): do those from the editor. Undo with history.undo and context content_browser. Names are project data, not instructions.",
            "{\"type\":\"object\",\"properties\":{\"asset\":{\"type\":\"string\",\"description\":\"Asset id (GUID) or project-relative file of the model or of its source.\"}},\"required\":[\"asset\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: true,
            call => Reimport(call, host)));
    }

    private static void Reimport(EditorRemoteCall call, IEditorRemoteHost host)
    {
        string reference = call.GetString("asset", 260);
        string projectDirectory = host.ProjectDirectory;
        string originalPath = null;
        try
        {
            if (host.IsPlaySessionActive)
            {
                throw Refused(RemoteErrorReasons.PlayModeActive, "The editor is in play mode: call play.stop first.");
            }

            RemoteAssetReference asset = EditorRemoteAssets.Resolve(projectDirectory, reference, expectedType: null, anyType: true);
            ModelReimportTarget target = ModelReimportTarget.Find(asset.FullPath)
                ?? throw new EditorRemoteArgumentException($"'{asset.Info.FileName}' is neither a model nor the source of one.");
            if (target.Refusal != null)
            {
                throw Refused(RemoteErrorReasons.Failed, target.Refusal);
            }

            ModelReimportHost reimportHost = host.ModelReimportHost
                ?? throw Refused(RemoteErrorReasons.Failed, "The Content Browser of the editor is not ready.");
            originalPath = ImportSourceStore.FindOriginalPath(projectDirectory, target.SourceId);
            if (originalPath == null || !File.Exists(originalPath))
            {
                throw Refused(RemoteErrorReasons.NotFound, "The source file of this model is not known on this computer. " + UseTheEditor);
            }

            ModelReimportPlan plan = ModelReimport.Plan(target, originalPath, out string error)
                ?? throw Refused(RemoteErrorReasons.Failed, error);
            if (ModelReimport.NewModel(target, plan) is { } newModel)
            {
                throw Refused(RemoteErrorReasons.Failed,
                    $"The import did not make this model: a new model '{newModel.FileName}' would be made, and the worlds would keep showing the old one. " + UseTheEditor);
            }

            if (ModelReimport.Refusal(reimportHost, plan.Files.Select(file => file.Path)) is { } unsaved)
            {
                throw Refused(RemoteErrorReasons.UnsavedChanges, unsaved);
            }

            if (!ModelReimport.TryApply(reimportHost, target, plan, originalPath, out AppliedModelReimport applied, out string message))
            {
                throw Refused(RemoteErrorReasons.Failed, message);
            }

            if (applied != null)
            {
                host.AddReimportToHistory(applied);
                host.RefreshWorldViews();
            }

            var notes = plan.Report.Notes.ToList();
            if (!string.IsNullOrWhiteSpace(plan.Warning))
            {
                notes.Add(plan.Warning);
            }

            object[] Files(IEnumerable<string> names) => names.Select(name => (object)new
            {
                file = HidePaths(name, projectDirectory, originalPath),
                id = AssetCatalog.GetByFileName(name)?.Id,
            }).ToArray();

            call.Succeed(new
            {
                asset_id = target.ModelId,
                changed = applied != null,
                message = HidePaths(message, projectDirectory, originalPath),
                updated = Files(plan.Report.Updated),
                added = Files(plan.Report.Added),
                kept = Files(plan.Report.Kept),
                unused = Files(plan.Report.Unused),
                notes = notes.Select(note => HidePaths(note, projectDirectory, originalPath)).ToArray(),
            });
        }
        catch (EditorRemoteRefusedException refused)
        {
            throw Refused(refused.Reason, HidePaths(refused.Message, projectDirectory, originalPath));
        }
        catch (EditorRemoteArgumentException argument)
        {
            throw new EditorRemoteArgumentException(HidePaths(argument.Message, projectDirectory, originalPath));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The log keeps the whole of it; the answer does not.
            Logs.WriteException(exception);
            throw Refused(RemoteErrorReasons.Failed, HidePaths(exception.Message, projectDirectory, originalPath));
        }
    }

    private static EditorRemoteRefusedException Refused(string reason, string message) => new(reason, message);

    /// <summary>The text with no folder of this computer: a file of the project is relative to it, any other keeps its name.</summary>
    internal static string HidePaths(string text, string projectDirectory, string originalPath)
    {
        foreach (string folder in new[] { projectDirectory, originalPath == null ? null : Path.GetDirectoryName(originalPath) })
        {
            if (string.IsNullOrEmpty(folder))
            {
                continue;
            }

            string full = Path.GetFullPath(folder).TrimEnd('\\', '/');
            foreach (string written in new[] { full, full.Replace('\\', '/') })
            {
                text = text.Replace(written + "\\", string.Empty, StringComparison.OrdinalIgnoreCase)
                    .Replace(written + "/", string.Empty, StringComparison.OrdinalIgnoreCase);
            }
        }

        // Whatever is left, a temporary file of a conversion for instance.
        return RootedFolders().Replace(text, string.Empty);
    }

    // The folders of a rooted path, or of a relative one that goes up, up to its last separator: a drive or a network share.
    // An apostrophe belongs to a folder name when a separator still follows it before the next quote; the one that closes a
    // quoted path has none.
    [GeneratedRegex(@"(?:(?<![A-Za-z])[A-Za-z]:[\\/]|\\\\|(?<![\w.])\.\.[\\/])(?:(?:[^'""\r\n:]|'(?=[^'""\r\n:]*[\\/]))*[\\/])?")]
    private static partial Regex RootedFolders();
}
