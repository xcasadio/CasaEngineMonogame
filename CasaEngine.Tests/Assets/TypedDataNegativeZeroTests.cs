using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>A typed data document keeps the sign of a negative zero, bit for bit, wherever it is written or read.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TypedDataNegativeZeroTests : IDisposable
{
    private const string Schema = "test.negative-zero";
    private const string FileName = "numbers.typeddata";
    private const uint NegativeZeroSingleBits = 0x80000000;
    private const ulong NegativeZeroDoubleBits = 0x8000000000000000;
    private static readonly Guid AssetId = Guid.Parse("7c1b8f2e-5e5c-4a55-9c3f-0b5ac0b0e6d1");
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-negative-zero-");

    [Theory]
    [InlineData("-0")]
    [InlineData("-0.0")]
    [InlineData("-0e0")]
    public void ALiteralInAFile_IsReadAsANegativeZero_InAFieldAndInAnArray(string literal)
    {
        var manager = Project();
        WriteFile($$"""{"Single":{{literal}},"Double":{{literal}},"Singles":[1.5,{{literal}}],"Doubles":[{{literal}},2]}""");

        AssertNegativeZeros(manager.LoadCopy<TypedDataAsset>(AssetId).ReadData<Numbers>());
    }

    [Fact]
    public void ANegativeZeroLiteral_InAnIntegerField_IsStillReadAsZero()
    {
        var manager = Project();
        WriteFile("""{"Integer":-0}""");

        Assert.Equal(0, manager.LoadCopy<TypedDataAsset>(AssetId).ReadData<Numbers>().Integer);
    }

    [Fact]
    public void ACreatedDocument_KeepsTheSign_InMemoryAndThroughTheDisk()
    {
        var manager = Project();
        var document = Create(manager, NegativeZeros());

        AssertNegativeZeros(document.ReadData<Numbers>());
        Save(document);
        AssertNegativeZeros(manager.LoadCopy<TypedDataAsset>(AssetId).ReadData<Numbers>());
    }

    [Fact]
    public void AnEditThatChangesOnlyTheSign_IsWritten_InBothDirections()
    {
        var manager = Project();
        var positive = Create(manager, new Numbers { Singles = [1.5f, 0f], Doubles = [0d, 2d] });
        AssertPositiveZeros(positive.ReadData<Numbers>());

        var negative = TypedDataAssetSerializer.WithData(positive, NegativeZeros());
        AssertNegativeZeros(negative.ReadData<Numbers>());
        Save(negative);
        AssertNegativeZeros(manager.LoadCopy<TypedDataAsset>(AssetId).ReadData<Numbers>());

        var restored = TypedDataAssetSerializer.WithData(negative, new Numbers { Singles = [1.5f, 0f], Doubles = [0d, 2d] });
        Save(restored);
        AssertPositiveZeros(manager.LoadCopy<TypedDataAsset>(AssetId).ReadData<Numbers>());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.0")]
    [InlineData("0e0")]
    public void APositiveZero_StaysPositive(string literal)
    {
        var manager = Project();
        WriteFile($$"""{"Single":{{literal}},"Double":{{literal}},"Singles":[1.5,{{literal}}],"Doubles":[{{literal}},2],"Integer":0}""");

        AssertPositiveZeros(manager.LoadCopy<TypedDataAsset>(AssetId).ReadData<Numbers>());
    }

    [Fact]
    public void ALargeReal_KeepsItsBits_InMemoryAndThroughTheDisk()
    {
        const double value = -2.738427007729792E+19;
        var manager = Project();
        var document = Create(manager, new Numbers { Double = value, Doubles = [value, 1.5, 1e20, 0.1] });

        Assert.Equal(BitConverter.DoubleToUInt64Bits(value), BitConverter.DoubleToUInt64Bits(document.ReadData<Numbers>().Double));
        Save(document);
        var read = manager.LoadCopy<TypedDataAsset>(AssetId).ReadData<Numbers>();
        Assert.Equal(BitConverter.DoubleToUInt64Bits(value), BitConverter.DoubleToUInt64Bits(read.Double));
        Assert.Equal(new[] { value, 1.5, 1e20, 0.1 }.Select(BitConverter.DoubleToUInt64Bits), read.Doubles.Select(BitConverter.DoubleToUInt64Bits));
    }

    [Fact]
    public void RandomReals_KeepTheirBits()
    {
        var manager = Project();
        var random = new Random(16);
        var doubles = new double[20000];
        var singles = new float[doubles.Length];
        for (var i = 0; i < doubles.Length; i++)
        {
            doubles[i] = (random.NextDouble() - 0.5) * Math.Pow(10, random.Next(-30, 30));
            singles[i] = (float)((random.NextDouble() - 0.5) * Math.Pow(10, random.Next(-30, 30)));
        }

        Save(Create(manager, new Numbers { Doubles = doubles, Singles = singles }));

        var read = manager.LoadCopy<TypedDataAsset>(AssetId).ReadData<Numbers>();
        Assert.Equal(0, Enumerable.Range(0, doubles.Length).Count(i => BitConverter.DoubleToUInt64Bits(doubles[i]) != BitConverter.DoubleToUInt64Bits(read.Doubles[i])));
        Assert.Equal(0, Enumerable.Range(0, singles.Length).Count(i => BitConverter.SingleToUInt32Bits(singles[i]) != BitConverter.SingleToUInt32Bits(read.Singles[i])));
    }

    private static Numbers NegativeZeros() => new() { Single = -0f, Double = -0d, Singles = [1.5f, -0f], Doubles = [-0d, 2d] };

    private static void AssertNegativeZeros(Numbers numbers)
    {
        Assert.Equal(NegativeZeroSingleBits, BitConverter.SingleToUInt32Bits(numbers.Single));
        Assert.Equal(NegativeZeroDoubleBits, BitConverter.DoubleToUInt64Bits(numbers.Double));
        Assert.Equal(NegativeZeroSingleBits, BitConverter.SingleToUInt32Bits(numbers.Singles[1]));
        Assert.Equal(NegativeZeroDoubleBits, BitConverter.DoubleToUInt64Bits(numbers.Doubles[0]));
        Assert.Equal((1.5f, 2d), (numbers.Singles[0], numbers.Doubles[1]));
    }

    private static void AssertPositiveZeros(Numbers numbers)
    {
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(numbers.Single));
        Assert.Equal(0ul, BitConverter.DoubleToUInt64Bits(numbers.Double));
        Assert.Equal(0u, BitConverter.SingleToUInt32Bits(numbers.Singles[1]));
        Assert.Equal(0ul, BitConverter.DoubleToUInt64Bits(numbers.Doubles[0]));
    }

    private static TypedDataAsset Create(AssetContentManager manager, Numbers numbers)
        => TypedDataAssetSerializer.Create(manager.TypedDataSchemas, AssetId, Schema, 1, numbers, new JObject());

    private void WriteFile(string data)
        => File.WriteAllText(Path.Combine(_root.FullName, FileName),
            $$$"""{"id":"{{{AssetId}}}","schema":"{{{Schema}}}","version":1,"data":{{{data}}},"provenance":{}}""");

    private void Save(TypedDataAsset document)
    {
        var previousRoot = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = _root.FullName;
            EditorAssetWriterService.SaveAsset(FileName, document);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousRoot;
        }
    }

    private AssetContentManager Project()
    {
        var info = new AssetInfo(AssetId) { FileName = FileName };
        var manager = new AssetContentManager
        {
            RuntimeContext = new EngineRuntimeContext(null, _root.FullName, id => id == AssetId ? info : null),
        };
        AssetLoaderRegistry.RegisterLoaders(manager);
        manager.TypedDataSchemas.Register<Numbers>(Schema, 1);
        return manager;
    }

    public void Dispose() => _root.Delete(recursive: true);

    public sealed class Numbers
    {
        public float Single { get; set; }
        public double Double { get; set; }
        public float[] Singles { get; set; } = [];
        public double[] Doubles { get; set; } = [];
        public int Integer { get; set; }
    }
}
