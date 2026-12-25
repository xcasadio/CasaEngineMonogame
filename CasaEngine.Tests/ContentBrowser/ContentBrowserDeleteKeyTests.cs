using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.Controls;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

public sealed class ContentBrowserDeleteKeyTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeleteRequest_AsksOnlyForAFolderBelowTheRoot(bool belowTheRoot)
    {
        ContentBrowserViewTestHarness harness = ContentBrowserViewTestHarness.Create();
        var messageBoxes = new EditorMessageBoxes(harness.Desktop);
        // The constructor needs the editor; asking the question only needs the message boxes.
        var panel = (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));
        typeof(ContentBrowserPanel).GetField("_messageBoxes", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(panel, messageBoxes);
        var root = new ContentItem(@"D:\Project", true);
        var folder = new ContentItem(@"D:\Project\Sprites", true) { Parent = root };

        typeof(ContentBrowserPanel).GetMethod("OnDeleteItemRequested", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(panel, new object[] { belowTheRoot ? folder : root });

        Assert.Equal(belowTheRoot, messageBoxes.HasPendingOrOpen);
    }
}
