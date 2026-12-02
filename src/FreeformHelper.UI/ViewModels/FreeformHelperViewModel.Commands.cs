using CommunityToolkit.Mvvm.Input;
using FreeformHelper.Application.Services;
using FreeformHelper.UI.Interaction;

namespace FreeformHelper.UI.ViewModels;

/// <summary>
/// This partial class of <see cref="FreeformHelperViewModel"/> defines and initializes
/// all the commands that the UI can bind to, exposing various functionalities to the user.
/// </summary>
public sealed partial class FreeformHelperViewModel
{
    // --- Public Properties for Commands ---

    /// <summary>
    /// Gets the command to open a DXF file.
    /// </summary>
    public IAsyncRelayCommand OpenDxfCommand => _generalCommands.OpenDxfCommand;
    /// <summary>
    /// Gets the command to perform pad matching.
    /// </summary>
    public IAsyncRelayCommand MatchCommand => Matching.MatchCommand;
    /// <summary>
    /// Gets the command to import a Step 1 regular visibility mask CSV.
    /// </summary>
    public IAsyncRelayCommand ImportRegularVisibilityMaskCommand => RegularMask.ImportRegularVisibilityMaskCommand;
    /// <summary>
    /// Gets the command to clear the imported Step 1 regular visibility mask CSV.
    /// </summary>
    public IRelayCommand ClearRegularVisibilityMaskCommand => RegularMask.ClearRegularVisibilityMaskCommand;
    /// <summary>
    /// Gets the command to automatically detect freeform pads.
    /// </summary>
    public IAsyncRelayCommand AutoDetectFreeformsCommand => Matching.AutoDetectFreeformsCommand;
    /// <summary>
    /// Gets the command to clear Step 1 result.
    /// </summary>
    public IRelayCommand ClearStep1ResultCommand => Matching.ClearStep1ResultCommand;
    /// <summary>
    /// Gets the command to clear Step 2 result.
    /// </summary>
    public IRelayCommand ClearStep2ResultCommand => Matching.ClearStep2ResultCommand;
    /// <summary>
    /// Gets the command to clear Step 3 result.
    /// </summary>
    public IRelayCommand ClearStep3ResultCommand => _generalCommands.ClearStep3ResultCommand;
    /// <summary>
    /// Gets the command to clear Step 4 result.
    /// </summary>
    public IRelayCommand ClearStep4ResultCommand => _generalCommands.ClearStep4ResultCommand;
    /// <summary>
    /// Gets the command to clear Step 5 result.
    /// </summary>
    public IRelayCommand ClearStep5ResultCommand => _generalCommands.ClearStep5ResultCommand;
    /// <summary>
    /// Gets the command to fit the canvas content to view.
    /// </summary>
    public IRelayCommand FitCommand => _generalCommands.FitCommand;
    /// <summary>
    /// Gets the command to undo the last action.
    /// </summary>
    public IRelayCommand UndoCommand => _generalCommands.UndoCommand;
    /// <summary>
    /// Gets the command to set the freeform type of selected pads to None.
    /// </summary>
    public IRelayCommand SetFreeformNoneCommand => Matching.SetFreeformNoneCommand;
    /// <summary>
    /// Gets the command to set the freeform type of selected pads to X-Way.
    /// </summary>
    public IRelayCommand SetFreeformXCommand => Matching.SetFreeformXCommand;
    /// <summary>
    /// Gets the command to set the freeform type of selected pads to Y-Way.
    /// </summary>
    public IRelayCommand SetFreeformYCommand => Matching.SetFreeformYCommand;
    /// <summary>
    /// Gets the command to set the freeform type of selected pads to XY-Way.
    /// </summary>
    public IRelayCommand SetFreeformXYCommand => Matching.SetFreeformXYCommand;

    private readonly GeneralCommands _generalCommands;
    private MatchingWorkspaceViewModel Matching => _generalCommands.Matching;

    /// <summary>Creates the general commands once during construction.</summary>
    private GeneralCommands CreateGeneralCommands()
    {
        var openDxf = CreateEditingAsyncCommand(OpenDxfAsync);
        Func<Action, IRelayCommand> createCommand = execute => CreateEditingCommand(execute);
        var matching = new MatchingWorkspaceViewModel(
            new MatchingWorkspaceNotifications(OnPropertyChanging, OnPropertyChanged),
            new MatchingCommandOperations(MatchAsync, AutoDetectFreeformsAsync,
                () => ClearWorkflowStep(WorkflowStepId.Step1Match),
                () => ClearWorkflowStep(WorkflowStepId.Step2Freeform), SetFreeformForSelection));
        matching.InitializeMatchCommand(CreateEditingAsyncCommand);
        RegularMask.InitializeCommands(CreateEditingAsyncCommand, createCommand);
        matching.InitializeWorkflowCommands(CreateEditingAsyncCommand, createCommand);
        var commands = new GeneralCommands(
            OpenDxfCommand: openDxf,
            ClearStep3ResultCommand: CreateEditingCommand(() => ClearWorkflowStep(WorkflowStepId.Step3NotchPreview)),
            ClearStep4ResultCommand: CreateEditingCommand(() => ClearWorkflowStep(WorkflowStepId.Step4IndexDiagnostics)),
            ClearStep5ResultCommand: CreateEditingCommand(() => ClearWorkflowStep(WorkflowStepId.Step5Export)),
            FitCommand: CreateEditingCommand(() => CanvasHost?.FitToContent()),
            UndoCommand: CreateEditingCommand(Undo, () => CanUndo), // Undo command with a CanExecute condition.
            Matching: matching);
        matching.InitializeTagCommands(createCommand);
        return commands;
    }
}
