// Copyright (c) 2026 Dennis Liu. All rights reserved.

using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class OwnerPropertyGuardTests
{
    [Fact]
    public void WritingThroughARefFieldAfterAChangingNotification_GainsNoNewImplementation()
    {
        // Covers methods that write through a "field" parameter. Besides OwnerProperty, three of them record undo
        // before the notification. Setters that write their own named field inline are not covered.
        // Remove a name when its copy goes. Do not add one: use OwnerProperty.Set.
        string[] known =
        [
            "src/FreeformHelper.UI/ViewModels/CadImportChoices.cs",
            "src/FreeformHelper.UI/ViewModels/Canvas/CanvasAppearanceState.cs",
            "src/FreeformHelper.UI/ViewModels/Canvas/CanvasStrokeFillState.cs",
            "src/FreeformHelper.UI/ViewModels/OwnerProperty.cs",
        ];

        var places = ArchitectureSource.Read(TestPaths.RepoRoot, ".cs")
            .SelectMany(source => source.Find(@"[Cc]hanging\(\w+\);\s*field\s*=\s*value;").Select(_ => source.Path));

        Assert.Equal(known, places);
    }

    [Fact]
    public void SetNotifiesAroundTheWriteAndSkipsAnEqualValue()
    {
        var value = 1;
        var trace = new List<string>();
        void Changing(string name) => trace.Add($"changing {name} {value}");
        void Changed(string name) => trace.Add($"changed {name} {value}");

        OwnerProperty.Set(ref value, 2, "A", Changing, Changed, () => trace.Add($"written {value}"));
        OwnerProperty.Set(ref value, 3, "B", Changing, Changed, (int written) => trace.Add($"written {written}"));
        OwnerProperty.Set(ref value, 3, "C", Changing, Changed, (Action?)null);

        Assert.Equal(
            ["changing A 1", "written 2", "changed A 2", "changing B 2", "written 3", "changed B 3"],
            trace);
    }
}
