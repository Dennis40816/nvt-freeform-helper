# Third-party notices

FreeformHelper is proprietary software. It ships with the third-party components below. Each component keeps its own license. The paths are relative to this `licenses` folder.

| Component | Packages | License | Files |
|---|---|---|---|
| .NET runtime | `Microsoft.NETCore.App.Runtime.win-x64` | MIT | `dotnet-runtime/LICENSE.txt`, `dotnet-runtime/THIRD-PARTY-NOTICES.txt` |
| .NET runtime inside the single-file executable, as Microsoft licenses it on Windows | - | Microsoft .NET Library License | `dotnet-library/LICENSE.txt` |
| Avalonia | `Avalonia`, `Avalonia.Desktop`, `Avalonia.Fonts.Inter`, `Avalonia.FreeDesktop`, `Avalonia.FreeDesktop.AtSpi`, `Avalonia.HarfBuzz`, `Avalonia.Native`, `Avalonia.Remote.Protocol`, `Avalonia.Skia`, `Avalonia.Themes.Fluent`, `Avalonia.Win32`, `Avalonia.X11` | MIT, and the licenses in the notice file | `Avalonia/LICENSE`, `Avalonia/NOTICE.md` |
| ANGLE | `Avalonia.Angle.Windows.Natives` | BSD-3-Clause | `ANGLE/LICENSE` |
| astc-encoder, inside ANGLE | - | Apache-2.0 | `astc-encoder/LICENSE.txt` |
| xxHash, inside ANGLE | - | BSD-2-Clause | `xxHash/LICENSE` |
| Abseil, inside ANGLE | - | Apache-2.0 | `abseil-cpp/LICENSE` |
| SkiaSharp and HarfBuzzSharp, with Skia and HarfBuzz | `SkiaSharp`, `SkiaSharp.NativeAssets.Win32`, `HarfBuzzSharp`, `HarfBuzzSharp.NativeAssets.Win32` | MIT, and the licenses in the notices file | `SkiaSharp/LICENSE.txt`, `SkiaSharp/THIRD-PARTY-NOTICES.txt` |
| SPIRV-Cross, inside Skia | - | Apache-2.0 | `SPIRV-Cross/LICENSE` |
| Vulkan Memory Allocator, inside Skia | - | MIT | `VulkanMemoryAllocator/LICENSE.txt` |
| D3D12 Memory Allocator, inside Skia | - | MIT | `D3D12MemoryAllocator/LICENSE.txt` |
| Wuffs, inside Skia | - | Apache-2.0 OR MIT | `Wuffs/LICENSE` |
| Clipper2 | `Clipper2` | BSL-1.0 | `Clipper2/LICENSE` |
| .NET Community Toolkit | `CommunityToolkit.Mvvm` | MIT | `CommunityToolkit.Mvvm/LICENSE.md`, `CommunityToolkit.Mvvm/THIRD-PARTY-NOTICES.txt` |
| .NET extensions | `Microsoft.Extensions.Configuration.Abstractions`, `Microsoft.Extensions.DependencyInjection`, `Microsoft.Extensions.DependencyInjection.Abstractions`, `Microsoft.Extensions.Logging`, `Microsoft.Extensions.Logging.Abstractions`, `Microsoft.Extensions.Options`, `Microsoft.Extensions.Primitives` | MIT | `Microsoft.Extensions/LICENSE.txt`, `Microsoft.Extensions/THIRD-PARTY-NOTICES.txt` |
| MicroCom | `MicroCom.Runtime` | MIT | `MicroCom/LICENSE` |
| NLog | `NLog` | BSD-3-Clause | `NLog/LICENSE` |
| NLog.Extensions.Logging | `NLog.Extensions.Logging` | BSD-2-Clause | `NLog.Extensions.Logging/LICENSE` |
| Reactive Extensions | `System.Reactive` | MIT | `System.Reactive/LICENSE` |
| Tmds.DBus | `Tmds.DBus.Protocol` | MIT | `Tmds.DBus/LICENSE` |
| NVT Core (first party), with the third-party parts it carries | `Nvt.Core`, `Nvt.Core.Avalonia` | Proprietary, with MIT and Apache-2.0 parts | `Nvt.Core.Avalonia/LICENSE` |
| NVT Core fonts package (first party) | `Nvt.Core.Fonts` | Proprietary | `Nvt.Core/LICENSE` |
| Inter font | - | OFL-1.1 | `Inter/LICENSE` |
| Cascadia Mono font | - | OFL-1.1 | `CascadiaMono/LICENSE` |
| Noto Sans TC font | - | OFL-1.1 | `NotoSansTC/LICENSE` |
| Material Symbols Outlined font | - | Apache-2.0 | `MaterialSymbolsOutlined/LICENSE`, `MaterialSymbolsOutlined/NOTICE` |

When a dependency changes, update this table and copy the license files from the new package version.
Rows without a package name are libraries linked into a native DLL. They are listed by hand.
