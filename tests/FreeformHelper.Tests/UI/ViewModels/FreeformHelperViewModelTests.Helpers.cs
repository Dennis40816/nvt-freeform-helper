using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests;

[Collection("HeadlessUiSerial")]
public sealed partial class FreeformHelperViewModelTests : FreeformHelperViewModelTestBase
{
    // Existing using-static callers need declarations here: C# does not import inherited static members.
    internal new static string CreateTempDxfFile(params (string Layer, double MinX, double MinY, double MaxX, double MaxY)[] pads)
        => FreeformHelperViewModelTestBase.CreateTempDxfFile(pads);

    internal new static Task SelectCadPadsAsync(FreeformHelperViewModel vm, IReadOnlyList<int> cadPadIds)
        => FreeformHelperViewModelTestBase.SelectCadPadsAsync(vm, cadPadIds);

    internal new static Task WaitForGridRebuildAsync(FreeformHelperViewModel vm)
        => FreeformHelperViewModelTestBase.WaitForGridRebuildAsync(vm);
}
