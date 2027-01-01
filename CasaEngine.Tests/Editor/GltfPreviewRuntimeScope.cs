using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// What a game does with the fixture of <see cref="GltfPreviewFixture"/> (ADR-0290): a project folder with the <c>.glb</c> and a
/// <c>.model</c> that names it, both in the catalog of an asset manager with the loaders of the engine, and a world whose game holds
/// that manager. Entities are attached to the world as a game attaches them.
/// </summary>
internal sealed class GltfPreviewRuntimeScope : IDisposable
{
    public static readonly Guid GlbId = Guid.Parse("6a1f2c3d-0000-4000-8000-000000000286");

    public static readonly Guid ModelId = Guid.Parse("6a1f2c3d-0000-4000-8000-000000001286");

    private const string GlbFile = "quad.glb";
    private const string ModelFile = "quad.model";

    private readonly string _folder;
    private readonly Dictionary<Guid, AssetInfo> _infos;

    public GltfPreviewRuntimeScope(GraphicsDevice device, bool unlit = false)
    {
        _folder = GltfPreviewFixture.NewFolder();
        GltfPreviewFixture.WriteGlb(GlbFullPath, unlit);
        File.WriteAllText(Path.Combine(_folder, ModelFile), $$"""
            {
              "id": "{{ModelId}}",
              "name": "quad-model",
              "geometry_asset_id": "{{GlbId}}"
            }
            """);

        _infos = new Dictionary<Guid, AssetInfo>
        {
            [GlbId] = new AssetInfo(GlbId) { Name = "quad", FileName = GlbFile },
            [ModelId] = new AssetInfo(ModelId) { Name = "quad-model", FileName = ModelFile },
        };

        Content = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _folder, id => _infos.GetValueOrDefault(id)),
        };
        if (device != null)
        {
            Content.Initialize(device);
        }

        AssetLoaderRegistry.RegisterLoaders(Content);

        Game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var componentsField = typeof(Microsoft.Xna.Framework.Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!;
        componentsField.SetValue(Game, new Microsoft.Xna.Framework.GameComponentCollection());
        SetBackingField(Game, nameof(CasaEngineGame.AssetContentManager), Content);

        World = new World();
        SetBackingField(World, nameof(World.Game), Game);
    }

    public string GlbFullPath => Path.Combine(_folder, GlbFile);

    public AssetContentManager Content { get; }

    /// <summary>A game that is never run: it only carries the asset manager and the game components the entities look up.</summary>
    public CasaEngineGame Game { get; }

    public World World { get; }

    public Guid SaveEntity(Entity entity)
    {
        var id = Guid.NewGuid();
        string fileName = $"entity-{id:N}.entity";
        var document = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, document);
        File.WriteAllText(Path.Combine(_folder, fileName), document.ToString());
        _infos[id] = new AssetInfo(id) { Name = entity.Name, FileName = fileName };
        return id;
    }

    /// <summary>Attaches <paramref name="component"/> as the root of a new entity of <see cref="World"/>.</summary>
    public Entity Attach(SkinnedMeshComponent component)
    {
        var entity = new Entity { RootComponent = component };
        entity.InitializeWithWorld(World);
        return entity;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void SetBackingField(object instance, string propertyName, object value)
    {
        var field = instance.GetType().GetField($"<{propertyName}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(instance, value);
    }
}
