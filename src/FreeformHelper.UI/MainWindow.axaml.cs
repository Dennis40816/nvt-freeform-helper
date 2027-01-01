using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FreeformHelper.UI.Services;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI;

/// <summary>
/// Represents the main application window of the FreeformHelper UI.
/// This class handles window-level events and interactions, particularly related to application shutdown.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly WindowNotificationManager _notificationManager;
    private readonly MainWindowCloseSeams _closeSeams;
    private bool _isClosePending;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindow"/> class.
    /// </summary>
    public MainWindow() : this(new MainWindowCloseSeams(ConfirmSaveOnCloseAsync))
    {
    }

    internal MainWindow(MainWindowCloseSeams closeSeams)
    {
        _closeSeams = closeSeams;
        StartupPerfTracker.Mark("window.initcomponent-start");
        InitializeComponent(); // Initializes the Avalonia UI components defined in MainWindow.axaml.
        StartupPerfTracker.Mark("window.initcomponent-complete");
        _notificationManager = new WindowNotificationManager(this)
        {
            Position = NotificationPosition.TopRight,
            MaxItems = 3
        };
        StartupPerfTracker.Mark("workspace.startup-overlay-hidden", "disabled");
        AddHandler(Button.ClickEvent, OnShellTabClick);
        Closing += OnClosing; // Subscribes to the window's Closing event to handle unsaved changes.
    }

    public void SetShellViewModel(ViewModels.ShellViewModel shellViewModel)
    {
        var helper = shellViewModel.FreeformHelper;
        helper.PickSaveProjectPathAsync = new MainWindowFilePickerService(StorageProvider).SaveProjectAsync;
        helper.ConfirmEmbedDxfAsync = () => Views.ProjectDialogPrompts.ConfirmEmbedDxfAsync(this);
        DataContext = shellViewModel;
        Closed += (_, _) =>
        {
            helper.PickSaveProjectPathAsync = null;
            helper.ConfirmEmbedDxfAsync = null;
            shellViewModel.Dispose();
        };
    }

    private void OnShellTabClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is ToggleButton { Tag: ViewModels.ShellPage page } button &&
            button.Classes.Contains("shellTab") && DataContext is ViewModels.ShellViewModel shell)
        {
            // ToggleButton toggles before Click; restore the projection while retaining its binding.
            button.SetCurrentValue(ToggleButton.IsCheckedProperty, shell.SelectedPage == page);
        }
    }

    public void ShowTopToast(string message, NotificationType type = NotificationType.Information)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        _notificationManager.Show(new Notification(
            title: "Freeform Helper",
            message: message,
            type: type,
            expiration: TimeSpan.FromSeconds(2.5)));
    }

    /// <summary>
    /// Event handler for the window's Closing event. This method asynchronously prompts the user
    /// to save changes if there are unsaved modifications to the project before the application exits.
    /// </summary>
    /// <param name="sender">The source of the event (this window).</param>
    /// <param name="e">Event arguments containing a <c>Cancel</c> property that can prevent closure.</param>
    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_isClosePending)
        {
            e.Cancel = true;
            return;
        }

        if (DataContext is not ShellViewModel shell || !shell.FreeformHelper.ShouldPromptSaveOnExit())
        {
            return;
        }

        e.Cancel = true;
        _isClosePending = true;
        shell.UiEvents.Run("Window.ClosingSave", _ => SaveBeforeClosingAsync(shell.FreeformHelper), CancellationToken.None);
    }

    private async Task SaveBeforeClosingAsync(FreeformHelperViewModel helper)
    {
        try
        {
            var choice = await _closeSeams.ConfirmSaveAsync(this);
            if (!await ProjectCloseWorkflow.CanCloseAsync(choice, helper.TryStartSaveProjectCommandAsync)) return;

            Closing -= OnClosing;
            Close();
        }
        finally
        {
            _isClosePending = false;
        }
    }

    private static Task<bool?> ConfirmSaveOnCloseAsync(Window owner)
    {
        var dialog = new Views.ConfirmDialog(
            "Unsaved project",
            "Save before exiting?",
            "Save and exit",
            "Exit without saving",
            emphasizeCancel: true,
            confirmTip: "Save the project and exit.",
            cancelTip: "Exit without saving the project.",
            consequenceText: "Project has not been saved.",
            dismissText: "Cancel",
            dismissTip: "Keep the project open.");
        return dialog.ShowDialog<bool?>(owner);
    }

    private void OpenSettingsWindow_Click(object? sender, RoutedEventArgs e)
    {
        this.GetVisualDescendants().OfType<Views.FreeformHelperView>().SingleOrDefault()
            ?.OpenSettingsWindow_Click(sender, e);
    }
}

internal sealed record MainWindowCloseSeams(Func<Window, Task<bool?>> ConfirmSaveAsync);
