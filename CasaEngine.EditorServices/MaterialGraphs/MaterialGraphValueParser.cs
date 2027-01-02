using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Materials.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>Reads a value given by hand to a graph, in the form its file writes it.</summary>
public static class MaterialGraphValueParser
{
    public static bool TryParse(MaterialPropertyType type, JToken token, out MaterialValue value, out string reason)
        => MaterialValueJsonSerializer.TryLoad(type, token, out value, out reason);
}
