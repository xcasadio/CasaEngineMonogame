using System;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.ContentBrowser.Services;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

[Collection(ProjectEnvironmentCollection.Name)]
public sealed class FileSystemScannerTests : IDisposable
{
    private readonly string _rootPath;

    public FileSystemScannerTests()
    {
        _rootPath = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame_ContentBrowserTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_rootPath);
    }

    [Fact]
    public void ScanDirectory_BuildsFoldersAndFilesTree()
    {
        var texturesPath = Path.Combine(_rootPath, "Textures");
        Directory.CreateDirectory(texturesPath);
        File.WriteAllText(Path.Combine(texturesPath, "hero.png"), "texture-data");

        var root = FileSystemScanner.ScanDirectory(_rootPath);

        Assert.True(root.IsDirectory);
        Assert.Single(root.SubFolders);
        var folder = Assert.Single(root.SubFolders);
        Assert.Equal("Textures", folder.Name);

        var file = Assert.Single(folder.Files);
        Assert.Equal("hero.png", file.Name);
        Assert.Equal(ContentItemType.Texture, file.Type);
        Assert.Equal(folder, file.Parent);
    }

    [Fact]
    public void Refresh_UpdatesDirectoryChildrenInPlace()
    {
        var root = FileSystemScanner.ScanDirectory(_rootPath);
        Assert.Empty(root.Children);

        var createdFile = Path.Combine(_rootPath, "new-file.cs");
        File.WriteAllText(createdFile, "class Demo {}\n");

        FileSystemScanner.Refresh(root);

        var file = Assert.Single(root.Files);
        Assert.Equal("new-file.cs", file.Name);
        Assert.Equal(ContentItemType.Script, file.Type);
    }

    [Fact]
    public void ScanDirectory_RefusedFolder_IsReportedOnce()
    {
        var refused = new DirectoryInfo(Path.Combine(_rootPath, "Refused"));
        refused.Create();
        var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        DirectorySecurity security = refused.GetAccessControl();
        security.AddAccessRule(rule);
        refused.SetAccessControl(security);
        var logger = new WarningRecorder();
        Logs.AddLogger(logger);
        try
        {
            FileSystemScanner.ScanDirectory(_rootPath);
            FileSystemScanner.ScanDirectory(_rootPath);

            Assert.Contains(refused.FullName, Assert.Single(logger.Warnings));
        }
        finally
        {
            Logs.RemoveLogger(logger);
            security.RemoveAccessRule(rule);
            refused.SetAccessControl(security);
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_rootPath))
        {
            Directory.Delete(_rootPath, true);
        }
    }
}