using System.Reflection;
using CasaEngine.Framework.Assets;
using Xunit;
using Xunit.Sdk;

namespace CasaEngine.Tests;

/// <summary>The tests that share the state of the whole process: the project path, the catalog of assets. They run one at a time, and each one
/// leaves the catalog empty.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
[EmptyAssetCatalogAfterTest]
public sealed class ProjectEnvironmentCollection
{
    public const string Name = "ProjectEnvironment";
}

/// <summary>Empties the catalog after each test, before the <c>Dispose</c> of its class. On a collection definition, it covers every test of
/// the collection.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class EmptyAssetCatalogAfterTestAttribute : BeforeAfterTestAttribute
{
    public override void After(MethodInfo methodUnderTest)
    {
        if (AssetCatalog.IsLoaded || AssetCatalog.AssetInfos.Any())
        {
            AssetCatalog.ClearInternal();
        }
    }
}
