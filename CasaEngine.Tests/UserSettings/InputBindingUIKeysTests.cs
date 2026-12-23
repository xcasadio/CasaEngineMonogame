using CasaEngine.EditorServices;
using CasaEngine.Engine;
using CasaEngine.Engine.Input;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UserSettings;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.UserSettings;

/// <summary>A player who exchanges buttons can always use the menus: the UI has its own copy of the mapping (ADR-0408).</summary>
// Mutates the asset catalog and the engine environment: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public class InputBindingUIKeysTests
{
    [Fact]
    public void AnExchange_ChangesNoButtonOfTheUI_EvenWhenBothReadTheSameFile()
    {
        string directory = Directory.CreateTempSubdirectory("casa-ui-keys-").FullName;
        string previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            EditorAssetCatalogService.Clear();
            var id = WriteMapping(directory);
            var assets = new AssetContentManager();
            AssetLoaderRegistry.RegisterLoaders(assets);

            // As CasaEngineGame loads the two mappings a project names.
            var players = new PlayerInputMappings(new InputMappingManager());
            players.Load(() => assets.LoadCopy<ButtonsMapping>(id));
            int cancels = 0;
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop(1024, 768);
            var ui = new UINavigationInput(desktop, assets.LoadCopy<ButtonsMapping>(id)) { CancelNotHandled = () => cancels++ };

            var declaration = new UserSettingsAsset();
            declaration.Add(UserSettingDefinition.InputBindings("keys", 1, new[] { "Submit", "Cancel" }));
            var settings = new UserSettingsService();
            settings.Start(declaration, null, null, players);
            settings.SwapButtons("keys", "Submit", "Cancel");
            Assert.Equal(Buttons.A, settings.GetButton("keys", "Cancel"));

            var now = TimeSpan.Zero;
            Press(Buttons.A);
            Assert.Equal(0, cancels);
            Press(Buttons.B);
            Assert.Equal(1, cancels);

            void Press(Buttons button)
            {
                ui.Update(now += TimeSpan.FromMilliseconds(16), _ => false);
                ui.Update(now += TimeSpan.FromMilliseconds(16), input => input.InputDevice == InputDevices.GamePad && input.GamePadButton == button);
            }
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(directory, recursive: true);
        }
    }

    private static Guid WriteMapping(string directory)
    {
        var mapping = new ButtonsMapping { Name = "same" };
        foreach (var (name, first, second) in new[]
                 {
                     ("Submit", new KeyButton(Keys.Z), new KeyButton(Buttons.A)),
                     ("Cancel", new KeyButton(Keys.X), new KeyButton(Buttons.B)),
                     ("NavigateUp", new KeyButton(Keys.Up), new KeyButton()),
                     ("NavigateDown", new KeyButton(Keys.Down), new KeyButton()),
                     ("NavigateLeft", new KeyButton(Keys.Left), new KeyButton()),
                     ("NavigateRight", new KeyButton(Keys.Right), new KeyButton()),
                 })
        {
            mapping.Buttons.Add(new InputMapping { Name = name, KeyButton = first, AlternativeKeyButton = second });
        }

        Assert.True(EditorAssetJsonSerializer.TrySerialize(mapping, out var document));
        File.WriteAllText(Path.Combine(directory, "same.buttonsMapping"), document.ToString());
        EditorAssetCatalogService.Add(new AssetInfo(mapping.Id)
        {
            Name = "same",
            FileName = "same.buttonsMapping",
            AssetType = AssetInfo.InferAssetType("same.buttonsMapping"),
        });
        return mapping.Id;
    }
}
