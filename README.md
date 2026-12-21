# DuoLink 1.1.0

[**DuoLink.exe für Windows herunterladen**](https://raw.githubusercontent.com/Suppini/DuoDraft/duolink/dist/DuoLink.exe)

Die einzelne EXE in einem beschreibbaren Ordner speichern und starten. Sie benötigt .NET Framework 4.8. Die Anwendung ist unsigniert. Sicherheitswarnungen nicht umgehen. Automatisierte Aktionen können eine Kontosperre zur Folge haben. Keine Freigabe durch Riot.

## Duo

DuoLink vor der Warteschlange starten. Unter „Duo & Chat“ erscheint die erkannte Zweiergruppe. Die App ermittelt über die lokale League-Schnittstelle, welcher der zwei Spieler du bist, und merkt sich die Kennung der anderen Person im Arbeitsspeicher. Dein Duo braucht keine App. Eine Eingabe der Riot-ID oder ein Abgleich der Freundesliste ist nicht nötig.

„Automatisch · nur mein Duo“ gilt für Anfragen zum Tausch von Rolle und Pickreihenfolge. Sobald eine andere Person mit dir in der Zweiergruppe ist, zählt deren Kennung. Fehlt im Draft eine eindeutige Zuordnung, bleibt die Anfrage manuell. Das gilt auch bei SoloQ und größeren Gruppen. Ausgehende Anfragen zielen unabhängig davon auf den ersten Pick des Teams.

## Änderungen in 1.1.0

- Championfelder öffnen sich beim Anklicken und Tippen. Maus, Pfeiltasten und Enter bestätigen eine Auswahl. Esc verwirft die Eingabe, × leert den Platz. Die Suche toleriert Tippfehler, Leerzeichen und fehlende Apostrophe. „kaisa“ findet zum Beispiel Kai’Sa.
- Jeder Champion kann im gesamten Profil nur einmal belegt werden. Bei doppelten Einträgen aus alten Profilen bleibt der erste bestehen. Prüfe deshalb nach dem Update die Hauptrolle, Bans und Zweitrolle.
- Die Zuordnung verwendet die regulären Champion-IDs. Bei 88 Champions konnten zusätzliche Varianten die ID überschreiben. 80 Porträts unterschieden sich. [Vollständiger Bildvergleich](Portraits.md)
- Die Reiter „Draft“, „Duo & Chat“ und „Settings“ zeigen jeweils eine kurze Erklärung. Settings enthält Verzögerungen, den League-Ordner und die Option für den Infobereich.

## Änderungen in 1.0.2

- Die App lädt die Championporträts aus dem lokalen League-Client im Hintergrund. Sie erscheinen in den Listen sowie neben den ausgewählten Picks und Bans.
- Unter „Duo & Chat“ stehen die aktuelle Zweiergruppe und das Duo des letzten Spiels dieser Sitzung. Die App fragt bei Bedarf den Anzeigenamen des bekannten Lobby-Partners ab. Die Anzeige des letzten Spiels hat keinen Einfluss auf Tauschanfragen.
- Die Ban-Auswahl nutzt eine zweite Quelle, falls die erste Liste fehlt. Fehlen beide, prüft die App den Draft und überlässt die endgültige Prüfung dem Client. Bei reiner Vorauswahl folgt einmalig eine Bestätigung, sofern Ziel und Aktion weiterhin übereinstimmen. Team-Hover, belegte Champions und eine abweichende manuelle Ban-Auswahl bleiben geschützt.
- „Gesendet“ zeigt den Versuch an. Erst „Bestätigt“ bedeutet, dass der Client die abgeschlossene Aktion zurückgemeldet hat. Wenn eine Bestätigung fehlt, bitte selbst prüfen.

## Bedienung

Beim Start ist die Vorschau aktiv. „Start“ aktiviert die gewählten Aktionen direkt, „Pause“ stoppt sie. Alle Felder bleiben lesbar und bearbeitbar. Änderungen während des Betriebs gelten nach „Pause“ und erneutem „Start“. Die App läuft minimiert weiter. Rechtsklick auf das Symbol neben der Uhr zum Pausieren oder Beenden. X schließt die App.

Picks und Bans haben je zwei Backups. Für eine zweite Rolle lassen sich weitere Picks konfigurieren. Bans und Zauber gelten gemeinsam. Prüfe die Auswahl im Client. Auto-Accept ist rollenunabhängig. Insta-Chat sendet bei Aktivierung einmal pro erkannter Championauswahl ans Team. Die lokale League-Verbindung akzeptiert das selbst signierte Zertifikat ausschließlich über 127.0.0.1.

## Updates

„Check for updates“ prüft den öffentlichen Branch duolink beim Start und alle fünf Minuten, auch im Infobereich. „Jetzt prüfen“ ist jederzeit verfügbar. Bei einer neueren Version erscheint „Update now“. Erst dieser Klick lädt die neue EXE. Während Matchannahme und Draft bleibt die Installation gesperrt. DuoLink speichert die Einstellungen, prüft den SHA-256-Wert aus dist/version.json und startet in der Vorschau neu. Kein GitHub-Konto oder zusätzliches Programm erforderlich. Die Prüfsumme ist keine unabhängige Signatur. Schreibberechtigte des Repositorys können auch die Updates verändern. Einstellungen und Sicherung liegen unter %LOCALAPPDATA%\\DuoLink. Persönliche Einstellungen werden nicht an GitHub gesendet.

## Entwicklung

Build in src mit dem C#-Compiler für .NET Framework 4.8 und UTF-8-Quellen erstellen.

    csc /codepage:65001 /target:winexe /win32icon:DuoLink.ico /out:DuoLink.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll Engine.cs Worker.cs Window.cs Features.cs Updates.cs Search.cs

Für Tests Tests.cs ergänzen und /main:Tests /target:exe /out:Tests.exe verwenden. Tests.txt dokumentiert lokale Tests unter Mono mit simulierten Client-Daten. Ein echter Windows-Neustart nach einem Update und das Verhalten im laufenden League-Client wurden nicht verifiziert.
