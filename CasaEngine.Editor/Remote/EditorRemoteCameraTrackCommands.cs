using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Cameras;
using CasaEngine.Framework.Assets;
using CasaEngine.Remote;

namespace CasaEngine.Editor.Remote;

/// <summary>
/// The rewrite of version 1 camera tracks as version 2 (ADR-0393, D26). Tracks have no document in the editor: the command
/// writes the files through <see cref="CameraTrackAssetJsonWriter"/>, outside any history.
/// </summary>
internal static class EditorRemoteCameraTrackCommands
{
    /// <summary>The asset type of a <c>.cameratrack</c> file, as <see cref="AssetInfo.InferAssetType"/> gives it.</summary>
    public const string CameraTrackType = "cameratrack";

    public static void Register(RemoteCommandRegistry registry, IEditorRemoteHost host)
    {
        registry.Register(new RemoteCommand(
            "camera_track.upgrade",
            "Rewrites version 1 camera tracks (.cameratrack) as version 2, in seconds: the track given by 'asset', or every catalogued track of the project. " +
            "A version 2 track is left as it is. A track the loader refuses is not written: with 'asset' the call fails, otherwise it is listed in 'failed'. " +
            "Returns 'written', 'unchanged' and 'failed' (file and error). Not undoable. Refused in play mode.",
            "{\"type\":\"object\",\"properties\":{\"asset\":{\"type\":\"string\",\"description\":\"Asset id (GUID) or project-relative file of one track; omit it for every track.\"}},\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                if (host.IsPlaySessionActive)
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.PlayModeActive, "The editor is in play mode: call play.stop first.");
                }

                var written = new List<string>();
                var unchanged = new List<string>();
                var failed = new List<object>();
                string reference = call.GetOptionalString("asset", 260);
                if (reference != null)
                {
                    RemoteAssetReference asset = EditorRemoteAssets.Resolve(host.ProjectDirectory, reference, CameraTrackType);
                    if (!TryUpgrade(asset, written, unchanged, out string error))
                    {
                        throw new RemoteRefusedException(RemoteErrorReasons.Failed, error);
                    }
                }
                else
                {
                    foreach (AssetInfo info in CatalogTracks())
                    {
                        try
                        {
                            RemoteAssetReference asset = EditorRemoteAssets.Resolve(host.ProjectDirectory, info.Id.ToString(), CameraTrackType);
                            if (!TryUpgrade(asset, written, unchanged, out string error))
                            {
                                failed.Add(new { file = RemoteWorldModel.Truncate(info.FileName), error = RemoteWorldModel.Truncate(error) });
                            }
                        }
                        catch (Exception exception) when (exception is RemoteRefusedException or RemoteArgumentException)
                        {
                            failed.Add(new { file = RemoteWorldModel.Truncate(info.FileName), error = RemoteWorldModel.Truncate(exception.Message) });
                        }
                    }
                }

                call.Succeed(new { written, unchanged, failed });
            }));
    }

    // The catalogued tracks, sorted by file, so that the answer does not depend on the order of the catalog.
    private static List<AssetInfo> CatalogTracks()
    {
        var tracks = new List<AssetInfo>();
        foreach (AssetInfo info in AssetCatalog.AssetInfos)
        {
            if (string.Equals(AssetInfo.InferAssetType(info.FileName), CameraTrackType, StringComparison.Ordinal))
            {
                tracks.Add(info);
            }
        }

        tracks.Sort((left, right) => string.Compare(left.FileName, right.FileName, StringComparison.OrdinalIgnoreCase));
        return tracks;
    }

    // Writes a version 1 track as version 2; a version 2 track is not touched. False, with the reason, when the file cannot be
    // read, is refused by the loader, or cannot be written.
    private static bool TryUpgrade(RemoteAssetReference asset, List<string> written, List<string> unchanged, out string error)
    {
        string file = RemoteWorldModel.Truncate(asset.Info.FileName);
        try
        {
            string json = File.ReadAllText(asset.FullPath);
            string text = CameraTrackAssetJsonWriter.WriteVersion2(json, asset.Info.FileName, out bool upgraded);
            if (!upgraded)
            {
                unchanged.Add(file);
                error = null;
                return true;
            }

            EditorAssetWriterService.SaveContent(asset.FullPath, new UTF8Encoding(false).GetBytes(text), asset.Info.Id);
            written.Add(file);
            error = null;
            return true;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            error = exception.Message;
            return false;
        }
    }
}
