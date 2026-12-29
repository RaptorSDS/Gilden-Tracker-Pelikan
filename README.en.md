# TURZX ASCT Guild Tracker

🇩🇪 [Deutsche Version](README.md) · 🇬🇧 English

**Counts your guild reputation in Star Citizen and shows what is left until the MISC Pelican.** A small Windows tray
program that follows Game.log, recognizes completed guild contracts and keeps the count across restarts of the game
and the PC. The program's own texts are German only.

Made by **Tobias ([@RaptorSDS](https://github.com/RaptorSDS))**. Noncommercial use only, see [License](#license).

> ⚠️ **Unofficial:** This project is unofficial and independent. It is neither endorsed nor supported by Roberts Space
> Industries or Cloud Imperium Games. Star Citizen® is a trademark of Cloud Imperium Rights LLC.

![Overview](docs/vorschau.png)

## Installation

1. Install the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). The `-standalone` build does not need it.
2. Unpack the zip from the [releases](../../releases) or the latest [build](../../actions) into a permanent folder.
3. Start `TURZX.ASCT.Gilden.exe`. The overview opens at http://localhost:8643.
4. To keep it running: right-click the tray icon, "Mit Windows starten" (start with Windows).

Options: `--game "D:\StarCitizen\LIVE"` (game folder), `--port`, `--data FOLDER`, `--no-browser`.

## Accuracy

Neither the telemetry nor Game.log contains guild reputation. The program recognizes completed contracts and looks up
their reputation in [`gildenruf.csv`](src/TURZX.ASCT.Gilden/gildenruf.csv) (300 contracts, data 5.0.0-live.13486822).
Contracts missing there are marked "geschätzt" (estimated) and can be edited. "Stand korrigieren" sets your real value.
Partly completed Covalex contracts pay only part of the reputation, which the program cannot see. German and English
game texts are recognized.

## Data and privacy

The program only reads Game.log and LogBackups and changes nothing in the game. The count is stored in
`%APPDATA%\TURZX.ASCT.Gilden` with 14 daily copies and survives deleted logs. The overview is reachable from your own PC
only, nothing is sent to the internet. Questions and bugs: [GitHub issues](../../issues).

## Sources

[SCMDB](https://scmdb.net/) (reputation per contract, ranks) and
[Citizen Starter Guide](https://citizen-starter-guide.com/misc-pelican-how-to-get-it/) (goals and route). Details:
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## License

Copyright © 2026 Tobias ([@RaptorSDS](https://github.com/RaptorSDS)). **[PolyForm Noncommercial License 1.0.0](LICENSE)**:
private and other noncommercial use, changes and sharing are allowed as long as the `Required Notice` is kept.
Third-party parts are excluded, see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
