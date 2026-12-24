using System;
using System.Collections.Generic;
using System.Linq;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Plugins;

public sealed class EditorExtensionRegistriesTests
{
    private readonly EditorExtensionRegistries _registries = new();
    private readonly List<string> _openedPanels = new();

    [Fact]
    public void ComponentEditor_OfTheClosestBaseType_IsFound()
    {
        var context = CreateContext("first");
        context.ComponentEditors.Register(typeof(EntityComponent), () => null);
        context.ComponentEditors.Register(typeof(SceneComponent), () => null);

        Assert.Equal(typeof(SceneComponent), _registries.ComponentEditors.Find(typeof(LightComponent)).ComponentType);
        Assert.Equal(typeof(EntityComponent), _registries.ComponentEditors.Find(typeof(EntityComponent)).ComponentType);
    }

    [Fact]
    public void ComponentEditor_ForATypeAlreadyTaken_IsRefusedWithBothPlugins()
    {
        CreateContext("first").ComponentEditors.Register(typeof(LightComponent), () => null);

        var error = Assert.Throws<InvalidOperationException>(
            () => CreateContext("second").ComponentEditors.Register(typeof(LightComponent), () => null));

        Assert.Contains("'first'", error.Message);
        Assert.Contains("'second'", error.Message);
        Assert.Equal("first", _registries.ComponentEditors.Find(typeof(LightComponent)).PluginId);
    }

    [Fact]
    public void ComponentEditor_ForAnotherKindOfType_IsRefused()
    {
        Assert.Throws<ArgumentException>(() => CreateContext("first").ComponentEditors.Register(typeof(string), () => null));
    }

    [Fact]
    public void Panel_IdIsPrefixedByThePlugin()
    {
        CreateContext("first").Panels.Register(CreatePanel("tools"));
        var second = CreateContext("second");
        second.Panels.Register(CreatePanel("tools"));

        Assert.Equal(new[] { "plugin:first:tools", "plugin:second:tools" }, _registries.Panels.Entries.Select(entry => entry.PanelId));
        Assert.Throws<InvalidOperationException>(() => second.Panels.Register(CreatePanel("tools")));
        Assert.True(PluginPanels.IsPluginPanelId("plugin:first:tools"));
        Assert.False(PluginPanels.IsPluginPanelId("inspector"));
    }

    [Fact]
    public void Panel_Open_AcceptsOnlyThePanelsOfThePlugin()
    {
        var first = CreateContext("first");
        first.Panels.Register(CreatePanel("tools"));

        first.Panels.Open("tools");

        Assert.Equal(new[] { "plugin:first:tools" }, _openedPanels);
        Assert.Throws<ArgumentException>(() => CreateContext("second").Panels.Open("tools"));
    }

    [Fact]
    public void Menu_KeepsTheDisplayNameOfThePlugin_AndRefusesALabelTwice()
    {
        var context = CreateContext("first");
        context.Menus.Register(CreateCommand("Reset"));

        var entry = Assert.Single(_registries.Menus.Entries);
        Assert.Equal("First plugin", entry.PluginDisplayName);
        Assert.Throws<InvalidOperationException>(() => context.Menus.Register(CreateCommand("Reset")));
    }

    [Theory]
    [InlineData(".material")]
    [InlineData(".MATERIAL")]
    [InlineData(".anim2d")]
    [InlineData(".png")]
    public void AssetType_WithAnExtensionOfTheEditor_IsRefused(string extension)
    {
        var error = Assert.Throws<InvalidOperationException>(() => CreateContext("first").AssetTypes.Register(CreateAssetType(extension)));

        Assert.Contains(extension, error.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(".")]
    [InlineData("rules")]
    [InlineData(".my.rules")]
    public void AssetType_WithAMalformedExtension_IsRefused(string extension)
    {
        Assert.Throws<ArgumentException>(() => CreateContext("first").AssetTypes.Register(CreateAssetType(extension)));
    }

    [Fact]
    public void AssetType_OfAnotherPlugin_IsRefusedWithoutRegardToCase()
    {
        CreateContext("first").AssetTypes.Register(CreateAssetType(".rules"));

        var error = Assert.Throws<InvalidOperationException>(() => CreateContext("second").AssetTypes.Register(CreateAssetType(".Rules")));

        Assert.Contains("'first'", error.Message);
        Assert.Equal("first", _registries.AssetTypes.Find(".RULES").PluginId);
    }

    [Fact]
    public void DisposingTheScope_RemovesEverythingOfThePlugin_AndNothingElse()
    {
        var first = CreateContext("first");
        var second = CreateContext("second");
        RegisterOneOfEach(first, typeof(LightComponent), ".rules");
        RegisterOneOfEach(second, typeof(CameraComponent), ".maps");

        first.Registrations.Dispose();

        Assert.Null(_registries.ComponentEditors.Find(typeof(LightComponent)));
        Assert.Equal(1, _registries.ComponentEditors.Count);
        Assert.Equal("second", Assert.Single(_registries.Panels.Entries).PluginId);
        Assert.Equal("second", Assert.Single(_registries.Menus.Entries).PluginId);
        Assert.Equal("second", Assert.Single(_registries.AssetTypes.Entries).PluginId);

        // The same names are free again.
        RegisterOneOfEach(CreateContext("first"), typeof(LightComponent), ".rules");
    }

    [Fact]
    public void ARegistrationRemovedEarly_IsNotRemovedAgainWithTheScope()
    {
        var first = CreateContext("first");
        first.ComponentEditors.Register(typeof(LightComponent), () => null).Dispose();
        CreateContext("second").ComponentEditors.Register(typeof(LightComponent), () => null);

        first.Registrations.Dispose();

        Assert.Equal("second", _registries.ComponentEditors.Find(typeof(LightComponent)).PluginId);
    }

    [Fact]
    public void AStoppedPlugin_CannotRegister()
    {
        var context = CreateContext("first");
        context.Registrations.Dispose();

        Assert.Throws<ObjectDisposedException>(() => context.Menus.Register(CreateCommand("Reset")));
        Assert.Empty(_registries.Menus.Entries);
    }

    private static void RegisterOneOfEach(IEditorPluginContext context, Type componentType, string extension)
    {
        context.ComponentEditors.Register(componentType, () => null);
        context.Panels.Register(CreatePanel("tools"));
        context.Menus.Register(CreateCommand("Reset"));
        context.AssetTypes.Register(CreateAssetType(extension));
    }

    private IEditorPluginContext CreateContext(string id)
        => new EditorPluginContext(_registries, id, char.ToUpperInvariant(id[0]) + id[1..] + " plugin", string.Empty, string.Empty, null, null, _openedPanels.Add);

    private static EditorPanelContribution CreatePanel(string id) => new() { Id = id, Title = id, CreateContent = _ => null };

    private static EditorMenuCommand CreateCommand(string label) => new() { Label = label, Execute = () => { } };

    private static AssetTypeContribution CreateAssetType(string extension) => new() { Extension = extension, DisplayName = "Rules" };
}
