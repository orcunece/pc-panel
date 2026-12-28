# What changed

The settings show this list at the bottom of the page About. The Turkish text is in `CHANGES.tr.md`: both have the same versions and points.

## 0.16.1 (2026-12-28)
- On a laptop with two graphics cards "Automatic" shows the card that works, plugged in or not: usually the one inside the processor, the separate card while a game or another program uses it. Before, the plug decided. The separate card is not read while it has nothing to do.
- The last hour and the highest temperature of a game stay when the panel changes back.
- On a PC with both kinds of graphics the card says "built-in" or "separate". The tool tip has the full name.
- "On battery" in Hardware is there only when you chose a card yourself.

## 0.16.0 (2026-12-28)
- Laptops have a card for the battery: percent, the time that is left or until it is full, and the watts of the whole PC. Details shows its health and charge cycles.
- A warning when the battery is low: yellow from 15%, red from 7%, only while the PC runs from it. You can turn it off in Warnings.
- On battery the card of the graphics names the maker of the one it shows, when the separate card is not read. Without a temperature there is no dash any more, and the highest temperature of the other card does not stay.
- An NVMe drive that names its own temperature for a warning gets that one as red, and yellow 10° below. Before, all drives had 60° and 70°. Limits you chose yourself stay.
- A card of NVIDIA that rests shows "idle" for its speed and voltage. Before, there was a dash.

## 0.15.1 (2026-12-24)
- The setup program says what uses the internet. The text is behind "Privacy" on its page.
- The first window has a switch for being told about new versions. Before, you could turn this off only in the settings.
- Windows shows "PC Panel" and "PC Panel sensor service" as the names of the two programs, for example in Task Manager. Before, it showed the names of their files.

## 0.15.0 (2026-12-24)
- The panel can update itself from the next version on: "Update now" in About downloads the new version, checks it and installs it. Windows asks once for your permission, then the panel comes back. Nothing is downloaded before you click.
- Each version now carries a signature of its own. The panel installs only a file that has it and that is newer.

## 0.14.6 (2026-12-24)
- A warning about a hard disk that you marked as seen comes back when the disk counts more bad sectors than before. Until now it came back only when the disk reported a failure.
- "Copy diagnostics" names the bad sectors of hard disks.
- The voltage of NVIDIA cards is shown.
- The card of the memory has one switch in Sections. Before, there were two that did the same.

## 0.14.4 (2026-12-24)
- Graphics of Intel are found now, inside the processor and as a separate card. Before, the panel had no graphics on such a PC, and a laptop with a second card could not change to them on battery.
- "Copy diagnostics" names the cards Windows sees and says whether the PC runs on battery.

## 0.14.3 (2026-12-23)
- The lists in the settings open again after a visit to the page Weather. Before, they stayed shut until the window was closed.
- A disk that gives no answer at the start is looked for again. Before, it had no temperature until the sensor service started anew.
- The VPN has a line only after it was connected once, or when you choose it in Hardware or want the warning. An installed VPN program alone shows nothing.
- The lists for the fan and the temperature of the processor show what each sensor reads now.

## 0.14.2 (2026-12-23)
- Choosing a program or folder for a click no longer leaves parts of other programs in the memory of the panel.

## 0.14.1 (2026-12-23)
- PC Panel is open source now, with the MIT license. The setup program shows the license terms, also those of the parts from Microsoft.
- The page About names all parts of others, and where their licenses are.
- The guide on GitHub is in Turkish too.
- After a security review: the part that runs as administrator takes no code from variables of the person, the setup of the driver starts from an empty folder, and answers of the weather service have a limit in size.

## 0.14.0 (2026-12-23)
- Choose the display of the panel, in General. When it is off, the panel goes to the main one and comes back later.
- Choose what a click on each card opens: a tool of Windows, your own program, folder or web page, or nothing.
- A clock with 12 hours, weather in °F, mph and inch, and networks in Mbit/s. The temperature of the PC has its own choice.
- A laptop with two graphics cards shows the one inside the processor while it runs on battery.
- Two displays of the same size keep their own font size and width.

## 0.13.2 (2026-12-23)
- The words of a warning follow every 5 seconds, no longer every second. A warning now needs clearly less of the processor. The values on the cards still change every second.

## 0.13.1 (2026-12-23)
- Tool tips no longer cover the cards. An arrow beside the title shows that a card opens something, a right click says what.
- Names that were cut and other information open beside the panel. Names that fit have no tool tip.
- The panel is no longer built anew when the number of busy programs changes.

## 0.13.0 (2026-12-23)
- The panel fits low screens: no card goes away, cards get smaller. Room for a warning is kept, so nothing moves when one comes.
- Each card can be large or small, in Sections.
- Choose the values on the cards of processor and graphics and their order, such as highest temperature or voltage.
- When there is more below, the panel says so.

## 0.12.0 (2026-12-23)
- The graphics card shows the speed of its fan, when it has one. The switch is in Sections, Graphics.
- The warning about a lost VPN is off until you turn it on. Who had it before keeps it.
- More networks are found: the VPN of Windows, more VPN programs and mobile broadband. The graph follows the connection to the internet.
- A drive that fails gives a warning also when it is hidden on the panel.
- Network drives and USB sticks have their own icon, and a full stick is no warning.
- The power of the processor comes from the sensor service where Windows does not count it. Without both the card says "Graphics power".
- The settings list only what this PC has.

## 0.11.1 (2026-12-23)
- The panel always starts with the cards, also when Details was open at the end.
- "Reset to defaults" keeps the language, °C or °F, the cities, sensors, networks and drives.

## 0.11.0 (2026-12-23)
- Details shows the energy of the last seven days. The week fills from now on, because older versions kept only today.
- The temperature of the board stands with the processor, type and modules of the memory beside their title.

## 0.10.0 (2026-12-23)
- Details begins with the last hour of the processor and the graphics: temperature, load, and when a limit was passed.

## 0.9.2 (2026-12-23)
- Hard disks tell their health too: bad sectors give a yellow warning, a value below the limit of the maker a red one.

## 0.9.1 (2026-12-23)
- A cloud drive no longer shows the health of the first disk.
- Details says "not known" when a drive does not tell its health, instead of leaving it out.

## 0.9.0 (2026-12-23)
- A warning when a drive wears out or fails. Details shows the health of each drive and how much of its life an SSD has left.
- Details knows more about the processor and the graphics: busiest core, highest temperature, video playback, fan and driver.
- Type, speed and modules of the memory without AIDA64.
- "Copy diagnostics" on the page About helps to find a problem. It has no name of the PC, no addresses, cities or programs.

## 0.8.2 (2026-12-23)
- A warning stays until its value was fine for a while, so the panel does not jump up and down. The page Warnings sets how long.

## 0.8.1 (2026-12-23)
- An arrow on the page Sections shows which rows open.

## 0.8.0 (2026-12-23)
- The settings have seven pages and follow the theme of the panel.
- Hardware shows the value read now beside each sensor, so the right one is easy to find.
- The background can be see-through down to 50%. The cards stay easy to read.
- Details shows how much PC Panel itself uses. It measures only while Details is open.
- You can look for a new version yourself, and this list is new.

## 0.7.1 (2026-12-23)
- The panel and the sensor service need less memory.

## 0.7.0 (2026-12-23)
- A new panel made of cards, with a new theme: Anthracite.
- A warning says the limit, how long it lasts and which program uses most.
- Details opens in the place of the cards.
- Nothing is drawn while nobody can see the panel. The graphs have no gap.

## 0.6.0 (2026-12-23)
- One setup file, with the sensor service inside.
- The first start asks for the language and the city.
- The panel says when there is a new version.

## 0.5.2 (2026-12-23)
- A small service reads the temperature of the processor, the fan and the disks. AIDA64 is not needed any more.

## 0.4.0 (2026-12-23)
- Power shows how much the processor, the graphics and the rest of the chip use, and the energy of today.
- Graphics works without AIDA64.

## 0.3.0 (2026-12-22)
- Shows how busy each drive is.

## 0.2.0 (2026-12-22)
- The first version for every PC: clock, weather, processor, graphics, memory, networks and drives.
