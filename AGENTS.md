# PC Panel: notes for coding agents

If `local/AGENTS.md` exists, read it first: private notes of the owner, never published.

Remote: `git@github.com:orcunece/pc-panel.git` (public). Read `README.md` before changing anything.

- This repository must fit anyone's PC. No names of people or PCs, no addresses, disk models or
  measurements of one machine; tests and pictures use sample values.
- `src/PcPanel.Core` has no Windows code: every rule goes there and gets a test.
- Ids of AIDA64 are read only through `SensorPicker`. Add new ones there with a test.
- A missing value is null and shows "No data" or a dash, never 0.
- Every text on screen goes through `Texts.T` and needs a Turkish entry in `Texts.cs`.
- What an administrator starts lies in Program Files and nowhere else. `PcPanel.Sensors.exe --install` is the only place that
  sets up the service and PawnIO; the setup program and the settings call it. An update goes the same way: `--update` checks the signed note again (`UpdateFiles.Take`). Exit codes: `SensorSetup.cs`, also used in
  `setup/PcPanel.iss`.
- Sizes in the panel are those of the design at font size 15 and go through `Look.U`. Numbers are never cut, only names (`Name`).
- Settings, menus and tool tips take their colors from `Skin` through the resources in `Styles.cs`; no fixed colors there.
- A new version needs an entry in `CHANGES.md` and `CHANGES.tr.md`: a test compares them with `Directory.Build.props`.
- `README.md` and `README.tr.md` change together, a test compares them. A new part of others needs its line in `THIRD-PARTY.md`, its text in `setup/licenses` and its name on the page About.
- Color is for warnings, download and upload. Themes: `Themes.cs`, with a contrast test.
- A graph draws only when its picture differs (`Plot.State`). Nothing is drawn while `DesktopLayer.LookSeen` is false, but every
  value with a graph is read each second.
- A new kind of value in an enum of `Settings` must not break older files: see `GraphStyleReader` and `CarryOver`.
- A new setting needs a decision in `Settings.Reset`: what belongs to the person or the PC stays. A test fails until it is made.
- Details has no free room: a usual PC needs 1301 units, 1368 with a warning is the most. A new row takes the place of another one.
- Disks with SATA inside are judged by `DriveRecord`, not by the status of the sensor library, which is wrong for hard disks.
- Everything the panel copies or logs for someone else goes through `Diagnostics.Clean`.
- Check: `dotnet test tests/PcPanel.Core.Tests`; pictures of all states: `PcPanel.exe --pictures FOLDER [NAME ...]`.
