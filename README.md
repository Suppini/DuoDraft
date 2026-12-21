# Pocket Draft 0.4.1

Windows-Testversion für Suppini/DuoDraft. Die Anwendung ist unsigniert. Automatisierte Aktionen können zu einer Kontosperre führen. Kein Riot-Produkt und keine Freigabe durch Riot.

## Start

[PocketDraft.zip](https://github.com/Suppini/DuoDraft/raw/refs/heads/main/dist/PocketDraft.zip) herunterladen und vollständig entpacken. Eine alte Version zuvor über das Tray beenden. Im Ordner PocketDraft die Datei PocketDraft.exe starten. Die .config daneben lassen. Windows mit .NET Framework 4.8 erforderlich. Keine Sicherheitswarnungen umgehen.

- Auf „Verbunden“ warten. Unter „Timing & Ordner“ bei Bedarf den lokalen Ordner mit LeagueClient.exe wählen und die Vorschau speichern. Die App akzeptiert das selbst signierte Zertifikat ausschließlich für ihre lokale League-Verbindung. Die lockfile privat halten.
- In der Vorschau werden Aktionen nur protokolliert. „Live aktivieren“ gilt bis zum Pausieren, Verbindungsfehler oder Beenden. Minimieren lässt die App im Infobereich weiterlaufen. Rechtsklick öffnet das Menü. X beendet die App.
- Pick, Ban und Hover lassen sich getrennt schalten. Leere Backups werden übersprungen. Team-Hover sind für Bans geschützt. Sofort bedeutet ohne zusätzliche Wartezeit. Überprüfe die Auswahl immer im Client.
- „Draft aktiv für“ bezeichnet die Hauptrolle. Unter „Duo & Chat“ lässt sich eine zweite Rolle mit eigenen Picks einstellen. Bans und Spell-Einstellungen sind gemeinsam. Bei „Alle Rollen“ Zweitrolle ausschalten. Im erkannten Practice Tool gilt die Hauptauswahl.
- Auto-Accept betrifft jede Queue vor Zuteilung einer Rolle. Nicht unbeaufsichtigt laufen lassen.
- Ausgehende Anfragen gehen an den ersten Pick des eigenen Teams. „Rolle“ ändert die Position und „Pickreihenfolge“ den Pickplatz. Wer selbst zuerst pickt, fragt niemanden an.
- Für „Nur mein Duo“ die App vor der Queue starten. Trage unter „Duo & Chat“ die vollständige Riot-ID mit #Tag ein. Ein leeres Feld erlaubt den jeweils erkannten Freund aus der Zweiergruppe. Die App vergleicht den Absender des Tauschs über seine vom Client bereitgestellte PUUID mit der Gruppe und der Freundesliste. Bei fehlender eindeutiger Zuordnung bleibt der Tausch manuell. „Alle Freunde“ erweitert den Kreis auch auf Freunde außerhalb der Gruppe. Es geht um Pickreihenfolge und Rolle, nicht um bereits gewählte Champions.
- Insta-Chat ist anfangs ausgeschaltet. Ist er aktiv, gilt der Text für das gesamte Team im Draft, unabhängig vom Rollenfilter. Bis zu 200 Zeichen, einmal pro erkannter Championauswahl. Kein Versand im erkannten Practice Tool oder in der Vorschau. Die App speichert die Nachricht lokal in %LOCALAPPDATA%\\PocketDraft\\desktop.json. Teile nur die unveränderte ZIP.

## Updates ohne Anmeldung

Ab 0.4.1 lädt Pocket Draft die Versionsinformation direkt per HTTPS von GitHub. Eine CLI oder ein GitHub-Konto ist nicht erforderlich. Wer von 0.4.0 oder einer älteren Version wechselt, entpackt die neue ZIP einmal manuell. Einstellungen bleiben unter %LOCALAPPDATA% gespeichert.

Beim Start und über „Updates“ liest die App dist/version.json aus main. Bei einer höheren Versionsnummer fragt sie vor dem Herunterladen der EXE nach. Die App vergleicht SHA-256 mit der Datei im selben Repository und ersetzt bei Übereinstimmung die EXE nach dem Schließen. Das ist keine unabhängige Signatur. Wer hier schreiben kann, kann auch Updates austauschen. Nur vertrauenswürdigen Personen Schreibzugriff geben. Die vorherige Datei bleibt als PocketDraft.previous im Ordner. Zur manuellen Wiederherstellung App schließen, die aktuelle EXE umbenennen und PocketDraft.previous in PocketDraft.exe umbenennen.

## Build und Prüfung

Aus src mit dem C#-Compiler für .NET Framework 4.8 erstellen. Quelldateien als UTF-8 lesen.

    csc /codepage:65001 /target:winexe /win32icon:Pocket.ico /out:PocketDraft.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll Engine.cs Worker.cs Window.cs Features.cs Updates.cs

Für Tests zusätzlich Tests.cs und /main:Tests angeben, /target:exe und /out:Tests.exe verwenden. Tests.txt enthält die unter Mono mit simulierten Client-Daten ausgeführten Prüfungen. Windows, echter League-Client und vollständiger GitHub-Updatezyklus sind noch nicht vollständig getestet.

Neue Versionen enthalten eine höhere Versionsnummer in Updates.cs. EXE, SHA-256 in dist/version.json und ZIP gemeinsam mit den Quellen in einem Commit aktualisieren. Persönliche Konfigurationen, League-Daten und Zugangsdaten gehören nicht ins Repository.
