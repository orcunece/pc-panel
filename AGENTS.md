# PC Panel: notes for coding agents

If `local/AGENTS.md` exists, read it first: private notes of the owner, never published.

Remote: `git@github.com:orcunece/pc-panel.git` (private). Read `README.md` before changing anything.

- This repository must fit anyone's PC. No names of people or PCs, no addresses, disk models or
  measurements of one machine; tests and pictures use sample values.
- `src/PcPanel.Core` has no Windows code: every rule goes there and gets a test.
- Ids of AIDA64 are read only through `SensorPicker`. Add new ones there with a test.
- A missing value is null and shows "No data" or a dash, never 0.
- Every text on screen goes through `Texts.T` and needs a Turkish entry in `Texts.cs`.
- What an administrator starts lies in Program Files and nowhere else. `PcPanel.Sensors.exe --install` is the only place that
  sets up the service and PawnIO; the setup program and the settings call it. Exit codes: `SensorSetup.cs`, also used in
  `setup/PcPanel.iss`.
- Check: `dotnet test tests/PcPanel.Core.Tests`; pictures of all states: `PcPanel.exe --pictures FOLDER`.
