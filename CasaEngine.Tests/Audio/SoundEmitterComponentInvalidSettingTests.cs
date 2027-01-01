using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using CasaEngine.Tests.Serialization;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>One badly written setting of a sound emitter takes its default; the rest of the component is read.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SoundEmitterComponentInvalidSettingTests
{
    [Fact]
    public void ABadlyWrittenSetting_TakesItsDefault_AndTheRestIsRead()
    {
        var entity = new Entity { Name = "Radio" };
        entity.AddComponent(new SoundEmitterComponent { PitchOverride = 0.5f });
        var document = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, document);
        JObject node = document.DescendantsAndSelf().OfType<JObject>().Single(candidate => candidate.ContainsKey("sound_asset_id"));
        node["sound_asset_id"] = "not a guid";
        node["play_on_start"] = "no idea";
        node["bus_name"] = new JObject();
        node["volume_override"] = "loud";
        node["is_looped_override"] = "maybe";
        var reloaded = new Entity();

        reloaded.Load(document);

        var component = Assert.IsType<SoundEmitterComponent>(Assert.Single(reloaded.Components, x => x is SoundEmitterComponent));
        Assert.Equal(Guid.Empty, component.SoundAssetId);
        Assert.Equal(new SoundEmitterComponent().PlayOnStart, component.PlayOnStart);
        Assert.Equal(string.Empty, component.BusName);
        Assert.Equal(1f, component.VolumeOverride);
        Assert.Equal(0.5f, component.PitchOverride);
        Assert.Null(component.IsLoopedOverride);
    }
}
