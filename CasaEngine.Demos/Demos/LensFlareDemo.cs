using System;
using System.Collections.Generic;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A sun drawn as a lens flare (ADR-0186): an entity whose root is a <see cref="LensFlareComponent"/> relative to the
/// camera, so its position is a direction from the camera of the view, and four elements on the soft round sprite of the
/// demo content, from the sun to the opposite side of the centre of the view. The camera sweeps slowly from side to side
/// so the flare crosses the view; once the camera is moved with the mouse the sweep stops and the flare follows the
/// orbit. The flare is occluded (ADR-0187): a block stands in front of the sun, and the flare fades out while the sweep
/// holds the sun behind it.
/// <para/>
/// Types to look at: <see cref="LensFlareComponent"/> (the settings of the flare), <see cref="LensFlareElement"/> (one
/// sprite on the line from the source to the centre) and <c>LensFlareRendererComponent</c>, which draws them after the
/// tone curve and before the interface.
/// </summary>
public sealed class LensFlareDemo : Demo
{
    // Id of the soft round sprite in the demo's asset catalogue (Textures\soft_particle.texture in AssetInfos.json).
    private static readonly Guid SoftParticleTextureAssetId = new("2af8c1e7-8d4e-4a87-b146-8b84d888fff2");

    // The sun: an offset from the camera, up and to the left of the first framing, within the far plane.
    private static readonly Vector3 SunOffset = new(-105.0f, 75.0f, -300.0f);

    private static readonly Vector3 CameraPosition = new(0.0f, 2.0f, 8.0f);
    private static readonly Vector3 CameraTarget = new(0.0f, 1.0f, 0.0f);

    // The block that hides the sun: its size, and its distance from the first camera position along the direction of the sun.
    // Close to the camera, so that the sweep moves the camera enough, against the block, to bring the sun out from behind it.
    private static readonly Vector3 BlockSize = new(2.5f, 2.5f, 0.5f);
    private const float BlockDistance = 10.0f;

    // The sweep: the yaw of the orbit swings by this angle on each side, over this period.
    private const float SweepAmplitude = 0.35f;
    private const float SweepPeriodSeconds = 10.0f;

    private OrbitCameraComponent _orbit;
    private float _sweepBaseYaw;
    private float _sweepYaw;
    private float _sweepTime;
    private bool _sweeping;

    public override string Title => "Lens flare demo";

    public override string Description =>
        "A sun drawn as a lens flare: additive sprites on the line from the sun to the centre of the view, placed from " +
        "the camera, hidden by the geometry of the scene through an occlusion query.";

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The camera sweeps from side to side: the flare elements slide along the line through the centre of the view.",
        "A block hangs in front of the sun: when the sweep brings the sun behind it, the flare fades out, and back in once the sun is clear.",
        "Orbit with the mouse to stop the sweep; turn away from the sun and the flare is gone.",
    };

    public override string DocumentationPath => "docs/engine/lens-flare-component.md";

    public override void Initialize(CasaEngineGame game)
    {
        var world = game.GameManager.CurrentWorld;

        AddGround(game);
        AddBlock(game);
        world.AddEntity(new Entity { Name = "Sun", RootComponent = CreateSunFlare() });
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, CameraPosition, CameraTarget);

        _orbit = camera.Owner?.GetComponent<OrbitCameraComponent>();
        _sweeping = _orbit != null;
        _sweepBaseYaw = _orbit?.Yaw ?? 0.0f;
        _sweepYaw = _sweepBaseYaw;
        _sweepTime = 0.0f;
    }

    public override void Update(GameTime gameTime)
    {
        if (!_sweeping || _orbit == null)
        {
            return;
        }

        // A yaw that is not the one the sweep set means the player moved the camera: the orbit is theirs from now on.
        if (_orbit.Yaw != _sweepYaw)
        {
            _sweeping = false;
            return;
        }

        _sweepTime += (float)gameTime.ElapsedGameTime.TotalSeconds;
        _sweepYaw = _sweepBaseYaw + SweepAmplitude * MathF.Sin(_sweepTime * MathHelper.TwoPi / SweepPeriodSeconds);
        _orbit.Yaw = _sweepYaw;
    }

    public override void Clean()
    {
        _orbit = null;
        _sweeping = false;
        _sweepTime = 0.0f;
    }

    private static LensFlareComponent CreateSunFlare()
    {
        // CameraRelative: LocalPosition is an offset from the camera of the view, so the sun stays at the same place in the
        // sky wherever the camera goes. EdgeFadeStart makes the elements that fade disappear as the sun leaves the view;
        // the sun itself does not fade.
        var flare = new LensFlareComponent
        {
            CameraRelative = true,
            LocalPosition = SunOffset,
            EdgeFadeStart = 1.0f / 1.75f,
            Occlusion = true,
        };

        flare.Elements.Add(Element(position: 1.0f, scale: 0.9f, new Color(255, 244, 214, 255), fades: false));
        flare.Elements.Add(Element(position: 0.55f, scale: 0.18f, new Color(150, 200, 255, 110), fades: true));
        flare.Elements.Add(Element(position: -0.15f, scale: 0.3f, new Color(255, 190, 120, 90), fades: true));
        flare.Elements.Add(Element(position: -0.6f, scale: 0.12f, new Color(170, 255, 190, 130), fades: true));
        return flare;
    }

    private static LensFlareElement Element(float position, float scale, Color color, bool fades)
    {
        return new LensFlareElement
        {
            TextureAssetId = SoftParticleTextureAssetId,
            Position = position,
            Scale = scale,
            Color = color,
            FadesAtScreenEdge = fades,
        };
    }

    private static void AddGround(CasaEngineGame game)
    {
        // A plain lit box, dark so the additive sprites stand out.
        var entity = new Entity { Name = "lens flare demo ground" };
        var meshComponent = new StaticModelComponent();
        entity.RootComponent = meshComponent;
        meshComponent.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(20.0f, 0.1f, 20.0f));
        meshComponent.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        meshComponent.StaticModel.Meshes[0].Material = new LitDiffuseMaterial
        {
            DiffuseColor = new Color(52, 60, 70),
            AmbientColor = new Vector3(0.2f, 0.22f, 0.25f),
            SpecularColor = Vector3.Zero,
        };
        meshComponent.LocalPosition = new Vector3(0.0f, -0.1f, 0.0f);
        game.GameManager.CurrentWorld.AddEntity(entity);
    }

    private static void AddBlock(CasaEngineGame game)
    {
        // An opaque lit box, so it writes depth: the occlusion query of the flare counts the pixels of the sun's test square
        // that it leaves visible. It stands on the line from the camera of the first framing to the sun; as the camera
        // sweeps, the sun goes behind it, then out from behind it.
        var entity = new Entity { Name = "lens flare demo block" };
        var meshComponent = new StaticModelComponent();
        entity.RootComponent = meshComponent;
        meshComponent.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(BlockSize.X, BlockSize.Y, BlockSize.Z));
        meshComponent.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        meshComponent.StaticModel.Meshes[0].Material = new LitDiffuseMaterial
        {
            DiffuseColor = new Color(190, 120, 70),
            AmbientColor = new Vector3(0.35f, 0.3f, 0.25f),
            SpecularColor = Vector3.Zero,
        };
        meshComponent.LocalPosition = CameraPosition + Vector3.Normalize(SunOffset) * BlockDistance;
        game.GameManager.CurrentWorld.AddEntity(entity);
    }
}
