using CasaEngine.Editor.Controls;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed class EditorClipboardTests
{
    private readonly List<string> _warnings = new();

    [Fact]
    public void AFailedCopyGivesOneWarning()
    {
        EditorClipboard.Copy("text", _ => throw new InvalidOperationException("locked"), _warnings.Add);

        Assert.Contains("locked", Assert.Single(_warnings));
    }

    [Fact]
    public void InvalidContentIsNotPasted_AndGivesAWarning()
    {
        Assert.False(EditorClipboard.TryReadScreenNode("<not xaml", out var document, _warnings.Add));

        Assert.Null(document);
        Assert.Single(_warnings);
    }
}
