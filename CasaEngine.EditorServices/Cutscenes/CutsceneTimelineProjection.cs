using System.Globalization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Projects a cutscene action tree onto timeline rows and times (ADR-0137). A pure function: the tree is not modified.
/// </summary>
public static class CutsceneTimelineProjection
{
    /// <summary>
    /// The rate the timeline snaps dragged times and durations to and shows its ruler in; every duration is in seconds
    /// (ADR-0392).
    /// </summary>
    public const double FramesPerSecond = 60.0;

    /// <summary>The duration shown for an action whose duration only a play can measure.</summary>
    public const double UnknownDurationSeconds = 1.0;

    private const double Epsilon = 1e-6;
    private const string NoEntityLabel = "(no entity)";

    /// <summary>
    /// True when the projection shows a measured duration for this action, so that a new measure changes what it draws: the
    /// actions placed by the measured path of the builder. Other actions end without changing the layout.
    /// </summary>
    public static bool UsesMeasuredDuration(CutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return action is MoveToCutsceneActionData
            or NavigateToCutsceneActionData
            or PlayVideoSpriteCutsceneActionData
            or PlayCameraTrackCutsceneActionData
            or PlayVideoCutsceneActionData
            or MoveSpriteCutsceneActionData
            or PlayClipCutsceneActionData
            or WaitSignalCutsceneActionData;
    }

    /// <summary>True when an action of this type gets an item; false for Sequence, Parallel and At, which have none.</summary>
    public static bool HasElement(string type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type is not (CutsceneActionTypes.Sequence or CutsceneActionTypes.Parallel or CutsceneActionTypes.At);
    }

    /// <param name="root">The root action of the cutscene; null gives an empty layout.</param>
    /// <param name="timings">The measured duration of the actions of the last play, if any.</param>
    public static CutsceneTimelineLayout Build(CutsceneActionData? root, IReadOnlyDictionary<CutsceneActionData, double>? timings = null)
        => Build(root, timings, null);

    /// <param name="root">The root action of the cutscene; null gives an empty layout.</param>
    /// <param name="timings">The measured duration of the actions of the last play, if any.</param>
    /// <param name="clipDurations">
    /// The length of a clip in the preview world, if there is one (ADR-0303, P7): a PlayClip whose entity is a plain name that
    /// the lookup resolves is drawn at the length of the clip divided by its speed, otherwise at its measured duration.
    /// </param>
    public static CutsceneTimelineLayout Build(
        CutsceneActionData? root,
        IReadOnlyDictionary<CutsceneActionData, double>? timings,
        CutsceneClipDurationLookup? clipDurations)
        => Build(root, timings, clipDurations, null);

    /// <param name="root">The root action of the cutscene; null gives an empty layout.</param>
    /// <param name="timings">The measured duration of the actions of the last play, if any.</param>
    /// <param name="clipDurations">The length of a clip in the preview world, if there is one (ADR-0303, P7).</param>
    /// <param name="spritePositions">
    /// The position of a sprite in the preview world when a play starts, if there is one (ADR-0311): a MoveSprite of a sprite
    /// that the cutscene has not placed yet starts from it.
    /// </param>
    public static CutsceneTimelineLayout Build(
        CutsceneActionData? root,
        IReadOnlyDictionary<CutsceneActionData, double>? timings,
        CutsceneClipDurationLookup? clipDurations,
        CutsceneSpritePositionLookup? spritePositions)
        => Build(root, timings, clipDurations, spritePositions, null);

    /// <param name="root">The root action of the cutscene; null gives an empty layout.</param>
    /// <param name="timings">The measured duration of the actions of the last play, if any.</param>
    /// <param name="clipDurations">The length of a clip in the preview world, if there is one (ADR-0303, P7).</param>
    /// <param name="spritePositions">The position of a sprite in the preview world when a play starts, if there is one (ADR-0311).</param>
    /// <param name="roles">
    /// The roles the cutscene declares (ADR-0314), or null: each gets a row, in this order, before the named entity rows, even when no
    /// action targets it, and an action on an undeclared role keeps a row of its own marked as undeclared. Null keeps the rows of
    /// before, where a role reference is a row like an entity name.
    /// </param>
    /// <param name="boundEntities">
    /// The entity the preview world binds to each role (ADR-0314, P2), by role name, or null: a bound role row reads
    /// "self → Hero".
    /// </param>
    /// <param name="randomSeed">
    /// The seed whose draws are shown (ADR-0544), the one of the preview: a RandomChoice shows the branch its first run picks, a Wait
    /// or an At with extra seconds lasts what its first run draws.
    /// </param>
    /// <param name="dialogues">
    /// What gives the length of a ShowDialogue that waits for the player (ADR-0569): its line typed, then one second. Null knows the
    /// lines written in the actions only, and shows a line without a speed at once.
    /// </param>
    public static CutsceneTimelineLayout Build(
        CutsceneActionData? root,
        IReadOnlyDictionary<CutsceneActionData, double>? timings,
        CutsceneClipDurationLookup? clipDurations,
        CutsceneSpritePositionLookup? spritePositions,
        IReadOnlyList<string>? roles,
        IReadOnlyDictionary<string, string>? boundEntities = null,
        int randomSeed = 0,
        CutsceneDialogueTiming? dialogues = null)
    {
        if (root == null)
        {
            return CutsceneTimelineLayout.Empty;
        }

        var builder = new Builder(timings, clipDurations, spritePositions, roles, boundEntities, CutsceneRandomDraws.Create(root, randomSeed), dialogues ?? CutsceneDialogueTiming.None);
        double advance = builder.Place(root, 0, true);
        return builder.Finish(advance);
    }

    private sealed class Builder
    {
        private readonly IReadOnlyDictionary<CutsceneActionData, double>? _timings;
        private readonly CutsceneClipDurationLookup? _clipDurations;
        private readonly CutsceneSpritePositionLookup? _spritePositions;
        private readonly CutsceneDialogueTiming _dialogues;
        private readonly IReadOnlyList<string>? _roles;
        private readonly IReadOnlyDictionary<string, string>? _boundEntities;

        // The draws of the shown play (ADR-0544), or null when nothing in the cutscene draws.
        private readonly CutsceneRandomDraws? _draws;
        private readonly List<CutsceneTimelineItem> _items = [];
        private readonly List<RepeatFrame> _repeats = [];
        private readonly Dictionary<CutsceneTimelineItem, RepeatFrame[]> _spriteRepeats = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<CutsceneTimelineItem, int> _spriteOrders = new(ReferenceEqualityComparer.Instance);
        private readonly HashSet<CutsceneTimelineItem> _neverRun = new(ReferenceEqualityComparer.Instance);

        // The order in which the flow reaches Repeats and sprite actions, numbered as they are placed (ADR-0311).
        private int _placeOrder;

        // True while the actions being placed come after an endless Repeat on their path: the game never runs them.
        private bool _afterEndless;

        // True while the actions being placed are in a branch that the draws do not pick: they are shown, and count for nothing.
        private bool _notPicked;
        private readonly List<string> _entities = [];
        private readonly Dictionary<CutsceneActionData, double> _containerStarts = new(ReferenceEqualityComparer.Instance);
        private double? _loopStart;
        private double? _loopEnd;
        private bool _loopVaries;

        public Builder(IReadOnlyDictionary<CutsceneActionData, double>? timings, CutsceneClipDurationLookup? clipDurations, CutsceneSpritePositionLookup? spritePositions, IReadOnlyList<string>? roles, IReadOnlyDictionary<string, string>? boundEntities, CutsceneRandomDraws? draws, CutsceneDialogueTiming dialogues)
        {
            _dialogues = dialogues;
            _draws = draws;
            _roles = roles;
            _boundEntities = boundEntities;
            _timings = timings;
            _clipDurations = clipDurations;
            _spritePositions = spritePositions;
        }

        /// <summary>Places an action and returns how long it holds the sequence.</summary>
        public double Place(CutsceneActionData action, double start, bool topLevel)
        {
            switch (action)
            {
                case SequenceCutsceneActionData sequence:
                    _containerStarts.TryAdd(action, start);
                    return PlaceSequence(sequence.Actions, start, topLevel);

                case ParallelCutsceneActionData parallel:
                {
                    _containerStarts.TryAdd(action, start);
                    double longest = 0;
                    bool before = _afterEndless;
                    bool after = before;
                    for (int index = 0; index < parallel.Actions.Count; index++)
                    {
                        // Each branch starts with the flow of the Parallel; the Parallel ends only when every branch ends.
                        _afterEndless = before;
                        longest = Math.Max(longest, Place(parallel.Actions[index], start, false));
                        after |= _afterEndless;
                    }

                    _afterEndless = after;
                    return longest;
                }

                case RepeatCutsceneActionData repeat:
                    _containerStarts.TryAdd(action, start);
                    return PlaceRepeat(repeat, start, topLevel);

                case RandomChoiceCutsceneActionData choice:
                    _containerStarts.TryAdd(action, start);
                    return PlaceChoice(choice, start, topLevel);

                case AtCutsceneActionData at:
                {
                    _containerStarts.TryAdd(action, start);
                    double delay = FirstSeconds(at, at.Seconds, at.RandomExtraSeconds);
                    return delay + PlaceSequence(at.Actions, start + delay, topLevel);
                }

                case WaitCutsceneActionData wait:
                {
                    double seconds = FirstSeconds(wait, wait.Seconds, wait.RandomExtraSeconds);
                    AddBar(action, CutsceneTimelineRowKind.Flow, null, start, seconds, false, false);
                    return seconds;
                }

                case FadeScreenCutsceneActionData fadeScreen:
                {
                    double seconds = Clamp(fadeScreen.DurationSeconds);
                    AddBar(action, CutsceneTimelineRowKind.Screen, null, start, seconds, false, false);
                    return seconds;
                }

                case FadeMusicCutsceneActionData fadeMusic:
                {
                    double seconds = Clamp(fadeMusic.DurationSeconds);
                    AddBar(action, CutsceneTimelineRowKind.Audio, null, start, seconds, false, false);
                    return seconds;
                }

                case MoveToCutsceneActionData moveTo:
                    return PlaceMeasured(action, CutsceneTimelineRowKind.Entity, moveTo.EntityName, start, true);

                case NavigateToCutsceneActionData navigateTo:
                    return PlaceMeasured(action, CutsceneTimelineRowKind.Entity, navigateTo.EntityName, start, true);

                case PlayVideoSpriteCutsceneActionData playVideoSprite:
                    return PlaceMeasured(action, CutsceneTimelineRowKind.Entity, playVideoSprite.EntityName, start, true);

                case PlayCameraTrackCutsceneActionData playCameraTrack:
                    return PlaceMeasured(action, CutsceneTimelineRowKind.Entity, playCameraTrack.EntityName, start, true);

                case PlayVideoCutsceneActionData:
                    return PlaceMeasured(action, CutsceneTimelineRowKind.Screen, null, start, true);

                case PlayClipCutsceneActionData playClip:
                    return PlacePlayClip(playClip, start);

                // The gestures declare their duration, and a sequence waits for it (ADR-0303).
                case FaceEntityCutsceneActionData faceEntity:
                    return PlaceDeclared(action, faceEntity.EntityName, start, faceEntity.Seconds);

                case MoveRelativeCutsceneActionData moveRelative:
                    return PlaceDeclared(action, moveRelative.EntityName, start, moveRelative.Seconds);

                case MoveByCutsceneActionData moveBy:
                    return PlaceDeclared(action, moveBy.EntityName, start, moveBy.Seconds);

                case AnimateTransformCutsceneActionData animateTransform:
                    // Its duration is the time of its last key: the bar shows it and the keys change it (ADR-0437).
                    return PlaceDeclared(action, animateTransform.EntityName, start, (float)animateTransform.DurationSeconds);

                case CameraShakeCutsceneActionData cameraShake:
                    {
                        double seconds = PlaceDeclared(action, cameraShake.EntityName, start, cameraShake.Seconds);
                        return cameraShake.Wait ? seconds : 0;
                    }

                case RestoreTransformCutsceneActionData restoreTransform:
                    return PlaceDeclared(action, restoreTransform.EntityName, start, restoreTransform.Seconds);

                // Its seconds, or the time of its last point when it gives none (ADR-0401).
                case FollowPathCutsceneActionData followPath:
                    return PlaceDeclared(action, followPath.EntityName, start, followPath.GetDurationSeconds());

                case MoveSpriteCutsceneActionData moveSprite:
                    PlaceMeasured(action, CutsceneTimelineRowKind.Entity, moveSprite.EntityName, start, false);
                    return 0;

                case TintSpriteCutsceneActionData tintSprite:
                    AddBar(action, CutsceneTimelineRowKind.Entity, tintSprite.EntityName, start, Clamp(tintSprite.Duration ?? 0f), false, false);
                    return 0;

                case ScrollLayerCutsceneActionData scrollLayer:
                    AddBar(action, CutsceneTimelineRowKind.Entity, scrollLayer.EntityName, start, Clamp(scrollLayer.Duration), false, false);
                    return 0;

                case PlayMusicCutsceneActionData playMusic:
                    AddBar(action, CutsceneTimelineRowKind.Audio, null, start, Clamp(playMusic.FadeInSeconds), false, false);
                    return 0;

                case StopMusicCutsceneActionData stopMusic:
                    AddBar(action, CutsceneTimelineRowKind.Audio, null, start, Clamp(stopMusic.FadeOutSeconds), false, false);
                    return 0;

                case StopSoundCutsceneActionData stopSound:
                    AddBar(action, CutsceneTimelineRowKind.Audio, null, start, Clamp(stopSound.FadeOutSeconds), false, false);
                    return 0;

                case ShowDialogueCutsceneActionData { AcceptsInput: true } showDialogue:
                {
                    // Without its line the length is not known: estimated, as for an action that only a play measures.
                    double? known = _dialogues.GetBarSeconds(showDialogue);
                    double seconds = Clamp(known ?? UnknownDurationSeconds);
                    AddBar(action, CutsceneTimelineRowKind.Screen, null, start, seconds, known == null, false);
                    return seconds;
                }

                case ShowDialogueCutsceneActionData:
                case CloseDialogueCutsceneActionData:
                    AddMarker(action, CutsceneTimelineRowKind.Screen, null, start);
                    return 0;

                case EventCutsceneActionData:
                    AddMarker(action, CutsceneTimelineRowKind.Flow, null, start);
                    return 0;

                // How long the game holds it is only known once played (ADR-0344): a measured bar, like MoveTo.
                case WaitSignalCutsceneActionData:
                    return PlaceMeasured(action, CutsceneTimelineRowKind.Flow, null, start, true);

                case ExitOnInputCutsceneActionData:
                    Add(action, CutsceneTimelineItemRole.Action, CutsceneTimelineItemShape.OpenBar, CutsceneTimelineRowKind.WorldAndInput, null, start, 0, CutsceneActionSummary.Describe(action), false, false);
                    return 0;

                case ChangeWorldCutsceneActionData:
                    AddMarker(action, CutsceneTimelineRowKind.WorldAndInput, null, start);
                    return 0;

                case OpenScreenCutsceneActionData:
                    AddMarker(action, CutsceneTimelineRowKind.Screen, null, start);
                    return 0;

                case PlaySoundCutsceneActionData:
                    AddMarker(action, CutsceneTimelineRowKind.Audio, null, start);
                    return 0;

                case ShowSpriteCutsceneActionData showSprite:
                    AddMarker(action, CutsceneTimelineRowKind.Entity, showSprite.EntityName, start);
                    return 0;

                case HideSpriteCutsceneActionData hideSprite:
                    AddMarker(action, CutsceneTimelineRowKind.Entity, hideSprite.EntityName, start);
                    return 0;

                case FadeEntityCutsceneActionData fadeEntity:
                    return PlaceDeclared(action, fadeEntity.EntityName, start, fadeEntity.Seconds);

                case SetParticleParameterCutsceneActionData particleParameter:
                    {
                        double seconds = PlaceDeclared(action, particleParameter.EntityName, start, particleParameter.Duration);
                        return particleParameter.Wait ? seconds : 0;
                    }

                case TintGroupCutsceneActionData tintGroup:
                    {
                        double seconds = Clamp(tintGroup.Seconds);
                        AddBar(action, CutsceneTimelineRowKind.RenderGroups, null, start, seconds, false, false);
                        return seconds;
                    }

                case SetTextureFlipbookCutsceneActionData setTextureFlipbook:
                    AddMarker(action, CutsceneTimelineRowKind.Entity, setTextureFlipbook.EntityName, start);
                    return 0;

                case SetVisibleCutsceneActionData setVisible:
                    bool hidesGroup = !string.IsNullOrEmpty(setVisible.Group);
                    AddMarker(action, hidesGroup ? CutsceneTimelineRowKind.RenderGroups : CutsceneTimelineRowKind.Entity, hidesGroup ? null : setVisible.EntityName, start);
                    return 0;

                case StartVideoSpriteCutsceneActionData startVideoSprite:
                    AddMarker(action, CutsceneTimelineRowKind.Entity, startVideoSprite.EntityName, start);
                    return 0;

                case StartCameraTrackCutsceneActionData startCameraTrack:
                    AddMarker(action, CutsceneTimelineRowKind.Entity, startCameraTrack.EntityName, start);
                    return 0;

                default:
                    AddMarker(action, CutsceneTimelineRowKind.Other, null, start);
                    return 0;
            }
        }

        public CutsceneTimelineLayout Finish(double advance)
        {
            ComputeSpriteMoves();
            double total = advance;
            for (int index = 0; index < _items.Count; index++)
            {
                if (!_items[index].IsPicked)
                {
                    continue;
                }

                total = Math.Max(total, _items[index].Shape == CutsceneTimelineItemShape.OpenBar ? _items[index].StartSeconds : _items[index].EndSeconds);
            }

            for (int index = 0; index < _items.Count; index++)
            {
                var item = _items[index];
                if (item.Shape == CutsceneTimelineItemShape.OpenBar)
                {
                    item.DurationSeconds = Math.Max(0, total - item.StartSeconds);
                }
            }

            var rows = BuildRows();
            AssignSubRows(rows);

            var ordered = new List<CutsceneTimelineItem>(_items.Count);
            AddShapes(ordered, CutsceneTimelineItemShape.Range);
            AddShapes(ordered, CutsceneTimelineItemShape.Bar, CutsceneTimelineItemShape.OpenBar);
            AddShapes(ordered, CutsceneTimelineItemShape.Marker);

            return new CutsceneTimelineLayout(rows, ordered, total, _loopStart, _loopEnd, _containerStarts, _loopVaries, BuildKeys(), advance);
        }

        // ADR-0638: the points and keys of the movement actions, from their bars, so a Repeat gives those of its drawn lap only.
        private List<CutsceneTimelineKey> BuildKeys()
        {
            var keys = new List<CutsceneTimelineKey>();
            for (int index = 0; index < _items.Count; index++)
            {
                CutsceneTimelineItem item = _items[index];
                if (item.Action is FollowPathCutsceneActionData path)
                {
                    for (int point = 0; point < path.Points.Count; point++)
                    {
                        if (path.Points[point]?.Time is { } time && float.IsFinite(time))
                        {
                            AddKey(keys, item, CutsceneMovementKeyKind.Point, point, time);
                        }
                    }
                }
                else if (item.Action is AnimateTransformCutsceneActionData animate)
                {
                    AddTrackKeys(keys, item, animate, VisualEffectProperty.Position, CutsceneMovementKeyKind.Position);
                    AddTrackKeys(keys, item, animate, VisualEffectProperty.Rotation, CutsceneMovementKeyKind.Rotation);
                    AddTrackKeys(keys, item, animate, VisualEffectProperty.Scale, CutsceneMovementKeyKind.Scale);
                }
            }

            return keys;
        }

        private static void AddTrackKeys(List<CutsceneTimelineKey> keys, CutsceneTimelineItem item, AnimateTransformCutsceneActionData action, VisualEffectProperty property, CutsceneMovementKeyKind kind)
        {
            if (action.FindTrack(property) is not { } track)
            {
                return;
            }

            for (int index = 0; index < track.Keys.Count; index++)
            {
                AddKey(keys, item, kind, index, track.Keys[index].Time);
            }
        }

        private static void AddKey(List<CutsceneTimelineKey> keys, CutsceneTimelineItem item, CutsceneMovementKeyKind kind, int index, double time)
            => keys.Add(new CutsceneTimelineKey(new CutsceneMovementKey(item.Action, kind, index), item.StartSeconds, item.StartSeconds + time, item.RowIndex, item.IsPicked));

        // ADR-0311: the duration of a MoveSprite that no play measured yet, from the position of its sprite. The sprite actions
        // are read per sprite in the order of their starts: a ShowSprite with x and y sets the position, a MoveSprite goes from
        // it to its target at its speed, and the next ShowSprite, HideSprite or MoveSprite of the same sprite stops it where it
        // is, as StaticSpriteComponent does. Before any of them the sprite is where the preview world puts it, when known.
        // Without a known position the move keeps the estimate.
        private void ComputeSpriteMoves()
        {
            var events = new List<int>();
            for (int index = 0; index < _items.Count; index++)
            {
                var item = _items[index];
                if (item.Role == CutsceneTimelineItemRole.Action && GetSpriteEntity(item.Action) != null && !_neverRun.Contains(item))
                {
                    events.Add(index);
                }
            }

            if (events.Count == 0)
            {
                return;
            }

            events.Sort((left, right) =>
            {
                int byEntity = string.CompareOrdinal(GetSpriteEntity(_items[left].Action), GetSpriteEntity(_items[right].Action));
                return byEntity != 0 ? byEntity : left.CompareTo(right);
            });

            var sprite = new List<int>();
            var occurrences = new List<SpriteEvent>();
            var durations = new Dictionary<CutsceneTimelineItem, double>(ReferenceEqualityComparer.Instance);
            int first = 0;
            while (first < events.Count)
            {
                string entity = GetSpriteEntity(_items[events[first]].Action)!;
                int end = first + 1;
                while (end < events.Count && string.Equals(GetSpriteEntity(_items[events[end]].Action), entity, StringComparison.Ordinal))
                {
                    end++;
                }

                sprite.Clear();
                for (int index = first; index < end; index++)
                {
                    sprite.Add(events[index]);
                }

                ComputeSpriteMoves(entity, sprite, occurrences, durations);
                first = end;
            }
        }

        // The most occurrences followed for one sprite; past it, the moves of the sprite keep the estimate.
        private const int MaxSpriteOccurrences = 100_000;

        // The actions of one sprite. A Repeat plays them again on every lap, so each action occurs at its start shifted by
        // every combination of laps of the Repeats around it (a Repeat inside another one restarts on every lap of the outer
        // one). The occurrences are followed in time up to a horizon; only those of the first laps are drawn and measured,
        // the others stop them and move the sprite. The horizon doubles while a drawn move is neither arrived nor stopped
        // before it and occurrences are left beyond it.
        private void ComputeSpriteMoves(string entity, List<int> sprite, List<SpriteEvent> occurrences, Dictionary<CutsceneTimelineItem, double> durations)
        {
            double horizon = 0;
            bool repeats = false;
            for (int index = 0; index < sprite.Count; index++)
            {
                var item = _items[sprite[index]];
                double reach = item.StartSeconds;
                if (_spriteRepeats.TryGetValue(item, out var chain))
                {
                    repeats = true;
                    for (int level = 0; level < chain.Length; level++)
                    {
                        if (!(chain[level].LapSeconds > 0))
                        {
                            // Every lap at the same instant: no order in time to follow.
                            return;
                        }

                        reach += chain[level].LapSeconds;
                    }
                }

                horizon = Math.Max(horizon, reach);
            }

            (double X, double Y)? start = null;
            if (_spritePositions != null && !CutsceneRoles.IsRoleReference(entity) && entity.Length > 0)
            {
                start = _spritePositions(entity);
            }

            for (int attempt = 0; attempt < 16; attempt++)
            {
                occurrences.Clear();
                bool truncated = false;
                for (int index = 0; index < sprite.Count; index++)
                {
                    var item = _items[sprite[index]];
                    int order = _spriteOrders[item];
                    if (!_spriteRepeats.TryGetValue(item, out var chain))
                    {
                        occurrences.Add(new SpriteEvent(item, item.StartSeconds, null, null, order));
                    }
                    else if (!AddOccurrences(item, order, chain, new int[chain.Length], 0, item.StartSeconds, horizon, occurrences, ref truncated))
                    {
                        return;
                    }
                }

                occurrences.Sort(CompareOccurrences);

                durations.Clear();
                bool open = Simulate(occurrences, start, horizon, durations);
                if (!open || !truncated || !repeats)
                {
                    break;
                }

                // After the last doubling, a move still running keeps the duration of its whole distance.
                horizon *= 2;
            }

            foreach (var pair in durations)
            {
                SetComputedDuration(pair.Key, pair.Value);
            }
        }

        // Adds the occurrences of an action for the laps of chain[level] and of the Repeats inside it. False past the limit.
        private static bool AddOccurrences(
            CutsceneTimelineItem item,
            int order,
            RepeatFrame[] chain,
            int[] laps,
            int level,
            double start,
            double horizon,
            List<SpriteEvent> occurrences,
            ref bool truncated)
        {
            if (level == chain.Length)
            {
                if (occurrences.Count >= MaxSpriteOccurrences)
                {
                    return false;
                }

                occurrences.Add(new SpriteEvent(item, start, (int[])laps.Clone(), chain, order));
                return true;
            }

            var frame = chain[level];
            for (int lap = 0; lap < frame.Count; lap++)
            {
                double lapStart = start + (lap * frame.LapSeconds);
                if (lapStart > horizon)
                {
                    truncated = true;
                    break;
                }

                laps[level] = lap;
                if (!AddOccurrences(item, order, chain, laps, level + 1, lapStart, horizon, occurrences, ref truncated))
                {
                    return false;
                }
            }

            laps[level] = 0;
            return true;
        }

        // In time, then in the order the flow reaches them at the same instant: the path of an occurrence is the place of each
        // Repeat around it and its lap, outermost first, then the place of the action. All the laps of a Repeat come before
        // what follows it, and lap k before lap k + 1.
        private static int CompareOccurrences(SpriteEvent left, SpriteEvent right)
        {
            int byStart = left.Start.CompareTo(right.Start);
            if (byStart != 0)
            {
                return byStart;
            }

            int leftLength = (left.Chain?.Length ?? 0) * 2 + 1;
            int rightLength = (right.Chain?.Length ?? 0) * 2 + 1;
            int length = Math.Min(leftLength, rightLength);
            for (int index = 0; index < length; index++)
            {
                int byPath = PathAt(left, index, leftLength).CompareTo(PathAt(right, index, rightLength));
                if (byPath != 0)
                {
                    return byPath;
                }
            }

            return leftLength.CompareTo(rightLength);
        }

        private static int PathAt(SpriteEvent occurrence, int index, int length)
        {
            if (index == length - 1)
            {
                return occurrence.Order;
            }

            return index % 2 == 0 ? occurrence.Chain![index / 2].Order : occurrence.Laps![index / 2];
        }

        // Follows the sprite through its occurrences and writes the duration of each drawn move (Laps 0) whose start position
        // is known. True when a drawn move is still running at the horizon: a later occurrence could stop it.
        private static bool Simulate(List<SpriteEvent> occurrences, (double X, double Y)? start, double horizon, Dictionary<CutsceneTimelineItem, double> durations)
        {
            bool hasPosition = start.HasValue;
            double x = start?.X ?? 0, y = start?.Y ?? 0;
            CutsceneTimelineItem? move = null;
            bool moveShown = false;
            double moveStart = 0, moveTargetX = 0, moveTargetY = 0, moveSpeed = 0, moveDistance = 0;
            for (int position = 0; position < occurrences.Count; position++)
            {
                var current = occurrences[position];

                // The motion in progress ends here: at its target when it arrived, else where it is.
                if (move != null)
                {
                    double travelled = (current.Start - moveStart) * moveSpeed;
                    if (travelled >= moveDistance)
                    {
                        x = moveTargetX;
                        y = moveTargetY;
                    }
                    else
                    {
                        double ratio = travelled / moveDistance;
                        x += (moveTargetX - x) * ratio;
                        y += (moveTargetY - y) * ratio;
                        if (moveShown)
                        {
                            durations[move] = current.Start - moveStart;
                        }
                    }

                    move = null;
                }

                switch (current.Item.Action)
                {
                    case ShowSpriteCutsceneActionData show when show.X is { } showX && show.Y is { } showY:
                        x = showX;
                        y = showY;
                        hasPosition = true;
                        break;

                    case MoveSpriteCutsceneActionData moveSprite:
                        if (moveSprite.X is not { } targetX || moveSprite.Y is not { } targetY)
                        {
                            break;
                        }

                        if (!hasPosition || moveSprite.Speed is not { } speed || !(speed > 0f) || float.IsInfinity(speed))
                        {
                            // From an unknown place, the place of arrival is known but not its time.
                            hasPosition = false;
                            break;
                        }

                        double dx = targetX - x;
                        double dy = targetY - y;
                        double distance = Math.Sqrt((dx * dx) + (dy * dy));
                        bool shown = current.IsFirstLap;
                        if (shown)
                        {
                            durations[current.Item] = distance / speed;
                        }

                        if (distance > 0)
                        {
                            // The move runs now; the next occurrence of the sprite may still stop it.
                            move = current.Item;
                            moveShown = shown;
                            moveStart = current.Start;
                            moveTargetX = targetX;
                            moveTargetY = targetY;
                            moveSpeed = speed;
                            moveDistance = distance;
                        }
                        else
                        {
                            x = targetX;
                            y = targetY;
                        }

                        break;
                }
            }

            return move != null && moveShown && moveStart + (moveDistance / moveSpeed) > horizon;
        }

        private static string? GetSpriteEntity(CutsceneActionData action)
        {
            return action switch
            {
                ShowSpriteCutsceneActionData show => show.EntityName ?? string.Empty,
                HideSpriteCutsceneActionData hide => hide.EntityName ?? string.Empty,
                MoveSpriteCutsceneActionData moveSprite => moveSprite.EntityName ?? string.Empty,
                _ => null,
            };
        }

        // A measured duration stays: the computed one only replaces the estimate.
        private static void SetComputedDuration(CutsceneTimelineItem item, double seconds)
        {
            if (item.IsMeasured)
            {
                return;
            }

            seconds = Math.Max(0, seconds);
            item.DurationSeconds = seconds;
            item.IsEstimated = false;
            item.Shape = seconds > 0 ? CutsceneTimelineItemShape.Bar : CutsceneTimelineItemShape.Marker;
        }

        // An occurrence of a sprite action: its item, its instant, its lap in each Repeat of Chain (null outside any), and the
        // place of its action in the flow.
        private readonly record struct SpriteEvent(CutsceneTimelineItem Item, double Start, int[]? Laps, RepeatFrame[]? Chain, int Order)
        {
            // The occurrence drawn on the timeline and measured by a play.
            public bool IsFirstLap
            {
                get
                {
                    if (Laps == null)
                    {
                        return true;
                    }

                    for (int index = 0; index < Laps.Length; index++)
                    {
                        if (Laps[index] != 0)
                        {
                            return false;
                        }
                    }

                    return true;
                }
            }
        }

        // A Repeat being placed: its number of laps (int.MaxValue for an endless one), its place in the flow, and its lap once
        // placed.
        private sealed class RepeatFrame(int count, int order)
        {
            public int Count { get; set; } = count;

            public int Order { get; } = order;

            public bool Loops => Count > 1;

            public double LapSeconds { get; set; }
        }

        private double PlaceSequence(List<CutsceneActionData> actions, double start, bool topLevel)
        {
            double cursor = start;
            for (int index = 0; index < actions.Count; index++)
            {
                cursor += Place(actions[index], cursor, topLevel);
            }

            return cursor - start;
        }

        private double PlaceRepeat(RepeatCutsceneActionData repeat, double start, bool topLevel)
        {
            bool endless = repeat.Count is 0;
            int count = repeat.Count is { } value && value > 1 ? value : 1;

                int rangeIndex = _items.Count;
            var frame = new RepeatFrame(endless ? int.MaxValue : count, _placeOrder++);
            bool before = _afterEndless;
            _repeats.Add(frame);
            double lap = PlaceSequence(repeat.Actions, start, false);
            _repeats.RemoveAt(_repeats.Count - 1);
            frame.LapSeconds = lap;
            if (_afterEndless && !before)
            {
                // A lap that never ends plays once.
                frame.Count = 1;
            }

            if (endless)
            {
                _afterEndless = true;
            }

            string label = endless
                ? "Repeat forever"
                : repeat.Count == null
                    ? "Repeat ×?"
                    : $"Repeat ×{count.ToString(CultureInfo.InvariantCulture)}";
            _items.Insert(rangeIndex, MakeRange(repeat, CutsceneTimelineItemRole.RepeatLap, start, lap, label));

            if (endless)
            {
                _loopVaries |= !before && !_notPicked && CutsceneRandomDraws.ContainsRandom(repeat);
                if (topLevel && _loopStart == null)
                {
                    _loopStart = start;
                    _loopEnd = start + lap;
                }

                return lap;
            }

            if (count > 1)
            {
                string more = $"×{(count - 1).ToString(CultureInfo.InvariantCulture)} more";
                _items.Insert(rangeIndex + 1, MakeRange(repeat, CutsceneTimelineItemRole.RepeatMoreLaps, start + lap, lap * (count - 1), more));
            }

            return lap * count;
        }

        // Every branch starts with the choice; only the one its first run picks lasts and moves the flow on (ADR-0544).
        private double PlaceChoice(RandomChoiceCutsceneActionData choice, double start, bool topLevel)
        {
            int picked = _draws!.FirstBranch(choice);
            int rangeIndex = _items.Count;
            bool before = _afterEndless;
            bool after = before;
            bool notPicked = _notPicked;
            double advance = 0;
            for (int index = 0; index < choice.Actions.Count; index++)
            {
                _afterEndless = before;
                _notPicked = notPicked || index != picked;
                double seconds = Place(choice.Actions[index], start, topLevel && index == picked);
                if (index == picked)
                {
                    advance = seconds;
                    after = _afterEndless;
                }
            }

            _afterEndless = after;
            _notPicked = notPicked;

            string count = choice.Actions.Count.ToString(CultureInfo.InvariantCulture);
            string label = picked < 0
                ? $"Random: none of {count}"
                : $"Random: {(picked + 1).ToString(CultureInfo.InvariantCulture)} of {count} ({CutsceneBranch.DescribeShare(choice, picked)})";
            _items.Insert(rangeIndex, MakeRange(choice, CutsceneTimelineItemRole.Action, start, advance, label));
            return advance;
        }

        private double FirstSeconds(CutsceneActionData action, float seconds, float randomExtraSeconds)
            => Clamp(_draws?.FirstSeconds(action, seconds, randomExtraSeconds) ?? seconds);

        private CutsceneTimelineItem MakeRange(CutsceneActionData container, CutsceneTimelineItemRole role, double start, double duration, string label)
        {
            return new CutsceneTimelineItem(container, role, CutsceneTimelineItemShape.Range, start, duration, label, false, false)
            {
                RowKind = CutsceneTimelineRowKind.Loops,
                IsPicked = !_notPicked,
            };
        }

        private double PlaceMeasured(CutsceneActionData action, CutsceneTimelineRowKind kind, string? entity, double start, bool advances)
        {
            bool measured = _timings != null && _timings.TryGetValue(action, out _);
            double seconds = measured ? Clamp(_timings![action]) : UnknownDurationSeconds;
            AddBar(action, kind, entity, start, seconds, !measured, measured);
            return advances ? seconds : 0;
        }

        // A duration the action declares: a bar on the row of its entity, which the sequence waits for. Zero is a marker.
        private double PlaceDeclared(CutsceneActionData action, string? entity, double start, float declaredSeconds)
        {
            double seconds = Clamp(declaredSeconds);
            AddBar(action, CutsceneTimelineRowKind.Entity, entity, start, seconds, false, false);
            return seconds;
        }

        // The length of the clip over its speed when the preview world gives it (P7), else the measured duration. Only
        // wait "end" holds the sequence.
        private double PlacePlayClip(PlayClipCutsceneActionData playClip, double start)
        {
            bool advances = playClip.Wait == PlayClipWait.End;
            if (TryGetClipSeconds(playClip, out double clipSeconds))
            {
                AddBar(playClip, CutsceneTimelineRowKind.Entity, playClip.EntityName, start, clipSeconds, false, false);
                return advances ? clipSeconds : 0;
            }

            return PlaceMeasured(playClip, CutsceneTimelineRowKind.Entity, playClip.EntityName, start, advances);
        }

        private bool TryGetClipSeconds(PlayClipCutsceneActionData playClip, out double seconds)
        {
            seconds = 0;
            if (_clipDurations == null
                || string.IsNullOrEmpty(playClip.EntityName)
                || string.IsNullOrEmpty(playClip.Clip)
                || !float.IsFinite(playClip.Speed)
                || playClip.Speed <= 0f)
            {
                return false;
            }

            if (_clipDurations(playClip.EntityName, playClip.Clip) is not { } clipSeconds || !double.IsFinite(clipSeconds) || clipSeconds < 0)
            {
                return false;
            }

            // A clip that is not looped plays from its fixed start (ADR-0305); a play parameter is not known in the editor.
            if (!playClip.Loop && float.IsFinite(playClip.StartSeconds) && playClip.StartSeconds > 0f)
            {
                clipSeconds = Math.Max(0, clipSeconds - playClip.StartSeconds);
            }

            seconds = clipSeconds / playClip.Speed;
            return true;
        }

        private void AddBar(CutsceneActionData action, CutsceneTimelineRowKind kind, string? entity, double start, double seconds, bool estimated, bool measured)
        {
            var shape = seconds > 0 ? CutsceneTimelineItemShape.Bar : CutsceneTimelineItemShape.Marker;
            Add(action, CutsceneTimelineItemRole.Action, shape, kind, entity, start, seconds, ItemLabel(action), estimated, measured, CutsceneActionSummary.Describe(action));
        }

        private void AddMarker(CutsceneActionData action, CutsceneTimelineRowKind kind, string? entity, double start)
        {
            Add(action, CutsceneTimelineItemRole.Action, CutsceneTimelineItemShape.Marker, kind, entity, start, 0, ItemLabel(action), false, false, CutsceneActionSummary.Describe(action));
        }

        // ADR-0314 (P4, P5): a PlayClip is named by its clip and an Event by its name; the row already names the entity or role.
        private static string ItemLabel(CutsceneActionData action)
        {
            return action switch
            {
                PlayClipCutsceneActionData { Clip.Length: > 0 } playClip => playClip.Clip,
                EventCutsceneActionData { Name.Length: > 0 } eventAction => eventAction.Name,
                _ => CutsceneActionSummary.Describe(action),
            };
        }

        private void Add(
            CutsceneActionData action,
            CutsceneTimelineItemRole role,
            CutsceneTimelineItemShape shape,
            CutsceneTimelineRowKind kind,
            string? entity,
            double start,
            double duration,
            string label,
            bool estimated,
            bool measured,
            string? summary = null)
        {
            string? key = null;
            if (kind == CutsceneTimelineRowKind.Entity)
            {
                key = string.IsNullOrWhiteSpace(entity) ? string.Empty : entity;
                if (!_entities.Contains(key))
                {
                    _entities.Add(key);
                }
            }

            var item = new CutsceneTimelineItem(action, role, shape, start, duration, label, estimated, measured)
            {
                RowKind = kind,
                EntityKey = key,
                Summary = summary ?? label,
                IsPicked = !_notPicked,
            };
            _items.Add(item);
            if (role == CutsceneTimelineItemRole.Action && GetSpriteEntity(action) != null)
            {
                _spriteOrders[item] = _placeOrder++;
                if (_afterEndless || _notPicked)
                {
                    _neverRun.Add(item);
                }

                // The Repeats that play more than one lap around the action, outermost first: a single lap changes no time.
                int looping = 0;
                for (int index = 0; index < _repeats.Count; index++)
                {
                    looping += _repeats[index].Loops ? 1 : 0;
                }

                if (looping > 0)
                {
                    var chain = new RepeatFrame[looping];
                    int next = 0;
                    for (int index = 0; index < _repeats.Count; index++)
                    {
                        if (_repeats[index].Loops)
                        {
                            chain[next++] = _repeats[index];
                        }
                    }

                    _spriteRepeats[item] = chain;
                }
            }
        }

        private List<CutsceneTimelineRow> BuildRows()
        {
            var rows = new List<CutsceneTimelineRow>();
            AddRowIfUsed(rows, CutsceneTimelineRowKind.Loops, "Loops");
            AddRowIfUsed(rows, CutsceneTimelineRowKind.Flow, "Flow");

            // ADR-0314 (P1): one row per declared role, in declaration order, even when no action targets it.
            var declared = new HashSet<string>(StringComparer.Ordinal);
            if (_roles != null)
            {
                for (int index = 0; index < _roles.Count; index++)
                {
                    string roleName = _roles[index];
                    if (string.IsNullOrWhiteSpace(roleName) || !declared.Add(CutsceneRoles.ReferencePrefix + roleName))
                    {
                        continue;
                    }

                    rows.Add(new CutsceneTimelineRow(CutsceneTimelineRowKind.Role, RoleRowLabel(roleName), CutsceneRoles.ReferencePrefix + roleName, roleName));
                }
            }

            if (HasKind(CutsceneTimelineRowKind.Entity))
            {
                for (int index = 0; index < _entities.Count; index++)
                {
                    string name = _entities[index];
                    if (declared.Contains(name))
                    {
                        continue;
                    }

                    rows.Add(new CutsceneTimelineRow(CutsceneTimelineRowKind.Entity, EntityRowLabel(name), name));
                }
            }

            AddRowIfUsed(rows, CutsceneTimelineRowKind.RenderGroups, "Render groups");
            AddRowIfUsed(rows, CutsceneTimelineRowKind.Screen, "Screen");
            AddRowIfUsed(rows, CutsceneTimelineRowKind.Audio, "Audio");
            AddRowIfUsed(rows, CutsceneTimelineRowKind.WorldAndInput, "World and input");
            AddRowIfUsed(rows, CutsceneTimelineRowKind.Other, "Other");

            for (int index = 0; index < _items.Count; index++)
            {
                var item = _items[index];
                for (int row = 0; row < rows.Count; row++)
                {
                    // An entity action on a declared role goes to the role's row (ADR-0314).
                    bool sameKind = rows[row].Kind == item.RowKind
                        || (rows[row].Kind == CutsceneTimelineRowKind.Role && item.RowKind == CutsceneTimelineRowKind.Entity);
                    if (sameKind
                        && (item.RowKind != CutsceneTimelineRowKind.Entity || rows[row].EntityName == item.EntityKey))
                    {
                        item.RowIndex = row;
                        break;
                    }
                }
            }

            return rows;
        }

        // ADR-0314 (P2): the entity the preview world binds to the role, when there is one.
        private string RoleRowLabel(string roleName)
        {
            return _boundEntities != null && _boundEntities.TryGetValue(roleName, out string? entity) && !string.IsNullOrEmpty(entity)
                ? roleName + " \u2192 " + entity
                : roleName;
        }

        // A role reference that the cutscene does not declare is marked, when the declared roles are known (ADR-0314, P1).
        private string EntityRowLabel(string name)
        {
            if (name.Length == 0)
            {
                return NoEntityLabel;
            }

            return _roles != null && CutsceneRoles.IsRoleReference(name) ? name + " (undeclared)" : name;
        }

        private void AddRowIfUsed(List<CutsceneTimelineRow> rows, CutsceneTimelineRowKind kind, string label)
        {
            if (HasKind(kind))
            {
                rows.Add(new CutsceneTimelineRow(kind, label, null));
            }
        }

        private bool HasKind(CutsceneTimelineRowKind kind)
        {
            for (int index = 0; index < _items.Count; index++)
            {
                if (_items[index].RowKind == kind)
                {
                    return true;
                }
            }

            return false;
        }

        // Overlapping bars and ranges of a row go to separate sub-rows; a marker stays on the first one.
        private void AssignSubRows(List<CutsceneTimelineRow> rows)
        {
            var spans = new List<CutsceneTimelineItem>();
            var ends = new List<double>();
            for (int row = 0; row < rows.Count; row++)
            {
                spans.Clear();
                ends.Clear();
                for (int index = 0; index < _items.Count; index++)
                {
                    var item = _items[index];
                    if (item.RowIndex == row && item.Shape != CutsceneTimelineItemShape.Marker)
                    {
                        spans.Add(item);
                    }
                }

                // Stable order by start: the list is in tree order, and insertion sort keeps ties in that order.
                for (int i = 1; i < spans.Count; i++)
                {
                    var current = spans[i];
                    int j = i - 1;
                    while (j >= 0 && spans[j].StartSeconds > current.StartSeconds)
                    {
                        spans[j + 1] = spans[j];
                        j--;
                    }

                    spans[j + 1] = current;
                }

                for (int i = 0; i < spans.Count; i++)
                {
                    var item = spans[i];
                    int sub = 0;
                    while (sub < ends.Count && ends[sub] > item.StartSeconds + Epsilon)
                    {
                        sub++;
                    }

                    if (sub == ends.Count)
                    {
                        ends.Add(0);
                    }

                    ends[sub] = item.EndSeconds;
                    item.SubRow = sub;
                }

                rows[row].SubRowCount = Math.Max(1, ends.Count);
            }
        }

        private void AddShapes(List<CutsceneTimelineItem> target, CutsceneTimelineItemShape first, CutsceneTimelineItemShape? second = null)
        {
            for (int index = 0; index < _items.Count; index++)
            {
                var shape = _items[index].Shape;
                if (shape == first || shape == second)
                {
                    target.Add(_items[index]);
                }
            }
        }

        private static double Clamp(float value) => float.IsFinite(value) && value > 0 ? value : 0;

        private static double Clamp(double value) => double.IsFinite(value) && value > 0 ? value : 0;
    }
}
