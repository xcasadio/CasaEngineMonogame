using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Text;
using Newtonsoft.Json;
using Thickness = MonoGame.Extended.Thickness;
using Orientation = MGUI.Core.UI.Orientation;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.ProjectLauncher;

/// <summary>
/// MGUI-based project launcher that lists recent projects and allows creating or
/// opening a project at application startup.
/// </summary>
public class ProjectLauncherWindow
{
    private readonly MGWindow _parentWindow;
    private readonly Action<string> _requestOpenProject;
    private readonly Action<string, string> _requestCreateProject;
    private readonly EditorMessageBoxes _messageBoxes;
    private readonly RecentProjectsStore _recentStore;
    private MGWindow _launcherWindow;
    private MGListBox<string> _recentList;
    private EditorDialog _dialog;
    private Action _createFromForm;
    private MGTextBox _newProjectName;

    // The list gives up its room to the new project form, which the launcher is too small to hold under all of it.
    private const int ListHeight = 280;
    private const int ListHeightWithForm = 150;
    private readonly Action _closedWithoutProject;
    private bool _chose;
    private List<string> _recentProjects;

    public ProjectLauncherWindow(
        MGWindow parentWindow,
        Action<string> requestOpenProject,
        Action<string, string> requestCreateProject)
        : this(parentWindow, requestOpenProject, requestCreateProject, null, null)
    {
    }

    /// <param name="messageBoxes">The editor's shared message box queue (ADR-0041); null gives this launcher a queue of its own.</param>
    /// <param name="userFolder">Where the recent projects are kept; null is the folder of the user preferences.</param>
    internal ProjectLauncherWindow(
        MGWindow parentWindow,
        Action<string> requestOpenProject,
        Action<string, string> requestCreateProject,
        EditorMessageBoxes messageBoxes,
        string userFolder,
        Action closedWithoutProject = null)
    {
        _closedWithoutProject = closedWithoutProject;
        _parentWindow = parentWindow;
        _requestOpenProject = requestOpenProject;
        _requestCreateProject = requestCreateProject;
        _messageBoxes = messageBoxes ?? new EditorMessageBoxes(parentWindow.Desktop);
        _recentStore = new RecentProjectsStore(Path.Combine(
            userFolder ?? Path.GetDirectoryName(EditorPreferencesStore.DefaultFilePath),
            RecentProjectsStore.FileName));
    }

    /// <param name="newProject">True opens the launcher on its new project form.</param>
    public void Show(bool newProject = false)
    {
        _recentProjects = _recentStore.Load();

        const int Width = 700;
        const int Height = 480;
        var dialog = new EditorDialog(_parentWindow, Width, Height, "Open a project");
        _dialog = dialog;
        _createFromForm = null;
        _chose = false;
        _launcherWindow = dialog.Window;
        _launcherWindow.WindowClosed += (_, _) =>
        {
            if (!_chose)
            {
                _closedWithoutProject?.Invoke();
            }
        };

        var outerStack = new MGStackPanel(_launcherWindow, Orientation.Vertical)
        {
            Spacing = 8
        };
        outerStack.Margin = new Thickness(12);

        outerStack.TryAddChild(new MGTextBlock(_launcherWindow, "[b]Recent Projects[/b]"));

        // The second click of a double-click must not undo the selection the first one made.
        _recentList = new MGListBox<string>(_launcherWindow) { CanDeselectByClickingSelectedItem = false };
        _recentList.SetItemsSource(_recentProjects);
        _recentList.ItemTemplate = path => new MGTextBlock(_launcherWindow, FTTokenizer.EscapeMarkdown(Path.GetFileName(path)) + "\n[i]" + FTTokenizer.EscapeMarkdown(path))
        {
            VerticalAlignment = VerticalAlignment.Center
        };
        _recentList.PreferredHeight = ListHeight;
        outerStack.TryAddChild(_recentList);

        var buttonRow = new MGStackPanel(_launcherWindow, Orientation.Horizontal)
        {
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        var openButton = new MGButton(_launcherWindow, _ => OpenSelectedProject());
        openButton.SetContent(new MGTextBlock(_launcherWindow, "Open Selected"));
        openButton.PreferredWidth = 120;
        buttonRow.TryAddChild(openButton);

        var browseButton = new MGButton(_launcherWindow, _ => BrowseForProject());
        browseButton.SetContent(new MGTextBlock(_launcherWindow, "Browse"));
        browseButton.PreferredWidth = 90;
        buttonRow.TryAddChild(browseButton);

        var newButton = new MGButton(_launcherWindow, _ => ShowNewProjectForm(outerStack, buttonRow));
        newButton.SetContent(new MGTextBlock(_launcherWindow, "New Project"));
        newButton.PreferredWidth = 110;
        buttonRow.TryAddChild(newButton);

        outerStack.TryAddChild(buttonRow);
        dialog.Open(outerStack, _recentList, () =>
        {
            // The main button is Create while the new project form is shown, else Open Selected. Both close the launcher
            // themselves, and keep it open when they refuse.
            if (_createFromForm != null)
            {
                _createFromForm();
            }
            else
            {
                OpenSelectedProject();
            }

            return false;
        });

        _recentList.MouseHandler.LMBClickedInside += (_, e) =>
        {
            if (e.IsDoubleClick)
            {
                OpenSelectedProject();
            }
        };

        if (newProject)
        {
            ShowNewProjectForm(outerStack, buttonRow);
        }
    }

    private void OpenSelectedProject()
    {
        // SelectedValue is empty for an item moved to out of view.
        var selected = _recentList.SelectedDataItems.FirstOrDefault();
        if (selected == null)
        {
            return;
        }

        TryOpenProject(selected);
    }

    private void BrowseForProject()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Open a CasaEngine Project",
            Filter = "CasaEngine project files (*.json)|*.json",
            CheckFileExists = true
        };

        if (dialog.ShowDialog() == DialogResult.OK)
        {
            AddToRecent(dialog.FileName);
            TryOpenProject(dialog.FileName);
        }
    }

    private void TryOpenProject(string fileName)
    {
        if (!File.Exists(fileName))
        {
            _messageBoxes.ShowMessage(
                "File Not Found",
                $"Project file not found:\n{fileName}\n\nIt will be removed from the recent list.");

            _recentProjects.Remove(fileName);
            ShowRecentProjects();
            _recentStore.Save(_recentProjects);
            return;
        }

        AddToRecent(fileName);
        _recentStore.Save(_recentProjects);

        _chose = true;
        _launcherWindow.TryCloseWindow();
        _requestOpenProject(fileName);
    }

    private void ShowNewProjectForm(MGStackPanel outerStack, MGStackPanel buttonRow)
    {
        if (_createFromForm != null)
        {
            _dialog.Focus(_newProjectName);
            return;
        }

        var formStack = new MGStackPanel(_launcherWindow, Orientation.Vertical) { Spacing = 6 };

        formStack.TryAddChild(new MGTextBlock(_launcherWindow, "[b]New Project[/b]"));

        var nameRow = new MGStackPanel(_launcherWindow, Orientation.Horizontal) { Spacing = 6 };
        nameRow.TryAddChild(new MGTextBlock(_launcherWindow, "Name:") { VerticalAlignment = VerticalAlignment.Center, PreferredWidth = 80 });
        var nameBox = new MGTextBox(_launcherWindow);
        nameBox.SetText("MyProject");
        nameBox.PreferredWidth = 260;
        nameRow.TryAddChild(nameBox);
        formStack.TryAddChild(nameRow);

        var pathRow = new MGStackPanel(_launcherWindow, Orientation.Horizontal) { Spacing = 6 };
        pathRow.TryAddChild(new MGTextBlock(_launcherWindow, "Path:") { VerticalAlignment = VerticalAlignment.Center, PreferredWidth = 80 });
        var pathBox = new MGTextBox(_launcherWindow);
        pathBox.SetText(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        pathBox.PreferredWidth = 200;
        pathRow.TryAddChild(pathBox);
        var folderButton = new MGButton(_launcherWindow, _ =>
        {
            using var dialog = new FolderBrowserDialog { Description = "Select project folder" };
            if (dialog.ShowDialog() == DialogResult.OK)
            {
                pathBox.SetText(dialog.SelectedPath);
            }
        });
        folderButton.SetContent(new MGTextBlock(_launcherWindow, "…"));
        folderButton.PreferredWidth = 28;
        pathRow.TryAddChild(folderButton);
        formStack.TryAddChild(pathRow);

        var createRow = new MGStackPanel(_launcherWindow, Orientation.Horizontal) { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };

        var cancelBtn = new MGButton(_launcherWindow, _ =>
        {
            outerStack.TryRemoveChild(formStack);
            _createFromForm = null;
            _recentList.PreferredHeight = ListHeight;
            _dialog.Focus(_recentList);
        });
        cancelBtn.SetContent(new MGTextBlock(_launcherWindow, "Cancel"));
        cancelBtn.PreferredWidth = 80;
        createRow.TryAddChild(cancelBtn);

        void Create()
        {
            var name = nameBox.Text?.Trim();
            var path = pathBox.Text?.Trim();

            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(path))
            {
                _messageBoxes.ShowMessage("Validation", "Please enter a project name and path.");
                return;
            }

            if (!Directory.Exists(path))
            {
                try
                {
                    Directory.CreateDirectory(path);
                }
                catch (Exception ex)
                {
                    _messageBoxes.ShowMessage("Error", $"Cannot create directory:\n{ex.Message}");
                    return;
                }
            }

            // Refused with the launcher still open, and before the project is listed as recent.
            if (EditorProjectAuthoringService.FindExistingProjectFile(name, path) is { } existingFile)
            {
                _messageBoxes.ShowMessage("New Project", EditorProjectAuthoringService.DescribeOccupiedProjectFolder(existingFile));
                return;
            }

            // Listed as recent by the editor, once the project exists.
            _chose = true;
            _launcherWindow.TryCloseWindow();
            _requestCreateProject(name, path);
        }

        var createBtn = new MGButton(_launcherWindow, _ => Create());
        createBtn.SetContent(new MGTextBlock(_launcherWindow, "Create"));
        createBtn.PreferredWidth = 80;
        createRow.TryAddChild(createBtn);

        formStack.TryAddChild(createRow);
        _recentList.PreferredHeight = ListHeightWithForm;
        outerStack.TryAddChild(formStack);
        _createFromForm = Create;
        _newProjectName = nameBox;
        _dialog.Focus(nameBox);
    }

    private void AddToRecent(string fileName)
    {
        _recentProjects.Remove(fileName);
        _recentProjects.Insert(0, fileName);
        ShowRecentProjects();
    }

    private void ShowRecentProjects()
    {
        // The selection is kept by index: it must not move to another project.
        _recentList.SelectedItems = null;
        _recentList.SetItemsSource(_recentProjects.ToList());
    }
}
