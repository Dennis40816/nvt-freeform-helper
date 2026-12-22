// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace FreeformHelper.UI.Controls;

/// <summary>
/// The body of a read-only detail window: a heading, scrolling content and a Close button that closes the window.
/// The template is in <c>Styles/DetailWindow.axaml</c>.
/// </summary>
public sealed class DetailWindowLayout : ContentControl
{
    public static readonly StyledProperty<string?> HeadingProperty =
        AvaloniaProperty.Register<DetailWindowLayout, string?>(nameof(Heading));

    public static readonly StyledProperty<string?> SubheadingProperty =
        AvaloniaProperty.Register<DetailWindowLayout, string?>(nameof(Subheading));

    public static readonly StyledProperty<string?> FooterNoteProperty =
        AvaloniaProperty.Register<DetailWindowLayout, string?>(nameof(FooterNote));

    public static readonly StyledProperty<bool> CloseOnEscapeProperty =
        AvaloniaProperty.Register<DetailWindowLayout, bool>(nameof(CloseOnEscape));

    public string? Heading
    {
        get => GetValue(HeadingProperty);
        set => SetValue(HeadingProperty, value);
    }

    public string? Subheading
    {
        get => GetValue(SubheadingProperty);
        set => SetValue(SubheadingProperty, value);
    }

    public string? FooterNote
    {
        get => GetValue(FooterNoteProperty);
        set => SetValue(FooterNoteProperty, value);
    }

    public bool CloseOnEscape
    {
        get => GetValue(CloseOnEscapeProperty);
        set => SetValue(CloseOnEscapeProperty, value);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (e.NameScope.Find<Button>("PART_CloseButton") is { } close)
        {
            close.Click += CloseButton_Click;
        }
    }

    private void CloseButton_Click(object? sender, RoutedEventArgs e) =>
        (TopLevel.GetTopLevel(this) as Window)?.Close();
}
