using FreeformHelper.Application.Services;
using FreeformHelper.Application.Settings;
using FreeformHelper.Domain.Notch;
using FreeformHelper.Domain.Pads;
using Xunit;

namespace FreeformHelper.Tests;

public sealed partial class NotchTableGeneratorTests
{
    [Fact]
    public void Generate_Skips_When_Freeform_None()
    {
        var grid = CreateGrid();
        var cad = CreateCad(grid);
        var settings = new ProjectSettings
        {
            Notch = new NotchSettings
            {
                ComputationMode = NotchComputationMode.CadAllocation,
                EnabledVersions = new HashSet<NotchAlgorithmVersion> { NotchAlgorithmVersion.V22 }
            }
        };

        var generator = new NotchTableGenerator();
        var table = generator.Generate(cad, grid, settings);

        Assert.Empty(table.Rows);
    }
    [Theory]
    [InlineData(FreeformType.XWay)]
    [InlineData(FreeformType.YWay)]
    [InlineData(FreeformType.XYWay)]
    public void Generate_CurrentMode_PreservesEligibilityAndCanonicalVersionOrder(FreeformType freeform)
    {
        var (grid, cad, settings) = CreateCurrentTriangleScenario();
        grid.Pads[0].Freeform = freeform;
        settings.Notch.EnabledVersions =
        [
            NotchAlgorithmVersion.V22,
            NotchAlgorithmVersion.V21,
        ];
        var expectedVersions = freeform == FreeformType.XYWay
            ? new[] { NotchAlgorithmVersion.V21 }
            : new[] { NotchAlgorithmVersion.V21, NotchAlgorithmVersion.V22 };
        var generator = new NotchTableGenerator();

        var eligibility = generator.EvaluateCadRowEligibility(cad.Pads[0], grid, settings);
        var table = generator.Generate(cad, grid, settings);

        Assert.Equal(expectedVersions, eligibility.EligibleVersions);
        Assert.Equal(expectedVersions.Length, eligibility.EstimatedRowCount);
        Assert.Equal(grid.Pads[0].RegularPadId, eligibility.AnchorRegularPadId);
        Assert.Equal(new[] { NotchAlgorithmVersion.V22, NotchAlgorithmVersion.V21 },
            table.Rows.Select(static row => row.Version));
    }

    [Fact]
    public void Generate_CurrentMode_FreezesRequestAtCandidateBoundary()
    {
        var (grid, cad, settings) = CreateCurrentTriangleScenario();
        var generator = new NotchTableGenerator();
        var expected = BuildPayloadSnapshots(generator.Generate(cad, grid, settings));
        var progress = new CallbackProgress<NotchGenerationProgress>(snapshot =>
        {
            if (snapshot.PhaseStep == 2 && snapshot.ProcessedCount == 1)
            {
                settings.Notch.NullValue = 12345;
            }
        });
        var current = generator.Generate(cad, grid, settings, progress);
        Assert.Equal(expected, BuildPayloadSnapshots(current));
        Assert.Equal(12345, settings.Notch.NullValue);
        Assert.NotEqual(expected, BuildPayloadSnapshots(generator.Generate(cad, grid, settings)));
    }

    [Fact]
    public void Generate_CurrentMode_OwnsEnabledVersionsAtCandidateBoundary()
    {
        var (grid, cad, settings) = CreateCurrentTriangleScenario();
        var progress = new CallbackProgress<NotchGenerationProgress>(snapshot =>
        {
            if (snapshot.PhaseStep != 2 || snapshot.ProcessedCount != 1)
            {
                return;
            }

            settings.Notch.EnabledVersions.Clear();
            settings.Notch.EnabledVersions.Add(NotchAlgorithmVersion.V21);
        });

        var current = Assert.Single(new NotchTableGenerator().Generate(cad, grid, settings, progress).Rows);
        var next = Assert.Single(new NotchTableGenerator().Generate(cad, grid, settings).Rows);

        Assert.Equal(NotchAlgorithmVersion.V22, current.Version);
        Assert.Equal(NotchAlgorithmVersion.V21, next.Version);
    }

    [Fact]
    public void Generate_CurrentMode_FreezesRowSettingsAndNextCallObservesChanges()
    {
        var (grid, cad) = CreateTwoRegularCurrentScenario();

        var settings = new ProjectSettings
        {
            Notch = new NotchSettings
            {
                ComputationMode = NotchComputationMode.CadAllocation,
                EnabledVersions = new HashSet<NotchAlgorithmVersion> { NotchAlgorithmVersion.V22 },
                LinkVersionThresholds = false,
                ThresholdPercentV22 = 0,
                NullValue = 54321,
            },
        };
        var progress = new CallbackProgress<NotchGenerationProgress>(snapshot =>
        {
            if (snapshot.PhaseStep == 2 && snapshot.ProcessedCount == 1)
            {
                settings.Notch.ThresholdPercentV22 = 75;
                settings.Notch.NullValue = 12345;
            }
        });
        var generator = new NotchTableGenerator();
        var current = Assert.Single(generator.Generate(cad, grid, settings, progress).Rows);
        Assert.Contains(54321, current.Values);
        Assert.Empty(generator.Generate(cad, grid, settings).Rows);
        settings.Notch.ThresholdPercentV22 = 0;
        Assert.Contains(12345, Assert.Single(generator.Generate(cad, grid, settings).Rows).Values);
    }

    [Fact]
    public void Generate_CurrentMode_FreezesLinkedThresholdForUnbuiltRows()
    {
        var (grid, cad) = CreateTwoRegularCurrentScenario();

        var settings = new ProjectSettings
        {
            Notch = new NotchSettings
            {
                ComputationMode = NotchComputationMode.CadAllocation,
                EnabledVersions = new HashSet<NotchAlgorithmVersion>
                {
                    NotchAlgorithmVersion.V22,
                    NotchAlgorithmVersion.V21,
                },
                LinkVersionThresholds = true,
                ThresholdQ7 = 0,
            },
        };
        var progress = new CallbackProgress<NotchGenerationProgress>(snapshot =>
        {
            if (snapshot.PhaseStep == 2 && snapshot.ProcessedCount == 1)
            {
                settings.Notch.ThresholdQ7 = 128;
            }
        });
        var generator = new NotchTableGenerator();

        var current = generator.Generate(cad, grid, settings, progress);

        Assert.Equal(
            new[]
            {
                NotchAlgorithmVersion.V22,
                NotchAlgorithmVersion.V21,
            },
            current.Rows.Select(static row => row.Version));
        Assert.Empty(generator.Generate(cad, grid, settings).Rows);
    }

    [Fact]
    public void Generate_V21_Adds_Row_When_Cad_Matched()
    {
        var grid = CreateGrid();
        var cad = CreateCad(grid);

        var reg = grid.Pads[0];
        reg.Freeform = FreeformType.XWay;
        reg.MatchedCadPadId = cad.Pads[0].Id;

        var settings = new ProjectSettings
        {
            Notch = new NotchSettings
            {
                EnabledVersions = new HashSet<NotchAlgorithmVersion> { NotchAlgorithmVersion.V21 }
            }
        };

        var generator = new NotchTableGenerator();
        var table = generator.Generate(cad, grid, settings);

        Assert.Single(table.Rows);
        Assert.Equal(NotchAlgorithmVersion.V21, table.Rows[0].Version);
    }
    [Fact]
    public void Generate_Skips_When_Cad_Not_Matched()
    {
        var grid = CreateGrid();
        var cad = CreateCadWithBounds(100, 100, 110, 110);

        var reg = grid.Pads[0];
        reg.Freeform = FreeformType.XWay;
        reg.MatchedCadPadId = null;

        var settings = new ProjectSettings
        {
            Notch = new NotchSettings
            {
                ComputationMode = NotchComputationMode.CadAllocation,
                EnabledVersions = new HashSet<NotchAlgorithmVersion> { NotchAlgorithmVersion.V22 }
            }
        };

        var generator = new NotchTableGenerator();
        var table = generator.Generate(cad, grid, settings);

        Assert.Empty(table.Rows);
    }

    [Fact]
    public void Generate_V21_WorksFromOverlapMatchAndAutoDetectPipeline()
    {
        var grid = CreateGrid(rows: 1, cols: 2);
        var cad = CreateCadWithBounds(0, 0, 20, 10); // exactly spans two regular pads on X axis

        var matchSettings = new MatchingSettings
        {
            Mode = MatchMode.LegacyOverlap,
            MatchThreshold = 0.35,
            FreeformAxisThreshold = 0.2,
            EnableAutoDetectXy = false
        };

        var matchResult = PadMatcher.Match(cad, grid);
        TestInfrastructure.FreeformDetectorTestSupport.AutoTag(grid, matchSettings, matchResult);

        var settings = new ProjectSettings
        {
            Matching = matchSettings,
            Notch = new NotchSettings
            {
                ComputationMode = NotchComputationMode.CadAllocation,
                EnabledVersions = new HashSet<NotchAlgorithmVersion> { NotchAlgorithmVersion.V21 }
            }
        };

        var generator = new NotchTableGenerator();
        var table = generator.Generate(cad, grid, settings);

        Assert.Single(table.Rows);
        Assert.All(table.Rows, row => Assert.Equal(NotchAlgorithmVersion.V21, row.Version));
        Assert.All(table.Rows, row => Assert.Equal(cad.Pads[0].Id, row.CadPadId));

        var diffSet = table.Rows.Select(r => r.DiffIndex).OrderBy(v => v).ToArray();
        Assert.Equal(0, Assert.Single(diffSet));
        Assert.All(table.Rows, row => Assert.Equal(row.DiffIndex, row.Values[0]));
    }
}
