using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Inspector;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The asset field of a narrow Inspector: the Browse button stays whole and the name is cut with an ellipsis.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AssetSelectorNarrowTests : IDisposable
{
    private const int WideWidth = 600;
    private const int NarrowWidth = 268;
    private const string LongName = "SM_Ancient_Temple_Broken_Column_Variant_B";
    private const char Ellipsis = '\u2026';

    private static readonly Guid LongId = Guid.Parse("d1000000-0000-0000-0000-0000000000a1");
    private static readonly Guid UnknownId = Guid.Parse("9f3c2a7e-5b14-4d0e-8a61-2c7b9e4f0d35");

    public AssetSelectorNarrowTests()
    {
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(LongId) { Name = LongName, FileName = "Models/column.staticModel" });
    }

    public void Dispose() => AssetCatalog.ClearInternal();

    private sealed class Field
    {
        public ContentBrowserViewTestHarness Harness;
        public MGInspector Inspector;
        public AssetSelector Selector;
        public Guid Id;
        private int _elapsed;

        public MGTextBlock Name => Selector.Children.OfType<MGTextBlock>().Single();
        public MGButton Button => Selector.Children.OfType<MGButton>().Single();

        public void Settle()
        {
            for (var frame = 0; frame < 4; frame++)
            {
                _elapsed += 16;
                Harness.AdvanceFrame(_elapsed);
            }
        }

        /// <summary>Rests the pointer on a point for longer than the delay of a tooltip.</summary>
        public void Hover(Microsoft.Xna.Framework.Point position)
        {
            for (var frame = 0; frame < 60; frame++)
            {
                _elapsed += 16;
                Harness.AdvanceFrame(_elapsed, position);
            }
        }

        public void Resize(int width)
        {
            Harness.Window.WindowWidth = width;
            Settle();
        }

        public void AssertButtonWhole(int buttonWidth)
        {
            Assert.Equal(buttonWidth, Button.LayoutBounds.Width);
            Assert.True(Button.LayoutBounds.Right <= Inspector.LayoutBounds.Right,
                $"button {Button.LayoutBounds}, inspector {Inspector.LayoutBounds}");
            Assert.True(Button.LayoutBounds.Left >= Selector.LayoutBounds.Left, Button.LayoutBounds.ToString());
        }
    }

    private static Field Create(Guid id, int width = WideWidth, bool readOnly = false)
    {
        var field = new Field { Harness = ContentBrowserViewTestHarness.Create(width, 300, surfaceWidth: 800), Id = id };
        field.Inspector = new MGInspector(field.Harness.Window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        field.Inspector.EditorRegistry.Register<Guid>(EditorInspectorOptions.AssetEditorKey, EditorAssetValueEditor.Create);
        field.Harness.Window.SetContent(field.Inspector);

        var builder = new InspectorBuilder();
        builder.Category("Model").Property("Model Asset",
            new InspectorProperty<Guid>(() => field.Id, readOnly ? null : value => { field.Id = value; return true; })
                .WithEditorKey(EditorInspectorOptions.AssetEditorKey));
        field.Inspector.Tree = builder.Build();
        field.Settle();
        field.Selector = field.Harness.Window.TraverseVisualTree().OfType<AssetSelector>().Single();
        return field;
    }

    private static string ToolTipText(MGElement element) => ((MGTextBlock)element.ToolTip.Content).Text;

    [Fact]
    public void AWideField_KeepsTheWholeName_WithTheButtonRightAfterIt()
    {
        var field = Create(LongId);

        Assert.Equal(LongName, field.Name.Text);
        Assert.Null(field.Name.ToolTip);
        Assert.Equal(field.Name.LayoutBounds.Right + field.Selector.Spacing, field.Button.LayoutBounds.Left);
    }

    [Fact]
    public void ANarrowField_KeepsTheButtonWhole_AndCutsTheNameWithItsFullNameAsToolTip()
    {
        var field = Create(LongId);
        var buttonWidth = field.Button.LayoutBounds.Width;

        field.Resize(NarrowWidth);

        field.AssertButtonWhole(buttonWidth);
        Assert.EndsWith(Ellipsis.ToString(), field.Name.Text);
        Assert.StartsWith(field.Name.Text[..^1], LongName);
        Assert.Equal(LongName, ToolTipText(field.Name));

        field.Resize(WideWidth);
        Assert.Equal(LongName, field.Name.Text);
        Assert.Null(field.Name.ToolTip);
    }

    [Fact]
    public void ANarrowField_WithAnUnknownOrNoAsset_KeepsTheButtonWhole()
    {
        var field = Create(UnknownId);
        var buttonWidth = field.Button.LayoutBounds.Width;

        field.Resize(NarrowWidth);

        field.AssertButtonWhole(buttonWidth);
        Assert.StartsWith("[c=Orange]", field.Name.Text);
        Assert.Contains(Ellipsis, field.Name.Text);
        Assert.Equal("Unknown (9f3c2a7e\u2026)", ToolTipText(field.Name));

        field.Selector.AssetId = Guid.Empty;
        field.Resize(230);
        field.AssertButtonWhole(buttonWidth);
        Assert.Contains("[i]", field.Name.Text);
    }

    [Fact]
    public void AnAssetChosenInANarrowField_IsCutToo()
    {
        var field = Create(Guid.Empty, NarrowWidth);
        var buttonWidth = field.Button.LayoutBounds.Width;

        field.Selector.AssetId = LongId;
        field.Settle();

        field.AssertButtonWhole(buttonWidth);
        Assert.EndsWith(Ellipsis.ToString(), field.Name.Text);
    }

    [Fact]
    public void TheFlipbooksDocument_ShowsTheWholeNameOfItsPreviewModel()
    {
        var harness = ContentBrowserViewTestHarness.Create(WideWidth, 300, surfaceWidth: 800);
        harness.Window.SetContent(new TextureFlipbooksAssetInspectorPanel(harness.Window).CreateContent());
        var field = new Field { Harness = harness };
        field.Settle();
        field.Selector = harness.Window.TraverseVisualTree().OfType<AssetSelector>().Single();

        field.Selector.AssetId = LongId;
        field.Settle();

        Assert.Equal(LongName, field.Name.Text);
        Assert.Null(field.Name.ToolTip);

        field.Resize(NarrowWidth);
        Assert.True(field.Button.LayoutBounds.Right <= NarrowWidth, field.Button.LayoutBounds.ToString());
        Assert.EndsWith(Ellipsis.ToString(), field.Name.Text);
    }

    [Fact]
    public void AtEveryWidth_TheButtonKeepsItsWholeWidth()
    {
        var field = Create(LongId);
        var buttonWidth = field.Button.LayoutBounds.Width;
        var narrowed = new List<string>();

        // Every pixel: the name can end anywhere against the room it is given.
        for (var width = 420; width >= NarrowWidth; width--)
        {
            field.Resize(width);
            if (field.Button.LayoutBounds.Width != buttonWidth)
            {
                narrowed.Add($"{width}: {field.Button.LayoutBounds.Width}");
            }
        }

        Assert.Empty(narrowed);
    }

    [Fact]
    public void AReadOnlyNarrowField_RefusesToBrowse_AndStillShowsItsFullNameOnHover()
    {
        var field = Create(LongId, NarrowWidth, readOnly: true);

        // The delay is counted on the wall clock, which the frames of the test do not move.
        ((MGToolTip)field.Name.ToolTip).ShowDelayOverride = TimeSpan.Zero;
        field.Hover(field.Name.LayoutBounds.Center);

        Assert.Same(field.Name.ToolTip, field.Harness.Desktop.ActiveToolTip);
        Assert.False(field.Button.IsEnabled);
    }

    [Fact]
    public void ANameWithBrackets_IsShownAsItIs_OnceCut()
    {
        var id = Guid.Parse("d1000000-0000-0000-0000-0000000000a2");
        AssetCatalog.AddInternal(new AssetInfo(id) { Name = "[b]" + LongName, FileName = "Models/bracket.staticModel" });

        var field = Create(id, NarrowWidth);

        var shown = string.Concat(field.Name.Runs.OfType<MGTextRunText>().Select(run => run.Text));
        Assert.StartsWith("[b]", shown);
        Assert.EndsWith(Ellipsis.ToString(), shown);
        Assert.Equal("[b]" + LongName, string.Concat(((MGTextBlock)field.Name.ToolTip.Content).Runs.OfType<MGTextRunText>().Select(run => run.Text)));
    }

    [Fact]
    public void AFrameOfACutField_AllocatesNoMoreThanAFrameOfAWholeName()
    {
        var id = Guid.Parse("d1000000-0000-0000-0000-0000000000a3");
        AssetCatalog.AddInternal(new AssetInfo(id) { Name = "Box", FileName = "Models/box.staticModel" });

        // Whole frames, not FitName alone: the difference between the two fields is the cut name and its tooltip.
        Assert.Equal(FrameBytes(Create(id, NarrowWidth)), FrameBytes(Create(LongId, NarrowWidth)));
    }

    private static long FrameBytes(Field field)
    {
        field.Settle();
        var before = AllocationWindow.Start();
        field.Settle();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Fact]
    public void ANarrowField_AtRest_AllocatesNothingOfItsOwn()
    {
        var field = Create(LongId, NarrowWidth);

        var before = AllocationWindow.Start();
        for (var index = 0; index < 100; index++)
        {
            field.Selector.FitName();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
