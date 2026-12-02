// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace FreeformHelper.UI.Controls;

/// <summary>The four Freeform assignment actions; each host supplies its existing commands.</summary>
public sealed partial class FreeformAssignmentButtons : UserControl
{
    /// <summary>Defines the command that clears Freeform tagging.</summary>
    public static readonly StyledProperty<ICommand?> NoneCommandProperty =
        AvaloniaProperty.Register<FreeformAssignmentButtons, ICommand?>(nameof(NoneCommand));

    /// <summary>Defines the X-way assignment command.</summary>
    public static readonly StyledProperty<ICommand?> XCommandProperty =
        AvaloniaProperty.Register<FreeformAssignmentButtons, ICommand?>(nameof(XCommand));

    /// <summary>Defines the Y-way assignment command.</summary>
    public static readonly StyledProperty<ICommand?> YCommandProperty =
        AvaloniaProperty.Register<FreeformAssignmentButtons, ICommand?>(nameof(YCommand));

    /// <summary>Defines the XY-way assignment command.</summary>
    public static readonly StyledProperty<ICommand?> XYCommandProperty =
        AvaloniaProperty.Register<FreeformAssignmentButtons, ICommand?>(nameof(XYCommand));

    /// <summary>Gets or sets the command that clears Freeform tagging.</summary>
    public ICommand? NoneCommand
    {
        get => GetValue(NoneCommandProperty);
        set => SetValue(NoneCommandProperty, value);
    }

    /// <summary>Gets or sets the X-way assignment command.</summary>
    public ICommand? XCommand
    {
        get => GetValue(XCommandProperty);
        set => SetValue(XCommandProperty, value);
    }

    /// <summary>Gets or sets the Y-way assignment command.</summary>
    public ICommand? YCommand
    {
        get => GetValue(YCommandProperty);
        set => SetValue(YCommandProperty, value);
    }

    /// <summary>Gets or sets the XY-way assignment command.</summary>
    public ICommand? XYCommand
    {
        get => GetValue(XYCommandProperty);
        set => SetValue(XYCommandProperty, value);
    }

    /// <summary>Initializes the shared action row.</summary>
    public FreeformAssignmentButtons() => InitializeComponent();
}
