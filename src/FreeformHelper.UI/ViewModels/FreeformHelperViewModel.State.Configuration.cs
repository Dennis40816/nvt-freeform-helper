using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Settings;
using FreeformHelper.UI.Logging;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    // --- Static/Constant UI Options ---

    /// <summary>
    /// Gets a read-only list of <see cref="ScanOrderOption"/> objects for display in UI dropdowns.
    /// </summary>
    public IReadOnlyList<ScanOrderOption> ScanOrderOptions => SettingsState.ScanOrderOptions;
    /// <summary>
    /// Gets a read-only list of <see cref="GridAlignmentOption"/> objects for display in UI dropdowns.
    /// </summary>
    public IReadOnlyList<GridAlignmentOption> GridAlignmentOptions => SettingsState.GridAlignmentOptions;
    /// <summary>
    /// Gets a read-only list of <see cref="RegularSourceModeOption"/> objects for display in UI dropdowns.
    /// </summary>
    public IReadOnlyList<RegularSourceModeOption> RegularSourceModeOptions => SettingsState.RegularSourceModeOptions;
    /// <summary>
    /// Gets a read-only list of <see cref="LogLevelOption"/> objects for display in UI dropdowns.
    /// </summary>
    public IReadOnlyList<LogLevelOption> LogLevelOptions { get; }

    // --- Settings Exposed in UI (persisted via project settings) ---

    // View settings
    /// <summary>
    /// Gets or sets the global UI font size scale in percent.
    /// </summary>
    [ObservableProperty] private decimal _globalFontSizePercent = 120m;
    /// <summary>
    /// Gets the global UI scale factor derived from <see cref="GlobalFontSizePercent"/>.
    /// </summary>
    public double GlobalFontScaleFactor => Math.Clamp((double)GlobalFontSizePercent / 100.0, 0.8, 1.4);
    /// <summary>
    /// Gets the inherited base font size used by shell/window (layout-safe, no render zoom).
    /// </summary>
    public double GlobalFontBaseSize => 12.0 * GlobalFontScaleFactor;

    // Grid settings
    // The grid, coordinate, active area, panel offset and match settings are stored once. The properties
    // below forward to the record and raise the same notifications and callbacks as the stored properties
    // they replaced.
    private readonly CalculationAndPreviewState _calculationAndPreview = new();
    private GridAndMatchSettings _gridAndMatch
    {
        get => Matching.GridAndMatch;
        set => Matching.GridAndMatch = value;
    }

    /// <summary>
    /// Gets or sets the number of X channels (columns) in the grid.
    /// </summary>
    public decimal XChannels
    {
        get => Matching.XChannels;
        set => Matching.XChannels = value;
    }

    /// <summary>
    /// Gets or sets the number of Y channels (rows) in the grid.
    /// </summary>
    public decimal YChannels
    {
        get => Matching.YChannels;
        set => Matching.YChannels = value;
    }

    /// <summary>
    /// Gets or sets the number of cascaded ICs.
    /// </summary>
    public decimal CascadeNum
    {
        get => Matching.CascadeNum;
        set => Matching.CascadeNum = value;
    }

    /// <summary>
    /// Gets or sets the default coordinate-planner pixel width.
    /// </summary>
    public decimal CoordinatePixelWidth
    {
        get => _gridAndMatch.CoordinatePixelWidth;
        set
        {
            if (_gridAndMatch.CoordinatePixelWidth == value)
            {
                return;
            }

            OnPropertyChanging();
            _gridAndMatch = _gridAndMatch with { CoordinatePixelWidth = value };
            OnCoordinatePixelWidthChanged(value);
            OnPropertyChanged();
        }
    }

    partial void OnCoordinatePixelWidthChanged(decimal value);

    /// <summary>
    /// Gets or sets the default coordinate-planner pixel height.
    /// </summary>
    public decimal CoordinatePixelHeight
    {
        get => _gridAndMatch.CoordinatePixelHeight;
        set
        {
            if (_gridAndMatch.CoordinatePixelHeight == value)
            {
                return;
            }

            OnPropertyChanging();
            _gridAndMatch = _gridAndMatch with { CoordinatePixelHeight = value };
            OnCoordinatePixelHeightChanged(value);
            OnPropertyChanged();
        }
    }

    partial void OnCoordinatePixelHeightChanged(decimal value);

    /// <summary>
    /// Gets or sets the currently selected <see cref="ScanOrderOption"/> object.
    /// </summary>
    public ScanOrderOption SelectedScanOrderOption
    {
        get => SettingsState.SelectedScanOrderOption;
        set => SettingsState.SelectedScanOrderOption = value;
    }
    /// <summary>
    /// Gets or sets the currently selected <see cref="GridAlignmentOption"/> object.
    /// </summary>
    public GridAlignmentOption SelectedGridAlignmentOption
    {
        get => SettingsState.SelectedGridAlignmentOption;
        set => SettingsState.SelectedGridAlignmentOption = value;
    }
    /// <summary>
    /// Gets or sets the currently selected <see cref="RegularSourceModeOption"/> object.
    /// </summary>
    public RegularSourceModeOption SelectedRegularSourceModeOption
    {
        get => SettingsState.SelectedRegularSourceModeOption;
        set => SettingsState.SelectedRegularSourceModeOption = value;
    }
    /// <summary>
    /// Gets or sets the currently selected application log level option.
    /// </summary>
    [ObservableProperty] private LogLevelOption _selectedLogLevelOption;

    /// <summary>
    /// Gets a value indicating whether the current <see cref="GridAlignmentMode"/> is <see cref="GridAlignmentMode.FromPanelAa"/>.
    /// </summary>
    public bool IsPanelAlignment => GridAlignmentMode == GridAlignmentMode.FromPanelAa;
    /// <summary>
    /// Gets a value indicating whether regular pads are sourced from a DXF layer.
    /// </summary>
    public bool IsDxfLayerRegularSource => RegularSourceMode == RegularSourceMode.FromDxfLayer;

    /// <summary>
    /// Gets or sets the grid padding percentage.
    /// </summary>
    public decimal GridPaddingPercent
    {
        get => Matching.GridPaddingPercent;
        set => Matching.GridPaddingPercent = value;
    }

    /// <summary>
    /// Gets or sets the active area width.
    /// </summary>
    public decimal ActiveAreaWidth
    {
        get => Matching.ActiveAreaWidth;
        set => Matching.ActiveAreaWidth = value;
    }

    /// <summary>
    /// Gets or sets the active area height.
    /// </summary>
    public decimal ActiveAreaHeight
    {
        get => Matching.ActiveAreaHeight;
        set => Matching.ActiveAreaHeight = value;
    }

    /// <summary>
    /// Gets or sets the panel bias X.
    /// </summary>
    public decimal PanelBiasX
    {
        get => Matching.PanelBiasX;
        set => Matching.PanelBiasX = value;
    }

    /// <summary>
    /// Gets or sets the panel bias Y.
    /// </summary>
    public decimal PanelBiasY
    {
        get => Matching.PanelBiasY;
        set => Matching.PanelBiasY = value;
    }

    // Matching settings
    /// <summary>
    /// Gets or sets the diagnostic threshold for highlighting low-coverage regular pads.
    /// </summary>
    public decimal MatchThreshold
    {
        get => Matching.MatchThreshold;
        set => Matching.MatchThreshold = value;
    }

    /// <summary>
    /// Gets or sets the directional spread threshold used for freeform auto-detection.
    /// </summary>
    public decimal FreeformAxisThreshold
    {
        get => Matching.FreeformAxisThreshold;
        set => Matching.FreeformAxisThreshold = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether auto-detect can classify XYWay.
    /// </summary>
    public bool EnableAutoDetectXy
    {
        get => Matching.EnableAutoDetectXy;
        set => Matching.EnableAutoDetectXy = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether freeform auto-detect should keep one-side
    /// boundary spill as freeform when TH would otherwise suppress it.
    /// </summary>
    public bool EnableFreeformEdgeSpecialization
    {
        get => Matching.EnableFreeformEdgeSpecialization;
        set => Matching.EnableFreeformEdgeSpecialization = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether project load should auto-run Step 2
    /// freeform auto-detect after Step 1 is restored.
    /// </summary>
    public bool AutoReplayStep2AfterProjectLoad
    {
        get => Matching.AutoReplayStep2AfterProjectLoad;
        set => Matching.AutoReplayStep2AfterProjectLoad = value;
    }
    /// <summary>
    /// Gets or sets a value indicating whether loading a project should re-apply
    /// app-level visual preferences (view snapshot whitelist) on top of project UI view.
    /// </summary>
    [ObservableProperty] private bool _applyAppVisualPreferencesOnProjectLoad = true;
    /// <summary>
    /// Gets or sets the latest freeform auto-detect statistics. The view model replaces the whole
    /// value. The properties below forward to it and raise their change notification when their
    /// own value changed.
    /// </summary>
    public FreeformAutoDetectResult FreeformAutoDetectResult
    {
        get => Matching.FreeformAutoDetectResult;
        set => Matching.FreeformAutoDetectResult = value;
    }
    /// <summary>
    /// Gets the summary text for the latest freeform auto-detect statistics.
    /// </summary>
    public string FreeformAutoDetectSummary => Matching.FreeformAutoDetectSummary;
    /// <summary>
    /// Gets the rows shown in the freeform auto-detect statistics table.
    /// </summary>
    public ObservableCollection<FreeformAutoDetectStatRow> FreeformAutoDetectRows => Matching.FreeformAutoDetectRows;
    /// <summary>
    /// Gets a value indicating whether freeform auto-detect statistics are available.
    /// </summary>
    public bool HasFreeformAutoDetectRows => Matching.HasFreeformAutoDetectRows;
    // Index mapping settings
    /// <summary>
    /// Holds the index mapping numbers. The view model replaces the whole value. The properties
    /// below forward to it and raise their change notification when their own value changed.
    /// </summary>
    private IndexMappingTuning _indexMappingTuning
    {
        get => _calculationAndPreview.IndexMappingTuning;
        set => _calculationAndPreview.IndexMappingTuning = value;
    }
    /// <summary>
    /// Gets or sets the IoU weight used for DXF/Regular mapping scoring.
    /// </summary>
    public decimal MappingWeightIou
    {
        get => _indexMappingTuning.WeightIou;
        set => SetIndexMappingTuning(_indexMappingTuning with { WeightIou = value });
    }
    /// <summary>
    /// Gets or sets the centroid distance weight used for DXF/Regular mapping scoring.
    /// </summary>
    public decimal MappingWeightCentroidDistance
    {
        get => _indexMappingTuning.WeightCentroidDistance;
        set => SetIndexMappingTuning(_indexMappingTuning with { WeightCentroidDistance = value });
    }
    /// <summary>
    /// Gets or sets the area ratio weight used for DXF/Regular mapping scoring.
    /// </summary>
    public decimal MappingWeightAreaRatio
    {
        get => _indexMappingTuning.WeightAreaRatio;
        set => SetIndexMappingTuning(_indexMappingTuning with { WeightAreaRatio = value });
    }
    /// <summary>
    /// Gets or sets the low-confidence score threshold for mapping suggestions.
    /// </summary>
    public decimal MappingLowConfidenceThreshold
    {
        get => _indexMappingTuning.LowConfidenceThreshold;
        set => SetIndexMappingTuning(_indexMappingTuning with { LowConfidenceThreshold = value });
    }
    /// <summary>
    /// Gets or sets the ambiguity margin threshold (best - secondBest) for mapping suggestions.
    /// </summary>
    public decimal MappingAmbiguousMargin
    {
        get => _indexMappingTuning.AmbiguousMargin;
        set => SetIndexMappingTuning(_indexMappingTuning with { AmbiguousMargin = value });
    }
    /// <summary>
    /// Gets or sets the legacy number of candidate padding cells used for mapping.
    /// Retained for project compatibility; UI uses <see cref="MappingCandidateNumber"/>.
    /// </summary>
    public decimal MappingCandidatePaddingCells
    {
        get => _indexMappingTuning.CandidatePaddingCells;
        set => SetIndexMappingTuning(_indexMappingTuning with { CandidatePaddingCells = value });
    }
    /// <summary>
    /// Gets or sets the number of retained candidates per CAD pad used for mapping.
    /// </summary>
    public decimal MappingCandidateNumber
    {
        get => _indexMappingTuning.CandidateNumber;
        set => SetIndexMappingTuning(_indexMappingTuning with { CandidateNumber = value });
    }
    private void SetIndexMappingTuning(IndexMappingTuning next, [CallerMemberName] string? propertyName = null)
    {
        if (_indexMappingTuning == next)
        {
            return;
        }

        OnPropertyChanging(propertyName);
        _indexMappingTuning = next;
        OnPropertyChanged(propertyName);
    }
    /// <summary>
    /// Gets or sets the CAD output ids that currently use manual CAD Output FW Diff override.
    /// </summary>
    [ObservableProperty] private ObservableCollection<int> _cadOutputFwDiffIndexOverrideCadIds = new();
    /// <summary>
    /// Gets or sets CAD output ids currently used as per-IC auto-numbering anchors.
    /// </summary>
    [ObservableProperty] private ObservableCollection<int> _cadOutputFwDiffIndexAnchorCadIdsForCanvas = new();

    partial void OnGlobalFontSizePercentChanged(decimal value)
    {
        var clamped = Math.Clamp(value, GlobalFontSizePercentMin, GlobalFontSizePercentMax);
        if (clamped != value)
        {
            using (_settingsSuppression.EnterSettingsApply())
            using (_undoSuppression.Enter())
            {
                GlobalFontSizePercent = clamped;
            }
            return;
        }

        OnPropertyChanged(nameof(GlobalFontScaleFactor));
        OnPropertyChanged(nameof(GlobalFontBaseSize));
    }

    private LogLevelOption ResolveInitialLogLevelOption()
    {
        var initialLogLevelName = LoggingBootstrapper.GetCurrentMinimumLevelName();
        var initialLogLevel = LogLevelOptions.FirstOrDefault(option =>
            string.Equals(option.Value, initialLogLevelName, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(initialLogLevel.Display))
        {
            initialLogLevel = LogLevelOptions.Count > 0 ? LogLevelOptions[0] : default;
        }
        if (string.IsNullOrWhiteSpace(initialLogLevel.Display))
        {
            initialLogLevel = new LogLevelOption("Info", "Info");
        }

        return initialLogLevel;
    }

    private static List<LogLevelOption> BuildLogLevelOptions() =>
        LoggingBootstrapper.SupportedMinimumLevels
            .Select(static level => new LogLevelOption(level, level))
            .ToList();
}
