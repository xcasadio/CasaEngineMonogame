#nullable enable

using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets.Animations;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Animations;

/// <summary>
/// Saves the events of a <c>.skeletonAnim</c> (ADR-0557): the file is read again and only its <c>events</c> key is
/// replaced, so the motion keys and the keys the editor does not know stay, even when the file changed since it was opened.
/// Nothing is written when the game would refuse to load an event.
/// </summary>
public static class AnimationClipEventsWriter
{
    private const string EventsKey = "events";

    /// <param name="fullPath">The <c>.skeletonAnim</c> file; it must exist.</param>
    /// <param name="events">The events, sorted by time.</param>
    /// <param name="skeleton">The skeleton of the clip, which the bones of the event sounds are checked against.</param>
    /// <param name="errorMessage">Why nothing was written, naming the event and the key.</param>
    public static bool TrySave(
        string fullPath,
        IReadOnlyList<AnimationEventAsset> events,
        SkeletonDefinition skeleton,
        string clipName,
        out string? errorMessage)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(skeleton);

        errorMessage = Validate(events, skeleton, clipName);
        if (errorMessage != null)
        {
            return false;
        }

        if (!File.Exists(fullPath))
        {
            errorMessage = $"Animation clip '{clipName}': the file '{fullPath}' no longer exists.";
            return false;
        }

        try
        {
            JObject document = JsonHelper.ParseObject(File.ReadAllText(fullPath));

            // A clip that never had events keeps its file without the key.
            if (events.Count > 0 || document[EventsKey] != null)
            {
                var node = new JArray();
                for (var index = 0; index < events.Count; index++)
                {
                    node.Add(AnimationEventAssetJsonWriter.Save(events[index]));
                }

                document[EventsKey] = node;
            }

            EditorAssetWriterService.SaveDocument(fullPath, document);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            errorMessage = $"Animation clip '{clipName}' could not be saved: {exception.Message}";
            return false;
        }
    }

    /// <summary>The first reason the game would refuse these events, or null.</summary>
    public static string? Validate(IReadOnlyList<AnimationEventAsset> events, SkeletonDefinition skeleton, string clipName)
    {
        var previousTime = 0f;
        for (var index = 0; index < events.Count; index++)
        {
            AnimationEventAsset animationEvent = events[index];
            var time = animationEvent.TimeSeconds;
            if (string.IsNullOrWhiteSpace(animationEvent.EventName))
            {
                return $"Animation clip '{clipName}', event at {time} s: key 'event_name' is empty.";
            }

            if (!float.IsFinite(time) || time < previousTime)
            {
                return $"Animation clip '{clipName}', event '{animationEvent.EventName}': key 'time_seconds' is {time}, it must be zero or more and in order.";
            }

            previousTime = time;
            try
            {
                AnimationAssetDataConverter.CreateEventKeyframe(animationEvent, skeleton, clipName);
            }
            catch (InvalidOperationException exception)
            {
                return exception.Message;
            }
        }

        return null;
    }
}
