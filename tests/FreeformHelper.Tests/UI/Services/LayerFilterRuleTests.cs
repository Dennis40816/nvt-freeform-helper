using FreeformHelper.Application.Services;
using FreeformHelper.Domain.Pads;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests;

public sealed class LayerFilterRuleTests
{
    private static readonly string[] _layerNames = ["beta", "Alpha", "alpha", ""];

    [Fact]
    public void GetLayerNames_PreservesFirstSpellingAndEmptyNamesAndSortsIgnoringCase()
    {
        var cad = CreateCad();

        Assert.Equal(["", "Alpha", "beta"], LayerFilterUseCase.GetLayerNames(cad));
        Assert.Empty(LayerFilterUseCase.GetLayerNames(null!));
        Assert.Empty(LayerFilterUseCase.GetLayerNames(new CadPadSet([])));
    }

    [Fact]
    public void Filter_NoTogglesKeepsAllPadsButClearedTogglesKeepNone()
    {
        var cad = CreateCad();
        var unconfigured = LayerFilterUseCase.Filter(cad, []);
        var cleared = LayerFilterUseCase.Filter(cad, [("Alpha", false)]);

        Assert.Equal(cad.Pads, unconfigured.VisiblePads);
        Assert.Empty(unconfigured.AllowedLayers);
        Assert.Empty(cleared.VisiblePads);
        Assert.Empty(cleared.AllowedLayers);
    }

    [Fact]
    public void Filter_IgnoresCaseRetainsPadOrderAndKeepsSelectedUnknownNames()
    {
        var cad = CreateCad();
        var filtered = LayerFilterUseCase.Filter(cad,
            [("ALPHA", true), ("alpha", true), ("missing", true), ("beta", false)]);

        Assert.Equal([cad.Pads[1], cad.Pads[2]], filtered.VisiblePads);
        Assert.Equal(["ALPHA", "missing"], filtered.AllowedLayers);
        Assert.Empty(LayerFilterUseCase.Filter(new CadPadSet([]), []).VisiblePads);
    }

    private static CadPadSet CreateCad() => new(
        _layerNames
            .Select((layer, index) => new CadPad(index, layer, layer, TestGeometryFactory.CreateRect(0, 0, 1, 1)))
            .ToArray());
}
