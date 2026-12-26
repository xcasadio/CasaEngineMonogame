using System.Globalization;
using System.Text;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary><c>perf.gpu</c>: the time of the graphics card in each drawn step.</summary>
internal sealed partial class MeasurementTools
{
    private GpuQuerySupport _gpuSupport;
    private GpuFrameTimer _gpuTimer;
    private CachedText _gpuText;

    /// <summary>How the queries of the card are opened.</summary>
    public Func<GpuQuerySupport> OpenGpuQueries { get; set; } = GlGpuQueries.Open;

    private void RegisterGpu(DebugToolRegistry registry)
    {
        _gpuText = new CachedText(this, BuildGpuText);
        registry.Register(new DebugReadout(
            "perf.gpu", "Graphics card", "Performance", "Average time of the graphics card in each drawn step.", () => _gpuText.Read())
        {
            Unavailable = GpuUnavailableReason,
        });
    }

    private string GpuUnavailableReason()
    {
        if (!_gpuSupport.IsFinal)
        {
            _gpuSupport = OpenGpuQueries();
        }

        return _gpuSupport.Reason;
    }

    // The first frames after the measure turned on may come before the context does.
    private void AttachGpuTimer()
    {
        if (_gpuTimer == null && GpuUnavailableReason() == null)
        {
            _gpuTimer = new GpuFrameTimer(_gpuSupport.Queries);
        }

        Recorder.Gpu = _gpuTimer;
    }

    private void DetachGpuTimer()
    {
        if (Recorder != null)
        {
            Recorder.Gpu = null;
        }

        _gpuTimer?.Dispose();
        _gpuTimer = null;
        _gpuText?.Forget();
    }

    private string BuildGpuText()
    {
        if (_gpuTimer == null || _gpuTimer.SampleCount == 0)
        {
            return "No result from the graphics card yet.";
        }

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"Average of {_gpuTimer.SampleCount} frames, read {_gpuTimer.AverageLatency():0.#} frames after they were drawn.\n");
        for (int step = 0; step < Recorder.StepCount; step++)
        {
            if (Recorder.GetStepParent(step) < 0 && Recorder.IsDrawnStep(step))
            {
                AppendGpuStep(text, step, 0);
            }
        }

        if (_gpuTimer.SkippedFrames > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"{_gpuTimer.SkippedFrames} frames not timed: the card was too far behind.\n");
        }

        if (_gpuTimer.UntimedSteps > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"{_gpuTimer.UntimedSteps} steps not timed: more than {GpuFrameTimer.MaxPairs} in a frame.\n");
        }

        return text.ToString().TrimEnd('\n');
    }

    private void AppendGpuStep(StringBuilder text, int step, int depth)
    {
        text.Append(' ', depth * 2);
        text.Append(CultureInfo.InvariantCulture, $"{Recorder.GetStepName(step)} {_gpuTimer.Average(step):F3} ms\n");
        for (int child = 0; child < Recorder.StepCount; child++)
        {
            if (Recorder.GetStepParent(child) == step)
            {
                AppendGpuStep(text, child, depth + 1);
            }
        }
    }
}
