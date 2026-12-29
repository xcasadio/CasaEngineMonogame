
using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Sprites;

public class Socket
{
    public string Name;
    public Point Position;

    public void Load(JObject JObject)
    {
        const string owner = "socket";
        Name = JObject.ReadRequired("name", owner, JsonHelper.GetString);
        Position = JObject.ReadRequired("position", owner, JsonHelper.GetPoint);
    }

}