using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Extensibility;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Plugins;

public sealed class EditorExtensibilityContractTests
{
    private static readonly Assembly Contract = typeof(IEditorPlugin).Assembly;

    [Fact]
    public void Contract_DoesNotReferenceTheEditorExecutable()
    {
        var references = Contract.GetReferencedAssemblies().Select(reference => reference.Name);

        Assert.DoesNotContain("CasaEngine.Editor", references);
    }

    [Fact]
    public void Contract_ExposesOnlyDocumentedTypes()
    {
        var folder = Path.Combine(GetRepositoryRoot(), "CasaEngine.Editor.Extensibility");

        foreach (var type in Contract.GetExportedTypes())
        {
            var lines = File.ReadAllLines(Path.Combine(folder, type.Name + ".cs"));
            var declaration = Array.FindIndex(lines, line => line.StartsWith("public ", StringComparison.Ordinal) && line.Contains(type.Name));
            Assert.True(declaration > 0 && lines[declaration - 1].StartsWith("/// ", StringComparison.Ordinal), $"{type.Name} has no summary.");
        }
    }

    [Fact]
    public void Plugin_CanBeActivatedByAHostWithoutWindow()
    {
        var context = new FakeContext();
        var plugin = new SamplePlugin();

        plugin.Activate(context);

        Assert.Equal(new[] { "editor EntityComponent", "panel tools", "menu Reset", "asset .rules" }, context.Registered);
    }

    private static string GetRepositoryRoot([CallerFilePath] string path = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "..", ".."));

    private sealed class SamplePlugin : IEditorPlugin
    {
        public void Activate(IEditorPluginContext context)
        {
            context.ComponentEditors.Register(typeof(EntityComponent), () => null);
            context.Panels.Register(new EditorPanelContribution { Id = "tools", Title = "Tools", CreateContent = _ => null });
            context.Menus.Register(new EditorMenuCommand { Label = "Reset", Execute = () => { } });
            context.AssetTypes.Register(new AssetTypeContribution { Extension = ".rules", DisplayName = "Rules" });
        }

        public void Deactivate()
        {
        }
    }

    private sealed class FakeContext : IEditorPluginContext, IComponentEditorRegistry, IEditorPanelRegistry, IEditorMenuRegistry, IAssetTypeRegistry,
        IViewportHandleProviderRegistry
    {
        public List<string> Registered { get; } = new();

        public string PluginId => "sample";
        public string PluginDirectory => string.Empty;
        public string ProjectPath => string.Empty;
        public IComponentEditorRegistry ComponentEditors => this;
        public IEditorPanelRegistry Panels => this;
        public IEditorMenuRegistry Menus => this;
        public IAssetTypeRegistry AssetTypes => this;
        public IViewportHandleProviderRegistry ViewportHandles => this;
        public IEditorSession Session => null;
        public IEditorHistory History => null;
        public PluginRegistrationScope Registrations { get; } = new("sample");

        public IDisposable Register(Type componentType, Func<IComponentEditor> factory) => Add("editor " + componentType.Name);

        public IDisposable Register(EditorPanelContribution panel) => Add("panel " + panel.Id);

        public IDisposable Register(EditorMenuCommand command) => Add("menu " + command.Label);

        public IDisposable Register(AssetTypeContribution assetType) => Add("asset " + assetType.Extension);

        public IDisposable Register(Type componentType, IViewportHandleProvider provider) => Add("handles " + componentType.Name);

        public void Open(string panelId)
        {
        }

        private IDisposable Add(string name)
        {
            Registered.Add(name);
            return null;
        }
    }
}
