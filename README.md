# PC Panel

**English** | [Türkçe](README.tr.md)

A panel for the Windows desktop: clock, weather, processor, graphics, power, memory, battery, networks and drives, with
a small mascot that shows how the PC feels. It stays at the edge of the screen behind your windows.

![The panel and its settings](docs/panel.png)

- Works at once after installing. No other program is needed.
- **Power** shows which part uses how much: the cores of the processor, the graphics and the rest of the
  chip. "Today" adds this up while the panel runs. It is not the whole PC: disks, fans and the display
  do not report their power.
- On a laptop **Battery** shows the time that is left and the watts of the whole PC, and warns when it gets low.
- With two graphics cards in a laptop the panel shows the one that works: usually the one inside the processor, the separate card while a
  game uses it. A separate card without work is left alone, so that it can sleep. You can choose one card in Hardware.
- Four themes: Graphite, Dusk, Anthracite and Daylight. Color means something: yellow and red for a passed limit, blue and
  green for download and upload.
- A warning says what is wrong, for how long, and which program uses most. The graph has its color from the moment it began.
- A warning when a drive says that it wears out or fails, also when you hide that drive on the panel. This needs the sensor part (see below).
- **Details** opens in the place of the cards, so the panel keeps its size. It begins with the last hour of the processor and the
  graphics, so you see how warm the PC became while nobody looked. Below are the
  energy of the last seven days and what PC Panel itself uses. After a restart the panel begins with the cards again.
- Light on the PC: while windows cover the panel, the PC is locked or the display is off, it draws nothing. Values are still
  read, so the graphs have no gap.
- The panel runs without administrator rights. Only installing asks for them.
- English and Turkish.

## Install

You need Windows 11, or Windows 10 version 1809 or later (not tested), 64-bit, on an Intel or AMD processor.

1. Download `PcPanel-Setup-….exe` from the [newest release](https://github.com/orcunece/pc-panel/releases/latest).
2. Check that it is the right file, see "Is it the right file?" below. It has no signature yet, so Windows cannot do this for you.
3. Start the file. Windows may show "Windows protected your PC": press **More info**, then **Run anyway**. Windows then asks for
   administrator rights.
4. Choose whether PC Panel may read the sensors of the PC (see below) and press **Install**.
5. At the first start choose the language and your city, or no weather.

The panel then starts with Windows. You can turn that off in its settings.

**Is it the right file?** Get it only from the page above. Each release there names the SHA-256 of its file. This command in PowerShell shows the one of
your download. When the two differ, do not start the file:

```powershell
Get-FileHash "$HOME\Downloads\PcPanel-Setup-*.exe"
```

This finds a damaged or exchanged download. It cannot help when somebody else controls the page itself: only a signature could.

**Smart App Control.** When this part of Windows 11 is on, it can block programs without a signature, and there is no "Run anyway". PC Panel then cannot
be installed yet. We do not advise turning it off for one program. It stands in Windows Security, **App & browser control**.

## The sensor part

Windows gives the temperature of the processor and the speed of the fan only to a driver. The box in the setup program
adds two things for this:

- **PC Panel sensors**, a small Windows service. It reads the sensors only while a panel runs, sends the numbers to the
  panel on this PC and takes no commands.
- [**PawnIO**](https://pawnio.eu), a signed driver that other hardware tools use too. The setup program downloads it from its
  [official page](https://github.com/namazso/PawnIO.Setup/releases) and checks the file, but only when your PC does not have
  PawnIO yet. An existing PawnIO is never changed.

Without this part everything else works. You can add or remove it at any time: right-click the panel, **Settings**,
**Hardware**. PawnIO stays when you remove the part, because other programs may use it; you can remove it in
Windows Settings, Apps.

## Make it yours

Right-click the panel, or its icon next to the Windows clock, and choose **Settings**.

| Page | What to do first |
|---|---|
| Weather | Add more cities, up to five |
| Hardware | The value read now stands beside each choice. If "Automatic" shows the wrong processor temperature, fan or network, choose another. With two graphics cards, choose which one to show |
| Hardware, Drives | The temperature is found by itself. For a USB disk you may have to choose it by hand |
| Appearance | Choose a theme, the font size and the kind of graphs: thin line or solid. "Fine tuning" has the background, which can be see-through down to 50%, and single colors |
| Warnings | Set the limits for yellow and red, and how long a warning stays after the value is fine again. While you do not change the limits for drives, an NVMe drive that names its own gets those |
| Sections | Leave out what you do not need and drag the rest into your order. Click a section for its own options: the size of its card, what a click on it opens, and for processor and graphics the values on it and their order |
| General | Language, start with Windows, the screen and edge of the panel, units: 12 or 24 hours, °C or °F, MB/s or Mbit/s |
| About | Look for a new version, install it, and see what changed in each version |

"Reset to defaults" brings back the looks, sections, warnings and general choices. Your language, units, screen, cities, sensors, networks and drives stay, and what a click opens.

Values your PC does not have, such as a missing fan sensor, are left out on their own.

## Update

The panel says at its bottom when a new version exists. Click it, then **Update now**: the panel downloads the new version, checks our
signature and installs it. Windows asks once for your permission, for `PcPanel.Sensors.exe`. The panel closes and comes back, your settings stay.
If the panel says that the file does not carry our signature, do not install that version by hand either.

Up to version 0.14.6 the panel cannot do this: download the new setup file and start it, it replaces the old version. After an update from 0.6.0 or before, the settings of the old look are kept as `settings.json.before-0.7`. It also replaces a version that was installed with `install.ps1`.

## Remove

Windows Settings, **Apps**, **PC Panel**, **Uninstall**. This removes the panel and the sensor service. Your settings stay in
`%LOCALAPPDATA%\PcPanel`; delete that folder if you do not need them. PawnIO is a separate entry in the same list.

## When something is wrong

| You see | Try this |
|---|---|
| No processor temperature or fan | Hardware: the first line there says what is missing and has a button for it |
| "PawnIO could not be downloaded" | Check the connection and press the button in Hardware again |
| "The sensor service does not run" | Press **Repair** in Hardware. Details are in `C:\Program Files\PC Panel\install.log` and in Event Viewer, Windows Logs, Application, source PcPanelSensors |
| Graphics shows "No data", the rest works | Update the driver of the graphics card, or choose another card in Hardware |
| No "Power" part, or it says "Graphics power" | This PC does not report the power of its processor to Windows. The sensor part can read it on many PCs |
| No word when the VPN is lost | Warnings: turn on "Warn if the VPN is lost" |
| Wrong processor temperature | Hardware |
| No temperature on a drive | Hardware, Drives. Virtual and cloud drives have none |
| Your network is missing | Hardware, Networks |
| Something else, and you want help | Settings, About, **Copy** beside "Diagnostics", and paste it into your message. It lists sensors, their sources and errors, without the name of the PC, addresses, cities and programs |
| The panel does not start | Read `%LOCALAPPDATA%\PcPanel\panel.log` |
| Some cards are small, or the forecast is missing | The screen is too low for all of it, so cards get smaller by themselves. In Sections, set the card that matters most to **Large**; another one gives way |

## AIDA64 (optional)

If you use [AIDA64](https://www.aida64.com), the panel can take values from it that no other source has, such as memory
timings. In AIDA64 open **File > Preferences > Hardware Monitoring > External Applications**, turn on **Enable writing sensor
values to Registry** and press **Select All**. **Time** must be selected. If you do not use AIDA64 any more, turn it off in
Hardware.

## Privacy

Everything stays on your PC, with these exceptions:

- The weather: the panel asks [Open-Meteo](https://open-meteo.com) with the coordinates of your cities, and with the text you
  type into the city search. Without weather nothing is sent. A click on the weather
  opens the forecast for the same coordinates on [yr.no](https://www.yr.no) in your browser; you can change that in Sections.
- New versions: once a day the panel opens the page of the newest release on GitHub. It sends nothing about your PC. You can
  turn this off at the first start and in the settings, About. The new version itself is downloaded from GitHub only when you click **Update now**.
- PawnIO is downloaded from GitHub once, when you install the sensor part and it is missing.

The setup program shows this too, behind **Privacy**.

Like every page you open, these services see your IP address. Open-Meteo [writes](https://open-meteo.com/en/terms) that its logs can contain
coordinates and are deleted after 90 days. When a program crashes, Windows itself may send a report to Microsoft; you choose that in the settings of Windows.

Settings and log are in `%LOCALAPPDATA%\PcPanel`.

## Help and license

- Something does not work, or you have an idea: open an [issue](https://github.com/orcunece/pc-panel/issues). Everyone can read it.
- A security problem: please report it [privately](SECURITY.md).
- PC Panel is free and has the [MIT license](LICENSE). It comes without a warranty. Parts of others and their licenses: [THIRD-PARTY.md](THIRD-PARTY.md).
- Weather data: [Open-Meteo.com](https://open-meteo.com), CC BY 4.0; city search with data of [GeoNames](https://www.geonames.org), CC BY 4.0.

## For developers

- `src/PcPanel.Core`: all rules without Windows code, with tests
- `src/PcPanel.Desktop`: reads Windows, the graphics driver, AIDA64 and the weather; keeps the window above the desktop
- `src/PcPanel.Sensors`: the sensor service, the only part with administrator rights. `--install` and `--remove` set it up; they
  work only from Program Files, so that nobody can change the files before an administrator starts them. `--update` checks a
  downloaded version there again and starts its setup program, `--start-panel` opens the panel afterwards without these rights
- `src/PcPanel.Core/update-key.pem`: the public key for updates. A release needs the file `PcPanel-Setup-….exe.sig` beside the setup
  file, see `UpdateNote.cs`. For a version of your own, put your own key and address into `PcPanel.Core.csproj`
- `src/PcPanel`: the panel, the settings window and the tray icon
- `CHANGES.md` and `CHANGES.tr.md`: what changed in each version, shown in the settings. A new version needs its entry in both
- `setup/PcPanel.iss`: the setup program
- `README.md` and `README.tr.md`: a change goes into both, only this part is in English alone. A test compares them

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), and [Inno Setup 7](https://jrsoftware.org/isdl.php) for the
setup program. The version is in `Directory.Build.props`. Who installs without windows (`/SILENT` or `/VERYSILENT`) accepts the same
license terms that the setup program shows otherwise.

```powershell
dotnet test tests/PcPanel.Core.Tests
dotnet publish src/PcPanel.Sensors -c Release --self-contained true -o out/app
dotnet publish src/PcPanel -c Release --self-contained true -o out/app
ISCC.exe setup\PcPanel.iss
out\app\PcPanel.exe --pictures out\pictures
out\app\PcPanel.exe --pictures out\pictures theme warning
```

GitHub runs the tests and builds the setup program for each change (`.github/workflows/build.yml`). The same commit gives the same
files, when the versions of .NET and Inno Setup and the times of the files are those of that file. Only `PcPanel*.json` differ between Windows and
Linux, in line ends and in the version numbers written there for some files of .NET.

Both parts go into one folder and share .NET; the panel must be published last. The last commands draw the panel and its
windows in many states with sample values, all of them or only those whose names start with the given words. `DesktopLayer.cs` keeps the panel above the desktop and below all windows, also
after Win+D.
