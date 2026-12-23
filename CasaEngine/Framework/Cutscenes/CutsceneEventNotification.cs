namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// What a <see cref="CutsceneDirector"/> reports when an Event action runs, or when a FollowPath action reaches a point that
/// has an event: the event and the play clock.
/// </summary>
public readonly struct CutsceneEventNotification
{
    public CutsceneEventNotification(string name, string payload, EventCutsceneActionData action, double elapsedSeconds, long elapsedFrames)
    {
        Name = name;
        Payload = payload;
        Action = action;
        ElapsedSeconds = elapsedSeconds;
        ElapsedFrames = elapsedFrames;
    }

    /// <summary>The name of the event, as the asset gives it.</summary>
    public string Name { get; }

    /// <summary>The payload of the event, or null when the asset gives none.</summary>
    public string Payload { get; }

    /// <summary>
    /// The Event action that raised it, or the event of the point of a FollowPath action that raised it, as it is in the asset
    /// being played.
    /// </summary>
    public EventCutsceneActionData Action { get; }

    /// <summary>The value of <see cref="CutsceneDirector.PlayElapsedSeconds"/> at that moment.</summary>
    public double ElapsedSeconds { get; }

    /// <summary>The value of <see cref="CutsceneDirector.PlayElapsedFrames"/> at that moment.</summary>
    public long ElapsedFrames { get; }
}

/// <summary>Receives an event of a play.</summary>
public delegate void CutsceneEventHandler(in CutsceneEventNotification notification);
