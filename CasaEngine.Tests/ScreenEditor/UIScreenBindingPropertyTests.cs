using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Layout;
using CasaEngine.EditorServices.ScreenEditor.Xaml;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

/// <summary>A <c>{Binding}</c> value is replaced, restored and copied like any other value of a property.</summary>
public class UIScreenBindingPropertyTests
{
    private const string Xaml =
        "<Window xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\">\r\n" +
        "  <TextBlock Name=\"title\" Text=\"Hello\" />\r\n" +
        "</Window>\r\n";

    [Fact]
    public void Undo_OfABindingAssignment_RemovesTheBinding()
    {
        var (document, title) = Open(Xaml);
        var command = new SetPropertyCommand(title, "Text", "{Binding A}");

        command.Execute();
        command.Undo();

        Assert.Equal(Xaml, Save(document));
    }

    [Fact]
    public void ClearingABoundProperty_WritesNoAttribute_AndUndoGivesTheBindingBack()
    {
        var (document, title) = Open(Xaml);
        new SetPropertyCommand(title, "Text", "{Binding A}").Execute();
        string bound = Save(document);
        var clear = new SetPropertyCommand(title, "Text", null);

        clear.Execute();
        Assert.DoesNotContain("Text=", Save(document));

        clear.Undo();
        Assert.Equal(bound, Save(document));
    }

    [Fact]
    public void ReplacingABinding_WritesTheNewValue_AlsoAfterUndoAndRedo()
    {
        var (document, title) = Open(Xaml);
        new SetPropertyCommand(title, "Text", "{Binding A}").Execute();
        var replace = new SetPropertyCommand(title, "Text", "World");

        replace.Execute();
        replace.Undo();
        replace.Execute();

        Assert.Contains("Text=\"World\"", Save(document));
    }

    [Fact]
    public void Undo_KeepsTheTextOfABindingReadFromTheFile()
    {
        string xaml = Xaml.Replace("Text=\"Hello\"", "Text=\"{Binding   A}\"");
        var (document, title) = Open(xaml);
        var command = new SetPropertyCommand(title, "Text", "World");

        command.Execute();
        command.Undo();

        Assert.Equal(xaml, Save(document));
    }

    [Fact]
    public void DeepClone_CopiesTheBinding()
    {
        var (_, title) = Open(Xaml);
        new SetPropertyCommand(title, "Text", "{Binding A}").Execute();

        var clone = title.DeepClone();

        Assert.Equal("{Binding A}", clone.Properties["Text"].EffectiveSerializedValue);
        Assert.NotSame(title.Properties["Text"].Binding, clone.Properties["Text"].Binding);
    }

    [Fact]
    public void Undo_OfAConstraint_GivesABoundSizeBack()
    {
        var (document, title) = Open(Xaml.Replace("Text=\"Hello\"", "Text=\"Hello\" Width=\"10\""));
        new SetPropertyCommand(title, "Width", "{Binding W}").Execute();
        string bound = Save(document);
        var command = new ApplyConstraintCommand(title, new DesignConstraint { Width = ConstraintAxis.Stretch });

        command.Execute();
        command.Undo();

        Assert.Equal(bound, Save(document));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Undo_OfAValueOverAPropertyElement_GivesTheElementBack(bool savedInBetween)
    {
        const string xaml =
            "<Window xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\">\r\n" +
            "  <Button Name=\"go\">\r\n" +
            "    <Button.Content>\r\n" +
            "      <TextBlock Text=\"Go\" />\r\n" +
            "    </Button.Content>\r\n" +
            "  </Button>\r\n" +
            "</Window>\r\n";
        var (document, button) = Open(xaml);
        var command = new SetPropertyCommand(button, "Content", "x");
        command.Execute();
        if (savedInBetween)
        {
            Assert.Contains("Content=\"x\"", Save(document));
        }

        command.Undo();
        string saved = Save(document);

        Assert.DoesNotContain("Content=", saved);
        Assert.Contains("<Button.Content>", saved);
        Assert.Contains("<TextBlock Text=\"Go\"", saved);
        if (!savedInBetween)
        {
            Assert.Equal(xaml, saved);
        }
    }

    [Fact]
    public void ADataBindingMarkup_StaysText()
    {
        var (document, title) = Open(Xaml);
        const string markup = "{dataBinding:MGBinding Path=Title}";

        new SetPropertyCommand(title, "Text", markup).Execute();

        Assert.Null(title.Properties["Text"].Binding);
        Assert.Equal(markup, title.Properties["Text"].SerializedValue);
        Assert.Contains(markup, Save(document));
    }

    private static (UIScreenDocument Document, UIScreenNode Title) Open(string xaml)
    {
        var document = new UIScreenXamlParser().Parse(xaml);
        return (document, document.Root!.Children[0]);
    }

    private static string Save(UIScreenDocument document) => new UIScreenXamlSerializer().Serialize(document);
}
