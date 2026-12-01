// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using FreeformHelper.Application.Services;

namespace FreeformHelper.UI.Views;

public sealed partial class NotchExportFilterBuilderWindow
{
    private string BuildQuery()
    {
        if (!HasInputControls())
        {
            return string.Empty;
        }

        return NotchExportFilterQueryComposer.Build(
            IcTextBox.Text,
            DiffTextBox.Text,
            RegTextBox.Text,
            CadTextBox.Text,
            AnchorTextBox.Text,
            (StatusComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString(),
            FuzzyTextBox.Text,
            _initialQuery);
    }
}
