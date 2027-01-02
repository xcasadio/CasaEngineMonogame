using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Textures;
using CasaEngine.EditorServices.StaticModels;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// Every asset document writes to the path the catalog gives its asset now, not to the one it was opened from
/// (<c>OpenAssetFile</c>). The sprite and audio mixer documents have their own tests; the entity document needs the hosted
/// editor runtime and is not covered here. The catalog, the project path and the history are global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class OpenAssetPathFollowTests : IDisposable
{
    private const string ContextId = "open-asset-path-follow-tests";

    private static readonly EditorHistoryContextKind[] ContextKinds =
    {
        EditorHistoryContextKind.Animation2d,
        EditorHistoryContextKind.Cutscene,
        EditorHistoryContextKind.Material,
        EditorHistoryContextKind.Particle,
        EditorHistoryContextKind.Sound,
        EditorHistoryContextKind.StaticModel,
        EditorHistoryContextKind.Texture,
        EditorHistoryContextKind.VisualEffect,
    };

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-open-asset-path-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _assetId = Guid.NewGuid();
    private IDisposable? _panel;

    public OpenAssetPathFollowTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
        ForgetContexts();
    }

    public void Dispose()
    {
        _panel?.Dispose();
        ForgetContexts();
        EditorHistoryService.Current.Deactivate();
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    [Theory]
    [InlineData("animation2d")]
    [InlineData("cutscene")]
    [InlineData("material")]
    [InlineData("particle")]
    [InlineData("sound")]
    [InlineData("staticModel")]
    [InlineData("texture")]
    [InlineData("vfx")]
    public void A_Moved_Asset_Is_Saved_To_Its_New_Path_And_The_File_That_Took_The_Old_One_Is_Left_Alone(string extension)
    {
        string oldPath = Path.Combine(_projectDirectory, "a." + extension);
        string newPath = Path.Combine(_projectDirectory, "a_2." + extension);
        var save = Open(extension, "a." + extension, oldPath);

        AssetCatalog.RemoveInternal(_assetId, out _);
        AssetCatalog.AddInternal(Guid.NewGuid(), "other", "a." + extension);
        AssetCatalog.AddInternal(_assetId, "a", "a_2." + extension);
        File.WriteAllText(oldPath, "another file");

        var (saved, error) = save();

        Assert.True(saved, error);
        Assert.Equal("another file", File.ReadAllText(oldPath));
        Assert.True(File.Exists(newPath), $"'{newPath}' was not written.");
    }

    [Theory]
    [InlineData("animation2d")]
    [InlineData("cutscene")]
    [InlineData("material")]
    [InlineData("particle")]
    [InlineData("sound")]
    [InlineData("staticModel")]
    [InlineData("texture")]
    [InlineData("vfx")]
    public void A_Deleted_Asset_Is_Not_Written_Back_To_Its_Old_Path(string extension)
    {
        string path = Path.Combine(_projectDirectory, "a." + extension);
        var save = Open(extension, "a." + extension, path);

        AssetCatalog.RemoveInternal(_assetId, out _);
        File.Delete(path);

        var (saved, error) = save();

        Assert.False(saved);
        Assert.Contains("no longer in the project", error);
        Assert.False(File.Exists(path));
    }

    /// <summary>Opens a document of the kind on <paramref name="path"/>, listed in the catalog, and returns its save.</summary>
    private Func<(bool, string?)> Open(string extension, string relativePath, string path)
    {
        AssetCatalog.AddInternal(_assetId, "a", relativePath);
        var harness = ContentBrowserViewTestHarness.Create(900, 900);
        var window = harness.Window;

        switch (extension)
        {
            case "animation2d":
            {
                var panel = new Animation2dAssetInspectorPanel(window, null!, null!, null!);
                panel.SetHistoryContextId(ContextId);
                panel.CreateInspectorContent();
                panel.LoadAsset(new Animation2dData { Name = "walk" }, path);
                return () => (panel.TrySaveLoadedAsset(out var error, force: true), error);
            }

            case "cutscene":
            {
                var document = new JObject
                {
                    ["id"] = _assetId.ToString(),
                    ["name"] = "a",
                    ["type"] = "CutsceneAsset",
                    ["version"] = 2,
                    ["schema_version"] = 2,
                    ["root_action"] = new JObject { ["type"] = "Wait", ["seconds"] = 1.5 },
                };
                File.WriteAllText(path, document.ToString());
                Assert.True(CutsceneAssetInspectorPanel.TryLoadAsset(path, out var session));
                var panel = new CutsceneAssetInspectorPanel(window);
                _panel = panel;
                panel.SetHistoryContextId(ContextId);
                panel.LoadAsset(session!, path);

                // This document only writes when it is modified.
                EditorDirtyStateService.Current.MarkUnsaved(new EditorHistoryContext(EditorHistoryContextKind.Cutscene, ContextId));
                return () => (panel.TrySaveLoadedAsset(out var error), error);
            }

            case "material":
            {
                var panel = new MaterialAssetInspectorPanel(window);
                panel.CreateContent();
                panel.LoadAsset(new MaterialAsset("lit-diffuse") { Name = "Brick" }, path);
                return () => (panel.TrySaveLoadedAsset(out var error, force: true), error);
            }

            case "particle":
            {
                var panel = new ParticleAssetInspectorPanel(window);
                _panel = panel;
                panel.CreateContent();
                panel.LoadAsset(new ParticleEffectAsset { Name = "Fire", Emitters = { new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Flame" } } }, path);
                return () => (panel.TrySaveLoadedAsset(out var error, force: true), error);
            }

            case "sound":
            {
                var panel = new SoundAssetInspectorPanel(window);
                panel.LoadAsset(new SoundAsset { Name = "step", AudioFileAssetId = Guid.NewGuid() }, path);
                return () => (panel.TrySaveLoadedAsset(out var error), error);
            }

            case "staticModel":
            {
                var model = new StaticModel { Name = "Car" };
                Assert.True(EditorAssetJsonSerializer.TrySerialize(model, out JObject root));
                File.WriteAllText(path, root.ToString());
                Assert.True(StaticModelAssetDocumentPanel.TryLoadAsset(path, out StaticModelAssetDocument document, out var loadError), loadError);
                var panel = new StaticModelAssetDocumentPanel(window, null, null);
                panel.SetHistoryContextId(ContextId);
                panel.CreateInspectorContent();
                panel.LoadAsset(document, path);
                return () => (panel.TrySaveLoadedAsset(out var error), error);
            }

            case "texture":
            {
                File.WriteAllText(path, new JObject
                {
                    ["id"] = _assetId.ToString(),
                    ["name"] = "a",
                    ["texture_asset_id"] = Guid.NewGuid().ToString(),
                    ["sampler_state"] = new JObject
                    {
                        ["texture_filter"] = "Linear",
                        ["address_u"] = "Clamp",
                        ["address_v"] = "Clamp",
                        ["address_w"] = "Clamp",
                        ["border_color"] = new JObject { ["r"] = 0, ["g"] = 0, ["b"] = 0, ["a"] = 255 },
                        ["max_anisotropy"] = 4,
                        ["max_mip_level"] = 0,
                        ["mip_map_level_of_detail_bias"] = 0,
                        ["comparison_function"] = "Less",
                        ["filter_mode"] = "Default",
                    },
                }.ToString());
                Assert.True(TextureAssetDocumentPanel.TryLoadAsset(path, out TextureAssetDocument document, out var loadError), loadError);
                var panel = new TextureAssetDocumentPanel(window, null);
                panel.SetHistoryContextId(ContextId);
                panel.CreateInspectorContent();
                panel.LoadAsset(document, path);
                return () => (panel.TrySaveLoadedAsset(out var error), error);
            }

            default:
            {
                var panel = new VisualEffectAssetInspectorPanel(window, null, null);
                _panel = panel;
                panel.SetHistoryContextId(ContextId);
                panel.CreateInspectorContent();
                panel.LoadAsset(new VisualEffectAsset { Name = "impact", DurationSeconds = 1.0 }, path);
                return () => (panel.TrySaveLoadedAsset(out var error), error);
            }
        }
    }

    private static void ForgetContexts()
    {
        foreach (var kind in ContextKinds)
        {
            var context = new EditorHistoryContext(kind, ContextId);
            EditorHistoryService.Current.Remove(context);
            EditorDirtyStateService.Current.Remove(context);
        }
    }
}
