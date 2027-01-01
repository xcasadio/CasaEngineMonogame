using System;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Animations;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The inspector of a Skinned Mesh: that of its transform and properties, then where its texture flipbooks come from and the
/// seed of their holds (ADR-0611).
/// </summary>
public sealed class SkinnedMeshComponentEditor : TransformComponentEditor
{
    private readonly SkinnedMeshComponent _mesh;
    private Guid _shownAssetId;
    private bool _shownList;

    /// <summary>Opens the document of an asset (first) with the model of a component as its preview (second). Set by the editor.</summary>
    internal static Action<Guid, Guid> OpenRequested;

    public SkinnedMeshComponentEditor(MGWindow window, SkinnedMeshComponent component, Action refreshRequested = null)
        : base(window, component, refreshRequested)
    {
        _mesh = component;
    }

    public override bool NeedsRebuild
        => _mesh.TextureFlipbooksAssetId != _shownAssetId || HasOwnList() != _shownList;

    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        base.AddAdditionalSections(builder);

        _shownAssetId = _mesh.TextureFlipbooksAssetId;
        _shownList = HasOwnList();
        var category = builder.Category("Texture Flipbooks");
        category.Property(
            "TextureFlipbooksAsset",
            new InspectorProperty<Guid>(() => _mesh.TextureFlipbooksAssetId, ChooseAsset)
                .WithEditorKey(EntityDetailsPanel.GetAssetEditorKey("textureFlipbooks"))
                .WithDefaultValue(Guid.Empty),
            "Asset");

        InspectorProperty<int?> seed = CreateProperty(
            "Texture Flipbook Seed",
            () => _mesh.TextureFlipbookSeed,
            value => _mesh.TextureFlipbookSeed = value);
        category.Property(
            "FixedSeed",
            new InspectorProperty<bool>(
                () => _mesh.TextureFlipbookSeed.HasValue,
                value => seed.TrySetValue(value ? _mesh.TextureFlipbookSeed ?? 0 : null)),
            "Fixed seed");
        category.Property(
            "Seed",
            new InspectorProperty<int>(
                () => _mesh.TextureFlipbookSeed ?? 0,
                value => seed.TrySetValue(value)),
            "Seed");

        if (_shownAssetId != Guid.Empty)
        {
            category.CustomRow("OpenTextureFlipbooks", CreateButton(
                "Open asset",
                () => OpenRequested?.Invoke(_mesh.TextureFlipbooksAssetId, _mesh.SkinnedMeshAssetId)));
        }
        else if (_shownList)
        {
            category.CustomRow(
                "TextureFlipbooksList",
                CreateMessage($"{_mesh.TextureFlipbooks.Count} texture flipbook(s) written in the world."));
            category.CustomRow("SaveTextureFlipbooks", CreateButton("Make asset from list", () => SaveListAsAsset()));
        }
    }

    /// <summary>Cites an asset, or none, as one history entry; false, changing nothing, when the component refuses it.</summary>
    internal bool ChooseAsset(Guid assetId)
    {
        string description = BuildComponentCommandDescription("Texture Flipbooks Asset");
        if (EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        if (assetId == _mesh.TextureFlipbooksAssetId)
        {
            return true;
        }

        var command = new TextureFlipbooksSourceCommand(_mesh, assetId, description);
        if (!command.TryRedo(out string refusal))
        {
            Logs.WriteWarning(refusal);
            return false;
        }

        // Executing it again changes nothing: the component already cites the asset.
        EditorHistoryService.Current.Execute(EffectiveHistoryContext, PrepareCommand(command));
        return true;
    }

    /// <summary>
    /// Writes the list of the component in a new asset of the project, then cites it. The undo gives the list back; the file
    /// stays.
    /// </summary>
    internal bool SaveListAsAsset()
    {
        if (_mesh.TextureFlipbooksAssetId != Guid.Empty || !HasOwnList()
            || EditorHistoryService.Current.RefuseWhileSuspended(BuildComponentCommandDescription("Texture Flipbooks Asset")))
        {
            return false;
        }

        if (!GameEditor.TryCreateTextureFlipbooksAssetInFolder(
                EngineEnvironment.ProjectPath, _mesh.TextureFlipbooks, out _, out string relativePath, out string error))
        {
            Logs.WriteWarning(error);
            return false;
        }

        var assetInfo = Framework.Assets.AssetCatalog.GetByFileName(relativePath);
        return assetInfo != null && ChooseAsset(assetInfo.Id);
    }

    private bool HasOwnList() => _mesh.TextureFlipbooksAssetId == Guid.Empty && _mesh.TextureFlipbooks.Count > 0;

    private MGButton CreateButton(string text, Action onClick)
    {
        var button = new MGButton(Window, _ => onClick());
        button.SetContent(text);
        return button;
    }
}
