using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Tests.Scripting;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>
/// A schema or a loader can be withdrawn with its cached assets (ADR-0393): the free ones are freed once, the held ones leave the
/// cache without being freed, and a hold given back late never counts for the asset loaded afterwards.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AssetRegistrationWithdrawalTests : IDisposable
{
    private const string Schema = "test.withdrawn";
    private static readonly Guid DocumentId = Guid.Parse("0d2f5f0b-13f4-4a2f-a6b8-5b7f3f9a1c01");
    private static readonly Guid ModuleAssetId = Guid.Parse("0d2f5f0b-13f4-4a2f-a6b8-5b7f3f9a1c02");
    private static readonly Guid OtherAssetId = Guid.Parse("0d2f5f0b-13f4-4a2f-a6b8-5b7f3f9a1c03");
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-withdrawal-");

    [Fact]
    public void AWithdrawnSchema_CanBeRegisteredAgain_AndItsDocumentIsReadWithTheNewType()
    {
        var manager = Project();
        WriteDocument();
        var schema = manager.TypedDataSchemas.Add<Rules>(Schema, 1);
        manager.Acquire<TypedDataAsset>(DocumentId).Dispose();

        Assert.Empty(manager.WithdrawTypedDataSchema(schema));
        Assert.Throws<InvalidDataException>(() => manager.Acquire<TypedDataAsset>(DocumentId));
        manager.TypedDataSchemas.Register<NewRules>(Schema, 1);

        using var document = manager.Acquire<TypedDataAsset>(DocumentId);
        Assert.Equal(3, document.Asset.ReadData<NewRules>().Count);
    }

    [Fact]
    public void AWithdrawnLoader_FreesItsPendingAssetOnce_AndCanBeRegisteredAgain()
    {
        var manager = Project();
        var loader = new Loader<ModuleAsset>();
        manager.RegisterAssetLoader(typeof(ModuleAsset), loader);
        var handle = manager.Acquire<ModuleAsset>(ModuleAssetId);
        var asset = handle.Asset;
        handle.Dispose();

        Assert.Empty(manager.WithdrawAssetLoader(typeof(ModuleAsset), loader));
        Assert.Empty(manager.WithdrawAssetLoader(typeof(ModuleAsset), loader));
        Assert.Equal(1, asset.DisposeCount);

        manager.RegisterAssetLoader(typeof(ModuleAsset), new Loader<ModuleAsset>());
        using var again = manager.Acquire<ModuleAsset>(ModuleAssetId);
        Assert.NotSame(asset, again.Asset);
    }

    [Fact]
    public void AHeldAsset_LeavesTheCacheWithoutBeingFreed_AndItsLateReleaseDoesNotCountForItsSuccessor()
    {
        var manager = Project();
        var loader = new Loader<ModuleAsset>();
        manager.RegisterAssetLoader(typeof(ModuleAsset), loader);
        var old = manager.Acquire<ModuleAsset>(ModuleAssetId);
        var oldAsset = old.Asset;

        Assert.Equal(new[] { ModuleAssetId }, manager.WithdrawAssetLoader(typeof(ModuleAsset), loader));
        Assert.Equal(0, oldAsset.DisposeCount);

        manager.RegisterAssetLoader(typeof(ModuleAsset), new Loader<ModuleAsset>());
        using var current = manager.Acquire<ModuleAsset>(ModuleAssetId);
        Assert.NotSame(oldAsset, current.Asset);
        old.Dispose();
        Assert.Equal(0, manager.CollectUnreferenced());
        Assert.Equal(0, current.Asset.DisposeCount);
        Assert.Equal(0, oldAsset.DisposeCount);
    }

    [Fact]
    public void AHeldDocument_IsReported_AndOtherAssetsAreUntouched()
    {
        var manager = Project();
        WriteDocument();
        var schema = manager.TypedDataSchemas.Add<Rules>(Schema, 1);
        var otherSchema = manager.TypedDataSchemas.Add<Rules>("test.other", 1);
        manager.RegisterAssetLoader(typeof(OtherAsset), new Loader<OtherAsset>());
        using var document = manager.Acquire<TypedDataAsset>(DocumentId);
        using var other = manager.Acquire<OtherAsset>(OtherAssetId);

        Assert.Equal(new[] { DocumentId }, manager.WithdrawTypedDataSchema(schema));

        Assert.Equal(3, document.Asset.ReadData<Rules>().Count);
        using var sameOther = manager.Acquire<OtherAsset>(OtherAssetId);
        Assert.Same(other.Asset, sameOther.Asset);
        Assert.True(manager.TypedDataSchemas.Contains(otherSchema));
    }

    [Fact]
    public void PendingAssetsOfOtherTypes_AreNotFreedByAWithdrawal()
    {
        var manager = Project();
        WriteDocument();
        var schema = manager.TypedDataSchemas.Add<Rules>(Schema, 1);
        var loader = new Loader<ModuleAsset>();
        manager.RegisterAssetLoader(typeof(ModuleAsset), loader);
        manager.RegisterAssetLoader(typeof(OtherAsset), new Loader<OtherAsset>());
        manager.Acquire<TypedDataAsset>(DocumentId).Dispose();
        var hold = manager.Acquire<OtherAsset>(OtherAssetId);
        var other = hold.Asset;
        hold.Dispose();

        Assert.Empty(manager.WithdrawTypedDataSchema(schema));
        Assert.Empty(manager.WithdrawAssetLoader(typeof(ModuleAsset), loader));

        Assert.Equal(0, other.DisposeCount);
        using var again = manager.Acquire<OtherAsset>(OtherAssetId);
        Assert.Same(other, again.Asset);
    }

    [Fact]
    public void AnAssetThatFailsToBeFreed_IsReported_AndStopsNeitherTheOthersNorTheWithdrawal()
    {
        var manager = Project();
        var registry = new HostAssetRegistry(manager);
        var registration = registry.RegisterAssetLoader(typeof(BrokenAsset), new Loader<BrokenAsset>());
        var first = manager.Acquire<BrokenAsset>(ModuleAssetId);
        var second = manager.Acquire<BrokenAsset>(OtherAssetId);
        var assets = (First: first.Asset, Second: second.Asset);
        first.Dispose();
        second.Dispose();
        var logger = new ErrorLogger();
        Logs.AddLogger(logger);

        registration.Dispose();
        logger.IsActive = false;

        Assert.Equal((1, 1), (assets.First.DisposeCount, assets.Second.DisposeCount));
        Assert.Contains(logger.Errors, error => error.Contains(ModuleAssetId.ToString()) && error.Contains("on purpose"));
        Assert.Contains(logger.Errors, error => error.Contains(OtherAssetId.ToString()));
        registry.RegisterAssetLoader(typeof(BrokenAsset), new Loader<BrokenAsset>());
        using var again = manager.Acquire<BrokenAsset>(ModuleAssetId);
        Assert.NotSame(assets.First, again.Asset);
    }

    [Fact]
    public void AnUnrelatedAssetThatFailsToBeFreed_DoesNotKeepASchema()
    {
        var manager = Project();
        var registry = new HostAssetRegistry(manager);
        manager.RegisterAssetLoader(typeof(BrokenAsset), new Loader<BrokenAsset>());
        var registration = registry.RegisterTypedDataSchema<Rules>(Schema, 1);
        manager.Acquire<BrokenAsset>(OtherAssetId).Dispose();

        registration.Dispose();

        registry.RegisterTypedDataSchema<NewRules>(Schema, 1).Dispose();
    }

    [Fact]
    public void AnAssetHeldOnlyByAnotherAssetOfTheSameLoader_IsFreedWithIt()
    {
        var manager = Project();
        var loader = new Loader<OwnerAsset>();
        manager.RegisterAssetLoader(typeof(OwnerAsset), loader);
        var dependency = manager.Acquire<OwnerAsset>(ModuleAssetId);
        var owner = manager.Acquire<OwnerAsset>(OtherAssetId);
        var assets = (Owner: owner.Asset, Dependency: dependency.Asset);
        assets.Owner.Dependency = dependency;
        owner.Dispose();

        Assert.Empty(manager.WithdrawAssetLoader(typeof(OwnerAsset), loader));

        Assert.Equal((1, 1), (assets.Owner.DisposeCount, assets.Dependency.DisposeCount));
    }

    [Fact]
    public void ACollectibleAssembly_IsCollected_AfterItsSchemaWasReadWrittenAndWithdrawn()
    {
        const string source = """
            namespace TestScripts;

            public sealed class Part { public float Weight { get; set; } }

            public sealed class Rules
            {
                public int Count { get; set; }
                public Part[] Parts { get; set; } = new[] { new Part { Weight = -0f } };
            }
            """;
        string path = ScriptAssemblyCompiler.CompileScriptAssembly(Path.Combine(_root.FullName, "scripts"), "WithdrawnSchema", 1, source);
        var manager = Project();
        WriteDocument();
        var host = new ScriptAssemblyHost();

        UseSchemaOf(host, path, manager);

        Assert.True(host.Unload(), "a type of the withdrawn schema is still referenced");
    }

    // In its own frame: a local of the test would keep the collectible context alive in a Debug build.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UseSchemaOf(ScriptAssemblyHost host, string path, AssetContentManager manager)
    {
        var dataType = host.Load(path).GetType("TestScripts.Rules")!;
        typeof(AssetRegistrationWithdrawalTests)
            .GetMethod(nameof(ReadWriteAndWithdraw), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(dataType)
            .Invoke(null, new object[] { manager });
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ReadWriteAndWithdraw<T>(AssetContentManager manager) where T : class, new()
    {
        var schema = manager.TypedDataSchemas.Add<T>(Schema, 1);
        using (var document = manager.Acquire<TypedDataAsset>(DocumentId))
        {
            var edited = TypedDataAssetSerializer.WithData(document.Asset, new T());
            Assert.NotNull(edited.ReadData<T>());
        }

        TypedDataAssetSerializer.Create(manager.TypedDataSchemas, Guid.NewGuid(), Schema, 1, new T(), new JObject());
        Assert.Empty(manager.WithdrawTypedDataSchema(schema));
    }

    private void WriteDocument()
        => File.WriteAllText(Path.Combine(_root.FullName, "rules.typeddata"),
            $$$"""{"id":"{{{DocumentId}}}","schema":"{{{Schema}}}","version":1,"data":{"Count":3},"provenance":{}}""");

    private AssetContentManager Project()
    {
        var infos = new Dictionary<Guid, AssetInfo>
        {
            [DocumentId] = new(DocumentId) { FileName = "rules.typeddata" },
            [ModuleAssetId] = new(ModuleAssetId) { FileName = "module.asset" },
            [OtherAssetId] = new(OtherAssetId) { FileName = "other.asset" },
        };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _root.FullName, id => infos.GetValueOrDefault(id)),
        };
        AssetLoaderRegistry.RegisterLoaders(manager);
        return manager;
    }

    public void Dispose()
    {
        try
        {
            _root.Delete(recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private sealed class Rules
    {
        public int Count { get; set; }
    }

    private sealed class NewRules
    {
        public int Count { get; set; }
    }

    private class ModuleAsset : IDisposable
    {
        public int DisposeCount;

        public void Dispose() => DisposeCount++;
    }

    private sealed class OtherAsset : ModuleAsset
    {
    }

    private sealed class ErrorLogger : ILogger
    {
        public List<string> Errors { get; } = new();

        public bool IsActive { get; set; } = true;

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg)
        {
        }

        public void WriteError(string msg)
        {
            if (IsActive)
            {
                Errors.Add(msg);
            }
        }
    }

    private sealed class OwnerAsset : IDisposable
    {
        public IDisposable Dependency;
        public int DisposeCount;

        public void Dispose()
        {
            DisposeCount++;
            Dependency?.Dispose();
        }
    }

    private sealed class BrokenAsset : IDisposable
    {
        public int DisposeCount;

        public void Dispose()
        {
            DisposeCount++;
            throw new InvalidOperationException("on purpose");
        }
    }

    private sealed class Loader<T> : IAssetLoader where T : new()
    {
        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => new T();

        public bool IsFileSupported(string fileName) => true;
    }
}
