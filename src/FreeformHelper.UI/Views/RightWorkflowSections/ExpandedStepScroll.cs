// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using Avalonia.Controls;
using FreeformHelper.UI.ViewModels;

namespace FreeformHelper.UI.Views.RightWorkflowSections;

internal static class ExpandedStepScroll
{
    /// <summary>Follows the view's current view model and scrolls to the block <paramref name="findBlock"/> returns.</summary>
    public static void Attach(Control view, Func<FreeformHelperViewModel, string?, Control?> findBlock)
    {
        INotifyPropertyChanged? observed = null;
        view.DataContextChanged += (_, _) =>
        {
            if (observed is not null) observed.PropertyChanged -= OnPropertyChanged;
            observed = view.DataContext as INotifyPropertyChanged;
            if (observed is not null) observed.PropertyChanged += OnPropertyChanged;
        };

        void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (view.DataContext is FreeformHelperViewModel vm && findBlock(vm, e.PropertyName) is { } block)
                view.Dispatcher.Post(() => block.BringIntoView());
        }
    }
}
