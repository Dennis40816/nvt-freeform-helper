// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Reflection;
using FreeformHelper.Tests.TestInfrastructure;
using FreeformHelper.UI.ViewModels;
using Xunit;

namespace FreeformHelper.Tests.Architecture;

public sealed class CopyrightNoticeTests
{
    // The .NET Library License asks a distributor to display a copyright notice on the program.
    [Fact]
    public void UiAssemblyCarriesTheLicenseCopyrightNotice()
    {
        var notice = typeof(FreeformHelperViewModel).Assembly
            .GetCustomAttribute<AssemblyCopyrightAttribute>();

        Assert.NotNull(notice);
        Assert.Equal(TestFiles.ReadContentLines(TestPaths.FromRepo("LICENSE"))[0], notice.Copyright);
    }
}
