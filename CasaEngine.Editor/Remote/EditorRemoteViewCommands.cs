using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;

namespace CasaEngine.Editor.Remote;

/// <summary>Result of a capture taken by the editor at the end of a frame.</summary>
internal sealed class RemoteCaptureResult
{
    public bool Succeeded { get; init; }

    public string Error { get; init; }

    public int Width { get; init; }

    public int Height { get; init; }
}

/// <summary>Capture and play mode commands (ADR-0092, plan T3.2).</summary>
internal static class EditorRemoteViewCommands
{
    public const string WindowCapture = "window";
    public const string ViewportCapture = "viewport";
    public const double CaptureTimeoutSeconds = 30;

    public static void Register(EditorRemoteCommandRegistry registry, IEditorRemoteHost host, Func<string> newCapturePath)
    {
        registry.Register(new EditorRemoteCommand(
            "capture.window",
            "Captures the whole editor window to a PNG file after the next frame. Returns its path and size. The image leaves the machine with the model's requests.",
            null,
            readOnly: true,
            destructive: false,
            call => Capture(call, host, WindowCapture, newCapturePath())));

        registry.Register(new EditorRemoteCommand(
            "capture.viewport",
            "Captures the world viewport (the 3D or 2D view, without the panels) to a PNG file after the next frame. Returns its path and size.",
            null,
            readOnly: true,
            destructive: false,
            call => Capture(call, host, ViewportCapture, newCapturePath())));

        registry.Register(new EditorRemoteCommand(
            "play.status",
            "Play mode state: editing, starting, playing, paused or stopping. During a session, also its mode (open_world or full_game) and the name of the world the game shows.",
            null,
            readOnly: true,
            destructive: false,
            call => call.Succeed(DescribePlay(host))));

        registry.Register(new EditorRemoteCommand(
            "play.start",
            "Builds the gameplay scripts if needed and starts play mode: runs the project's code. mode: open_world (default, the edited world) or full_game (from the first world of the game); arguments: the launch arguments of the game. The choice of the author in the toolbar is not used. During a session, changes nothing. Fails, with the reason in logs.read, when it does not start.",
            PlayStartSchema,
            readOnly: false,
            destructive: true,
            call =>
            {
                EditorPlayOptions options = ReadPlayOptions(call);
                if (!host.IsPlaySessionActive)
                {
                    host.StartPlay(options);
                    if (!host.IsPlaySessionActive)
                    {
                        throw new EditorRemoteRefusedException(RemoteErrorReasons.Failed, "Play mode did not start: see logs.read for the reason.");
                    }
                }

                call.Succeed(DescribePlay(host));
            }));

        registry.Register(new EditorRemoteCommand(
            "play.stop",
            "Stops play mode and returns to the edited world.",
            null,
            readOnly: false,
            destructive: false,
            call =>
            {
                if (host.IsPlaySessionActive)
                {
                    host.StopPlay();
                }

                call.Succeed(DescribePlay(host));
            }));
    }

    private const int MaxPlayArguments = 64;

    private const string PlayStartSchema = """
        {"type":"object","properties":{"mode":{"type":"string","enum":["open_world","full_game"]},"arguments":{"type":"array","items":{"type":"string"},"maxItems":64}},"additionalProperties":false}
        """;

    private static object DescribePlay(IEditorRemoteHost host)
        => host.PlayMode is { } mode
            ? new { state = host.PlayState, mode = EditorPlayOptionsStore.GetModeName(mode), world = host.CurrentWorldName }
            : new { state = host.PlayState };

    private static EditorPlayOptions ReadPlayOptions(EditorRemoteCall call)
    {
        GameStartMode mode = GameStartMode.OpenWorld;
        if (call.GetOptionalString("mode", 32) is { } name && !EditorPlayOptionsStore.TryParseMode(name, out mode))
        {
            throw new EditorRemoteArgumentException($"Argument 'mode' must be 'open_world' or 'full_game', not '{name}'.");
        }

        var arguments = new List<string>();
        if (call.HasArgument("arguments"))
        {
            JsonElement values = call.GetArgument("arguments");
            if (values.ValueKind != JsonValueKind.Array || values.GetArrayLength() > MaxPlayArguments)
            {
                throw new EditorRemoteArgumentException($"Argument 'arguments' must be an array of at most {MaxPlayArguments} strings.");
            }

            foreach (JsonElement value in values.EnumerateArray())
            {
                if (value.ValueKind != JsonValueKind.String)
                {
                    throw new EditorRemoteArgumentException("Argument 'arguments' must hold strings only.");
                }

                arguments.Add(value.GetString());
            }
        }

        return new EditorPlayOptions { Mode = mode, LaunchArguments = arguments };
    }

    private static void Capture(EditorRemoteCall call, IEditorRemoteHost host, string kind, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!host.RequestCapture(kind, path, out string error))
        {
            throw new EditorRemoteRefusedException(RemoteErrorReasons.Failed, error ?? "The capture could not be requested.");
        }

        call.Defer(
            c =>
            {
                if (!host.TryTakeCaptureResult(path, out RemoteCaptureResult result))
                {
                    return false;
                }

                if (result.Succeeded)
                {
                    c.Succeed(new { file = path, width = result.Width, height = result.Height, kind });
                }
                else
                {
                    c.Fail(RemoteError.Refused(RemoteErrorReasons.Failed, result.Error ?? "The capture failed."));
                }

                return true;
            },
            CaptureTimeoutSeconds);
    }
}
