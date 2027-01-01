using CasaEngine.Framework.Assets;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace CasaEngine.Tests.Assets;

/// <summary>A test that leaves the catalog filled changes nothing for the next one of the collection: the order of the two tests is imposed.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
[TestCaseOrderer("CasaEngine.Tests.Assets.AssetCatalogResetTests+ByName", "CasaEngine.Tests")]
public sealed class AssetCatalogResetTests
{
    [Fact]
    public void A_ATestThatFillsTheCatalog_AndDoesNotClearIt()
    {
        AssetCatalog.AddInternal(Guid.NewGuid(), "Left behind", "left-behind.material");

        Assert.NotEmpty(AssetCatalog.AssetInfos);
    }

    [Fact]
    public void B_TheNextTest_FindsItEmpty()
    {
        Assert.Empty(AssetCatalog.AssetInfos);
    }

    public sealed class ByName : ITestCaseOrderer
    {
        public IEnumerable<TTestCase> OrderTestCases<TTestCase>(IEnumerable<TTestCase> testCases)
            where TTestCase : ITestCase
            => testCases.OrderBy(testCase => testCase.TestMethod.Method.Name, StringComparer.Ordinal);
    }
}
