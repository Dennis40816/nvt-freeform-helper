using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.Services;
using Nvt.Core.Threading;

namespace FreeformHelper.UI.ViewModels;

/// <summary>
/// ViewModel for the Dev page used to preview controls, tokens, and icon sizing.
/// </summary>
public sealed partial class DevViewModel : ObservableObject
{
    public FreeformHelperViewModel WorkspaceActionPreview { get; } = new();

    public NotchDetailViewModel NotchDetailPreview { get; } = NotchDetailPreviewSample.Build();

    public static SimulationScaleRange SimulationLegendPreviewRange => new(-20d, 80d, 40d);

    internal UiEventRunner? UiEvents { get; init; }

    [ObservableProperty]
    private string _status = "Dev preview";
}
