# Suppinis Auto Accept Tool 1.2.0

[**Suppinis-Auto-Accept-Tool.exe für Windows herunterladen**](https://raw.githubusercontent.com/Suppini/DuoDraft/duolink/dist/Suppinis-Auto-Accept-Tool.exe)

Die einzelne EXE in einem beschreibbaren Ordner speichern und starten. Sie benötigt .NET Framework 4.8. Die Anwendung ist unsigniert. Sicherheitswarnungen nicht umgehen. Automatisierte Aktionen können eine Kontosperre zur Folge haben. Keine Freigabe durch Riot.

[**Versionsverlauf mit Neuerungen, Fehlerkorrekturen und entfernten Funktionen**](CHANGELOG.md)

## Start und Profile

Beim Öffnen ist die App pausiert. Wähle dein Profil, schalte Auto-Accept ein und klicke nach der Verbindung mit League auf „Start“. Beim Minimieren läuft die App weiter. Rechtsklick auf das Symbol neben der Uhr zum Pausieren oder Beenden. X schließt die App.

- Top, Jungle, Mid, ADC und Support haben eigene Einstellungen. „+ Profil“ erstellt ein eigenes Profil für alle Rollen mit Auto-Accept als einziger aktiver Aktion. Bei einem eigenen Profil kannst du es über „Name“ umbenennen oder über „+“ ein weiteres erstellen.
- Ein Profilwechsel pausiert die App. Nach einem Update aus DuoLink werden die bisherigen Einstellungen der Hauptrolle zugeordnet. „Alle Rollen“ erhält ein eigenes Profil.
- Bestätigte Eingaben werden lokal gespeichert. Geänderte Aktionen im laufenden Betrieb gelten nach Pause und erneutem Start. Design, League-Ordner, Verzögerungen, Updateprüfung und Infobereich gelten profilübergreifend.
- Leere Pick- oder Ban-Listen lösen keine entsprechende Aktion aus. Für reines Auto-Accept eignet sich ein neues eigenes Profil. Für reines Bannen kannst du darin Auto-Accept abwählen, einen Ban wählen und die automatische Bestätigung eingeschaltet lassen.
- Championbilder und Suche sind auch ohne laufenden Client verfügbar. Bei einer Verbindung liefert der Client die aktuelle Auswahl. Jeder Champion kann pro Profil nur einmal gewählt werden.
- Unter „Duo & Chat“ wählst du die zweite Rolle, Zauber und Teamnachricht. D steht für den linken, F für den rechten Platz bei Standardbelegung. ⇄ vertauscht die Zauber. „Unverändert“ behält die aktuelle Belegung des Platzes bei. Gleiche Zauber werden nicht gesendet.
- „Design“ bietet fünf Farbschemata und eine eigene Palette. Wähle ein Element, gib sechs Hex-Ziffern ein oder verschiebe die RGB-Regler. Das Bearbeiten einer Vorlage ersetzt die bisherige eigene Palette. Die Schriftfarbe passt sich bei geringem Kontrast an.

## Tauschanfragen

Öffne die App vor der Warteschlange. Sie erkennt die Zweiergruppe über die lokale League-Schnittstelle. Dein Partner benötigt keine App. Das angezeigte Duo des letzten Spiels dient nur der Information.

| Eingehende Anfragen | Verhalten |
| --- | --- |
| Manuell | Du entscheidest selbst. |
| Duo annehmen · Rest manuell | Wie bisher nur Rolle und Pickreihenfolge des Duos annehmen. Championtausch bleibt manuell. |
| Duo annehmen · Rest ablehnen | Auch Championtausch. Bei eindeutig zugeordnetem Duo werden dessen Anfragen angenommen und eindeutig fremde abgelehnt. Bei fehlender Zuordnung bleibt die Entscheidung manuell, auch in der Soloqueue. |
| Alle ablehnen | Alle drei Arten einschließlich Anfragen des Duos ablehnen. |

Ausgehende Anfragen gehen bei Aktivierung an den First Pick. Sperrzeiten des Clients bleiben bestehen.

## Updates

„Check for updates“ prüft den öffentlichen Branch duolink beim Start und alle fünf Minuten, auch im Infobereich. „Jetzt prüfen“ ist jederzeit verfügbar. Bei einer neueren Version erscheint „Update now“. Erst dieser Klick lädt die neue EXE. Während Matchannahme und Draft bleibt die Installation gesperrt. Die App speichert die Einstellungen, prüft den SHA-256-Wert aus dist/version.json und startet pausiert neu. Kein GitHub-Konto oder zusätzliches Programm erforderlich. Die Prüfsumme ist keine unabhängige Signatur. Schreibberechtigte des Repositorys können auch die Updates verändern. Einstellungen und Sicherung liegen unter %LOCALAPPDATA%\\DuoLink. Persönliche Einstellungen werden nicht an GitHub gesendet.

## Entwicklung

Build in src mit dem C#-Compiler für .NET Framework 4.8 und UTF-8-Quellen erstellen.

    csc /codepage:65001 /target:winexe /win32icon:DuoLink.ico /out:Suppinis-Auto-Accept-Tool.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll Engine.cs Worker.cs Window.cs Features.cs Updates.cs Search.cs Profiles.cs Design.cs /resource:Portraits.bin,Portraits.bin

Für Tests Tests.cs ergänzen und /main:Tests /target:exe /out:Tests.exe verwenden. Tests.txt dokumentiert lokale Tests unter Mono mit simulierten Client-Daten. Ein echter Windows-Neustart nach einem Update und das Verhalten im laufenden League-Client wurden nicht verifiziert.

## Kompatibilität und Bilder

Die Pfade für Updates und lokale Einstellungen bleiben unter dem früheren Namen DuoLink bestehen. Beide EXE-Dateien in dist enthalten denselben Build. Bei der Veröffentlichung beide Pfade und die Prüfsumme gemeinsam aktualisieren.

Portraits.bin enthält verkleinerte Champion- und Zauberbilder aus [Riot Data Dragon 16.24.1](https://ddragon.leagueoflegends.com/cdn/16.24.1/data/en_US/champion.json). Bilder © Riot Games. Dieses unabhängige Projekt wird von Riot Games weder unterstützt noch betrieben.
