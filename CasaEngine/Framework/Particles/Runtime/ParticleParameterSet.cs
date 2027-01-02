using CasaEngine.Framework.Particles.Authoring;

namespace CasaEngine.Framework.Particles.Runtime;

/// <summary>
/// The values of the parameters of one instance of an effect (ADR-0657), in the order the effect declares them. Allocates only
/// when it is built.
/// </summary>
internal sealed class ParticleParameterSet
{
    private readonly ParticleParameter[] _parameters;
    private readonly ParticleParameterValue[] _values;

    public ParticleParameterSet(ParticleEffectAsset asset)
    {
        _parameters = asset.Parameters.ToArray();
        _values = new ParticleParameterValue[_parameters.Length];
        for (int index = 0; index < _parameters.Length; index++)
        {
            _values[index] = ParticleParameterValue.DefaultOf(_parameters[index]);
        }
    }

    public int Count => _parameters.Length;

    public string NameAt(int index) => _parameters[index].Name;

    public ref readonly ParticleParameterValue this[int index] => ref _values[index];

    /// <summary>The place of the parameter of that name, or -1.</summary>
    public int IndexOf(string name)
    {
        for (int index = 0; index < _parameters.Length; index++)
        {
            if (string.Equals(_parameters[index].Name, name, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>False when there is no parameter of that name and type; a number is brought back between its limits.</summary>
    public bool TrySet(string name, in ParticleParameterValue value)
    {
        int index = IndexOf(name);
        if (index < 0 || _parameters[index].Type != value.Type)
        {
            return false;
        }

        _values[index] = value.Type == ParticleParameterType.Number
            ? ParticleParameterValue.From(_parameters[index].Limit(value.Number))
            : value;
        return true;
    }

    public bool TryGet(string name, ParticleParameterType type, out ParticleParameterValue value)
    {
        int index = IndexOf(name);
        if (index < 0 || _parameters[index].Type != type)
        {
            value = default;
            return false;
        }

        value = _values[index];
        return true;
    }

    public void SetDefault(int index) => _values[index] = ParticleParameterValue.DefaultOf(_parameters[index]);
}
