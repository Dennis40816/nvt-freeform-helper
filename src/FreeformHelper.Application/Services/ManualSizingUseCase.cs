using FreeformHelper.Domain.Pads;

namespace FreeformHelper.Application.Services;

/// <summary>
/// Evaluates manual sizing input and returns the action plan for the ViewModel.
/// </summary>
public static class ManualSizingUseCase
{
    /// <summary>Parses zero-based display row and column ranges and plans sizes in millimeters. If both sizes are nonpositive, only selection changes; otherwise each nonpositive size is left unset.</summary>
    public static ManualSizingPlan Evaluate(
        RegularGrid grid,
        string manualRowsRange,
        string manualColsRange,
        decimal pendingWidth,
        decimal pendingHeight)
    {
        if (!TryParseRowRange(grid, manualRowsRange, out var rows, out var rowError))
        {
            return ManualSizingPlan.Invalid(rowError);
        }

        if (!TryParseColRange(grid, manualColsRange, out var cols, out var colError))
        {
            return ManualSizingPlan.Invalid(colError);
        }

        var width = (double)pendingWidth;
        var height = (double)pendingHeight;

        if (width <= 0 && height <= 0)
        {
            return ManualSizingPlan.SyncSelection(rows, cols);
        }

        var widthValue = pendingWidth > 0 ? (decimal?)pendingWidth : null;
        var heightValue = pendingHeight > 0 ? (decimal?)pendingHeight : null;
        return ManualSizingPlan.ApplySizing(rows, cols, widthValue, heightValue);
    }

    private static bool TryParseRowRange(RegularGrid grid, string input, out List<int> rows, out string error)
    {
        return ManualSizingService.TryParseRowRange(input, grid.Rows, out rows, out error);
    }

    private static bool TryParseColRange(RegularGrid grid, string input, out List<int> cols, out string error)
    {
        return ManualSizingService.TryParseColRange(input, grid.Cols, out cols, out error);
    }
}

/// <summary>The action the caller should take after evaluating sizing input.</summary>
public enum ManualSizingAction
{
    /// <summary>Perform no selection or size action.</summary>
    None,
    /// <summary>Update the selection without applying sizes.</summary>
    SyncSelection,
    /// <summary>Apply the supplied dimensions to the selected rows and columns.</summary>
    ApplySizing,
}

/// <summary>The selection or sizing action to apply after parsing.</summary>
/// <param name="Action">The action to perform.</param>
/// <param name="Rows">Zero-based internal row indices, increasing from bottom to top.</param>
/// <param name="Cols">Zero-based column indices, increasing from left to right.</param>
/// <param name="Width">The width in millimeters, or null to leave widths unchanged.</param>
/// <param name="Height">The height in millimeters, or null to leave heights unchanged.</param>
/// <param name="ErrorMessage">The validation error, or empty text when none is supplied.</param>
public sealed record ManualSizingPlan(
    ManualSizingAction Action,
    IReadOnlyList<int> Rows,
    IReadOnlyList<int> Cols,
    decimal? Width,
    decimal? Height,
    string ErrorMessage)
{
    /// <summary>Whether the plan contains a nonempty error message.</summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    /// <summary>Creates a no-action plan with empty ranges, unset sizes and the supplied error.</summary>
    public static ManualSizingPlan Invalid(string errorMessage)
    {
        return new ManualSizingPlan(
            ManualSizingAction.None,
            Array.Empty<int>(),
            Array.Empty<int>(),
            null,
            null,
            errorMessage);
    }

    /// <summary>Creates a selection-only plan with the supplied zero-based internal rows and columns.</summary>
    public static ManualSizingPlan SyncSelection(IReadOnlyList<int> rows, IReadOnlyList<int> cols)
    {
        return new ManualSizingPlan(
            ManualSizingAction.SyncSelection,
            rows,
            cols,
            null,
            null,
            string.Empty);
    }

    /// <summary>Creates a sizing plan in millimeters; each null dimension leaves that size unchanged.</summary>
    public static ManualSizingPlan ApplySizing(
        IReadOnlyList<int> rows,
        IReadOnlyList<int> cols,
        decimal? width,
        decimal? height)
    {
        return new ManualSizingPlan(
            ManualSizingAction.ApplySizing,
            rows,
            cols,
            width,
            height,
            string.Empty);
    }
}
