# Parts of others in PC Panel

PC Panel itself has the MIT license, see `LICENSE`. The setup program also contains these parts, unchanged:

| Part | License | Source |
|---|---|---|
| .NET 10 runtime with Windows Desktop, without the files in the next two rows | MIT | <https://github.com/dotnet/dotnet> |
| Of .NET: `coreclr.dll`, `PresentationNative_cor3.dll`, `vcruntime140_cor3.dll`, `wpfgfx_cor3.dll` | [.NET Library License](https://dotnet.microsoft.com/dotnet_library_license.htm) of Microsoft | [List of Microsoft](https://github.com/dotnet/core/blob/main/license-information-windows.md) |
| Of .NET: `D3DCompiler_47_cor3.dll` | [Windows SDK License](https://learn.microsoft.com/legal/windows-sdk/license) of Microsoft | the same list |
| LibreHardwareMonitorLib 0.9.6 | MPL 2.0 | <https://github.com/LibreHardwareMonitor/LibreHardwareMonitor> |
| DiskInfoToolkit 1.1.2 | MPL 2.0 | <https://github.com/Blacktempel/DiskInfoToolkit> |
| RAMSPDToolkit-NDD 1.4.2 | MPL 2.0 | <https://github.com/Blacktempel/RAMSPDToolkit> |
| BlackSharp.Core 1.0.7 | MPL 2.0 | <https://github.com/Blacktempel/BlackSharp> |
| HidSharp 2.6.4 | Apache 2.0 | <https://software.seekye.com/hidsharp> |
| Mono.Posix.NETStandard 1.0.0 | MIT | <https://github.com/mono/mono> |
| Sofia Sans 4.101 (font: Light, Regular, SemiBold) | OFL 1.1 | <https://github.com/lettersoup/Sofia-Sans> |

LibreHardwareMonitorLib carries modules of [PawnIO.Modules](https://github.com/namazso/PawnIO.Modules) (LGPL 2.1).

The files under the two licenses of Microsoft are not open source. You get them only as part of PC Panel: do not pass them on alone
and do not take them apart, except where the law allows it. The setup program shows these terms.

The texts of the licenses and the notices of .NET and Mono are in the folder `licenses` beside this file (in the repository:
`setup/licenses`). The setup program is made with [Inno Setup](https://jrsoftware.org).

Not in the setup program: the driver [PawnIO](https://pawnio.eu) (GPL 2.0 or later, with exceptions). Its official setup file is
downloaded from <https://github.com/namazso/PawnIO.Setup> when the sensor part is installed and PawnIO is missing.

Weather data: [Open-Meteo.com](https://open-meteo.com), CC BY 4.0. City search: Open-Meteo with data of [GeoNames](https://www.geonames.org), CC BY 4.0.

The mascot, the icons and the pictures of the setup program were made for PC Panel and belong to it.
