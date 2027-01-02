using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>A change of a particle parameter in progress in a play: what a SetParticleParameter action still owes.</summary>
internal sealed class CutsceneParticleRamp
{
    public CutsceneParticleRamp(ParticleSystemComponent component, string parameter, float to)
    {
        Component = component;
        Parameter = parameter;
        To = to;
    }

    public ParticleSystemComponent Component { get; }

    public string Parameter { get; }

    public float To { get; }

    /// <summary>True once the final value is written, or a later action has taken the parameter: nothing more is written.</summary>
    public bool IsDone { get; set; }

    public void Finish()
    {
        if (!IsDone)
        {
            IsDone = true;
            Component.SetParameter(Parameter, To);
        }
    }
}
