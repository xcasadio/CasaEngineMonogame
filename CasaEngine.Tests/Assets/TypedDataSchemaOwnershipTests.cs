using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.Assets;

/// <summary>The typed data schemas belong to the runtime context of the project, and its content managers show them.</summary>
public sealed class TypedDataSchemaOwnershipTests
{
    private const string Schema = "test.rules";

    [Fact]
    public void A_manager_shows_the_schemas_of_its_context()
    {
        var context = Context();
        context.TypedDataSchemas.Register<Rules>(Schema, 1);

        var manager = new AssetContentManager { RuntimeContext = context };

        Assert.Same(context.TypedDataSchemas, manager.TypedDataSchemas);
        Assert.NotNull(manager.TypedDataSchemas.Resolve(Schema, 1));
    }

    [Fact]
    public void Two_contexts_do_not_share_their_schemas()
    {
        var first = Context();
        var second = Context();
        first.TypedDataSchemas.Register<Rules>(Schema, 1);

        var error = Assert.Throws<InvalidDataException>(() => second.TypedDataSchemas.Resolve(Schema, 1));

        Assert.Contains(Schema, error.Message);
    }

    [Fact]
    public void A_copy_of_a_context_sees_the_schemas_registered_later_in_the_original()
    {
        var context = Context();
        var clone = context.Clone();
        var cloneWithInput = context.CloneWithWindowInputSource(null);

        context.TypedDataSchemas.Register<Rules>(Schema, 1);

        Assert.NotNull(clone.TypedDataSchemas.Resolve(Schema, 1));
        Assert.NotNull(cloneWithInput.TypedDataSchemas.Resolve(Schema, 1));
    }

    [Fact]
    public void A_manager_without_a_context_keeps_schemas_of_its_own_and_then_refuses_a_context()
    {
        var manager = new AssetContentManager();
        manager.TypedDataSchemas.Register<Rules>(Schema, 1);

        Assert.NotNull(manager.TypedDataSchemas.Resolve(Schema, 1));
        Assert.Throws<InvalidOperationException>(() => manager.RuntimeContext = Context());
        Assert.Null(manager.RuntimeContext);
    }

    private static EngineRuntimeContext Context() => new(null, Path.GetTempPath(), _ => null);

    public sealed class Rules
    {
        public int Count { get; set; }
    }
}
