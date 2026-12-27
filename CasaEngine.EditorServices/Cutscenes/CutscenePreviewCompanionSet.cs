using System.Globalization;
using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The companion cutscenes of a preview play (ADR-0383): the other cutscenes the binding of the edited cutscene lists, each
/// played on a director of its own that the preview world advances with its own (<see cref="Framework.Scene.World.WorldRuntimeSystems.CreateCutsceneDirector()"/>),
/// with its own binding, from its start on the clock of the edited cutscene.
/// </summary>
/// <remarks>
/// The order of a launch: <see cref="Launch"/> after the world is loaded, <see cref="RunUntilEditedStart"/> (the steps of a
/// negative start, then the companions of start 0), the play of the edited cutscene, then <see cref="LaunchDue"/> before each step
/// of the world while the edited cutscene plays; <see cref="Stop"/> when it ends; <see cref="Release"/> before the world is
/// rebuilt or dropped. <see cref="LaunchDue"/> walks a kept array and allocates nothing on a step where no companion starts.
/// </remarks>
public sealed class CutscenePreviewCompanionSet
{
    /// <summary>
    /// How early a companion starts: at the first step before which the clock of the edited cutscene is at least its start
    /// minus half a step of the preview (<see cref="CutscenePreviewTransport.StepSeconds"/>).
    /// </summary>
    public const double StartTolerance = CutscenePreviewTransport.StepSeconds / 2.0;

    private readonly ICutsceneEffectHost _previewHost;
    private readonly EventHandler<CutsceneEndedEventArgs> _onEnded;
    private readonly StringBuilder _note = new();
    private Companion[] _companions = [];
    private int _count;
    private World _world;
    private bool _stopped;

    /// <param name="previewHost">The host of the preview: each companion gets a <see cref="CutscenePreviewCompanionHost"/> over it.</param>
    public CutscenePreviewCompanionSet(ICutsceneEffectHost previewHost)
    {
        ArgumentNullException.ThrowIfNull(previewHost);

        _previewHost = previewHost;
        _onEnded = OnCompanionEnded;
    }

    /// <summary>The companions of the last launch, playable or not.</summary>
    public int Count => _count;

    /// <summary>
    /// The steps of <see cref="CutscenePreviewTransport.StepSeconds"/> that <see cref="RunUntilEditedStart"/> makes before the edited
    /// cutscene starts: the most negative start of a playable companion, rounded to the nearest step; 0 without one.
    /// </summary>
    public int PrerollStepCount { get; private set; }

    /// <summary>
    /// The line the preview shows about the companions (ADR-0383, P9): each companion, its start, its state and why it does not
    /// play; empty without a companion. Rebuilt when a companion starts or ends, never on a step where nothing changes.
    /// </summary>
    public string Note { get; private set; } = string.Empty;

    /// <summary>The cutscene id of the companion at <paramref name="index"/>.</summary>
    public Guid GetCutsceneAssetId(int index) => Get(index).Id;

    /// <summary>The director of the companion at <paramref name="index"/>, or null when it cannot play (its asset or its binding is missing).</summary>
    public CutsceneDirector GetDirector(int index) => Get(index).Director;

    /// <summary>True once the companion at <paramref name="index"/> was started.</summary>
    public bool IsLaunched(int index) => Get(index).Launched;

    /// <summary>The state of the companion at <paramref name="index"/>: Idle until it starts, then the state of its play.</summary>
    public CutsceneRuntimeState GetState(int index) => Get(index).State;

    /// <summary>
    /// Releases the companions of the previous launch, then prepares those of <paramref name="companions"/> in
    /// <paramref name="world"/>: loads a copy of each asset, creates its director and its host. Nothing plays yet.
    /// </summary>
    /// <param name="world">The preview world, just loaded.</param>
    /// <param name="companions">The companions of the binding of the edited cutscene, in their order.</param>
    /// <param name="loadCopy">Loads a copy of a cutscene asset; it may throw or return null when the asset cannot be loaded.</param>
    /// <param name="previewSeed">The seed of the random draws of the preview (ADR-0544): each companion plays with one derived from it and from its rank.</param>
    public void Launch(World world, IReadOnlyList<CutscenePreviewCompanionBinding> companions, Func<Guid, CutsceneAsset> loadCopy, int previewSeed)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(companions);
        ArgumentNullException.ThrowIfNull(loadCopy);

        Release();
        _world = world;
        _stopped = false;
        if (_companions.Length < companions.Count)
        {
            _companions = new Companion[companions.Count];
        }

        double earliest = 0d;
        for (int index = 0; index < companions.Count; index++)
        {
            CutscenePreviewCompanionBinding binding = companions[index];
            var companion = new Companion
            {
                Id = binding.CutsceneAssetId,
                Name = AssetCatalog.Get(binding.CutsceneAssetId)?.Name ?? binding.CutsceneAssetId.ToString(),
                StartSeconds = binding.StartSeconds,
                Binding = binding.Binding,
                IgnoredCompanionCount = binding.IgnoredCompanionCount,
                State = CutsceneRuntimeState.Idle,
                Message = string.Empty,
            };
            _companions[index] = companion;
            _count = index + 1;

            if (binding.Binding.Error.Length > 0)
            {
                companion.State = CutsceneRuntimeState.Invalid;
                companion.Message = binding.Binding.Error;
                continue;
            }

            companion.Asset = LoadAsset(companion, loadCopy);
            if (companion.Asset == null)
            {
                companion.State = CutsceneRuntimeState.Invalid;
                continue;
            }

            companion.Host = new CutscenePreviewCompanionHost(_previewHost, RebuildNote);
            companion.Director = world.RuntimeSystems.CreateCutsceneDirector();
            companion.Director.EffectHost = companion.Host;
            companion.Director.DrawsEffectSeeds = false;
            companion.Director.RandomSeed = DeriveSeed(previewSeed, index);
            companion.Director.Ended += _onEnded;
            earliest = Math.Min(earliest, companion.StartSeconds);
        }

        PrerollStepCount = (int)Math.Round(-earliest / CutscenePreviewTransport.StepSeconds, MidpointRounding.AwayFromZero);
        RebuildNote();
    }

    /// <summary>
    /// Brings the preview world to the start of the edited cutscene (O2): makes <see cref="PrerollStepCount"/> steps of
    /// <see cref="CutscenePreviewTransport.StepSeconds"/> by <paramref name="stepper"/>, starting each companion of negative start
    /// at its step, then starts the companions of start 0, in their order. Call it right before the edited cutscene is played,
    /// so that the companions of start 0 run before it in each update (P6).
    /// </summary>
    public void RunUntilEditedStart(ICutscenePreviewStepper stepper)
    {
        ArgumentNullException.ThrowIfNull(stepper);

        int steps = PrerollStepCount;
        for (int step = 0; step < steps; step++)
        {
            LaunchDue((step - steps) * (double)CutscenePreviewTransport.StepSeconds);
            stepper.Step(CutscenePreviewTransport.StepSeconds);
        }

        LaunchDue(0d);
    }

    /// <summary>
    /// Starts, in their order, the companions not started yet whose start is reached by <paramref name="editedClockSeconds"/>, the
    /// clock of the edited cutscene before the step about to be made (P5). Allocates nothing when no companion starts.
    /// </summary>
    public void LaunchDue(double editedClockSeconds)
    {
        if (_stopped)
        {
            return;
        }

        for (int index = 0; index < _count; index++)
        {
            Companion companion = _companions[index];
            if (companion.Director == null || companion.Launched || companion.StartSeconds - StartTolerance > editedClockSeconds)
            {
                continue;
            }

            Start(companion);
        }
    }

    /// <summary>Stops the companions that play, and starts no other (P8, O3): the entities keep the pose they have.</summary>
    public void Stop()
    {
        _stopped = true;
        for (int index = 0; index < _count; index++)
        {
            Companion companion = _companions[index];
            if (companion.Director != null && companion.Launched)
            {
                companion.Director.Stop();
            }
        }

        RebuildNote();
    }

    /// <summary>Releases the directors of the companions from their world and forgets them; the note becomes empty.</summary>
    public void Release()
    {
        for (int index = 0; index < _count; index++)
        {
            Companion companion = _companions[index];
            if (companion.Director != null)
            {
                companion.Director.Ended -= _onEnded;
                if (!companion.Director.IsReleased)
                {
                    _world.RuntimeSystems.ReleaseCutsceneDirector(companion.Director);
                }
            }

            _companions[index] = null;
        }

        _count = 0;
        _world = null;
        _stopped = false;
        PrerollStepCount = 0;
        Note = string.Empty;
    }

    // Two companions that play the same cutscene must not draw the same numbers, nor those of the edited cutscene.
    private static int DeriveSeed(int previewSeed, int rank)
        => unchecked((previewSeed * 397) ^ ((rank + 1) * 0x5BD1E995));

    private Companion Get(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _count);
        return _companions[index];
    }

    private static CutsceneAsset LoadAsset(Companion companion, Func<Guid, CutsceneAsset> loadCopy)
    {
        try
        {
            CutsceneAsset asset = loadCopy(companion.Id);
            if (asset == null)
            {
                companion.Message = "its cutscene asset is not found.";
            }

            return asset;
        }
        catch (Exception exception)
        {
            Logs.WriteWarning($"Cutscene preview: the companion cutscene '{companion.Name}' cannot be loaded. {exception.Message}");
            companion.Message = $"its cutscene asset cannot be loaded: {exception.Message}";
            return null;
        }
    }

    private void Start(Companion companion)
    {
        companion.Launched = true;
        if (companion.Binding.IsBound)
        {
            companion.Director.Play(companion.Asset, companion.Binding.Roles, companion.Binding.Parameters);
        }
        else
        {
            companion.Director.Play(companion.Asset);
        }

        if (companion.Director.IsPlaying)
        {
            companion.State = CutsceneRuntimeState.Playing;
        }
        else if (companion.State == CutsceneRuntimeState.Idle)
        {
            // An invalid asset starts nothing and raises no Ended (ADR-0302).
            CutsceneDebugSnapshot snapshot = companion.Director.GetDebugSnapshot();
            companion.State = snapshot.State;
            companion.Message = DescribeInvalid(snapshot.ValidationMessages, companion.Binding.IsBound);
        }

        RebuildNote();
    }

    private static string DescribeInvalid(IReadOnlyList<CutsceneValidationMessage> messages, bool bindingUsed)
    {
        string roles = CutscenePreviewRoleReport.Describe(messages, bindingUsed);
        if (roles.Length > 0)
        {
            return roles;
        }

        var text = new StringBuilder();
        for (int index = 0; index < messages.Count; index++)
        {
            if (text.Length > 0)
            {
                text.Append(' ');
            }

            text.Append(messages[index].Message);
        }

        return text.ToString();
    }

    private void OnCompanionEnded(object sender, CutsceneEndedEventArgs e)
    {
        for (int index = 0; index < _count; index++)
        {
            Companion companion = _companions[index];
            if (!ReferenceEquals(companion.Director, sender))
            {
                continue;
            }

            companion.State = e.State;
            companion.Message = e.State == CutsceneRuntimeState.Failed
                ? companion.Director.GetDebugSnapshot().ActiveActionStopReason ?? string.Empty
                : string.Empty;
            RebuildNote();
            return;
        }
    }

    private void RebuildNote()
    {
        if (_count == 0)
        {
            Note = string.Empty;
            return;
        }

        _note.Clear();
        _note.Append("Companions:");
        for (int index = 0; index < _count; index++)
        {
            Companion companion = _companions[index];
            _note.Append(index == 0 ? " '" : "; '").Append(companion.Name).Append("' from ")
                .Append(companion.StartSeconds.ToString("0.###", CultureInfo.InvariantCulture)).Append(" s, ")
                .Append(DescribeState(companion));
            if (companion.Message.Length > 0)
            {
                _note.Append(": ").Append(companion.Message.TrimEnd('.'));
            }

            if (companion.Host != null && companion.Host.SkippedExitOnInput)
            {
                _note.Append(", its ExitOnInput is not armed by the preview");
            }

            if (companion.IgnoredCompanionCount > 0)
            {
                _note.Append(", its own ").Append(companion.IgnoredCompanionCount).Append(" companion(s) are not played");
            }
        }

        _note.Append('.');
        Note = _note.ToString();
    }

    private string DescribeState(Companion companion)
    {
        if (companion.Director == null)
        {
            return "not played";
        }

        if (!companion.Launched)
        {
            return _stopped ? "not started" : "waiting";
        }

        return companion.State.ToString();
    }

    private sealed class Companion
    {
        public Guid Id;
        public string Name;
        public float StartSeconds;
        public CutscenePreviewBinding Binding;
        public int IgnoredCompanionCount;
        public CutsceneAsset Asset;
        public CutsceneDirector Director;
        public CutscenePreviewCompanionHost Host;
        public bool Launched;
        public CutsceneRuntimeState State;
        public string Message;
    }
}
