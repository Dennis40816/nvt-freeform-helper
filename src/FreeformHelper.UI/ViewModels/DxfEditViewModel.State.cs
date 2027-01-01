// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using FreeformHelper.Application.CadEditing;
using FreeformHelper.UI.CadEditing;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class DxfEditViewModel
{
    /// <summary>Gets the number of hidden CAD pads.</summary>
    public int DeletedCadPadCount => _cadEdit.HiddenCadPadIds.Count;

    /// <summary>Gets whether hidden CAD pads exist.</summary>
    public bool HasDeletedCadPads => DeletedCadPadCount > 0;

    /// <summary>Gets the number of detected duplicate CAD pads.</summary>
    public int DuplicateCadPadCount => _cadEdit.DuplicateCadPadIdToCanonicalId.Count;

    /// <summary>Gets whether detected duplicate CAD pads exist.</summary>
    public bool HasDuplicateCadPads => DuplicateCadPadCount > 0;

    private int RestoredDuplicateCadPadCount => DuplicateCadPadCount - _cadEdit.AutoHiddenDuplicateCadPadIds.Count;

    /// <summary>Gets the number of synthetic combined CAD pads.</summary>
    public int CombinedCadPadCount => _combinedCad.OutputCadIds.Count;

    /// <summary>Gets whether synthetic combined CAD pads exist.</summary>
    public bool HasCombinedCadPads => CombinedCadPadCount > 0;

    /// <summary>
    /// Gets or sets the count of CAD pads whose layer differs from the current DXF edit baseline.
    /// </summary>
    // UI-thread owned; sync measures the O(n) baseline scan so binding reads stay O(1).
    public int RelayeredCadPadCount
    {
        get => CadDocument.EditDelta.Relayered;
        set => SetStored(RelayeredCadPadCount, value,
            v => CadDocument.EditDelta = CadDocument.EditDelta with { Relayered = v });
    }

    /// <summary>Gets whether any CAD pad has been moved to a different layer.</summary>
    public bool HasRelayeredCadPads => RelayeredCadPadCount > 0;

    /// <summary>
    /// Gets or sets the count of CAD pads whose polygon differs from the current DXF edit baseline.
    /// </summary>
    // UI-thread owned; sync measures the O(n) baseline scan so binding reads stay O(1).
    public int RotatedCadPadCount
    {
        get => CadDocument.EditDelta.Rotated;
        set => SetStored(RotatedCadPadCount, value,
            v => CadDocument.EditDelta = CadDocument.EditDelta with { Rotated = v });
    }

    /// <summary>Gets whether any CAD pad geometry differs from baseline.</summary>
    public bool HasRotatedCadPads => RotatedCadPadCount > 0;

    /// <summary>Gets whether any CAD edits can be reset.</summary>
    public bool HasAnyCadEdits => CaptureCadEditNotifications().HasAny;

    /// <summary>
    /// Gets or sets available DXF layer names for "move selected pads" action.
    /// </summary>
    [ObservableProperty] private ObservableCollection<string> _dxfEditLayerOptions = new();

    // The DXF edit panel inputs are stored once. The properties below forward to the record and raise
    // the same notifications and callbacks as the stored properties they replaced.
    private DxfEditPanelInput _dxfEditPanel = DxfEditPanelInput.Initial;

    private void SetStored<T>(T current, T value, Action<T> write, Action<T>? written = null,
        [CallerMemberName] string property = "") =>
        OwnerProperty.Set(current, value, write, property, OnPropertyChanging, OnPropertyChanged, written: written);

    /// <summary>
    /// Gets or sets the target DXF layer name used to move selected pads.
    /// </summary>
    public string DxfEditTargetLayerName
    {
        get => _dxfEditPanel.DxfEditTargetLayerName;
        set => SetStored(DxfEditTargetLayerName, value,
            v => _dxfEditPanel = _dxfEditPanel with { DxfEditTargetLayerName = v }, OnDxfEditTargetLayerNameChanged);
    }

    partial void OnDxfEditTargetLayerNameChanged(string value);

    /// <summary>
    /// Gets or sets the currently selected DXF rotation scope option.
    /// </summary>
    public DxfEditRotationScopeOption SelectedDxfEditRotationScopeOption
    {
        get => _dxfEditPanel.SelectedDxfEditRotationScopeOption;
        set => SetStored(SelectedDxfEditRotationScopeOption, value,
            v => _dxfEditPanel = _dxfEditPanel with { SelectedDxfEditRotationScopeOption = v }, OnSelectedDxfEditRotationScopeOptionChanged);
    }

    partial void OnSelectedDxfEditRotationScopeOptionChanged(DxfEditRotationScopeOption value);

    /// <summary>
    /// Gets or sets the target DXF layer name used when rotating by layer scope.
    /// </summary>
    public string DxfEditRotationLayerName
    {
        get => _dxfEditPanel.DxfEditRotationLayerName;
        set => SetStored(DxfEditRotationLayerName, value,
            v => _dxfEditPanel = _dxfEditPanel with { DxfEditRotationLayerName = v }, OnDxfEditRotationLayerNameChanged);
    }

    partial void OnDxfEditRotationLayerNameChanged(string value);

    /// <summary>
    /// Gets or sets the input text used to create a new DXF layer.
    /// </summary>
    public string DxfEditNewLayerName
    {
        get => _dxfEditPanel.DxfEditNewLayerName;
        set => SetStored(DxfEditNewLayerName, value,
            v => _dxfEditPanel = _dxfEditPanel with { DxfEditNewLayerName = v }, OnDxfEditNewLayerNameChanged);
    }

    partial void OnDxfEditNewLayerNameChanged(string value);

    /// <summary>
    /// Gets or sets the rotation angle for selected CAD pads in DXF edit workflow.
    /// </summary>
    public decimal DxfEditRotationDegrees
    {
        get => _dxfEditPanel.DxfEditRotationDegrees;
        set => SetStored(DxfEditRotationDegrees, value,
            v => _dxfEditPanel = _dxfEditPanel with { DxfEditRotationDegrees = v }, OnDxfEditRotationDegreesChanged);
    }

    partial void OnDxfEditRotationDegreesChanged(decimal value);

    /// <summary>
    /// Gets or sets a value indicating whether the advanced DXF edit block is expanded.
    /// </summary>
    public bool IsDxfEditAdvancedPanelExpanded
    {
        get => _dxfEditPanel.IsDxfEditAdvancedPanelExpanded;
        set => SetStored(IsDxfEditAdvancedPanelExpanded, value,
            v => _dxfEditPanel = _dxfEditPanel with { IsDxfEditAdvancedPanelExpanded = v });
    }

    /// <summary>
    /// Gets a read-only list of <see cref="DxfEditRotationScopeOption"/> objects for DXF rotation scope selection.
    /// </summary>
    public IReadOnlyList<DxfEditRotationScopeOption> DxfEditRotationScopeOptions { get; }

    private CadEditState _cadEdit => CadDocument.Edit;

    private CombinedCadState _combinedCad => CadDocument.Combined;

    private static List<DxfEditRotationScopeOption> BuildDxfEditRotationScopeOptions() =>
        new List<DxfEditRotationScopeOption>
        {
            new(DxfEditRotationScope.SelectedPads, "Selected pads", "Rotate the currently selected baseline CAD pads as one rigid group."),
            new(DxfEditRotationScope.TargetLayer, "Target layer", "Rotate all visible baseline CAD pads in the selected rotation layer as one rigid group."),
        };

    /// <summary>Selects the first rotation-scope option in the edit panel.</summary>
    private void InitializeDxfEditOptionSelection()
    {
        _dxfEditPanel = _dxfEditPanel with { SelectedDxfEditRotationScopeOption = DxfEditRotationScopeOptions[0] };
    }
}
