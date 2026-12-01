using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Services;
using FreeformHelper.UI.Services;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class FreeformHelperViewModel
{
    /// <summary>Gets the safety overview child, whose identity survives audit updates.</summary>
    public SimulationSafetyOverviewViewModel SimulationSafetyOverview { get; } = new();

    public string SimulationSafetyOverviewEmsCapText => SimulationSafetyOverview.Current.EmsCapText;

    public void ApplySimulationSafetyOverview(
        SimulationSafetyAuditResult? audit,
        bool isStale,
        string? buildFailureText)
    {
        SimulationSafetyOverview.Apply(audit, isStale, buildFailureText, OnSimulationSafetyOverviewCapChanged);
    }

    private void OnSimulationSafetyOverviewCapChanged()
    {
        OnPropertyChanged(nameof(NotchEmsSafetyPolicySummary));
        OnPropertyChanged(nameof(NotchEmsSafetyShortText));
        OnPropertyChanged(nameof(NotchTargetCoverageCapHelpText));
        OnPropertyChanged(nameof(NotchExportSafetyPolicySummary));
        OnPropertyChanged(nameof(SimulationSafetyOverviewEmsCapText));
    }
}

/// <summary>Owns the safety overview that the workflow card shows.</summary>
public sealed class SimulationSafetyOverviewViewModel : ObservableObject
{
    public SimulationSafetyOverviewProjection Current { get; private set; } = SimulationSafetyOverviewProjection.Initial;

    internal void Apply(SimulationSafetyAuditResult? audit, bool isStale, string? buildFailureText, Action onCapChanged)
    {
        var projection = SimulationSafetyOverviewProjector.Project(audit, isStale, buildFailureText);
        if (Current == projection)
        {
            return;
        }

        var capChanged = !string.Equals(Current.EmsCapText, projection.EmsCapText, StringComparison.Ordinal);
        Current = projection;
        if (capChanged)
        {
            // Publish root guidance against the new cap before the card bindings refresh.
            onCapChanged();
        }

        OnPropertyChanged(nameof(Current));
    }
}
