// Copyright (c) 2026 Dennis Liu. All rights reserved.

using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Export;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using NotchExportFileType = FreeformHelper.UI.ViewModels.FreeformHelperViewModel.NotchExportFileType;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class NotchWorkspaceViewModel
{
    private NotchExportWorkflow _notchExportWorkflow = null!;

    private NotchExportFileTypeOption _selectedNotchExportFileTypeOption;
    private NotchExportProfileOption _selectedNotchExportProfileOption;

    /// <summary>Gets or sets the selected Step 5 export file type.</summary>
    public NotchExportFileTypeOption SelectedNotchExportFileTypeOption
    {
        get => _selectedNotchExportFileTypeOption;
        set
        {
            if (EqualityComparer<NotchExportFileTypeOption>.Default.Equals(_selectedNotchExportFileTypeOption, value)) return;
            OnPropertyChanging();
            _selectedNotchExportFileTypeOption = value;
            _exportOperations.FileTypeChanged(value);
            OnPropertyChanged();
        }
    }

    /// <summary>Gets or sets the selected C export profile.</summary>
    public NotchExportProfileOption SelectedNotchExportProfileOption
    {
        get => _selectedNotchExportProfileOption;
        set
        {
            if (EqualityComparer<NotchExportProfileOption>.Default.Equals(_selectedNotchExportProfileOption, value)) return;
            OnPropertyChanging();
            _selectedNotchExportProfileOption = value;
            _exportOperations.ProfileChanged(value);
            OnPropertyChanged();
        }
    }

    /// <summary>Gets or sets the latest Step 5 export summary.</summary>
    [ObservableProperty] private string _notchExportSummary = ExportNotRunSummary;

    /// <summary>Gets the available export file types.</summary>
    public IReadOnlyList<NotchExportFileTypeOption> NotchExportFileTypeOptions { get; private set; } = null!;

    /// <summary>Gets the available C export profiles.</summary>
    public IReadOnlyList<NotchExportProfileOption> NotchExportProfileOptions { get; private set; } = null!;

    internal void InitializeExportOptions()
    {
        NotchExportFileTypeOptions = BuildNotchExportFileTypeOptions();
        NotchExportProfileOptions = BuildNotchExportProfileOptions();
        _selectedNotchExportFileTypeOption = NotchExportFileTypeOptions[0];
        _selectedNotchExportProfileOption = NotchExportProfileOptions[0];
    }

    internal void InitializeExportWorkflow()
        => _notchExportWorkflow = new(
            _exportOperations.CreatePorts(BuildNotchTableForExportAsync), _exportOperations.WorkflowOperations);

    internal async Task ExportNotchAsync()
    {
        var target = _notchExportWorkflow.ResolveDynamicNotchExportTarget();
        await _notchExportWorkflow.ExportNotchTableAsync(
            exportKind: target.ExportKind,
            operationName: "Export notch table",
            baseName: "notch_table",
            extension: target.Extension,
            serialize: target.Serialize,
            allowSelectionExportTypeOverride: true);
    }

    private async Task<NotchTable?> BuildNotchTableForExportAsync(
        CadPadSet cad,
        RegularGrid grid,
        string exportKind,
        bool allowExportTypeSelection = false)
    {
        var status = _exportOperations.WorkflowOperations.CreateStatus("BuildNotchTableForExport");
        if (!_notchExportWorkflow.TryPassNotchExportWorkflowGate(exportKind, status))
        {
            return null;
        }

        _notchExportWorkflow.ReportExportStage(exportKind, 2, "Generating notch table");
        var generationProgress = _notchExportWorkflow.CreateNotchGenerationProgressReporter(exportKind);
        var generation = await _exportOperations.GenerateAsync(
            cad,
            grid,
            $"{exportKind} export stage 2",
            generationProgress);
        if (generation is null)
        {
            return null;
        }

        var table = generation.Table;
        var crossIcMismatch = generation.CrossIcMismatch;
        if (table.Rows.Count == 0)
        {
            _notchExportWorkflow.ReportNotchExportNoRows(status, exportKind);
            return null;
        }

        _notchExportWorkflow.ReportNotchExportStage2Summary(status, exportKind, table, crossIcMismatch);

        var (safetyAudit, refreshMessage) = _exportOperations.ReadSafetyAudit();
        if (_exportOperations.GetSelectionDialog() is null)
        {
            return _notchExportWorkflow.ResolveNotchExportTableWithoutSelectionDialog(status, exportKind, table, safetyAudit);
        }

        var isCurrent = _notchExportWorkflow.CaptureGenerationCurrency();
        _notchExportWorkflow.ReportExportStage(exportKind, 3, "Waiting row selection dialog");
        NotchExportSelectionViewModel selectionViewModel = CreateNotchExportSelectionViewModel(
            table, allowExportTypeSelection, generation.ExportSettings.Notch.NullValue);
        selectionViewModel.ReadSafetyAudit = _exportOperations.ReadSafetyAudit;
        selectionViewModel.AttachSimulationSafetyAudit(safetyAudit, refreshMessage);
        var selectedTable = await _exportOperations.GetSelectionDialog()!(selectionViewModel);
        if (selectedTable is null)
        {
            _notchExportWorkflow.ReportNotchExportCanceled(status, $"{exportKind} export canceled at stage 3 (row selection).");
            return null;
        }

        if (!_notchExportWorkflow.TryReadNotchExportSource(exportKind, status, isCurrent)) return null;
        if (allowExportTypeSelection)
        {
            ApplyNotchExportTypeSelection(selectionViewModel.SelectedExportTypeOption, exportKind);
            _exportOperations.ApplyVersion(selectionViewModel.SelectedVersionOption, exportKind);
        }

        if (selectedTable.Rows.Count == 0)
        {
            _notchExportWorkflow.ReportNotchExportCanceled(status, $"{exportKind} export canceled at stage 3: no rows selected.");
            return null;
        }

        if (_notchExportWorkflow.TryBlockNotchExportBySimulationSafety(exportKind, status, selectionViewModel))
        {
            return null;
        }

        _notchExportWorkflow.ReportNotchExportRowsKept(exportKind, selectedTable, table);

        return selectedTable;
    }

    private NotchExportSelectionViewModel CreateNotchExportSelectionViewModel(
        NotchTable table,
        bool allowExportTypeSelection,
        int nullValue)
    {
        var selectionViewModel = allowExportTypeSelection
            ? new NotchExportSelectionViewModel(
                table,
                _exportOperations.PreviewRow,
                NotchExportFileTypeOptions,
                SelectedNotchExportFileTypeOption,
                nullValue)
            : new NotchExportSelectionViewModel(table, _exportOperations.PreviewRow, nullValue: nullValue);
        _exportOperations.AttachEditing(selectionViewModel);
        return selectionViewModel;
    }

    private void ApplyNotchExportTypeSelection(NotchExportFileTypeOption selectedOption, string exportKind)
    {
        if (string.IsNullOrWhiteSpace(selectedOption.Display))
        {
            return;
        }

        var resolved = NotchExportFileTypeOptions.FirstOrDefault(option => option.Value == selectedOption.Value);
        if (string.IsNullOrWhiteSpace(resolved.Display))
        {
            return;
        }

        if (resolved.Equals(SelectedNotchExportFileTypeOption))
        {
            return;
        }

        SelectedNotchExportFileTypeOption = resolved;
        _exportOperations.WorkflowOperations.InfoFormat("{0} export stage 3 switched file type to {1}.", exportKind, resolved.Display);
    }

    private static List<NotchExportFileTypeOption> BuildNotchExportFileTypeOptions() =>
        new List<NotchExportFileTypeOption>
        {
            new(NotchExportFileType.Csv, "CSV review (.csv)", "csv"),
            new(NotchExportFileType.Cv21, "C v2.1 (.c)", "c", NotchAlgorithmVersion.V21),
            new(NotchExportFileType.Cv22, "C v2.2 (.c)", "c", NotchAlgorithmVersion.V22),
        };

    private static List<NotchExportProfileOption> BuildNotchExportProfileOptions() =>
        new List<NotchExportProfileOption>
        {
            new(NotchExportProfile.Release, "Release (minimal FW)"),
            new(NotchExportProfile.Debug, "Debug (trace + sim mask)"),
        };
}
