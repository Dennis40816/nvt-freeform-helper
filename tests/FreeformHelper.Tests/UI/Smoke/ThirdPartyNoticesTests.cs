// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using System.Text.RegularExpressions;
using FreeformHelper.Tests.TestInfrastructure;
using Xunit;

namespace FreeformHelper.Tests.UI.Smoke;

public sealed class ThirdPartyNoticesTests
{
    private static readonly Regex _quoted = new("`([^`]+)`", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly string[] _assetGroups = ["runtime", "native", "runtimeTargets"];
    // No package reference leads to these files, so dropping a file together with its row must still fail.
    private static readonly string[] _handListedFiles =
    [
        "dotnet-library/LICENSE.txt",
        "Avalonia/NOTICE.md",
        "astc-encoder/LICENSE.txt",
        "SPIRV-Cross/LICENSE",
        "xxHash/LICENSE",
        "abseil-cpp/LICENSE",
        "VulkanMemoryAllocator/LICENSE.txt",
        "D3D12MemoryAllocator/LICENSE.txt",
        "Wuffs/LICENSE",
    ];

    [Fact]
    public void EveryShippedPackageIsListedInTheNotices()
    {
        var listed = ReadRows().SelectMany(static row => row.Packages).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var shipped = ReadShippedPackages();

        Assert.Contains("Avalonia", shipped);
        // The runtime pack is part of a self-contained publish but not of the package targets.
        Assert.Contains("Microsoft.NETCore.App.Runtime.win-x64", listed);
        Assert.DoesNotContain(shipped, id => !listed.Contains(id));
    }

    [Fact]
    public void EveryListedLicenseFileIsInTheDistribution()
    {
        // Set this to a publish directory to check the exact distribution with the same guard.
        var distribution = TestEnvironment.Get("NFH_FONTS_DISTRIBUTION_PATH") ?? AppContext.BaseDirectory;
        var licenses = Path.Combine(distribution, "licenses");
        var rows = ReadRows();

        Assert.True(File.Exists(Path.Combine(licenses, "THIRD-PARTY-NOTICES.md")), $"Distribution has no notices index: {distribution}");
        Assert.All(rows, static row => Assert.NotEmpty(row.Files));
        var referenced = rows.SelectMany(static row => row.Files).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain(_handListedFiles, file => !referenced.Contains(file));
        Assert.DoesNotContain(referenced, file => !HasText(Path.Combine(licenses, file)));
        // A license file that no row names means a row was dropped.
        var unlisted = Directory.EnumerateFiles(licenses, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(licenses, file).Replace('\\', '/'))
            .Where(file => file != "THIRD-PARTY-NOTICES.md" && !referenced.Contains(file));
        Assert.Empty(unlisted);
    }

    private static bool HasText(string path) => File.Exists(path) && new FileInfo(path).Length > 0;

    private static List<(string[] Packages, string[] Files)> ReadRows()
    {
        var path = Path.Combine(TestPaths.RepoRoot, "src", "FreeformHelper.UI", "licenses", "THIRD-PARTY-NOTICES.md");
        var rows = TestFiles.ReadContentLines(path)
            .Where(static line => line.StartsWith("| ", StringComparison.Ordinal))
            .Skip(1) // header
            .Select(static line => line.Split('|', StringSplitOptions.TrimEntries))
            .Select(static cells => (ReadQuoted(cells[2]), ReadQuoted(cells[4])))
            .ToList();
        Assert.NotEmpty(rows);
        return rows;
    }

    private static string[] ReadQuoted(string cell) => _quoted.Matches(cell).Select(static match => match.Groups[1].Value).ToArray();

    // The restore of the UI project covers the shipped runtime, so its win-x64 target is the published package set.
    private static List<string> ReadShippedPackages()
    {
        using var assets = JsonDocument.Parse(TestFiles.ReadContent(Path.Combine(
            TestPaths.RepoRoot, "build", "obj", "FreeformHelper.UI", "project.assets.json")));
        var target = assets.RootElement.GetProperty("targets").EnumerateObject()
            .Single(static item => item.Name.EndsWith("/win-x64", StringComparison.Ordinal));
        return target.Value.EnumerateObject()
            .Where(static library => library.Value.GetProperty("type").GetString() == "package" && ShipsFiles(library.Value))
            .Select(static library => library.Name.Split('/')[0])
            .ToList();
    }

    // "_._" marks an empty folder in a package, so it is not a shipped file.
    private static bool ShipsFiles(JsonElement library) =>
        _assetGroups.Any(group => library.TryGetProperty(group, out var files)
            && files.EnumerateObject().Any(static file => !file.Name.EndsWith("_._", StringComparison.Ordinal)));
}
