// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FreeformHelper.UI.ViewModels;

public sealed partial class NotchWorkspaceViewModel
{
    /// <summary>
    /// Gets or sets target REG id used by Step 6 validation quick trace.
    /// </summary>
    [ObservableProperty] private decimal _notchValidationRegularPadId;
    // The Step 6 quick trace display is stored once. The summary and the four row collections below
    // forward to it. Each setter raises the notifications of the stored property it replaced.
    private NotchValidationDisplayState _notchValidationDisplay = NotchValidationDisplayState.CreateInitial();

    /// <summary>
    /// Gets or sets quick trace summary text for Step 6 validation.
    /// </summary>
    public string NotchValidationSummaryText
    {
        get => _notchValidationDisplay.SummaryText;
        set
        {
            if (EqualityComparer<string>.Default.Equals(_notchValidationDisplay.SummaryText, value))
            {
                return;
            }

            OnPropertyChanging();
            _notchValidationDisplay = _notchValidationDisplay with { SummaryText = value };
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets merged validation rows for Step 6 quick trace.
    /// </summary>
    public ObservableCollection<NotchValidationDisplayItem> NotchValidationItems
    {
        get => _notchValidationDisplay.Items;
        set
        {
            if (EqualityComparer<ObservableCollection<NotchValidationDisplayItem>>.Default.Equals(_notchValidationDisplay.Items, value))
            {
                return;
            }

            OnPropertyChanging();
            _notchValidationDisplay = _notchValidationDisplay with { Items = value };
            OnPropertyChanged(nameof(HasNotchValidationItems));
            OnPropertyChanged(nameof(IsNotchValidationItemsEmpty));
            OnPropertyChanged();
        }
    }
    /// <summary>
    /// Gets direct row count for Step 6 validation.
    /// </summary>
    public int NotchValidationDirectCount => NotchValidationDirectItems.Count;
    /// <summary>
    /// Gets incoming row count for Step 6 validation.
    /// </summary>
    public int NotchValidationIncomingCount => NotchValidationIncomingItems.Count;
    /// <summary>
    /// Gets outgoing row count for Step 6 validation.
    /// </summary>
    public int NotchValidationOutgoingCount => NotchValidationOutgoingItems.Count;
    /// <summary>
    /// Gets a value indicating whether Step 6 merged validation list contains rows.
    /// </summary>
    public bool HasNotchValidationItems => NotchValidationItems.Count > 0;
    /// <summary>
    /// Gets a value indicating whether Step 6 merged validation list is empty.
    /// </summary>
    public bool IsNotchValidationItemsEmpty => NotchValidationItems.Count == 0;

    /// <summary>
    /// Gets or sets direct row items for Step 6 validation.
    /// </summary>
    public ObservableCollection<NotchValidationDisplayItem> NotchValidationDirectItems
    {
        get => _notchValidationDisplay.DirectItems;
        set
        {
            if (EqualityComparer<ObservableCollection<NotchValidationDisplayItem>>.Default.Equals(_notchValidationDisplay.DirectItems, value))
            {
                return;
            }

            OnPropertyChanging();
            _notchValidationDisplay = _notchValidationDisplay with { DirectItems = value };
            OnPropertyChanged(nameof(HasNotchValidationDirectItems));
            OnPropertyChanged(nameof(IsNotchValidationDirectEmpty));
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets incoming allocation items for Step 6 validation.
    /// </summary>
    public ObservableCollection<NotchValidationDisplayItem> NotchValidationIncomingItems
    {
        get => _notchValidationDisplay.IncomingItems;
        set
        {
            if (EqualityComparer<ObservableCollection<NotchValidationDisplayItem>>.Default.Equals(_notchValidationDisplay.IncomingItems, value))
            {
                return;
            }

            OnPropertyChanging();
            _notchValidationDisplay = _notchValidationDisplay with { IncomingItems = value };
            OnPropertyChanged(nameof(HasNotchValidationIncomingItems));
            OnPropertyChanged(nameof(IsNotchValidationIncomingEmpty));
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Gets or sets outgoing allocation items for Step 6 validation.
    /// </summary>
    public ObservableCollection<NotchValidationDisplayItem> NotchValidationOutgoingItems
    {
        get => _notchValidationDisplay.OutgoingItems;
        set
        {
            if (EqualityComparer<ObservableCollection<NotchValidationDisplayItem>>.Default.Equals(_notchValidationDisplay.OutgoingItems, value))
            {
                return;
            }

            OnPropertyChanging();
            _notchValidationDisplay = _notchValidationDisplay with { OutgoingItems = value };
            OnPropertyChanged(nameof(HasNotchValidationOutgoingItems));
            OnPropertyChanged(nameof(IsNotchValidationOutgoingEmpty));
            OnPropertyChanged();
        }
    }
    /// <summary>
    /// Gets a value indicating whether Step 6 validation has direct rows.
    /// </summary>
    public bool HasNotchValidationDirectItems => NotchValidationDirectItems.Count > 0;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation direct section is empty.
    /// </summary>
    public bool IsNotchValidationDirectEmpty => NotchValidationDirectItems.Count == 0;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation has incoming allocations.
    /// </summary>
    public bool HasNotchValidationIncomingItems => NotchValidationIncomingItems.Count > 0;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation incoming section is empty.
    /// </summary>
    public bool IsNotchValidationIncomingEmpty => NotchValidationIncomingItems.Count == 0;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation has outgoing allocations.
    /// </summary>
    public bool HasNotchValidationOutgoingItems => NotchValidationOutgoingItems.Count > 0;
    /// <summary>
    /// Gets a value indicating whether Step 6 validation outgoing section is empty.
    /// </summary>
    public bool IsNotchValidationOutgoingEmpty => NotchValidationOutgoingItems.Count == 0;

}
