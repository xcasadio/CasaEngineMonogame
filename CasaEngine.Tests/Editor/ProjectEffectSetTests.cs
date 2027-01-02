using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Shaders;
using CasaEngine.Tests.Assets;
using CasaEngine.Tests.Rendering;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0297, decisions D6 and D6b: the logic of <see cref="EditorProjectEffectService"/> that needs no window, on a copy of
/// <c>Projects/SourceEffectSample</c>. The editor compiles a stale source effect when the project opens, finds the effects a
/// changed file belongs to, replaces the shared instance after a good compilation, and keeps a hold on the last good instance
/// so that a failed compilation followed by a world change still gives the last good effect.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class ProjectEffectSetTests
{
    [Fact]
    public void OnlyTheEffectSourcesOfTheCatalogue_AreTracked()
    {
        var infos = new[]
        {
            new AssetInfo(Guid.NewGuid()) { Name = "source", FileName = @"Effects\Ripple.fx" },
            new AssetInfo(Guid.NewGuid()) { Name = "compiled", FileName = "Effects/Swirl.mgfxc" },
            new AssetInfo(Guid.NewGuid()) { Name = "include", FileName = "Effects/Ripple.fxh" },
            new AssetInfo(Guid.NewGuid()) { Name = "world", FileName = "EffectWorld.world" },
        };

        using var set = new ProjectEffectSet(new AssetContentManager(), Path.GetTempPath(), infos, null);

        ProjectEffectSet.Entry entry = Assert.Single(set.Entries);
        Assert.Equal(infos[0].Id, entry.Id);
        Assert.Equal("Effects/Ripple.fx", entry.SourceRelativePath);
    }

    [Fact]
    public void AChangedFile_AffectsTheEffectsWhoseSourceOrListedIncludeItIs()
    {
        var ripple = new AssetInfo(Guid.NewGuid()) { Name = "ripple", FileName = @"Effects\Ripple.fx" };
        var other = new AssetInfo(Guid.NewGuid()) { Name = "other", FileName = "Other/Other.fx" };
        using var set = new ProjectEffectSet(new AssetContentManager(), Path.GetTempPath(), new[] { ripple, other }, null);
        set.Entries[0].Sources = new[] { "Effects/Ripple.fx", "Effects/Ripple.fxh" };
        var affected = new List<ProjectEffectSet.Entry>();

        set.CollectAffected(@"Effects\Ripple.fxh", affected);
        set.CollectAffected("effects/ripple.fx", affected);
        Assert.Equal(new[] { set.Entries[0] }, affected);

        affected.Clear();
        set.CollectAffected("Other/Other.fx", affected);
        Assert.Equal(new[] { set.Entries[1] }, affected);

        affected.Clear();
        set.CollectAffected("Effects/Unrelated.fxh", affected);
        Assert.Empty(affected);
    }

    [Fact]
    public void Synchronize_FollowsTheEffectsAddedToAndRemovedFromTheCatalogue()
    {
        var ripple = new AssetInfo(Guid.NewGuid()) { Name = "ripple", FileName = "Effects/Ripple.fx" };
        var added = new AssetInfo(Guid.NewGuid()) { Name = "added", FileName = "Effects/Added.fx" };
        using var set = new ProjectEffectSet(new AssetContentManager(), Path.GetTempPath(), new[] { ripple }, null);
        ProjectEffectSet.Entry first = set.Entries[0];
        var news = new List<ProjectEffectSet.Entry>();

        set.Synchronize(new[] { ripple, added }, news);

        Assert.Equal(added.Id, Assert.Single(news).Id);
        Assert.Equal(2, set.Entries.Count);
        Assert.Same(first, set.Entries[0]);

        news.Clear();
        set.Synchronize(new[] { added }, news);

        Assert.Empty(news);
        Assert.Equal(added.Id, Assert.Single(set.Entries).Id);
        Assert.False(set.Contains(first));
    }

    [GpuFact]
    public void TheService_CompilesAnAddedEffect_HandsOverTheDefinitions_AndForgetsARemovedEffect()
    {
        string root = SourceEffectSampleCopy.Create();
        string previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                // The catalogue of the project as opened is empty: the effect is added afterwards, as an import does.
                AssetCatalog.ClearInternal();
                EngineEnvironment.ProjectPath = root;
                AssetContentManager manager = EffectSourceLoaderGpuTests.NewManager(GpuDeviceHost.Instance.GraphicsDevice, root);
                var definitions = new List<Guid>();
                using var service = new EditorProjectEffectService(() => manager, definitions.Add);
                service.Reconfigure();

                string cachePath = ProjectEffectCache.GetCachePath(root, "Effects/Ripple.fx");
                EditorAssetCatalogService.Add(SourceEffectSampleCopy.EffectId, "ripple", "Effects/Ripple.fx");
                Guid definitionId = Guid.NewGuid();
                EditorAssetCatalogService.Add(definitionId, "shield", "shield.matdef");
                PumpUntil(service, () => File.Exists(cachePath));

                Assert.True(File.Exists(cachePath));
                Assert.Equal(new[] { definitionId }, definitions);

                // A save of the definition file hands it over again.
                definitions.Clear();
                File.WriteAllText(Path.Combine(root, "shield.matdef"), "{}");
                PumpUntil(service, () => definitions.Count > 0);
                Assert.Equal(definitionId, definitions[0]);

                Assert.True(EditorAssetCatalogService.TryRemoveEntry(SourceEffectSampleCopy.EffectId, out _));
                File.Delete(cachePath);
                File.Delete(Path.Combine(root, "Effects", "Ripple.fx"));
                var until = Environment.TickCount64 + 1000;
                PumpUntil(service, () => Environment.TickCount64 > until);
                Assert.False(File.Exists(cachePath));
            });
        }
        finally
        {
            AssetCatalog.ClearInternal();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(root, true);
        }
    }

    // One editor frame at a time, as the editor calls it, until the condition holds or the time is up.
    private static void PumpUntil(EditorProjectEffectService service, Func<bool> condition)
    {
        long end = Environment.TickCount64 + 30_000;
        while (!condition() && Environment.TickCount64 < end)
        {
            service.ProcessPendingChanges();
            Thread.Sleep(20);
        }

        service.ProcessPendingChanges();
    }

    [Theory]
    [InlineData("Effects/Ripple.fx", false)]
    [InlineData("Ripple.fx", false)]
    [InlineData(".cache/effects/Effects/Ripple.fx", true)]
    [InlineData(".casaeditor/Ripple.fx", true)]
    [InlineData("bin/Debug/Ripple.fx", true)]
    [InlineData("obj/Ripple.fxh", true)]
    [InlineData("Effects/bin/Ripple.fx", false)]
    public void TheWatcher_SkipsTheDerivedAndBuildFolders(string relativePath, bool excluded)
    {
        Assert.Equal(excluded, EditorProjectEffectService.IsUnderExcludedFolder(relativePath));
    }

    [Theory]
    [InlineData("Effects/Ripple.fx", true)]
    [InlineData("Effects/Ripple.FXH", true)]
    [InlineData("Effects/Ripple.fx.cfx", false)]
    [InlineData("Effects/Ripple.mgfxc", false)]
    [InlineData("Materials/Shield.matdef", false)]
    public void TheWatcher_FollowsTheEffectSourcesAndIncludes(string path, bool watched)
    {
        Assert.Equal(watched, EditorProjectEffectService.IsWatchedEffectFile(path));
    }

    [GpuFact]
    public void AFailedCompilation_KeepsTheLastGoodEffect_ThroughAWorldChange_UntilTheHoldIsGivenBack()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                AssetContentManager manager = EffectSourceLoaderGpuTests.NewManager(GpuDeviceHost.Instance.GraphicsDevice, root);
                var messages = new List<(LogVerbosity Verbosity, string Message)>();
                var set = new ProjectEffectSet(manager, root, Catalogue(root), (verbosity, message) => messages.Add((verbosity, message)));
                ProjectEffectSet.Entry entry = Assert.Single(set.Entries);

                // The project opens: the stale effect is compiled and its last good instance is held.
                set.CompileStaleAndAcquire();
                string cachePath = ProjectEffectCache.GetCachePath(root, "Effects/Ripple.fx");
                Assert.True(File.Exists(cachePath));
                Assert.Equal(new[] { "Effects/Ripple.fx", "Effects/Ripple.fxh" }, entry.Sources);
                Assert.NotNull(entry.LastGood);
                Effect good = entry.LastGood.Asset;
                Assert.Contains(messages, m => m.Verbosity == LogVerbosity.Info && m.Message.Contains("compiled to"));

                // A syntax error: the compilation fails, the derived file and the hold do not change.
                byte[] goodBytes = File.ReadAllBytes(cachePath);
                string sourcePath = Path.Combine(root, "Effects", "Ripple.fx");
                File.WriteAllText(sourcePath, File.ReadAllText(sourcePath).Replace("return float4(scene.rgb, 1.0f);", "return float4(scene.rgb, 1.0f)"));
                messages.Clear();

                Assert.False(set.Apply(entry, set.Compile(entry)));

                Assert.Equal(goodBytes, File.ReadAllBytes(cachePath));
                Assert.Same(good, entry.LastGood.Asset);
                Assert.Contains(messages, m => m.Verbosity == LogVerbosity.Error && m.Message.Contains("Ripple.fx("));

                // A world change frees what nobody holds, then the next world acquires the effect: still the last good one.
                manager.CollectUnreferenced();
                using (AssetHandle<Effect> acquired = manager.Acquire<Effect>(SourceEffectSampleCopy.EffectId))
                {
                    Assert.Same(good, acquired.Asset);
                }

                // Once the hold is given back, a load from disk refuses the stale derived file (D4).
                set.Dispose();
                manager.CollectUnreferenced();
                var error = Assert.Throws<InvalidOperationException>(() => manager.Acquire<Effect>(SourceEffectSampleCopy.EffectId));
                Assert.Contains("it is stale: 'Effects/Ripple.fx' changed since it was compiled", error.Message);
            });
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [GpuFact]
    public void AGoodCompilationAfterAnIncludeChange_ReplacesTheSharedInstance_AndMovesTheHold()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                AssetContentManager manager = EffectSourceLoaderGpuTests.NewManager(GpuDeviceHost.Instance.GraphicsDevice, root);
                using var set = new ProjectEffectSet(manager, root, Catalogue(root), null);
                set.CompileStaleAndAcquire();
                ProjectEffectSet.Entry entry = Assert.Single(set.Entries);
                Effect first = entry.LastGood.Asset;

                // A handle a user already holds keeps the instance it was given (ADR-0037).
                using AssetHandle<Effect> heldByAUser = manager.Acquire<Effect>(SourceEffectSampleCopy.EffectId);
                Assert.Same(first, heldByAUser.Asset);

                File.AppendAllText(Path.Combine(root, "Effects", "Ripple.fxh"), Environment.NewLine + "// edited" + Environment.NewLine);
                var affected = new List<ProjectEffectSet.Entry>();
                set.CollectAffected("Effects/Ripple.fxh", affected);
                Assert.Equal(new[] { entry }, affected);

                Assert.True(set.Apply(entry, set.Compile(entry)));

                Effect second = entry.LastGood.Asset;
                Assert.NotSame(first, second);
                Assert.Same(first, heldByAUser.Asset);
                Assert.False(first.IsDisposed);
                using (AssetHandle<Effect> next = manager.Acquire<Effect>(SourceEffectSampleCopy.EffectId))
                {
                    Assert.Same(second, next.Asset);
                }

                Assert.True(ProjectEffectCache.IsUpToDate(root, "Effects/Ripple.fx"));
            });
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [GpuFact]
    public void ARecompiledEffect_IsDrawnByTheRendererThatAlreadyHoldsIt_WithoutARestart()
    {
        string root = SourceEffectSampleCopy.Create();
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                AssetContentManager manager = EffectSourceLoaderGpuTests.NewManager(GpuDeviceHost.Instance.GraphicsDevice, root);
                var set = new ProjectEffectSet(manager, root, Catalogue(root), null);
                set.CompileStaleAndAcquire();
                ProjectEffectSet.Entry entry = Assert.Single(set.Entries);

                // What a mesh renderer does: the variant library first, over its own ShaderManager (RenderShaderSelector).
                var shaders = new ShaderManager(manager);
                var library = new ShaderVariantLibrary(shaders);
                // The sample effect has its own technique name; without this the library warns at every draw.
                library.RegisterTechniqueAliases(SourceEffectSampleCopy.EffectId, new Dictionary<string, string> { ["Opaque"] = "Ripple" });
                var key = new ShaderVariantKey(SourceEffectSampleCopy.EffectId, ShaderFeature.None);
                ShaderWrapper wrapper = library.Get(key);
                Assert.Same(entry.LastGood.Asset, wrapper.Effect);

                string includePath = Path.Combine(root, "Effects", "Ripple.fxh");
                string sourcePath = Path.Combine(root, "Effects", "Ripple.fx");
                void Edit() => File.AppendAllText(includePath, Environment.NewLine + "// edited" + Environment.NewLine);

                // Several changes in a row, through the library and through the manager alone.
                for (int change = 0; change < 3; change++)
                {
                    Edit();
                    Assert.True(set.Apply(entry, set.Compile(entry)));
                    Assert.Same(entry.LastGood.Asset, library.Get(key).Effect);
                    Assert.Same(wrapper, shaders.GetShader(SourceEffectSampleCopy.EffectId));
                }

                // Broken: the last good one stays; repaired, then changed again.
                string source = File.ReadAllText(sourcePath);
                File.WriteAllText(sourcePath, source.Replace("return float4(scene.rgb, 1.0f);", "return float4(scene.rgb, 1.0f)"));
                Effect good = wrapper.Effect;
                Assert.False(set.Apply(entry, set.Compile(entry)));
                Assert.Same(good, library.Get(key).Effect);
                File.WriteAllText(sourcePath, source);
                Edit();
                Assert.True(set.Apply(entry, set.Compile(entry)));
                Assert.NotSame(good, library.Get(key).Effect);
                Edit();
                Assert.True(set.Apply(entry, set.Compile(entry)));
                Assert.Same(entry.LastGood.Asset, library.Get(key).Effect);

                // The project is closed, the source changes, the project is opened again.
                set.Dispose();
                Edit();
                using var reopened = new ProjectEffectSet(manager, root, Catalogue(root), null);
                reopened.CompileStaleAndAcquire();
                Assert.Same(Assert.Single(reopened.Entries).LastGood.Asset, library.Get(key).Effect);

                // A draw of an unchanged effect allocates nothing.
                long before = AllocationWindow.Start();
                for (int draw = 0; draw < 100; draw++)
                {
                    library.Get(key);
                    shaders.GetShader(SourceEffectSampleCopy.EffectId);
                }

                Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

                // Every earlier hold was given back: only the current instance is left to free.
                reopened.Dispose();
                shaders.Dispose();
                Assert.Equal(1, manager.CollectUnreferenced());
            });
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [GpuFact]
    public void ARepairedEffect_IsToldOnceItIsLoaded()
    {
        string root = SourceEffectSampleCopy.Create();
        var logger = new ShaderCompileLogTests.CapturingLogger();
        try
        {
            // A name no other test writes, so that only the messages about this copy are counted.
            string name = $"Told{Guid.NewGuid():N}.fx";
            string sourcePath = Path.Combine(root, "Effects", name);
            File.Move(Path.Combine(root, "Effects", "Ripple.fx"), sourcePath);
            string cataloguePath = Path.Combine(root, "AssetInfos.json");
            File.WriteAllText(cataloguePath, File.ReadAllText(cataloguePath).Replace("Ripple.fx\"", name + "\""));

            GpuDeviceHost.Instance.Invoke(() =>
            {
                AssetContentManager manager = EffectSourceLoaderGpuTests.NewManager(GpuDeviceHost.Instance.GraphicsDevice, root);
                using var set = new ProjectEffectSet(manager, root, Catalogue(root), null);
                set.CompileStaleAndAcquire();
                ProjectEffectSet.Entry entry = Assert.Single(set.Entries);
                Logs.AddLogger(logger);
                string source = File.ReadAllText(sourcePath);

                File.WriteAllText(sourcePath, source.Replace("return float4(scene.rgb, 1.0f);", "return float4(scene.rgb, 1.0f)"));
                Assert.False(set.Apply(entry, set.Compile(entry)));
                File.WriteAllText(sourcePath, source);
                Assert.True(set.Apply(entry, set.Compile(entry)));

                var told = logger.About(name);
                Assert.Equal(2, told.Length);
                Assert.Contains("last valid shader stays displayed", told[0].Message);
                Assert.Contains("compiles again", told[1].Message);
            });
        }
        finally
        {
            Logs.RemoveLogger(logger);
            Directory.Delete(root, true);
        }
    }

    private static List<AssetInfo> Catalogue(string root)
    {
        var infos = new List<AssetInfo>();
        JObject catalogue = JObject.Parse(File.ReadAllText(Path.Combine(root, "AssetInfos.json")));
        foreach (JToken entry in catalogue["asset_infos"]!)
        {
            infos.Add(new AssetInfo(Guid.Parse((string)entry["id"]!)) { Name = (string)entry["name"]!, FileName = (string)entry["file_name"]! });
        }

        return infos;
    }
}
