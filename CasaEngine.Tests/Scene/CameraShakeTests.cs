using CasaEngine.Core.Time;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The law of a camera shake and the shakes the game starts (ADR-0417 D2, D4). Runs in
/// <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraShakeTests : IDisposable
{
    private static readonly CameraShakeSettings Valid = new()
    {
        Seconds = 1f,
        PositionAmplitude = new Vector3(0f, 0.5f, 0f),
        Frequency = 2f,
        Waveform = CameraShakeWaveform.Sine,
    };

    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0, 1]));
    private readonly PerspectiveCameraComponent _camera;
    private long _frame;

    public CameraShakeTests()
    {
        _camera = CameraTrackTestRig.Camera(_rig.AddCamera(null, "Camera", string.Empty));
    }

    public void Dispose() => _rig.Dispose();

    private World World => _rig.World;

    private CameraShakeSystem Shakes => World.RuntimeSystems.CameraShakes;

    // ---- the law ----

    [Fact]
    public void Sine_OscillatesTheSameWayOnEveryAxis()
    {
        CameraShakeSettings settings = Valid with { PositionAmplitude = new Vector3(1f, 2f, 0f), RotationAmplitudeDegrees = new Vector3(0f, 0f, 4f) };

        Assert.True(CameraShakeLaw.Evaluate(in settings, 0d).IsZero);
        CameraShakeOffset top = CameraShakeLaw.Evaluate(in settings, 0.125d);
        Assert.Equal(1f, top.Position.X, 5);
        Assert.Equal(2f, top.Position.Y, 5);
        Assert.Equal(0f, top.Position.Z);
        Assert.Equal(4f, top.RotationDegrees.Z, 5);
        Assert.Equal(-2f, CameraShakeLaw.Evaluate(in settings, 0.375d).Position.Y, 5);
    }

    [Theory]
    [InlineData(CameraShakeWaveform.Noise)]
    [InlineData(CameraShakeWaveform.Sine)]
    public void AShake_NeverExceedsItsAmplitude_AndMovesOnEveryAxisItNames(CameraShakeWaveform waveform)
    {
        var position = new Vector3(0.5f, 1f, 2f);
        var rotation = new Vector3(3f, 4f, 5f);
        CameraShakeSettings settings = Valid with { Seconds = 20f, PositionAmplitude = position, RotationAmplitudeDegrees = rotation, Frequency = 7f, Waveform = waveform };
        Vector3 reachedPosition = Vector3.Zero;
        Vector3 reachedRotation = Vector3.Zero;
        for (int index = 0; index <= 20000; index++)
        {
            CameraShakeOffset offset = CameraShakeLaw.Evaluate(in settings, index / 1000d);
            reachedPosition = Vector3.Max(reachedPosition, Abs(offset.Position));
            reachedRotation = Vector3.Max(reachedRotation, Abs(offset.RotationDegrees));
        }

        AssertReached(reachedPosition, position);
        AssertReached(reachedRotation, rotation);

        static Vector3 Abs(Vector3 value) => new(MathF.Abs(value.X), MathF.Abs(value.Y), MathF.Abs(value.Z));

        static void AssertReached(Vector3 reached, Vector3 amplitude)
        {
            Assert.InRange(reached.X, amplitude.X * 0.8f, amplitude.X);
            Assert.InRange(reached.Y, amplitude.Y * 0.8f, amplitude.Y);
            Assert.InRange(reached.Z, amplitude.Z * 0.8f, amplitude.Z);
        }
    }

    [Fact]
    public void Noise_LeavesFromRest_IsContinuous_AndDiffersPerAxis()
    {
        CameraShakeSettings settings = Valid with { Seconds = 10f, PositionAmplitude = Vector3.One, Waveform = CameraShakeWaveform.Noise };
        Vector3 previous = CameraShakeLaw.Evaluate(in settings, 1e-6d).Position;
        Assert.True(previous.Length() < 1e-4f);
        for (int index = 1; index < 9999; index++)
        {
            Vector3 value = CameraShakeLaw.Evaluate(in settings, index / 1000d).Position;

            // Two cycles per second and at most 2 per cycle with a slope of 1.5: under 0.006 per millisecond on an axis.
            Assert.True(Vector3.Distance(previous, value) < 0.011f, $"a jump at {index} ms");
            previous = value;
        }

        Vector3 sample = CameraShakeLaw.Evaluate(in settings, 1.3d).Position;
        Assert.NotEqual(sample.X, sample.Y);
        Assert.NotEqual(sample.Y, sample.Z);
    }

    [Fact]
    public void Noise_TurnsTheCameraIndependentlyOfItsOffset()
    {
        CameraShakeSettings settings = Valid with { PositionAmplitude = Vector3.One, RotationAmplitudeDegrees = Vector3.One, Waveform = CameraShakeWaveform.Noise };

        CameraShakeOffset sample = CameraShakeLaw.Evaluate(in settings, 0.7d);

        // Six axes, six noises: with amplitudes of 1, a shared one would show as two equal values.
        float[] values = [sample.Position.X, sample.Position.Y, sample.Position.Z, sample.RotationDegrees.X, sample.RotationDegrees.Y, sample.RotationDegrees.Z];
        Assert.Equal(6, values.Distinct().Count());
    }

    [Fact]
    public void TheSameSeed_GivesTheSameShake_AndAnotherSeedAnotherOne()
    {
        CameraShakeSettings settings = Valid with { Waveform = CameraShakeWaveform.Noise, Seed = 7 };
        CameraShakeSettings same = settings with { };
        CameraShakeSettings other = settings with { Seed = 8 };
        Assert.Equal(CameraShakeLaw.Evaluate(in settings, 0.4d), CameraShakeLaw.Evaluate(in same, 0.4d));
        Assert.NotEqual(CameraShakeLaw.Evaluate(in settings, 0.4d), CameraShakeLaw.Evaluate(in other, 0.4d));
    }

    [Fact]
    public void TheEnvelope_FadesInDampsAndFadesOut()
    {
        CameraShakeSettings damped = Valid with { HalfLifeSeconds = 0.2f };
        Assert.Equal(0.5d, CameraShakeLaw.GetEnvelope(in damped, 0.2d), 6);
        Assert.Equal(0.25d, CameraShakeLaw.GetEnvelope(in damped, 0.4d), 6);

        CameraShakeSettings faded = Valid with { FadeInSeconds = 0.4f, FadeOutSeconds = 0.2f };
        Assert.Equal(0.25d, CameraShakeLaw.GetEnvelope(in faded, 0.1d), 6);
        Assert.Equal(1d, CameraShakeLaw.GetEnvelope(in faded, 0.6d), 6);
        Assert.Equal(0.5d, CameraShakeLaw.GetEnvelope(in faded, 0.9d), 6);
    }

    [Theory]
    [InlineData(-1d)]
    [InlineData(0d)]
    [InlineData(1d)]
    [InlineData(3d)]
    [InlineData(double.NaN)]
    public void OutsideItsDuration_TheOffsetIsExactlyZero(double seconds)
    {
        CameraShakeSettings settings = Valid with { Frequency = 1.3f };
        Assert.Equal(default, CameraShakeLaw.Evaluate(in settings, seconds));
    }

    [Fact]
    public void TheSettings_SayWhichKeyIsWrong()
    {
        Assert.Null(Valid.GetError());
        Assert.Null((Valid with { Seconds = 0.8f, FadeInSeconds = 0.1f, FadeOutSeconds = 0.7f }).GetError());
        AssertError("seconds", Valid with { Seconds = 0f });
        AssertError("seconds", Valid with { Seconds = float.NaN });
        AssertError("position_amplitude", Valid with { PositionAmplitude = new Vector3(0f, -1f, 0f) });
        AssertError("rotation_amplitude_degrees", Valid with { RotationAmplitudeDegrees = new Vector3(float.PositiveInfinity, 0f, 0f) });
        AssertError("position_amplitude or rotation_amplitude_degrees", Valid with { PositionAmplitude = Vector3.Zero });
        AssertError("frequency", Valid with { Frequency = 0f });
        AssertError("waveform", Valid with { Waveform = (CameraShakeWaveform)9 });
        AssertError("fade_in_seconds", Valid with { FadeInSeconds = -0.1f });
        AssertError("half_life_seconds", Valid with { HalfLifeSeconds = 0f });
        AssertError("fade_out_seconds", Valid with { FadeOutSeconds = -0.1f });
        AssertError("fade_in_seconds and fade_out_seconds", Valid with { FadeInSeconds = 0.6f, FadeOutSeconds = 0.6f });

        static void AssertError(string key, CameraShakeSettings settings) => Assert.StartsWith(key, settings.GetError());
    }

    // ---- the shakes of the game ----

    [Fact]
    public void AShakeOfTheGame_FollowsTheTimeOfTheWorld_ThenGivesTheViewBack()
    {
        Matrix before = _camera.ViewMatrix;
        CameraShakeHandle handle = Shakes.Start(_camera, in Valid);
        Assert.Equal(1, Shakes.Count);

        // The update of the start shows its first instant.
        Update(0.125f);
        Assert.True(_camera.ShakeOffset.IsZero);
        Update(0.125f);
        Assert.Equal(0.5f, _camera.ShakeOffset.Position.Y, 5);
        Assert.Equal(Vector3.Zero, _camera.Position);
        Assert.Equal(0.5f, RenderFrameFactory.From(_camera).CameraPosition.Y, 5);

        // A stopped time holds it.
        Update(0f);
        Assert.Equal(0.5f, _camera.ShakeOffset.Position.Y, 5);

        Update(0.9f);
        Assert.False(handle.IsValid);
        Assert.Equal(0, Shakes.Count);
        Assert.Equal(before, _camera.ViewMatrix);
    }

    [Theory]
    [InlineData(4)]
    [InlineData(16)]
    public void AtAnyRate_TheSameInstantGivesTheSameOffset(int updates)
    {
        CameraShakeSettings settings = Valid with { Waveform = CameraShakeWaveform.Noise, HalfLifeSeconds = 0.3f, Seed = 3 };
        Shakes.Start(_camera, in settings);
        Update(0f);
        for (int index = 0; index < updates; index++)
        {
            Update(0.5f / updates);
        }

        Assert.Equal(CameraShakeLaw.Evaluate(in settings, 0.5d), _camera.ShakeOffset);
    }

    [Fact]
    public void Shakes_AddUp_AndEachStopsAlone()
    {
        CameraShakeSettings side = Valid with { PositionAmplitude = Vector3.Zero, RotationAmplitudeDegrees = new Vector3(0f, 0f, 3f) };
        CameraShakeHandle first = Shakes.Start(_camera, in Valid);
        CameraShakeHandle second = Shakes.Start(_camera, in side);
        Update(0f);
        Update(0.125f);
        Assert.Equal(0.5f, _camera.ShakeOffset.Position.Y, 5);
        Assert.Equal(3f, _camera.ShakeOffset.RotationDegrees.Z, 5);

        Assert.True(Shakes.Stop(first));
        Assert.Equal(0f, _camera.ShakeOffset.Position.Y);
        Assert.Equal(3f, _camera.ShakeOffset.RotationDegrees.Z, 5);
        Assert.True(second.IsValid);
    }

    [Fact]
    public void AStaleHandle_DoesNothing()
    {
        CameraShakeHandle stale = Shakes.Start(_camera, in Valid);
        Assert.True(Shakes.Stop(stale));

        // The next shake takes the same object from the pool.
        CameraShakeHandle current = Shakes.Start(_camera, in Valid);
        Assert.False(stale.IsValid);
        Assert.NotEqual(stale, current);
        Assert.False(Shakes.Stop(stale));
        Assert.False(Shakes.Stop(default));
        Assert.True(current.IsValid);
    }

    [Fact]
    public void ACameraThatLeavesTheWorld_LosesItsShakes()
    {
        CameraShakeHandle handle = Shakes.Start(_camera, in Valid);
        Update(0f);
        World.RemoveEntityImmediate(_camera.Owner);
        Update(0.1f);
        Assert.False(handle.IsValid);
        Assert.True(_camera.ShakeOffset.IsZero);
        Assert.Throws<ArgumentException>(() => Shakes.Start(_camera, in Valid));
    }

    [Fact]
    public void AClearedWorld_HoldsNoShake()
    {
        CameraShakeHandle handle = Shakes.Start(_camera, in Valid);
        World.RuntimeSystems.Clear();
        Assert.False(handle.IsValid);
        Assert.Equal(0, Shakes.Count);
        Assert.True(_camera.ShakeOffset.IsZero);
    }

    [Fact]
    public void InvalidSettingsAndAForeignCamera_AreRefused()
    {
        CameraShakeSettings still = Valid with { PositionAmplitude = Vector3.Zero };
        Assert.Throws<ArgumentException>(() => Shakes.Start(_camera, in still));
        Assert.Throws<ArgumentException>(() => Shakes.Start(new PerspectiveCameraComponent(), in Valid));
        Assert.Throws<ArgumentNullException>(() => Shakes.Start(null, in Valid));
        Assert.Equal(0, Shakes.Count);
    }

    [Fact]
    public void ACloneOfAShakenCamera_IsStill()
    {
        Shakes.Start(_camera, in Valid);
        Update(0f);
        Update(0.125f);
        Assert.True(_camera.Clone().ShakeOffset.IsZero);
    }

    [Fact]
    public void AWarmPool_AllocatesNothing()
    {
        CameraShakeSettings settings = Valid with { Waveform = CameraShakeWaveform.Noise, Seconds = 0.25f };
        Shake();
        FrameTime frameTime = FrameTime.FromElapsedTime(0.1f, ++_frame);
        long before = AllocationWindow.Start();
        for (int index = 0; index < 20; index++)
        {
            Shakes.Start(_camera, in settings);
            Shakes.Start(_camera, in settings);
            for (int step = 0; step < 5; step++)
            {
                World.RuntimeSystems.PoseCameraShots(frameTime);
                _ = _camera.ViewMatrix;
            }
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(0, Shakes.Count);

        void Shake()
        {
            Shakes.Start(_camera, in settings);
            Shakes.Start(_camera, in settings);
            for (int step = 0; step < 5; step++)
            {
                Update(0.1f);
            }
        }
    }

    private void Update(float elapsed)
    {
        FrameTime frameTime = FrameTime.FromElapsedTime(elapsed, ++_frame);
        World.RuntimeSystems.Update(frameTime);
        World.RuntimeSystems.PoseCameraShots(frameTime);
    }
}
