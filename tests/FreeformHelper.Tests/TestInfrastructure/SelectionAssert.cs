// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Xunit;

namespace FreeformHelper.Tests.TestInfrastructure;

internal static class SelectionAssert
{
    /// <summary>
    /// One item is checked and it looks different from every other item.
    /// Which difference is used (fill or border) is owned by the appearance guards.
    /// </summary>
    public static void CheckedIsVisiblyDistinct(IReadOnlyList<ToggleButton> items)
    {
        // Read the final colours, not a colour half way through the Core brush transition.
        foreach (var item in items)
        {
            item.Transitions = null;
        }

        var selected = Assert.Single(items, static item => item.IsChecked == true);
        Assert.All(items.Where(item => item != selected), item => Assert.NotEqual(Look(selected), Look(item)));
    }

    private static (uint Fill, uint Border) Look(ToggleButton item) => (Painted(item.Background), Painted(item.BorderBrush));

    private static uint Painted(IBrush? brush) =>
        brush is ISolidColorBrush { Color.A: > 0 } solid ? solid.Color.ToUInt32() : 0;
}
