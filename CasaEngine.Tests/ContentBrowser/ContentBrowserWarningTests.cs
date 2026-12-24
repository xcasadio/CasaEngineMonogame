using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

public sealed class ContentBrowserWarningTests
{
    // One operation can report several warnings before the panel shows them: a Tiled map and a reused image.
    [Fact]
    public void TwoWarningsOfTheSameOperation_AreBothShown()
    {
        // The constructor needs a window; keeping the message to show does not.
        var panel = (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));
        FieldInfo? pending = typeof(ContentBrowserPanel).GetField("_pendingOperationWarning", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo? report = typeof(ContentBrowserPanel).GetMethod("OnFileOperationWarning", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(pending);
        Assert.NotNull(report);

        report.Invoke(panel, new object[] { "Imported Tiled map with warnings:" });
        report.Invoke(panel, new object[] { "Identical image already imported, reused:" });

        var message = (string)pending.GetValue(panel)!;
        Assert.Contains("Tiled map", message);
        Assert.Contains("Identical image", message);
    }
}
