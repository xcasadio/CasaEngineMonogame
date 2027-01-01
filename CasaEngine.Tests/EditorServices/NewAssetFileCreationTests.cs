using CasaEngine.Editor;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>The sound, mixer, particle and gameplay mode assets that the Content Browser creates own their file before they write it.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class NewAssetFileCreationTests
{
    private delegate bool Creation(string folderPath, out string fullPath, out string relativePath, out string errorMessage);

    [Theory]
    [InlineData("sound", "NewSound")]
    [InlineData("mixer", "NewAudioMixer")]
    [InlineData("particle", "NewParticleEffect")]
    [InlineData("gameplayMode", "NewGameplayMode")]
    [InlineData("textureFlipbooks", "NewTextureFlipbooks")]
    public void Creation_ReservesTheFile_BeforeAnythingElseCanTakeIt(string kind, string name)
    {
        WithProject(directory =>
        {
            bool? reserved = null;
            void OnAdded(object? sender, AssetInfo info) => reserved = File.Exists(Path.Combine(directory, info.FileName));
            EditorAssetCatalogService.AssetAdded += OnAdded;
            try
            {
                Assert.True(Create(kind)(directory, out string fullPath, out _, out _));
                Assert.Equal(name, Path.GetFileNameWithoutExtension(fullPath));
                Assert.True(new FileInfo(fullPath).Length > 0);
            }
            finally
            {
                EditorAssetCatalogService.AssetAdded -= OnAdded;
            }

            Assert.True(reserved);
        });
    }

    [Theory]
    [InlineData("sound", "NewSound")]
    [InlineData("mixer", "NewAudioMixer")]
    [InlineData("particle", "NewParticleEffect")]
    [InlineData("gameplayMode", "NewGameplayMode")]
    [InlineData("textureFlipbooks", "NewTextureFlipbooks")]
    public void Creation_WhoseFileIsHeldByAnotherProgram_LeavesNoEntry(string kind, string name)
    {
        WithProject(directory =>
        {
            FileStream? held = null;
            void OnAdded(object? sender, AssetInfo info)
                => held = new FileStream(Path.Combine(directory, info.FileName), FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read);
            EditorAssetCatalogService.AssetAdded += OnAdded;
            try
            {
                Assert.False(Create(kind)(directory, out _, out _, out string errorMessage));
                Assert.False(string.IsNullOrWhiteSpace(errorMessage));
            }
            finally
            {
                EditorAssetCatalogService.AssetAdded -= OnAdded;
                held?.Dispose();
            }

            Assert.DoesNotContain(name, File.ReadAllText(Path.Combine(directory, "AssetInfos.json")));
        });
    }

    private static Creation Create(string kind) => kind switch
    {
        "sound" => GameEditor.TryCreateSoundAssetInFolder,
        "mixer" => GameEditor.TryCreateAudioMixerAssetInFolder,
        "gameplayMode" => GameEditor.TryCreateGameplayModeAssetInFolder,
        "textureFlipbooks" => GameEditor.TryCreateTextureFlipbooksAssetInFolder,
        _ => GameEditor.TryCreateParticleAssetInFolder,
    };

    private static void WithProject(Action<string> test)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = directory;
            EditorAssetCatalogService.Clear();
            test(directory);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(directory, recursive: true);
        }
    }
}
