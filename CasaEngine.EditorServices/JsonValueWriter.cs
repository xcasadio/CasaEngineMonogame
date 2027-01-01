using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices;

/// <summary>The JSON nodes of the values the asset writers share.</summary>
internal static class JsonValueWriter
{
    public static JObject SaveVector3(Vector3 value)
        => new()
        {
            ["x"] = value.X,
            ["y"] = value.Y,
            ["z"] = value.Z,
        };

    public static JObject SaveColor(Color value)
        => new()
        {
            ["r"] = value.R,
            ["g"] = value.G,
            ["b"] = value.B,
            ["a"] = value.A,
        };
}
