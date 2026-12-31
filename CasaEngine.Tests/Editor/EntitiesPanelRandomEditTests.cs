#nullable enable

using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// After any series of gestures on the world, the rows the panel changed one at a time are the ones a panel built from nothing
/// shows: no row is left behind, out of order or under another parent.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntitiesPanelRandomEditTests
{
    private const int Gestures = 500;

    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(800, 600, surfaceHeight: 600, surfaceWidth: 800);
    private readonly World _world = new() { Name = "TestWorld" };
    private readonly Random _random = new(20261231);
    private int _names;

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    public void RandomGestures_LeaveTheTreeAPanelBuiltFromNothingWouldShow(string filter)
    {
        var panel = new EntitiesPanel(_harness.Window, () => _world);
        _harness.Window.SetContent(panel.CreateContent());
        panel.Update();
        Type(panel, filter);
        int rebuildsBefore = panel.TreeRebuildCount;

        for (int gesture = 0; gesture < Gestures; gesture++)
        {
            Gesture(panel);
            if (_random.Next(4) == 0)
            {
                panel.Update();
                AssertSameAsABuiltPanel(panel, filter, gesture);
            }
        }

        panel.Update();
        AssertSameAsABuiltPanel(panel, filter, Gestures);
        Assert.Equal(rebuildsBefore, panel.TreeRebuildCount);
    }

    private void Gesture(EntitiesPanel panel)
    {
        var all = All().ToList();
        var target = all.Count == 0 ? null : all[_random.Next(all.Count)];
        switch (_random.Next(target == null ? 2 : 7))
        {
            case 0:
                EditorWorldEditingService.AddEntity(_world, New());
                break;
            case 1:
                var group = New();
                group.AddChild(New());
                group.AddChild(New());
                EditorWorldEditingService.AttachEntity(_world, group, target);
                break;
            case 2:
                EditorWorldEditingService.DetachEntity(_world, target!);
                break;
            case 3:
                var parent = target!.Parent;
                EditorWorldEditingService.DetachEntity(_world, target);
                EditorWorldEditingService.AttachEntity(_world, target, parent);
                break;
            case 4:
                var candidates = All().Where(entity => entity != target && !IsUnder(entity, target!)).ToList();
                var newParent = candidates.Count == 0 || _random.Next(3) == 0 ? null : candidates[_random.Next(candidates.Count)];
                EditorWorldEditingService.DetachEntity(_world, target!);
                EditorWorldEditingService.AttachEntity(_world, target!, newParent);
                break;
            case 5:
                var effect = New();
                EditorWorldEditingService.AttachEntity(_world, effect, target);
                EditorWorldEditingService.DetachEntity(_world, effect);
                break;
            default:
                panel.SetSelectedEntity(target);
                break;
        }
    }

    private Entity New() => new() { Name = $"entity {_names++}" };

    private static bool IsUnder(Entity entity, Entity ancestor)
    {
        for (var current = entity.Parent; current != null; current = current.Parent)
        {
            if (current == ancestor)
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerable<Entity> All() => _world.Entities.SelectMany(Subtree);

    private static IEnumerable<Entity> Subtree(Entity entity) => new[] { entity }.Concat(entity.Children.SelectMany(Subtree));

    private static void Type(EntitiesPanel panel, string filter)
        => ((MGTextBox)typeof(EntitiesPanel).GetField("_searchBox", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel)!)
            .SetText(filter);

    private void AssertSameAsABuiltPanel(EntitiesPanel panel, string filter, int gesture)
    {
        var built = new EntitiesPanel(_harness.Window, () => _world);
        built.CreateContent();
        Type(built, filter);

        var expected = Describe(built);
        var actual = Describe(panel);
        Assert.True(expected == actual, $"After gesture {gesture}:\nexpected {expected}\nactual   {actual}");
    }

    private static string Describe(EntitiesPanel panel)
    {
        var tree = (MGTreeView)typeof(EntitiesPanel).GetField("_treeView", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel)!;
        var map = (Dictionary<MGTreeViewItem, Entity>)typeof(EntitiesPanel)
            .GetField("_itemToEntity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel)!;
        var summary = (MGTextBlock)typeof(EntitiesPanel)
            .GetField("_summaryText", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel)!;

        string Row(MGTreeViewItem item)
            => (map.TryGetValue(item, out var entity) ? entity.Name : "world") + "(" + string.Join(",", item.Items.Select(Row)) + ")";

        return $"{map.Count} {string.Join(",", tree.Items.Select(Row))} {summary.Text.Split(' ')[0]}";
    }
}
