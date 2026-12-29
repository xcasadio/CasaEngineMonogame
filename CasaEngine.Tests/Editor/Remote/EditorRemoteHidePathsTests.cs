#nullable enable

using CasaEngine.Editor.Remote;
using Xunit;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>A message sent to a remote caller names no folder of this computer.</summary>
public sealed class EditorRemoteHidePathsTests
{
    [Theory]
    // An apostrophe in a folder name, quoted or not.
    [InlineData(@"Cannot read C:\Users\Sean O'Brien\models\crate.obj.", "Cannot read crate.obj.")]
    [InlineData(@"Cannot read 'C:\Users\Sean O'Brien\models\crate.obj'.", "Cannot read 'crate.obj'.")]
    [InlineData(@"Cannot read 'C:\Users\James' Files\crate.obj'.", "Cannot read 'crate.obj'.")]
    // Two quoted files: the text between them stays.
    [InlineData(@"'C:\a\crate.obj' and 'C:\b\barrel.obj' differ.", "'crate.obj' and 'barrel.obj' differ.")]
    // A relative path that goes up.
    [InlineData(@"Cannot read '..\..\Users\someone\crate.obj'.", "Cannot read 'crate.obj'.")]
    [InlineData("Cannot read ../../Users/someone/crate.obj.", "Cannot read crate.obj.")]
    [InlineData(@"Cannot read \\server\share\Sean O'Brien\crate.obj", "Cannot read crate.obj")]
    [InlineData("The model was reimported...", "The model was reimported...")]
    public void NoFolderOfThisComputerIsNamed(string text, string expected)
        => Assert.Equal(expected, EditorRemoteReimportCommands.HidePaths(text, @"D:\project", null));
}
