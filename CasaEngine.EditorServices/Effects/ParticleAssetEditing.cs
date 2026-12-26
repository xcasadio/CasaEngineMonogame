using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Effects;

internal static class ParticleAssetEditing
{
    // History must restore intermediate edits (e.g. Mesh before choosing its model)
    // without relaxing the reader used for assets on disk.
    internal static string Capture(ParticleEffectAsset asset)
    {
        var node = new JObject();
        ParticleEffectAssetJsonWriter.Save(asset, node, preserveEditorIds: true);
        return node.ToString(Formatting.None);
    }

    internal static ParticleEffectAsset Restore(string snapshot)
    {
        var asset = new ParticleEffectAsset();
        asset.Load(JsonHelper.ParseObject(snapshot), allowIncompleteConfiguration: true);
        return asset;
    }
}
