using CasaEngine.Framework.Assets;

namespace CasaEngine.Framework.Audio;

/// <summary>
/// <see cref="IAudioClipProvider"/> backed by the engine asset pipeline: clips go through the normal
/// catalogue lookup. Each distinct clip is acquired once and held through a handle (ADR-0037). At a world change the
/// provider gives back the clips nobody asked for since the previous one and no voice plays (ADR-0634), so a sound two
/// worlds share is read once. <see cref="Dispose"/> gives every held clip back.
/// </summary>
public sealed class AssetContentManagerAudioClipProvider : IAudioClipProvider, IDisposable
{
    private readonly AssetContentManager _assetContentManager;
    private readonly AudioLogThrottle _log = new();
    private readonly Dictionary<Guid, HeldClip> _clips = new();

    // The clips that could not be read, with the file and its date then: not read again while the file has not changed.
    private readonly Dictionary<Guid, (string Path, DateTime Written)> _unreadable = new();
    private readonly HashSet<Guid> _busy = new();

    public AssetContentManagerAudioClipProvider(AssetContentManager assetContentManager)
    {
        _assetContentManager = assetContentManager ?? throw new ArgumentNullException(nameof(assetContentManager));
    }

    public IAudioClip GetClip(Guid audioFileAssetId)
    {
        if (audioFileAssetId == Guid.Empty)
        {
            return null;
        }

        if (_clips.TryGetValue(audioFileAssetId, out var held))
        {
            held.IsRequested = true;
            return held.Handle.Asset;
        }

        // Read again once the catalog names another file, or the file itself was written.
        if (_unreadable.TryGetValue(audioFileAssetId, out var failure)
            && failure.Path == ResolveClipPath(audioFileAssetId)
            && (failure.Path == null || File.GetLastWriteTimeUtc(failure.Path) == failure.Written))
        {
            return null;
        }

        try
        {
            var clipHandle = _assetContentManager.Acquire<IAudioClip>(audioFileAssetId);
            _unreadable.Remove(audioFileAssetId);
            _busy.Remove(audioFileAssetId);
            _clips.Add(audioFileAssetId, new HeldClip { Handle = clipHandle, IsRequested = true });
            return clipHandle.Asset;
        }
        catch (Exception exception)
        {
            string path = ResolveClipPath(audioFileAssetId);
            // A file that another process holds, or that cannot be opened for now, says nothing about its content.
            bool busy = exception is UnauthorizedAccessException
                || exception is IOException and not FileNotFoundException and not DirectoryNotFoundException;
            if (!busy || _busy.Add(audioFileAssetId))
            {
                _log.WriteError($"Audio: cannot load audio file asset '{audioFileAssetId}'. {exception.Message}");
            }

            if (!busy)
            {
                _unreadable[audioFileAssetId] = (path, path == null ? default : File.GetLastWriteTimeUtc(path));
            }

            return null;
        }
    }

    /// <summary>
    /// Gives back the clips not asked for since the previous call that no voice of <paramref name="service"/> plays; the
    /// asset manager frees them at its next collection. The others start a new period.
    /// </summary>
    internal void ReleaseUnrequested(AudioService service)
    {
        // Removing an entry does not stop the enumeration of a Dictionary.
        foreach (var pair in _clips)
        {
            var held = pair.Value;
            if (held.IsRequested || service.IsClipInUse(held.Handle.Asset))
            {
                held.IsRequested = false;
                continue;
            }

            service.ForgetClip(held.Handle.Asset);
            held.Handle.Dispose();
            _clips.Remove(pair.Key);
        }
    }

    /// <summary>Gives back every clip handle held by this provider.</summary>
    public void Dispose()
    {
        foreach (var held in _clips.Values)
        {
            held.Handle.Dispose();
        }

        _clips.Clear();
        _unreadable.Clear();
        _busy.Clear();
    }

    private string ResolveClipPath(Guid audioFileAssetId)
    {
        var assetInfo = ResolveAssetInfo(audioFileAssetId);
        return assetInfo == null ? null : _assetContentManager.ResolveAssetFullPath(assetInfo.FileName);
    }

    public Stream OpenStream(Guid audioFileAssetId)
    {
        if (audioFileAssetId == Guid.Empty)
        {
            return null;
        }

        try
        {
            var assetInfo = ResolveAssetInfo(audioFileAssetId);
            if (assetInfo == null)
            {
                _log.WriteError($"Audio: audio file asset '{audioFileAssetId}' is not in the catalogue.");
                return null;
            }

            var fullPath = _assetContentManager.ResolveAssetFullPath(assetInfo.FileName);
            if (!File.Exists(fullPath))
            {
                _log.WriteError($"Audio: audio file '{fullPath}' does not exist.");
                return null;
            }

            return new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception exception)
        {
            _log.WriteError($"Audio: cannot open audio file asset '{audioFileAssetId}'. {exception.Message}");
            return null;
        }
    }

    private sealed class HeldClip
    {
        public AssetHandle<IAudioClip> Handle;

        /// <summary>Asked for since the last <see cref="ReleaseUnrequested"/>.</summary>
        public bool IsRequested;
    }

    private AssetInfo ResolveAssetInfo(Guid audioFileAssetId)
    {
        var runtimeResolver = _assetContentManager.RuntimeContext?.ResolveAssetInfo;
        return runtimeResolver != null
            ? runtimeResolver(audioFileAssetId)
            : AssetCatalog.Get(audioFileAssetId);
    }
}
