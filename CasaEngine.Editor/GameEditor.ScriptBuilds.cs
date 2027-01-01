using System;
using System.IO;
using System.Linq;
using System.Threading;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.EditorServices.Plugins;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Framework.Application;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor;

/// <summary>The scripts and the plugins built in the background: Build Scripts, and the Play that waits for them.</summary>
public partial class GameEditor
{
    private ScriptBuildSession _scriptBuilds;

    private ScriptBuildSession ScriptBuilds => _scriptBuilds ??= NewScriptBuilds();

    private ScriptBuildSession NewScriptBuilds()
    {
        var session = new ScriptBuildSession(MayLoadScripts, options => StartPlaySession(options, IsReadyToPlay));
        Exiting += (_, _) => session.Close();
        return session;
    }

    private bool IsPlayPending => _scriptBuilds?.IsPlayPending == true;

    private string? PlayRefusal => _scriptBuilds?.PlayRefusal;

    private bool MustBuildScriptsBeforePlay()
    {
        try
        {
            return AreGameplayBinariesOutOfDate();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The request of the build reads the same files, and reports what cannot be read.
            Logs.WriteWarning($"Could not tell whether the scripts are out of date: {exception.Message}");
            return true;
        }
    }

    private bool AreGameplayBinariesOutOfDate()
    {
        if (HasEnabledPlugin)
        {
            return ScriptBuilds.IsBuilding || _pluginReload.IsOutOfDate(GameSettings.ProjectSettings, GetCurrentProjectDirectory());
        }

        return EditorScriptReloadCoordinator.IsRebuildConfigured
               && (ScriptBuilds.IsBuilding || EditorScriptReloadCoordinator.AreScriptsOutOfDate());
    }

    private bool IsReadyToPlay() => HasEnabledPlugin ? CanPlayWithPlugins() : CanPlayWorld();

    private void RequestScriptBuild(EditorPlayOptions play = null)
    {
        if (ScriptBuilds.IsBuilding && play == null)
        {
            Logs.WriteInfo("The gameplay scripts are already being built.");
            return;
        }

        if (!ScriptBuilds.IsBuilding && play != null)
        {
            Logs.WriteInfo("Gameplay scripts changed: rebuilding before play...");
        }

        ScriptBuilds.Request(PrepareScriptBuild, play);
        SynchronizePlayToolbar();
    }

    private ScriptBuildWork PrepareScriptBuild()
    {
        if (HasEnabledPlugin)
        {
            return PreparePluginReload();
        }

        return EditorScriptReloadCoordinator.PrepareBuild() is { } request ? new EditorScriptWork(this, request) : null;
    }

    private void WithdrawPendingPlay()
    {
        ScriptBuilds.WithdrawPlay();
        Logs.WriteInfo("Play request withdrawn: the scripts are still built and loaded.");
        SynchronizePlayToolbar();
    }

    // A load replaces the world and refreshes the inspectors: it would take away what is being dragged or typed.
    private bool MayLoadScripts()
    {
        var mouse = _windowInputSource.GetMouseState();
        return _playModeService?.IsPlaySessionActive != true
               && mouse.LeftButton != ButtonState.Pressed
               && mouse.RightButton != ButtonState.Pressed
               && !_editorHistory.HasInteractiveEdit
               && !IsTextBeingTyped(_desktop, _worldViewportPanel?.PlayArgumentsBox);
    }

    // The arguments box of Play keeps the keyboard after F5, and a load leaves it alone: Play does not wait for it.
    internal static bool IsTextBeingTyped(MGDesktop desktop, MGElement argumentsBox)
        => desktop?.FocusedKeyboardHandler is MGTextBox { IsReadonly: false } textBox
           && !ReferenceEquals(textBox, argumentsBox);

    private void UpdateScriptBuild()
    {
        if (_scriptBuilds == null)
        {
            return;
        }

        var wasBuilding = _scriptBuilds.IsBuilding;
        _scriptBuilds.Update();
        _worldViewportPanel?.SetScriptBuildStatus(
            !_scriptBuilds.IsBuilding ? null
            : _scriptBuilds.IsWaitingToLoad ? "Scripts built: loaded when the edit ends"
            : "Building scripts...");
        if (wasBuilding && !_scriptBuilds.IsBuilding)
        {
            SynchronizePlayToolbar();
        }
    }

    private void OnProjectClosedAbandonScriptBuild(object sender, EventArgs e)
    {
        if (_scriptBuilds == null)
        {
            return;
        }

        _scriptBuilds.Abandon();
        _worldViewportPanel?.SetScriptBuildStatus(null);
        SynchronizePlayToolbar();
    }

    private sealed class EditorScriptWork(GameEditor editor, ScriptBuildRequest request) : ScriptBuildWork
    {
        private ScriptBuildResult _result;

        public override void Compile(CancellationToken cancellation) => _result = EditorScriptReloadCoordinator.Compile(request, cancellation);

        public override bool HasSourcesChanged() => _result.Success && EditorScriptReloadCoordinator.HaveSourcesChanged(request, _result);

        public override bool Load()
        {
            // The old code stays; its errors are in the log.
            if (!_result.Success)
            {
                return false;
            }

            editor._editorHistory.CancelInteractiveEdit();
            return editor.LoadRebuiltScripts(() =>
            {
                EditorScriptReloadCoordinator.Load(request, _result, editor.PrepareWorldsForScriptReload);
                Logs.WriteInfo("The undo history of the world is cleared by the reload.");
                return true;
            });
        }
    }
}
