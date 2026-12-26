using System.Globalization;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Cutscenes.Serialization;

/// <summary>
/// Turns the JSON of a version 1 cutscene into version 2 JSON before it is read (ADR-0392). Version 1 counted two actions in
/// frames: <c>WaitFrames</c> N becomes a <c>Wait</c> of N / R seconds, and <c>FadeScreenFrames</c> becomes the explicit
/// <c>FadeScreen</c> with the same keys and <c>duration_seconds</c> = N / R. A key the target action reads but the version 1
/// action ignored (<c>seconds</c> on a <c>WaitFrames</c>; <c>duration_seconds</c>, <c>r</c>, <c>g</c>, <c>b</c>,
/// <c>sort_order</c> or a <c>mask</c> key on a <c>FadeScreenFrames</c>) is dropped, wherever it stands in the action, so it
/// changes nothing it did not change before. R is
/// <see cref="CutsceneAsset.Version1FramesPerSecond"/>, or the root key <c>frames_per_second</c> of the file. An action that
/// the version 1 validator refused is left as it is, and its cause is reported: no error becomes a valid action. The source
/// is not changed.
/// </summary>
public static class CutsceneAssetUpgrader
{
    /// <summary>The root key by which a version 1 file declares the rate its frames were written for.</summary>
    public const string FramesPerSecondKey = "frames_per_second";

    private const string WaitFramesType = "WaitFrames";
    private const string FadeScreenFramesType = "FadeScreenFrames";

    /// <summary>The keys a version 2 <c>Wait</c> reads that a version 1 <c>WaitFrames</c> ignored.</summary>
    private static readonly HashSet<string> IgnoredByWaitFrames = new(StringComparer.Ordinal) { "seconds" };

    /// <summary>The keys a version 2 <c>FadeScreen</c> reads that a version 1 <c>FadeScreenFrames</c> ignored.</summary>
    private static readonly HashSet<string> IgnoredByFadeScreenFrames = new(StringComparer.Ordinal)
    {
        "duration_seconds", "r", "g", "b", "sort_order", "mask", "mask_from", "mask_to", "mask_softness", "mask_invert",
    };

    /// <summary>The largest integer a <c>float</c> holds exactly: below it, N / R is one correctly rounded division.</summary>
    private const int ExactFloatInteger = 1 << 24;

    /// <summary>
    /// The version a cutscene file declares: <c>version</c>, else <c>schema_version</c>, else 1, the version of the files
    /// written before the key existed.
    /// </summary>
    public static int ReadVersion(JObject node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node["version"] is { } version)
        {
            return version.GetInt32();
        }

        return node["schema_version"]?.GetInt32() ?? 1;
    }

    /// <summary>
    /// A deep copy of the version 1 <paramref name="source"/> at version 2, and what was converted. A rate key that is not a
    /// finite number above 0 is kept and reported, and no frame action is converted.
    /// </summary>
    public static JObject Upgrade(JObject source, out CutsceneUpgradeReport report)
    {
        ArgumentNullException.ThrowIfNull(source);

        var target = (JObject)source.DeepClone();
        double rate = CutsceneAsset.Version1FramesPerSecond;
        bool declared = false;
        string rateError = null;
        if (target[FramesPerSecondKey] is { } rateToken)
        {
            if (rateToken.Type is JTokenType.Integer or JTokenType.Float && rateToken.Value<double>() is var declaredRate && double.IsFinite(declaredRate) && declaredRate > 0d)
            {
                rate = declaredRate;
                declared = true;
                target.Remove(FramesPerSecondKey);
            }
            else
            {
                rateError = $"{FramesPerSecondKey} must be a finite number above 0, but is {rateToken.ToString(Newtonsoft.Json.Formatting.None)}.";
            }
        }

        target["version"] = CutsceneAsset.CurrentVersion;
        if (target["schema_version"] != null)
        {
            target["schema_version"] = CutsceneAsset.CurrentVersion;
        }

        var notConverted = new List<CutsceneUpgradeIssue>();
        int converted = 0;
        if (target["root_action"] is JObject root)
        {
            target["root_action"] = UpgradeAction(root, "root_action", rate, rateError, notConverted, ref converted);
        }

        report = new CutsceneUpgradeReport(1, rate, declared, rateError, converted, notConverted);
        return target;
    }

    private static JObject UpgradeAction(JObject node, string path, double rate, string rateError, List<CutsceneUpgradeIssue> notConverted, ref int converted)
    {
        if (node["actions"] is JArray actions)
        {
            for (int index = 0; index < actions.Count; index++)
            {
                if (actions[index] is JObject child)
                {
                    actions[index] = UpgradeAction(child, $"{path}.actions[{index}]", rate, rateError, notConverted, ref converted);
                }
            }
        }

        string type = node["type"] is { Type: JTokenType.String } typeToken ? typeToken.GetString() : null;
        if (type is not (WaitFramesType or FadeScreenFramesType))
        {
            return node;
        }

        string cause = rateError ?? (type == WaitFramesType ? WaitFramesCause(node) : FadeScreenFramesCause(node));
        if (cause != null)
        {
            notConverted.Add(new CutsceneUpgradeIssue(path, type, cause));
            return node;
        }

        converted++;
        float seconds = Seconds(node["frames"].GetInt32(), rate);
        var ignored = type == WaitFramesType ? IgnoredByWaitFrames : IgnoredByFadeScreenFrames;
        var upgraded = new JObject();
        foreach (var property in node.Properties())
        {
            if (ignored.Contains(property.Name))
            {
                continue;
            }

            switch (property.Name)
            {
                case "type":
                    upgraded["type"] = type == WaitFramesType ? CutsceneActionTypes.Wait : CutsceneActionTypes.FadeScreen;
                    break;
                case "frames":
                    upgraded[type == WaitFramesType ? "seconds" : "duration_seconds"] = seconds;
                    break;
                default:
                    upgraded[property.Name] = property.Value.DeepClone();
                    break;
            }
        }

        return upgraded;
    }

    /// <summary>The float the loader reads for N frames at the rate: one correctly rounded division when both are exact.</summary>
    private static float Seconds(int frames, double rate)
        => frames <= ExactFloatInteger && rate == Math.Floor(rate) && rate <= ExactFloatInteger
            ? (float)frames / (float)rate
            : (float)(frames / rate);

    private static string WaitFramesCause(JObject node)
    {
        var errors = new Dictionary<string, string>();
        int? frames = CutsceneAssetJsonSerializer.ReadInteger(node, "frames", errors);
        return FramesCause(WaitFramesType, frames, errors) ?? ConversionHint(errors);
    }

    // The keys the version 1 validator required, and the rules of its wipe: from, to, frames, layer and blend_mode present
    // and well formed; with a wipe_edge, wipe_from and wipe_to from 0 to 1; without one, neither.
    private static string FadeScreenFramesCause(JObject node)
    {
        var errors = new Dictionary<string, string>();
        var from = CutsceneAssetJsonSerializer.ReadColor(node, "from", errors);
        var to = CutsceneAssetJsonSerializer.ReadColor(node, "to", errors);
        int? frames = CutsceneAssetJsonSerializer.ReadInteger(node, "frames", errors);
        var layer = CutsceneAssetJsonSerializer.ReadEnum<ScreenEffectLayer>(node, "layer", errors);
        var blend = CutsceneAssetJsonSerializer.ReadEnum<SpriteBlendMode>(node, "blend_mode", errors);
        var edge = CutsceneAssetJsonSerializer.ReadEnum<ScreenWipeEdge>(node, "wipe_edge", errors);
        var wipeFrom = CutsceneAssetJsonSerializer.ReadNumber(node, "wipe_from", errors);
        var wipeTo = CutsceneAssetJsonSerializer.ReadNumber(node, "wipe_to", errors);
        if (errors.Count > 0)
        {
            return ConversionHint(errors);
        }

        string missing = from == null ? "from" : to == null ? "to" : layer == null ? "layer" : blend == null ? "blend_mode" : null;
        if (missing != null)
        {
            return $"{FadeScreenFramesType}.{missing} is required.";
        }

        if (FramesCause(FadeScreenFramesType, frames, errors) is { } framesCause)
        {
            return framesCause;
        }

        if (edge == null)
        {
            return wipeFrom.HasValue || wipeTo.HasValue ? $"{FadeScreenFramesType}.wipe_edge is required with wipe_from and wipe_to." : null;
        }

        foreach (var (key, value) in new[] { ("wipe_from", wipeFrom), ("wipe_to", wipeTo) })
        {
            if (!value.HasValue)
            {
                return $"{FadeScreenFramesType}.{key} is required with a wipe_edge.";
            }

            if (!ScreenEffectService.IsValidCoverage(value.Value))
            {
                return $"{FadeScreenFramesType}.{key} must be a number from 0 to 1, but is {value.Value.ToString(CultureInfo.InvariantCulture)}.";
            }
        }

        return null;
    }

    private static string FramesCause(string type, int? frames, Dictionary<string, string> errors)
    {
        if (errors.Count > 0)
        {
            return null;
        }

        if (frames == null)
        {
            return $"{type}.frames is required.";
        }

        return frames < 0 ? $"{type}.frames must be greater than or equal to zero." : null;
    }

    private static string ConversionHint(Dictionary<string, string> errors)
    {
        if (errors.Count == 0)
        {
            return null;
        }

        var keys = new List<string>(errors.Keys);
        keys.Sort(StringComparer.Ordinal);
        return errors[keys[0]];
    }
}

/// <summary>What <see cref="CutsceneAssetUpgrader.Upgrade"/> did to a version 1 cutscene.</summary>
public sealed class CutsceneUpgradeReport
{
    public CutsceneUpgradeReport(int fromVersion, double framesPerSecond, bool rateDeclared, string rateError, int convertedActions, IReadOnlyList<CutsceneUpgradeIssue> notConverted)
    {
        FromVersion = fromVersion;
        FramesPerSecond = framesPerSecond;
        RateDeclared = rateDeclared;
        RateError = rateError;
        ConvertedActions = convertedActions;
        NotConverted = notConverted;
    }

    /// <summary>The version of the file, 1.</summary>
    public int FromVersion { get; }

    /// <summary>The rate the frames were converted at.</summary>
    public double FramesPerSecond { get; }

    /// <summary>True when the file declared the rate with <c>frames_per_second</c>; false for the default rate.</summary>
    public bool RateDeclared { get; }

    /// <summary>Why the declared rate could not be used, or null. No frame action is converted then.</summary>
    public string RateError { get; }

    /// <summary>The number of WaitFrames and FadeScreenFrames actions turned into Wait and FadeScreen.</summary>
    public int ConvertedActions { get; }

    /// <summary>The frame actions left as they were, each with the cause the version 1 validator gave.</summary>
    public IReadOnlyList<CutsceneUpgradeIssue> NotConverted { get; }
}

/// <summary>A frame action of a version 1 cutscene that the upgrade did not convert.</summary>
public sealed class CutsceneUpgradeIssue
{
    public CutsceneUpgradeIssue(string path, string type, string cause)
    {
        Path = path;
        Type = type;
        Cause = cause;
    }

    /// <summary>The path of the action in the tree, as the validator writes it (<c>root_action.actions[0]</c>).</summary>
    public string Path { get; }

    /// <summary>WaitFrames or FadeScreenFrames.</summary>
    public string Type { get; }

    /// <summary>The message of the version 1 validator for the action.</summary>
    public string Cause { get; }

    /// <summary>The cause, with the conversion the upgrade would have made.</summary>
    public string Message
        => Type == "WaitFrames"
            ? $"{Cause} It was not upgraded to a Wait of frames / rate seconds."
            : $"{Cause} It was not upgraded to the explicit FadeScreen with duration_seconds = frames / rate.";
}
