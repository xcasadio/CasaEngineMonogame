using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Framework.Application;

namespace CasaEngine.Editor;

public sealed class EditorAutomationOptions
{
    private const double DefaultCaptureDelaySeconds = 6.0;
    private const double DefaultAutomationTimeoutSeconds = 300.0;

    private readonly List<string> _errors = new();

    /// <summary>What <see cref="Parse"/> could not read: unknown options and missing or unreadable values.</summary>
    public IReadOnlyList<string> Errors => _errors;

    public string ProjectPath { get; private set; }
    public string OpenAssetPath { get; private set; }
    public string ActivatePanelId { get; private set; }
    /// <summary>Filter applied to the Logs panel before the capture (<c>All</c> or a <c>LogVerbosity</c> name), so that the
    /// entries of one level are on screen even when later entries would scroll them out of view.</summary>
    public string LogsFilter { get; private set; }
    public string ContentBrowserFolderPath { get; private set; }
    public string ContentBrowserScrollTarget { get; private set; }
    public string DockResizeTarget { get; private set; }
    public string DockInputDragTarget { get; private set; }
    public string CreateParticleAssetFolder { get; private set; }
    public string CreateParticlePresetName { get; private set; }
    public string DropParticleAssetPath { get; private set; }
    public string SetParticlePropertyKey { get; private set; }
    public string SetParticlePropertyValue { get; private set; }
    public bool ParticleUndoRedoSmoke { get; private set; }

    /// <summary>The undo smoke of a document opened by <c>--open-asset</c> (<c>--document-undo-smoke</c>, ADR-0315): a sound, a texture, a
    /// static model or a sprite is edited, undone, redone, reloaded and closed, and each step is reported in the diagnostics.</summary>
    public bool DocumentUndoSmoke { get; private set; }
    public string SetMaterialPropertyKey { get; private set; }
    public string SetMaterialPropertyValue { get; private set; }
    /// <summary>Sampler field of a <c>.texture</c> asset to change (<c>--set-texture-sampler &lt;key&gt;=&lt;value&gt;</c>), by its JSON key.</summary>
    public string SetTextureSamplerKey { get; private set; }
    public string SetTextureSamplerValue { get; private set; }
    /// <summary>Mesh whose material of a <c>.staticModel</c> asset to change (<c>--set-static-model-material &lt;mesh index&gt;=&lt;material id&gt;</c>), as typed; the editor validates both.</summary>
    public string SetStaticModelMaterialMeshIndex { get; private set; }
    public string SetStaticModelMaterialId { get; private set; }
    public string SetScreenPropertyNodeName { get; private set; }
    public string SetScreenPropertyName { get; private set; }
    public string SetScreenPropertyValue { get; private set; }
    public bool SaveProject { get; private set; }

    /// <summary>The folder to publish the opened project into (<c>--publish-game</c>, ADR-0602), or null.</summary>
    public string PublishGameFolder { get; private set; }
    public string EntityName { get; private set; }
    public int EntityIndex { get; private set; }
    public string ComponentName { get; private set; }
    public string DiagnosticsOutputPath { get; private set; }
    public bool PlaySmoke { get; private set; }

    /// <summary>
    /// The mode the play smoke starts (<c>--play-smoke-mode open-world|full-game</c>, which asks for the smoke too): the open world
    /// unless the full game is asked for.
    /// </summary>
    public GameStartMode PlaySmokeMode { get; private set; } = GameStartMode.OpenWorld;

    /// <summary>The text given to <c>--play-smoke-mode</c> when it is not a mode: the smoke fails without playing. Null otherwise.</summary>
    public string UnknownPlaySmokeMode { get; private set; }

    public bool CutscenePreviewPlay { get; private set; }
    public string CutsceneSelectActionPath { get; private set; }
    public string CutsceneAddActionType { get; private set; }
    public bool CutsceneReactivate { get; private set; }

    /// <summary>
    /// Play times, in seconds, the cutscene preview goes to one after the other (<c>--cutscene-preview-seek</c>). Empty when
    /// the option is absent or malformed: a list with an unreadable or negative value is ignored as a whole.
    /// </summary>
    public double[] CutscenePreviewSeekSeconds { get; private set; } = Array.Empty<double>();

    /// <summary>
    /// Frames the cutscene preview moves once its seeks are done (<c>--cutscene-preview-step</c>): forward when positive, back
    /// (one previous-frame move each) when negative; 0 when absent or not an integer, which is ignored.
    /// </summary>
    public int CutscenePreviewStepFrames { get; private set; }

    /// <summary>
    /// True when the cutscene edits (<c>--cutscene-select-action</c>, <c>--cutscene-add-action</c>) are applied after the seeks
    /// and steps of the preview instead of before (<c>--cutscene-edit-after-transport</c>).
    /// </summary>
    public bool CutsceneEditAfterTransport { get; private set; }

    /// <summary>
    /// The structure operations of the cutscene (<c>--cutscene-edit-ops "select:path;up;paste"</c>, ADR-0140 P14), applied one
    /// per frame after the select and add edits. Empty when the option is absent.
    /// </summary>
    public CutsceneEditOperation[] CutsceneEditOperations { get; private set; } = Array.Empty<CutsceneEditOperation>();

    /// <summary>
    /// True when the cutscene preview play is resumed, as the Play button does during a pause, after the seeks, the steps and
    /// the edits (<c>--cutscene-preview-resume</c>). Ignored when <see cref="CutscenePreviewStop"/> is set.
    /// </summary>
    public bool CutscenePreviewResume { get; private set; }

    /// <summary>True when the cutscene preview is stopped after the seeks and steps (<c>--cutscene-preview-stop</c>).</summary>
    public bool CutscenePreviewStop { get; private set; }

    /// <summary>True when the sound of the cutscene preview is turned on before any play or seek (<c>--cutscene-preview-sound</c>).</summary>
    public bool CutscenePreviewSound { get; private set; }

    /// <summary>True when the opened animation clip document switches its preview to the blend mode (<c>--animation-clip-blend</c>).</summary>
    public bool AnimationClipBlend { get; private set; }

    /// <summary>
    /// The armed input the cutscene preview simulates once the other transport steps are done (<c>--cutscene-preview-input</c>),
    /// or null when the option is absent or has no name. Ignored when <see cref="CutscenePreviewStop"/> is set, as the resume is.
    /// </summary>
    public string CutscenePreviewInput { get; private set; }
    public string ScreenshotOutputPath { get; private set; }
    public double CaptureDelaySeconds { get; private set; } = DefaultCaptureDelaySeconds;
    /// <summary>Longest an automation run may take before it writes its diagnostics and stops with exit code 2.</summary>
    public double AutomationTimeoutSeconds { get; private set; } = DefaultAutomationTimeoutSeconds;
    public bool ExitAfterCapture { get; private set; } = true;

    /// <summary><c>--remote</c>: starts the remote control pipe for the CLI and the MCP server (ADR-0092). Not an automation run.</summary>
    public bool StartRemoteControl { get; private set; }

    private bool EntityIndexSpecified { get; set; }
    public bool HasEntityIndex => EntityIndexSpecified;
    private bool CaptureDelaySpecified { get; set; }

    public bool HasProjectPath => !string.IsNullOrWhiteSpace(ProjectPath);
    public bool HasAutomation => !string.IsNullOrWhiteSpace(EntityName)
        || EntityIndexSpecified
        || !string.IsNullOrWhiteSpace(ComponentName)
        || !string.IsNullOrWhiteSpace(ActivatePanelId)
        || !string.IsNullOrWhiteSpace(LogsFilter)
        || !string.IsNullOrWhiteSpace(ContentBrowserFolderPath)
        || !string.IsNullOrWhiteSpace(ContentBrowserScrollTarget)
        || !string.IsNullOrWhiteSpace(DockResizeTarget)
        || !string.IsNullOrWhiteSpace(DockInputDragTarget)
        || !string.IsNullOrWhiteSpace(CreateParticleAssetFolder)
        || !string.IsNullOrWhiteSpace(CreateParticlePresetName)
        || !string.IsNullOrWhiteSpace(DropParticleAssetPath)
        || !string.IsNullOrWhiteSpace(SetParticlePropertyKey)
        || ParticleUndoRedoSmoke
        || DocumentUndoSmoke
        || !string.IsNullOrWhiteSpace(SetMaterialPropertyKey)
        || !string.IsNullOrWhiteSpace(SetTextureSamplerKey)
        || !string.IsNullOrWhiteSpace(SetStaticModelMaterialMeshIndex)
        || !string.IsNullOrWhiteSpace(SetScreenPropertyNodeName)
        || SaveProject
        || PublishGameFolder != null
        || !string.IsNullOrWhiteSpace(DiagnosticsOutputPath)
        || PlaySmoke
        || CutscenePreviewPlay
        || !string.IsNullOrWhiteSpace(CutsceneSelectActionPath)
        || !string.IsNullOrWhiteSpace(CutsceneAddActionType)
        || CutsceneReactivate
        || CutscenePreviewSeekSeconds.Length > 0
        || CutscenePreviewStepFrames != 0
        || CutscenePreviewStop
        || CutsceneEditAfterTransport
        || CutsceneEditOperations.Length > 0
        || CutscenePreviewResume
        || CutscenePreviewSound
        || AnimationClipBlend
        || !string.IsNullOrWhiteSpace(CutscenePreviewInput)
        || !string.IsNullOrWhiteSpace(ScreenshotOutputPath)
        || CaptureDelaySpecified;

    public static EditorAutomationOptions Parse(string[] args)
    {
        var options = new EditorAutomationOptions();

        for (int index = 0; index < args.Length; index++)
        {
            string arg = args[index];

            switch (arg.ToLowerInvariant())
            {
                case "--project":
                    if (TryTakeValue(args, ref index, options._errors, out string projectPath))
                    {
                        options.ProjectPath = projectPath;
                    }

                    break;

                case "--entity":
                    if (TryTakeValue(args, ref index, options._errors, out string entityName))
                    {
                        options.EntityName = entityName;
                    }

                    break;

                case "--open-asset":
                    if (TryTakeValue(args, ref index, options._errors, out string openAssetPath))
                    {
                        options.OpenAssetPath = openAssetPath;
                    }

                    break;

                case "--activate-panel":
                    if (TryTakeValue(args, ref index, options._errors, out string activatePanelId))
                    {
                        options.ActivatePanelId = activatePanelId;
                    }

                    break;

                case "--logs-filter":
                    if (TryTakeValue(args, ref index, options._errors, out string logsFilter))
                    {
                        options.LogsFilter = logsFilter;
                    }

                    break;

                case "--content-folder":
                    if (TryTakeValue(args, ref index, options._errors, out string contentBrowserFolderPath))
                    {
                        options.ContentBrowserFolderPath = contentBrowserFolderPath;
                    }

                    break;

                case "--content-scroll":
                    if (TryTakeValue(args, ref index, options._errors, out string contentBrowserScrollTarget))
                    {
                        options.ContentBrowserScrollTarget = contentBrowserScrollTarget;
                    }

                    break;

                case "--dock-resize":
                    if (TryTakeValue(args, ref index, options._errors, out string dockResizeTarget))
                    {
                        options.DockResizeTarget = dockResizeTarget;
                    }

                    break;

                case "--dock-input-drag":
                    if (TryTakeValue(args, ref index, options._errors, out string dockInputDragTarget))
                    {
                        options.DockInputDragTarget = dockInputDragTarget;
                    }

                    break;

                case "--create-particle-asset":
                    if (TryTakeValue(args, ref index, options._errors, out string createParticleAssetFolder))
                    {
                        options.CreateParticleAssetFolder = createParticleAssetFolder;
                    }

                    break;

                case "--create-particle-preset":
                    if (TryTakeValue(args, ref index, options._errors, out string createParticlePresetName))
                    {
                        options.CreateParticlePresetName = createParticlePresetName;
                    }

                    break;

                case "--drop-particle-asset":
                    if (TryTakeValue(args, ref index, options._errors, out string dropParticleAssetPath))
                    {
                        options.DropParticleAssetPath = dropParticleAssetPath;
                    }

                    break;

                case "--set-particle-property":
                    if (TryTakeValue(args, ref index, options._errors, out string particleSeparatorText))
                    {
                        int particleSeparator = particleSeparatorText.IndexOf('=');
                        if (particleSeparator > 0 && particleSeparator < particleSeparatorText.Length - 1)
                        {
                            options.SetParticlePropertyKey = particleSeparatorText[..particleSeparator];
                            options.SetParticlePropertyValue = particleSeparatorText[(particleSeparator + 1)..];
                        }
                        else
                        {
                            options.ReportUnreadable(arg, particleSeparatorText);
                        }
                    }

                    break;

                case "--set-material-property":
                    if (TryTakeValue(args, ref index, options._errors, out string materialPropertySeparatorText))
                    {
                        int materialPropertySeparator = materialPropertySeparatorText.IndexOf('=');
                        if (materialPropertySeparator > 0 && materialPropertySeparator < materialPropertySeparatorText.Length - 1)
                        {
                            options.SetMaterialPropertyKey = materialPropertySeparatorText[..materialPropertySeparator];
                            options.SetMaterialPropertyValue = materialPropertySeparatorText[(materialPropertySeparator + 1)..];
                        }
                        else
                        {
                            options.ReportUnreadable(arg, materialPropertySeparatorText);
                        }
                    }

                    break;

                case "--set-texture-sampler":
                    if (TryTakeValue(args, ref index, options._errors, out string samplerSeparatorText))
                    {
                        int samplerSeparator = samplerSeparatorText.IndexOf('=');
                        if (samplerSeparator > 0 && samplerSeparator < samplerSeparatorText.Length - 1)
                        {
                            options.SetTextureSamplerKey = samplerSeparatorText[..samplerSeparator];
                            options.SetTextureSamplerValue = samplerSeparatorText[(samplerSeparator + 1)..];
                        }
                        else
                        {
                            options.ReportUnreadable(arg, samplerSeparatorText);
                        }
                    }

                    break;

                case "--set-static-model-material":
                    if (TryTakeValue(args, ref index, options._errors, out string meshSeparatorText))
                    {
                        int meshSeparator = meshSeparatorText.IndexOf('=');
                        if (meshSeparator > 0 && meshSeparator < meshSeparatorText.Length - 1)
                        {
                            options.SetStaticModelMaterialMeshIndex = meshSeparatorText[..meshSeparator];
                            options.SetStaticModelMaterialId = meshSeparatorText[(meshSeparator + 1)..];
                        }
                        else
                        {
                            options.ReportUnreadable(arg, meshSeparatorText);
                        }
                    }

                    break;

                case "--particle-undo-redo-smoke":
                    options.ParticleUndoRedoSmoke = true;
                    break;

                case "--document-undo-smoke":
                    options.DocumentUndoSmoke = true;
                    break;

                case "--set-screen-property":
                    // <NodeName>:<Property>=<Value> -- node name before the first ':', property name
                    // before the first '=' found after it, value after that '='.
                    if (TryTakeValue(args, ref index, options._errors, out string screenText))
                    {
                        int nodeSeparatorIndex = screenText.IndexOf(':');
                        int propertySeparatorIndex = nodeSeparatorIndex > 0 ? screenText.IndexOf('=', nodeSeparatorIndex + 1) : -1;
                        if (propertySeparatorIndex > nodeSeparatorIndex + 1 && propertySeparatorIndex < screenText.Length - 1)
                        {
                            options.SetScreenPropertyNodeName = screenText[..nodeSeparatorIndex];
                            options.SetScreenPropertyName = screenText[(nodeSeparatorIndex + 1)..propertySeparatorIndex];
                            options.SetScreenPropertyValue = screenText[(propertySeparatorIndex + 1)..];
                        }
                        else
                        {
                            options.ReportUnreadable(arg, screenText);
                        }
                    }

                    break;

                case "--save-project":
                    options.SaveProject = true;
                    break;

                case "--entity-index":
                    if (TryTakeValue(args, ref index, options._errors, out string entityIndexText))
                    {
                        if (int.TryParse(entityIndexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int entityIndex))
                        {
                            options.EntityIndex = Math.Max(0, entityIndex);
                            options.EntityIndexSpecified = true;
                        }
                        else
                        {
                            options.ReportUnreadable(arg, entityIndexText);
                        }
                    }

                    break;

                case "--component":
                    if (TryTakeValue(args, ref index, options._errors, out string componentName))
                    {
                        options.ComponentName = componentName;
                    }

                    break;

                case "--diagnostics-out":
                    if (TryTakeValue(args, ref index, options._errors, out string diagnosticsOutputPath))
                    {
                        options.DiagnosticsOutputPath = diagnosticsOutputPath;
                    }

                    break;

                case "--play-smoke":
                    options.PlaySmoke = true;
                    break;

                case "--play-smoke-mode":
                    options.PlaySmoke = true;
                    if (TryTakeValue(args, ref index, options._errors, out string mode))
                    {
                        options.PlaySmokeMode = mode == "full-game" ? GameStartMode.FullGame : GameStartMode.OpenWorld;
                        options.UnknownPlaySmokeMode = mode is "open-world" or "full-game" ? null : mode;
                    }
                    else
                    {
                        options.UnknownPlaySmokeMode = string.Empty;
                    }

                    break;

                case "--cutscene-preview-play":
                    options.CutscenePreviewPlay = true;
                    break;

                case "--cutscene-select-action":
                    if (TryTakeValue(args, ref index, options._errors, out string cutsceneSelectActionPath))
                    {
                        options.CutsceneSelectActionPath = cutsceneSelectActionPath;
                    }

                    break;

                case "--cutscene-add-action":
                    if (TryTakeValue(args, ref index, options._errors, out string cutsceneAddActionType))
                    {
                        options.CutsceneAddActionType = cutsceneAddActionType;
                    }

                    break;

                case "--cutscene-reactivate":
                    options.CutsceneReactivate = true;
                    break;

                case "--cutscene-preview-seek":
                    if (TryTakeValue(args, ref index, options._errors, out string seekText))
                    {
                        options.CutscenePreviewSeekSeconds = ParseSeekSeconds(seekText);
                        if (options.CutscenePreviewSeekSeconds.Length == 0)
                        {
                            options.ReportUnreadable(arg, seekText);
                        }
                    }

                    break;

                case "--cutscene-preview-step":
                    if (TryTakeValue(args, ref index, options._errors, out string stepText))
                    {
                        if (int.TryParse(stepText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int stepFrames))
                        {
                            options.CutscenePreviewStepFrames = stepFrames;
                        }
                        else
                        {
                            options.ReportUnreadable(arg, stepText);
                        }
                    }

                    break;

                case "--cutscene-preview-stop":
                    options.CutscenePreviewStop = true;
                    break;

                case "--cutscene-edit-after-transport":
                    options.CutsceneEditAfterTransport = true;
                    break;

                case "--cutscene-edit-ops":
                    if (TryTakeValue(args, ref index, options._errors, out string editOperations))
                    {
                        options.CutsceneEditOperations = CutsceneEditOperation.ParseList(editOperations);
                    }

                    break;

                case "--cutscene-preview-resume":
                    options.CutscenePreviewResume = true;
                    break;

                case "--cutscene-preview-sound":
                    options.CutscenePreviewSound = true;
                    break;

                case "--animation-clip-blend":
                    options.AnimationClipBlend = true;
                    break;

                case "--cutscene-preview-input":
                    if (TryTakeValue(args, ref index, options._errors, out string previewInput))
                    {
                        options.CutscenePreviewInput = previewInput;
                    }

                    break;

                case "--publish-game":
                    if (TryTakeValue(args, ref index, options._errors, out string publishGameFolder))
                    {
                        options.PublishGameFolder = publishGameFolder;
                    }

                    break;

                case "--screenshot-out":
                    if (TryTakeValue(args, ref index, options._errors, out string screenshotOutputPath))
                    {
                        options.ScreenshotOutputPath = screenshotOutputPath;
                    }

                    break;

                case "--capture-delay":
                    if (TryTakeValue(args, ref index, options._errors, out string captureDelayText))
                    {
                        if (double.TryParse(captureDelayText, NumberStyles.Float, CultureInfo.InvariantCulture, out double captureDelay))
                        {
                            options.CaptureDelaySeconds = Math.Max(0.5, captureDelay);
                            options.CaptureDelaySpecified = true;
                        }
                        else
                        {
                            options.ReportUnreadable(arg, captureDelayText);
                        }
                    }

                    break;

                case "--automation-timeout":
                    if (TryTakeValue(args, ref index, options._errors, out string timeoutText))
                    {
                        if (double.TryParse(timeoutText, NumberStyles.Float, CultureInfo.InvariantCulture, out double timeout))
                        {
                            options.AutomationTimeoutSeconds = Math.Max(1.0, timeout);
                        }
                        else
                        {
                            options.ReportUnreadable(arg, timeoutText);
                        }
                    }

                    break;

                case "--keep-open":
                    options.ExitAfterCapture = false;
                    break;

                case "--remote":
                    options.StartRemoteControl = true;
                    break;

                default:
                    options._errors.Add($"Unknown start option '{arg}'.");
                    break;
            }
        }

        return options;
    }

    // The value of an option is the next argument, unless that one is an option itself.
    private static bool TryTakeValue(string[] args, ref int index, List<string> errors, out string value)
    {
        string option = args[index];
        value = index + 1 < args.Length ? args[index + 1] : null;
        if (value != null && !value.StartsWith("--", StringComparison.Ordinal))
        {
            index++;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return true;
            }
        }

        errors.Add($"The start option '{option}' has no value.");
        return false;
    }

    private void ReportUnreadable(string option, string value)
        => _errors.Add($"The value '{value}' of the start option '{option}' cannot be read.");

    private static double[] ParseSeekSeconds(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Array.Empty<double>();
        }

        string[] parts = value.Split(',');
        var seconds = new double[parts.Length];
        for (int index = 0; index < parts.Length; index++)
        {
            if (!double.TryParse(parts[index], NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed)
                || double.IsNaN(parsed)
                || double.IsInfinity(parsed)
                || parsed < 0d)
            {
                return Array.Empty<double>();
            }

            seconds[index] = parsed;
        }

        return seconds;
    }
}
