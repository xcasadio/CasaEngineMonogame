
using CasaEngine.Core.Math;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities;

public class EntityReference
{
    private JObject _nodeToLoad;

    // The enabled state of a placed instance, which replaces the one of its asset (ADR-0583).
    private bool _isEnabled = true;

    //if id = Guid.Empty => no reference, the world save the entire entity
    public Guid AssetId { get; set; } = Guid.Empty;
    public string Name { get; set; }
    public LocalTransform InitialLocalTransform { get; private set; } = new();
    public Entity Entity { get; internal set; }

    public void Load(JObject element)
    {
        AssetId = element.ReadRequired("asset_id", "entity reference", JsonHelper.GetGuid);

        if (AssetId == Guid.Empty)
        {
            _nodeToLoad = element.ReadRequired("entity", "entity reference with an empty asset_id", static token => (JObject)token);
        }
        else
        {
            var owner = $"entity reference to the asset {AssetId}";
            Name = element.ReadOptionalText("name", owner, string.Empty);
            // Absent is the normal case, so it gives no warning.
            _isEnabled = !element.ContainsKey("is_enabled") || element.ReadRequired("is_enabled", owner, JsonHelper.GetBoolean);

            var initialLocalTransformNodeName = "initial_local_transform";
            if (element.ContainsKey("initial_coordinates"))
            {
                initialLocalTransformNodeName = "initial_coordinates";
            }

            InitialLocalTransform = element.ReadOptional(initialLocalTransformNodeName, owner, JsonHelper.GetLocalTransform, InitialLocalTransform);
        }
    }

    public void Load(AssetContentManager assetContentManager)
    {
        if (Entity != null)
        {
            return;
        }

        if (AssetId == Guid.Empty)
        {
            // ADR-0037: an inline entity has no asset id, so it is deserialized directly instead of
            // going through the asset manager (P4).
            var entity = new Entity();
            entity.Load(_nodeToLoad);
            Entity = entity;
        }
        else
        {
            Entity = assetContentManager.LoadCopy<Entity>(AssetId).Clone();

            //the reference name identifies this instance in the world; an empty reference name keeps the asset name
            if (!string.IsNullOrEmpty(Name))
            {
                Entity.Name = Name;
            }

            Entity.RootComponent?.CopyLocalTransformFrom(InitialLocalTransform);
            Entity.IsEnabled = _isEnabled;
        }
    }

    public static EntityReference CreateFromAssetInfo(AssetInfo assetInfo, AssetContentManager assetContentManager)
    {
        var entityReference = new EntityReference();
        entityReference.AssetId = assetInfo.Id;
        entityReference.Name = assetInfo.Name;
        entityReference.Entity = assetContentManager.LoadCopy<Entity>(assetInfo.Id).Clone();

        if (entityReference.Entity.RootComponent != null)
        {
            entityReference.Entity.RootComponent.CopyLocalTransformFrom(entityReference.InitialLocalTransform);
        }

        return entityReference;
    }

}