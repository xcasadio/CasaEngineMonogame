using CasaEngine.Editor.Inspector;
using CasaEngine.Tests.ContentBrowser;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>A slider row of the Inspector puts the name above the slider when the value column has no room for a usable track and the
/// value (MGUI ADR-0074).</summary>
public sealed class SliderTwoLevelsTests
{
    private const int Wide = 600;
    private const int Narrow = 280;
    private const int MinimumTrack = 60;
    private const string Id = "Parameters/Bands";

    private sealed class Rig
    {
        public ContentBrowserViewTestHarness Harness = null!;
        public MGInspector Inspector = null!;
        private int _elapsed;

        public InspectorRow Row
        {
            get
            {
                Assert.True(Inspector.Tree.TryFind(Id, out var node));
                Assert.True(Inspector.TryGetRow(node, out var row));
                return row;
            }
        }

        public MGSlider Slider => Assert.IsType<MGSlider>(Row.Editor.Element);

        public void Resize(int width)
        {
            Harness.Window.WindowWidth = width;
            Settle();
        }

        public void Settle()
        {
            for (int frame = 0; frame < 4; frame++)
            {
                Harness.AdvanceFrame(_elapsed += 16);
            }
        }
    }

    private static Rig Create(int width)
    {
        var harness = ContentBrowserViewTestHarness.Create(width, 400, surfaceWidth: 800);
        var inspector = new MGInspector(harness.Window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            EditorRegistry = EditorInspectorOptions.CreateEditorRegistry(),
        };
        harness.Window.SetContent(inspector);
        float value = 6f;
        var property = new InspectorProperty<float>(() => value, x => { value = x; return true; })
            .WithMetadata(new InspectorPropertyMetadata { Minimum = 0d, Maximum = 20d })
            .WithEditorKey(EditorInspectorOptions.SliderEditorKey);
        InspectorBuilder builder = new();
        builder.Category("Parameters").Property("Bands", property);
        inspector.Tree = builder.Build();
        var rig = new Rig { Harness = harness, Inspector = inspector };
        rig.Settle();
        return rig;
    }

    private static int Track(MGSlider slider) => slider.LayoutBounds.Width - slider.ActualThumbWidth
        - slider.ValueLabelComponent.Element.LayoutBounds.Width;

    // The number fields are written with a point whatever the culture of the PC is: the value beside the slider is too.
    [Fact]
    public void TheValueBesideTheSlider_IsWrittenWithAPoint()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
        try
        {
            var rig = Create(Wide);

            Assert.Equal("6.00", rig.Slider.ValueLabelComponent.Element.Text);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void AWideInspector_KeepsTheNameBesideTheSlider()
    {
        var rig = Create(Wide);

        Assert.False(rig.Row.IsStacked);
    }

    [Fact]
    public void ANarrowInspector_PutsTheNameAboveASliderOfTheFullWidth()
    {
        var rig = Create(Narrow);

        Assert.True(rig.Row.IsStacked);
        Assert.True(rig.Slider.LayoutBounds.Width > Narrow / 2, $"The slider is {rig.Slider.LayoutBounds.Width} wide");
        Assert.True(Track(rig.Slider) >= MinimumTrack, $"The track is {Track(rig.Slider)} wide");
    }

    [Fact]
    public void WhileResizing_TheShapeChangesOnceAndEachShapeHasAUsableTrack()
    {
        var rig = Create(200);
        bool wasStacked = rig.Row.IsStacked;
        Assert.True(wasStacked);
        int changes = 0;

        for (int width = 200; width <= Wide; width += 3)
        {
            rig.Resize(width);
            bool stacked = rig.Row.IsStacked;
            rig.Settle();
            Assert.Equal(stacked, rig.Row.IsStacked);
            changes += stacked != wasStacked ? 1 : 0;
            wasStacked = stacked;
            if (width >= Narrow)
            {
                Assert.True(Track(rig.Slider) >= MinimumTrack, $"At {width} the track is {Track(rig.Slider)} wide");
            }
        }

        Assert.Equal(1, changes);
        Assert.False(wasStacked);
    }

    [Fact]
    public void AfterTheColumnIsFittedToTheNames_ASliderBesideItsNameStillHasAUsableTrack()
    {
        var rig = Create(Wide);

        rig.Inspector.FitLabelColumnToNames();
        rig.Settle();

        Assert.False(rig.Row.IsStacked);
        Assert.True(Track(rig.Slider) >= MinimumTrack);
    }
}
