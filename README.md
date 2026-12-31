# Gilden-Tracker Pelikan

🇩🇪 Deutsch · 🇬🇧 [English version](README.en.md)

**Zählt deinen Gildenruf in Star Citizen mit und zeigt, was bis zum MISC Pelican noch fehlt.** Ein kleines
Windows-Programm neben der Uhr, das die Game.log laufend mitliest, abgeschlossene Gildenaufträge erkennt und den
Stand über Neustarts von Spiel und PC behält.

Erstellt von **Tobias ([@RaptorSDS](https://github.com/RaptorSDS))**. Nur für nicht-kommerzielle Nutzung,
siehe [Lizenz](#lizenz).

> ⚠️ **Inoffiziell:** Dieses Projekt ist unabhängig und wird weder von Roberts Space Industries noch von Cloud
> Imperium Games unterstützt oder befürwortet. *This project is unofficial and independent. It is neither endorsed
> nor supported by Roberts Space Industries or Cloud Imperium Games.* Star Citizen® ist eine Marke von Cloud
> Imperium Rights LLC.

![Übersicht](docs/vorschau.png)

## Funktionen

- Ruf und Rang bei Mercenary Guild, Interstellar Transport Guild und Hockrow Agency, dazu United Resource Workers und Academy of Science
- Meldung nach jedem gezählten Auftrag, und sobald „Tools Stolen from Teach's“ (der Pelican-Auftrag) frei sein sollte
- Fehlende Punkte je Gilde und die restlichen Aufträge auf der Route zum Pelican, gerechnet ab deinem Stand
- Liest beim ersten Start auch die 5.0-Logs aus LogBackups
- Version und Link zur neuesten Version auf GitHub im Tray-Menü und auf der Übersicht
- Sicherung: Der Stand bleibt, auch wenn Game.log gelöscht wird

## Installation

1. [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64) installieren. Die Variante `-standalone` braucht sie nicht.
2. Das Zip aus den [Releases](../../releases) oder aus dem letzten [Build](../../actions) in einen festen Ordner entpacken.
3. `TURZX.ASCT.Gilden.exe` starten. Die Übersicht öffnet sich unter http://localhost:8643.
4. Für die Dauerüberwachung: Rechtsklick auf das Symbol neben der Uhr, „Mit Windows starten“.

**Update:** Die laufende Version steht oben auf der Übersicht und im Menü des Tray-Symbols. Der Link daneben öffnet die
neueste Version auf GitHub. Das Programm sucht nicht selbst nach Updates. Zum Aktualisieren den Tracker beenden, die exe
ersetzen und neu starten.

| Option | Bedeutung |
| --- | --- |
| `--game "D:\StarCitizen\LIVE"` | Spielordner, falls er nicht von selbst gefunden wird |
| `--port 8643` | Port der Übersicht |
| `--data ORDNER` | anderer Datenordner |
| `--no-browser` | Übersicht beim Start nicht öffnen |

## Wie genau ist das?

Weder die Telemetrie noch die Game.log enthalten den Gildenruf. Das Programm erkennt abgeschlossene Aufträge und
schlägt ihren Ruf in [`gildenruf.csv`](src/TURZX.ASCT.Gilden/gildenruf.csv) nach (355 Aufträge, Datenstand 5.0.0-live.13486822).

- Aufträge, die dort fehlen, sind als „geschätzt“ markiert und lassen sich ändern.
- Über „Stand korrigieren“ trägst du deinen echten Stand ein, ab dann wird von dort weitergezählt.
- Teilweise erfüllte Covalex-Aufträge geben im Spiel nur einen Teil des Rufs. Das erkennt das Programm nicht.
- Erkannt werden die Spieltexte auf Deutsch und Englisch.
- Nach einem Patch kann eine neuere `gildenruf.csv` im Datenordner die eingebaute ersetzen.

## Sicherung

Jeder gezählte Auftrag steht sofort in `%APPDATA%\TURZX.ASCT.Gilden\state.json`. Im Unterordner `Sicherung` liegt
eine Kopie pro Tag (die letzten 14); ist die Datei beschädigt oder weg, nimmt das Programm die neueste Kopie. Auf der
Übersicht gibt es außerdem Export und Import. Nicht zählen lassen sich Aufträge, deren Log gelöscht wurde, bevor das
Programm es gelesen hat.

## Datenschutz

Das Programm liest nur Game.log und LogBackups und ändert nichts am Spiel. Die Übersicht ist nur auf dem eigenen PC
erreichbar, es wird nichts ins Internet gesendet. Zum Löschen aller Daten den Ordner `%APPDATA%\TURZX.ASCT.Gilden`
entfernen. Fragen und Fehler bitte über die [GitHub-Issues](../../issues).

## Selbst bauen

```
dotnet publish src/TURZX.ASCT.Gilden -f net10.0-windows -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o out
```

Das Ziel `net10.0` baut dasselbe Programm ohne Tray-Symbol, zum Testen auf anderen Systemen.

## Quellen

Abgerufen am 29. und 30. Dezember 2026, Datenstand 5.0.0-live.13486822.

| Quelle | Wofür |
| --- | --- |
| [SCMDB](https://scmdb.net/) | Gildenruf und Hockrow-Ruf pro Auftrag, Ränge (Grundlage der `gildenruf.csv`) |
| [Citizen Starter Guide](https://citizen-starter-guide.com/misc-pelican-how-to-get-it/) | Ziele und Route zum MISC Pelican |
| [Star Citizen Wiki, scunpacked-data](https://github.com/StarCitizenWiki/scunpacked-data) | Gegenprobe: welche Aufträge bei welcher Gilde Ruf geben (ohne Höhe des Gildenrufs) |
| [Citadel](https://www.citadelsc.com/en/guides/misc-pelican) | Gegenprobe: Ränge und Ruf der Aufträge auf der Route |
| [timesaver.gg](https://timesaver.gg/blog/star-citizen-nyx-1-guide), [ExpCarry](https://expcarry.com/star-citizen-5-0-guild-contracts-nyx) | Gegenprobe: Ränge und einzelne Rufwerte (beide nutzen selbst SCMDB) |

Vollständige Hinweise: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

## Lizenz

Copyright © 2026 Tobias ([@RaptorSDS](https://github.com/RaptorSDS)).

Dieses Projekt steht unter der **[PolyForm Noncommercial License 1.0.0](LICENSE)**:

- ✅ privat nutzen, ändern, weitergeben, für Hobby, Bildung, Forschung und gemeinnützige Zwecke
- ✅ Bedingung: der Hinweis auf den Ersteller (`Required Notice` in [LICENSE](LICENSE)) muss bei jeder Weitergabe erhalten bleiben
- ❌ keine kommerzielle Nutzung

Übernommene Teile von Dritten sind davon ausgenommen (siehe [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)).
