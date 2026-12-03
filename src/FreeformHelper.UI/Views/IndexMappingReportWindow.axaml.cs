// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Views;

public sealed partial class IndexMappingReportWindow : Window
{
    public IndexMappingReportWindow()
    {
        FocusSearchCommand = new RelayCommand(FocusSearch);
        InitializeComponent();
    }

    public IRelayCommand FocusSearchCommand { get; }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        // A closed report no longer follows workflow results.
        (DataContext as IndexMappingReportViewModel)?.StopTrackingExecution();
    }

    private void FocusSearch() => FilterBar.FocusSearch();
}

