using System.Runtime.InteropServices;
using CasaEngine.Core.Randomization;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The random draws of one play (ADR-0544). A draw depends on the seed of the play, on the rank of the action among the actions
/// that draw, in the order of the tree, and on how many times that action has drawn. It depends neither on the update rate nor
/// on what the other branches do. Drawing allocates nothing.
/// The seeds of the visual effects the play starts are drawn the same way, with ranks of their own: a <c>PlayEffect</c> added to
/// a cutscene changes neither its branches nor its delays.
/// </summary>
internal sealed class CutsceneRandomDraws
{
    private readonly int _seed;
    private readonly Dictionary<CutsceneActionData, Stream> _streams = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<CutsceneActionData, Stream> _effectStreams = new(ReferenceEqualityComparer.Instance);

    private CutsceneRandomDraws(int seed)
    {
        _seed = seed;
    }

    /// <summary>The draws of a play of <paramref name="root"/>, or null when none of its actions draws or plays an effect.</summary>
    internal static CutsceneRandomDraws Create(CutsceneActionData root, int seed)
    {
        var draws = new CutsceneRandomDraws(seed);
        draws.Register(root);
        return draws._streams.Count + draws._effectStreams.Count > 0 ? draws : null;
    }

    /// <summary>True for an action that draws each time it runs: a choice, or a Wait or an At with extra seconds.</summary>
    internal static bool IsRandom(CutsceneActionData action) => action switch
    {
        RandomChoiceCutsceneActionData => true,
        WaitCutsceneActionData wait => wait.RandomExtraSeconds > 0f,
        AtCutsceneActionData at => at.RandomExtraSeconds > 0f,
        _ => false,
    };

    /// <summary>True when <paramref name="root"/> or one of its descendants draws.</summary>
    internal static bool ContainsRandom(CutsceneActionData root)
    {
        if (root == null)
        {
            return false;
        }

        if (IsRandom(root))
        {
            return true;
        }

        List<CutsceneActionData> children = CutsceneValidator.GetChildren(root);
        for (int index = 0; children != null && index < children.Count; index++)
        {
            if (ContainsRandom(children[index]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The index of the child this run of the choice plays, or -1 when none can be. Counts the run.</summary>
    internal int NextBranch(RandomChoiceCutsceneActionData choice)
        => PickBranch(choice.Actions, Draw(choice, true));

    /// <summary>The index of the child the first run of the choice plays, or -1 when none can be. Counts nothing.</summary>
    internal int FirstBranch(RandomChoiceCutsceneActionData choice)
        => PickBranch(choice.Actions, Draw(choice, false));

    /// <summary>The seconds this run of the action lasts. Counts the run when the action draws.</summary>
    internal float NextSeconds(CutsceneActionData action, float seconds, float randomExtraSeconds)
        => randomExtraSeconds > 0f ? AddExtra(seconds, randomExtraSeconds, Draw(action, true)) : seconds;

    /// <summary>The seconds the first run of the action lasts. Counts nothing.</summary>
    internal float FirstSeconds(CutsceneActionData action, float seconds, float randomExtraSeconds)
        => randomExtraSeconds > 0f ? AddExtra(seconds, randomExtraSeconds, Draw(action, false)) : seconds;

    /// <summary>
    /// The seed of the visual effect this run of the action starts, for an effect that asks for a new one at each play. Counts the
    /// run, whether the effect takes the seed or not.
    /// </summary>
    internal uint NextEffectSeed(PlayEffectCutsceneActionData action)
    {
        ref Stream stream = ref GetStream(_effectStreams, action);
        return DrawEffectSeed(_seed, stream.Rank, stream.Runs++);
    }

    /// <summary>The seed of the effect a director starts outside a cutscene, for its seed and the effects it started so before.</summary>
    internal static uint GetEffectSeed(int seed, int run) => DrawEffectSeed(seed, int.MaxValue, run);

    /// <summary>The share of the draws, from 0 to 1, that pick the child at <paramref name="index"/>.</summary>
    internal static double GetShare(List<CutsceneActionData> branches, int index)
    {
        double total = TotalWeight(branches);
        return total > 0d ? WeightOf(branches[index]) / total : 0d;
    }

    private static int PickBranch(List<CutsceneActionData> branches, float unit)
    {
        double target = unit * TotalWeight(branches);
        int last = -1;
        for (int index = 0; index < branches.Count; index++)
        {
            double weight = WeightOf(branches[index]);
            if (weight <= 0d)
            {
                continue;
            }

            last = index;
            target -= weight;
            if (target < 0d)
            {
                break;
            }
        }

        return last;
    }

    private static double TotalWeight(List<CutsceneActionData> branches)
    {
        double total = 0d;
        for (int index = 0; index < branches.Count; index++)
        {
            total += WeightOf(branches[index]);
        }

        return total;
    }

    // The editor draws a cutscene that is not valid yet: a weight the validator refuses counts for nothing.
    private static double WeightOf(CutsceneActionData branch)
        => branch != null && branch.Weight > 0f && float.IsFinite(branch.Weight) ? branch.Weight : 0d;

    // The draw is in [0, 1): turned round, the extra time is never 0, so a delay that varies always takes at least one update.
    // The sum stays finite, so that two very long times make a very long delay and not one that a clock cannot count.
    private static float AddExtra(float seconds, float randomExtraSeconds, float unit)
        => MathF.Min(seconds + ((1f - unit) * randomExtraSeconds), float.MaxValue);

    private float Draw(CutsceneActionData action, bool count)
    {
        ref Stream stream = ref GetStream(_streams, action);
        float unit = SeededDraw.Unit(_seed, stream.Rank, count ? stream.Runs : 0);
        if (count)
        {
            stream.Runs++;
        }

        return unit;
    }

    // An action an editor added to the tree during the play takes the next rank.
    private static ref Stream GetStream(Dictionary<CutsceneActionData, Stream> streams, CutsceneActionData action)
    {
        ref Stream stream = ref CollectionsMarshal.GetValueRefOrAddDefault(streams, action, out bool exists);
        if (!exists)
        {
            stream.Rank = streams.Count - 1;
        }

        return ref stream;
    }

    // The streams of the effects are counted down from -1, the lowest one being for the effects outside a cutscene, and those of the
    // other draws up from 0. A draw has 24 bits, so its seed is a
    // whole number below 2^24, which the play parameter of the seed, a float, gives back exactly.
    private static uint DrawEffectSeed(int seed, int rank, int run)
        => (uint)(SeededDraw.Unit(seed, ~rank, run) * (1 << 24));

    private void Register(CutsceneActionData action)
    {
        if (action == null)
        {
            return;
        }

        if (IsRandom(action))
        {
            _streams.TryAdd(action, new Stream { Rank = _streams.Count });
        }
        else if (action is PlayEffectCutsceneActionData)
        {
            _effectStreams.TryAdd(action, new Stream { Rank = _effectStreams.Count });
        }

        List<CutsceneActionData> children = CutsceneValidator.GetChildren(action);
        for (int index = 0; children != null && index < children.Count; index++)
        {
            Register(children[index]);
        }
    }

    private struct Stream
    {
        public int Rank;
        public int Runs;
    }
}
