// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using FreeformHelper.Domain.Pads;

namespace FreeformHelper.UI.ViewModels;

internal sealed partial class MatchingWorkspaceViewModel
{
    // The UI thread owns these values and their _notifications.
    internal RegularGrid? Grid;
    private ObservableCollection<RegularPad> _regularPads = new();
    private string _canvasHintText = string.Empty;
    private bool _isMatchingPads;
    private double _matchProgress;
    private FreeformAutoDetectResult _freeformAutoDetectResult = FreeformAutoDetectResult.CreateNotRun();

    public ObservableCollection<RegularPad> RegularPads
    {
        get => _regularPads;
        set
        {
            if (EqualityComparer<ObservableCollection<RegularPad>>.Default.Equals(_regularPads, value)) return;
            _notifications.Changing(nameof(RegularPads));
            _regularPads = value;
            _notifications.Changed(nameof(RegularPads));
        }
    }

    public string CanvasHintText
    {
        get => _canvasHintText;
        set
        {
            if (EqualityComparer<string>.Default.Equals(_canvasHintText, value)) return;
            var oldValue = _canvasHintText;
            _notifications.Changing(nameof(CanvasHintText));
            _canvasHintText = value;
            if (string.IsNullOrWhiteSpace(oldValue) != string.IsNullOrWhiteSpace(value))
            {
                _notifications.Changed(nameof(HasCanvasHint));
            }
            _notifications.Changed(nameof(CanvasHintText));
        }
    }

    public bool HasCanvasHint => !string.IsNullOrWhiteSpace(CanvasHintText);

    public bool IsMatchingPads
    {
        get => _isMatchingPads;
        set
        {
            if (_isMatchingPads == value) return;
            _notifications.Changing(nameof(IsMatchingPads));
            _isMatchingPads = value;
            _notifications.Changed(nameof(IsMatchingPads));
        }
    }

    public double MatchProgress
    {
        get => _matchProgress;
        set
        {
            if (EqualityComparer<double>.Default.Equals(_matchProgress, value)) return;
            _notifications.Changing(nameof(MatchProgress));
            _matchProgress = value;
            _notifications.Changed(nameof(MatchProgress));
        }
    }

    public FreeformAutoDetectResult FreeformAutoDetectResult
    {
        get => _freeformAutoDetectResult;
        set
        {
            if (EqualityComparer<FreeformAutoDetectResult>.Default.Equals(_freeformAutoDetectResult, value)) return;
            var previous = _freeformAutoDetectResult;
            _notifications.Changing(nameof(FreeformAutoDetectResult));
            _freeformAutoDetectResult = value;
            OnFreeformAutoDetectResultChanged(previous, value);
            _notifications.Changed(nameof(FreeformAutoDetectResult));
        }
    }

    public string FreeformAutoDetectSummary => _operations.PresentFreeformSummary(FreeformAutoDetectResult.Summary);

    public ObservableCollection<FreeformAutoDetectStatRow> FreeformAutoDetectRows => FreeformAutoDetectResult.Rows;

    public bool HasFreeformAutoDetectRows => FreeformAutoDetectResult.HasRows;

    private void OnFreeformAutoDetectResultChanged(FreeformAutoDetectResult? oldValue, FreeformAutoDetectResult newValue)
    {
        ArgumentNullException.ThrowIfNull(oldValue);
        RaiseWhenChanged(oldValue.Summary, newValue.Summary, nameof(FreeformAutoDetectSummary));
        RaiseWhenChanged(oldValue.Rows, newValue.Rows, nameof(FreeformAutoDetectRows));
        RaiseWhenChanged(oldValue.HasRows, newValue.HasRows, nameof(HasFreeformAutoDetectRows));
    }

    private void RaiseWhenChanged<T>(T oldValue, T newValue, string propertyName)
    {
        if (!EqualityComparer<T>.Default.Equals(oldValue, newValue))
        {
            _notifications.Changed(propertyName);
        }
    }
}
