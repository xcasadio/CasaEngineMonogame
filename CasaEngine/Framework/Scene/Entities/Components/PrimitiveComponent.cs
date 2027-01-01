
using System.ComponentModel;
using CasaEngine.Framework.Rendering;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

//Primitive Components (class UPrimitiveComponent, a child of USceneComponent) are Scene Components with geometric representation, 
//which is generally used to render visual elements or to collide or overlap with physical objects.
//This includes Static or skeletal meshes, sprites or billboards, and particle systems as well as box, capsule, and sphere collision volumes. 
public abstract class PrimitiveComponent : SceneComponent
{
    //geometric representation
    //physics object

    public bool CastShadows { get; set; } = true;

    public bool ReceiveShadows { get; set; } = true;

    /// <summary>
    /// The lighting layers of this model (ADR-0608): it receives the lights that share at least one with it. A model taken off the
    /// first layer leaves the lights that set no layer, the sun included. The layers change neither its ambient nor the shadow it casts.
    /// </summary>
    [Category("Rendering"), DisplayName("Lighting Layers"), DefaultValue(LightingLayers.Default)]
    public LightingLayers LightingLayers { get; set; } = LightingLayers.Default;

    /// <summary>What this component decides of the light it receives, for its submission to a renderer.</summary>
    internal ModelLighting Lighting => new(LightingLayers);

    protected PrimitiveComponent()
    {

    }

    protected PrimitiveComponent(PrimitiveComponent other) : base(other)
    {
        CastShadows = other.CastShadows;
        ReceiveShadows = other.ReceiveShadows;
        LightingLayers = other.LightingLayers;
    }

    protected override void InitializePrivate()
    {
        base.InitializePrivate();
    }

    public override void Draw(float elapsedTime)
    {
        base.Draw(elapsedTime);
    }

    /// <summary>
    /// How much the camera occluder of the owning entity takes this primitive away in the view being drawn (ADR-0394): 0 when
    /// the entity has none or it does not give way, 1 when its meshes leave the colour and depth passes.
    /// </summary>
    internal float GetCameraOcclusion()
    {
        CameraOccluderComponent occluder = Owner?.CameraOccluder;
        return occluder == null ? 0f : 1f - occluder.CurrentViewVisibility;
    }

    public override void Load(JObject element)
    {
        base.Load(element);
        CastShadows = element["cast_shadows"]?.Value<bool>() ?? true;
        ReceiveShadows = element["receive_shadows"]?.Value<bool>() ?? true;
        LightingLayers = LightingLayersText.Read(element, $"component '{Name}'");
    }

}