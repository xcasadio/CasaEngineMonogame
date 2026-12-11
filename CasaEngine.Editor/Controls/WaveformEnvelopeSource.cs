using System;
using CasaEngine.EditorServices.Audio;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The columns of the drawing of a file for <see cref="AudioEnvelopeControl"/>: a linear scale, the lowest sample below the axis
/// and the highest above it (a column that does not cross zero is drawn from the axis), no inner band.
/// </summary>
internal sealed class WaveformEnvelopeSource : IAudioEnvelopeSource
{
    public AudioWaveform Waveform { get; set; }

    public int ColumnCount => Waveform?.ColumnCount ?? 0;

    public void GetColumn(int index, out float lower, out float upper, out float inner)
    {
        AudioWaveform waveform = Waveform;
        if (waveform == null || (uint)index >= (uint)waveform.ColumnCount)
        {
            lower = 0f;
            upper = 0f;
            inner = 0f;
            return;
        }

        lower = Math.Min(waveform.GetMinimum(index), 0f);
        upper = Math.Max(waveform.GetMaximum(index), 0f);
        inner = 0f;
    }
}
