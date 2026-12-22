# PC Panel

A panel for the Windows desktop: clock, weather, processor, graphics, power, memory, networks and drives, with
a small mascot that shows how the PC feels. It stays at the edge of the screen behind your windows.

![The panel and its settings](docs/panel.png)

- Most values come from Windows and from the driver of your graphics card. The temperature of the
  processor, the fan and the temperature of some disks need [AIDA64](https://www.aida64.com/downloads).
  Without AIDA64 these values are left out.
- **Power** shows which part uses how much: the cores of the processor, the graphics and the rest of the
  chip. "Today" adds this up while the panel runs. It is not the whole PC: disks, fans and the display
  do not report their power.
- No administrator rights and no driver of its own.
- English and Turkish.

## What you need

- Windows 11, or Windows 10 (not tested), 64-bit
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Git](https://git-scm.com/downloads/win)
- Optional: AIDA64 Extreme, for processor temperature and fan. It is a paid program with a free trial.

In PowerShell:

```powershell
winget install Microsoft.DotNet.SDK.10
winget install Git.Git
```

Then open a new PowerShell window, so that both commands are found.

## Install

This repository is private: Git asks you to sign in to GitHub the first time.

```powershell
git clone https://github.com/orcunece/pc-panel.git
cd pc-panel
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

The script builds the panel, copies it to `%LOCALAPPDATA%\PcPanel\app` and starts it. The panel then
starts with Windows; you can turn that off in its settings.

## Set up AIDA64 (optional)

AIDA64 must run all the time and share its values:

1. Open **File > Preferences > Hardware Monitoring > External Applications**.
2. Turn on **Enable writing sensor values to Registry**. The other three boxes stay off.
3. Press **Select All** in the list below. **Time** must be selected: the panel uses it to see that
   AIDA64 is alive. You can leave out **External IP Address**; the panel hides it by default.
4. Open **Hardware Monitoring > Update Frequency** and set **External applications** to **2000 ms**.
   With the default of 5000 ms temperatures change only every five seconds.
5. In **Preferences > General**, let AIDA64 start with Windows and minimize to the tray.

After a few seconds "No data" goes away.

## Make it yours

Right-click the panel, or its icon next to the Windows clock, and choose **Settings**.

| Page | What to do first |
|---|---|
| Weather | Search for your city, add it, remove the sample city |
| General, Sensors | Compare the processor temperature with AIDA64. If "Automatic" shows the wrong one, choose another. With two graphics cards, choose which one to show |
| General, Networks | Choose your main network and your VPN if "Automatic" is wrong. Without a VPN there is no VPN line |
| General, Drives | The temperature is found by the name of the disk. USB disks often have another name in AIDA64: choose it by hand |
| Warnings | Set the limits for amber and red |
| Show and hide | Leave out what you do not need and drag the rest into your order |

Values your PC does not have, such as a missing fan sensor, are left out on their own.

## Update

```powershell
git pull
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

Your settings stay.

## Remove

```powershell
powershell -ExecutionPolicy Bypass -File .\uninstall.ps1
```

Add `-RemoveSettings` to delete the settings and the log too.

## When something is wrong

| You see | Try this |
|---|---|
| "No sensor data. Open AIDA64" | AIDA64 is closed, its trial has ended, or Registry sharing is off (see above). If you do not use it any more, turn it off in General, Sensors |
| Graphics shows "No data", the rest works | Update the driver of the graphics card, or choose another card in General, Sensors |
| No "Power" part | This PC does not report the power of its processor |
| Wrong processor temperature | General, Sensors |
| No temperature on a drive | General, Drives. Virtual and cloud drives have none |
| Your network is missing | General, Networks |
| The panel does not start | Read `%LOCALAPPDATA%\PcPanel\panel.log` |
| The panel is too tall | It leaves out program lists and the forecast by itself. Or make the font smaller |

## Privacy

Everything stays on your PC, with one exception: the weather. The panel asks
[Open-Meteo](https://open-meteo.com) with the coordinates of your cities, and with the text you type into
the city search. Settings and log are in `%LOCALAPPDATA%\PcPanel`.

## For developers

- `src/PcPanel.Core`: all rules without Windows code, with tests
- `src/PcPanel.Desktop`: reads Windows, the graphics driver, AIDA64 and the weather; keeps the window above the desktop
- `src/PcPanel`: the panel, the settings window and the tray icon

```powershell
dotnet test tests/PcPanel.Core.Tests
dotnet publish src/PcPanel -c Release -o out/panel
out\panel\PcPanel.exe --pictures out\pictures
```

The last command draws the panel in many states with sample values. `DesktopLayer.cs` keeps the panel
above the desktop and below all windows, also after Win+D.

Weather data: [Open-Meteo.com](https://open-meteo.com), CC BY 4.0.

Graphics values: [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor), MPL 2.0, unchanged.
