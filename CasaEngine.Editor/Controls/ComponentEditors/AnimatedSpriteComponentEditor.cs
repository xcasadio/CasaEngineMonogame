using System;
using System.Collections.Generic;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.History;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of an animated sprite: its properties, then its <c>.directionalAnim2d</c> assets, one row each and a last empty row
/// that adds one. Choosing no asset removes the row. Each change is one history entry and loads the component again, which sends it
/// back to the start of its first animation. A set that the component cannot load is refused and the reason is logged.
/// </summary>
public sealed class AnimatedSpriteComponentEditor : TransformComponentEditor
{
    internal const string DirectionalAnimationAssetType = "directionalAnim2d";

    private AnimatedSpriteComponent AnimatedSprite => (AnimatedSpriteComponent)Component;

    public AnimatedSpriteComponentEditor(MGWindow window, AnimatedSpriteComponent component, Action refreshRequested = null)
        : base(window, component, refreshRequested)
    {
    }

    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        base.AddAdditionalSections(builder);

        var category = builder.Category("Directional Animations");
        var ids = AnimatedSprite.DirectionalAnimationAssetIds;
        for (var index = 0; index < ids.Count; index++)
        {
            AddRow(category, $"Set{index}", index, $"Set {index + 1}");
        }

        AddRow(category, "Add", ids.Count, "Add");
    }

    private void AddRow(InspectorNodeBuilder category, string name, int index, string displayName)
    {
        category.Property(
            name,
            new InspectorProperty<Guid>(
                    () => index < AnimatedSprite.DirectionalAnimationAssetIds.Count ? AnimatedSprite.DirectionalAnimationAssetIds[index] : Guid.Empty,
                    value => TrySetDirectionalAnimation(index, value))
                .WithEditorKey(EntityDetailsPanel.GetAssetEditorKey(DirectionalAnimationAssetType))
                .WithDefaultValue(Guid.Empty),
            displayName);
    }

    private bool TrySetDirectionalAnimation(int index, Guid assetId)
    {
        string description = BuildComponentCommandDescription("Directional Animations");
        if (EditorHistoryService.Current.RefuseWhileSuspended(description))
        {
            return false;
        }

        Guid[] before = AnimatedSprite.DirectionalAnimationAssetIds.ToArray();
        var after = new List<Guid>(before);
        if (index < after.Count)
        {
            if (after[index] == assetId)
            {
                return true;
            }

            if (assetId == Guid.Empty)
            {
                after.RemoveAt(index);
            }
            else
            {
                after[index] = assetId;
            }
        }
        else if (assetId != Guid.Empty)
        {
            after.Add(assetId);
        }
        else
        {
            return true;
        }

        if (!TryLoad(after))
        {
            TryLoad(before);
            return false;
        }

        // The component already has the new list: the first run of the command only shows it.
        bool applied = false;
        Guid[] applyIds = after.ToArray();
        ExecuteHistoryCommand(
            description,
            () =>
            {
                if (applied)
                {
                    TryLoad(applyIds);
                }

                applied = true;
                RefreshRequested?.Invoke();
            },
            () =>
            {
                TryLoad(before);
                RefreshRequested?.Invoke();
            });
        return true;
    }

    /// <summary>Gives the component a list of sets and loads it again in its world; false, with the reason logged, when it cannot.</summary>
    private bool TryLoad(IReadOnlyList<Guid> assetIds)
    {
        AnimatedSprite.DirectionalAnimationAssetIds.Clear();
        AnimatedSprite.DirectionalAnimationAssetIds.AddRange(assetIds);
        if (AnimatedSprite.Owner?.World is not { } world)
        {
            return true;
        }

        try
        {
            AnimatedSprite.InitializeWithWorld(world);
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            return false;
        }
    }
}
