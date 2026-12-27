using CasaEngine.Core.Logging;
using CasaEngine.Framework.Common;

namespace CasaEngine.Framework.Assets.Animations;

/// <summary>
/// The missing or unknown values of one animation asset, gathered while it is read and logged as one warning naming the file.
/// </summary>
internal sealed class AnimationAssetWarnings
{
    private SortedDictionary<string, int> _issues;

    public void Add(string issue)
    {
        _issues ??= new SortedDictionary<string, int>(StringComparer.Ordinal);
        _issues[issue] = _issues.GetValueOrDefault(issue) + 1;
    }

    /// <summary>Returns the token of <paramref name="key"/>, or reports <paramref name="label"/> as missing and returns null.</summary>
    public Newtonsoft.Json.Linq.JToken Read(Newtonsoft.Json.Linq.JObject node, string key, string label)
    {
        var token = node[key];
        if (token == null)
        {
            Add($"missing '{label}' (default used)");
        }

        return token;
    }

    public void Write(string kind, ObjectBase asset)
    {
        if (_issues == null)
        {
            return;
        }

        var text = string.Join(", ", _issues.Select(issue => issue.Value > 1 ? $"{issue.Key} x{issue.Value}" : issue.Key));
        Logs.WriteWarning($"{kind} '{asset.FileName ?? asset.Name}': {text}.");
    }
}
