# Security

## Report a problem

Please do not open a public issue for a security problem. Use
[**Report a vulnerability**](https://github.com/orcunece/pc-panel/security/advisories/new) on the page "Security" of this repository: only the
maintainer sees your report. You need a GitHub account. English and Turkish are both fine.

Helpful are the version (Settings, About), what an attacker needs, and the steps to see the problem.

This is a project of one person in their free time, so there is no promised time for an answer. Problems get fixed in the newest version only.

## What matters most here

- `PcPanel.Sensors.exe`, the sensor service: it runs with the rights of the system
- its pipe `PcPanel.Sensors`, which signed-in people of the same PC can read
- the setup program, and the download and check of the driver PawnIO
- the update: the signed file beside each version, its check in the panel and again in `PcPanel.Sensors.exe`, and the start of the setup program
- the answers of the weather service and of the page with new versions, which the panel reads

Problems in PawnIO itself belong to [its own project](https://github.com/namazso/PawnIO), and those in reading the sensors to
[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor). If you are not sure, report them here.

---

Güvenlik açıklarını lütfen herkese açık bir "issue" olarak yazma. Yukarıdaki **Report a vulnerability** bağlantısını kullan, bildirimi yalnız projenin
sahibi görür. Türkçe yazabilirsin.
