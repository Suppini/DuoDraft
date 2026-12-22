# Suppinis Auto Accept Tool (vormals DuoLink) – Versionsverlauf

Die Windows-App wird über den Branch `duolink` verteilt. Die Links führen zum jeweiligen historischen Stand. Die Tests liefen lokal mit simulierten Client-Daten. Sie ersetzen keinen Live-Test unter Windows.

[Zur aktuellen Version und Bedienung](README.md)

## 1.4.0 · 22. Dezember 2026

[Quellcode](src/) · [152 lokale Prüfungen](Tests.txt) · [Version und SHA-256](dist/version.json) · [Beispielansicht](Draft.png)

### Neu

- Linke Seitenleiste mit Symbolen und sieben Bereichen. Profil, Auto-Accept, Start/Pause und Verbindungsstatus bleiben beim Wechsel erreichbar.
- Größere Oberfläche mit 1000 × 754 Pixeln im Inhaltsbereich und einer kompakteren Variante mit 658 Pixeln Höhe für niedrigere Bildschirme.
- Eigene Seiten für Duo & Tausch, Chat und Timing. Der Chat zeigt die Zahl der verwendeten Zeichen an.

### Geändert

- Championfelder sind 46 statt 32 Pixel hoch. Vorschläge, Bilder und Schaltflächen erhalten mehr Platz. D und F bleiben auf der Startseite.
- Die Updateprüfung liegt unter Settings. „Update now“ erscheint bei einer neuen Version weiterhin auf jeder Seite.

### Entfallen

- Die horizontale Reiterleiste und die dauerhaft sichtbare Updateleiste entfallen. Die Aktionen im League-Client und die gespeicherten Profile bleiben unverändert.

## 1.3.0 · 21. Dezember 2026

[Quellcode](https://github.com/Suppini/DuoDraft/tree/cff6202bf781f86ee783e2394c8d3a53388361af/src/) · [140 lokale Prüfungen](https://github.com/Suppini/DuoDraft/blob/cff6202bf781f86ee783e2394c8d3a53388361af/Tests.txt) · [Version und SHA-256](https://github.com/Suppini/DuoDraft/blob/cff6202bf781f86ee783e2394c8d3a53388361af/dist/version.json)

### Neu

- „Logs“ zeigt bis zu 300 Meldungen der Sitzung. Die Auswahl lässt sich per Strg+C oder Knopf kopieren. „Alles kopieren“ übernimmt den gesamten Verlauf. Die App-Version steht jeweils am Anfang.
- Verbindungsfehler erscheinen im Protokoll. Identische aufeinanderfolgende Verbindungsfehler werden zusammengefasst. Die jüngste Meldung unter der Updateleiste öffnet die Logs.
- Dark Mode mit anthrazitfarbenen Flächen. RGB-Zahlen sind anklickbar und synchron mit den Reglern. Eingaben unter 0 oder über 255 werden auf die nächste Grenze gesetzt.

### Geändert

- Ein Profilmenü oben links bündelt alle fünf Rollen und eigene Profile. Auto-Accept ist auf jeder Seite erreichbar.
- D und F, Zaubertausch und Duo-Anzeige stehen direkt im Draft. Chat-Schalter und Nachricht sind unter Settings.
- Bei Standardprofilen folgt der Rollenfilter jetzt dem Profilnamen, auch wenn vorher eine abweichende Hauptrolle gewählt war. Alte eigene Profile behalten ihre Rollenzuordnung.

### Entfallen

- Die separate Hauptrollen-Auswahl, der Reiter „Duo & Chat“ und die Hex-Erklärungen entfallen.
- Die Zweitrolle ist deaktiviert. Ihre bisherigen Daten bleiben lokal erhalten, beeinflussen aber weder Picks noch Bans oder Zauber.

## 1.2.0 · 21. Dezember 2026

[Quellcode](https://github.com/Suppini/DuoDraft/tree/3e1d1625e0a425a8e76ca703ee78b4445c87ec59/src/) · [130 lokale Prüfungen](https://github.com/Suppini/DuoDraft/blob/3e1d1625e0a425a8e76ca703ee78b4445c87ec59/Tests.txt) · [Version und SHA-256](https://github.com/Suppini/DuoDraft/blob/3e1d1625e0a425a8e76ca703ee78b4445c87ec59/dist/version.json)

### Neu

- Fünf Rollenprofile und frei benennbare eigene Profile. Ein neues eigenes Profil startet mit Auto-Accept ohne Draft-Aktionen.
- 173 Offline-Porträts und neun Zauberbilder in der EXE. Zauberplätze D und F mit Tauschknopf.
- Eigener Reiter „Design“ mit Klassisch, Spirit Blossom, Black Rose, Wintersegen und Elderwood. Persönliche Palette mit Hex-Feld, RGB-Reglern, Farbansicht und automatischer Kontrastanpassung.
- „Duo annehmen · Rest ablehnen“ und „Alle ablehnen“ für Rollen-, Pickplatz- und Championanfragen. Bei der Duo-Ausnahme bleiben unklare Zuordnungen manuell.

### Geändert und behoben

- DuoLink heißt jetzt Suppinis Auto Accept Tool. Der alte Updatepfad funktioniert weiter. Die aktuelle Konfiguration wird beim ersten Speichern in das passende Profil übernommen.
- Die Championsuche funktioniert direkt nach dem Öffnen auch ohne League. Leere Listen verhindern den Start anderer Funktionen nicht mehr.
- Bestätigte Änderungen werden automatisch gespeichert. Neue Aktionen gelten nach Pause und erneutem Start. Profilwechsel pausieren die App.

### Entfallen

- Die Bezeichnung „Vorschau“, die simulierten Aktionen im Pausenprotokoll und „Vorschau speichern“ entfallen. Der Status zeigt jetzt „Pausiert“ oder „Aktiv“.

## 1.1.0 · 21. Dezember 2026

[Quellcode](https://github.com/Suppini/DuoDraft/tree/84ea336e1675aac00e8e98aaebea691a72f6efc3) · [Änderungen](https://github.com/Suppini/DuoDraft/commit/84ea336e1675aac00e8e98aaebea691a72f6efc3) · [102 lokale Prüfungen](https://github.com/Suppini/DuoDraft/blob/84ea336e1675aac00e8e98aaebea691a72f6efc3/Tests.txt) · [Version und SHA-256 der EXE](https://github.com/Suppini/DuoDraft/blob/84ea336e1675aac00e8e98aaebea691a72f6efc3/dist/version.json)

### Neu

- Alle neun Championfelder zeigen eine dunkle Vorschlagsliste mit Bildern. Ein Klick ins Feld oder Tippen öffnet die Suche. Sie toleriert Tippfehler, Leerzeichen und fehlende Apostrophe.
- Klick oder Enter bestätigt die Auswahl, die Pfeiltasten wechseln den Treffer. Esc verwirft die Suche, × leert das Feld.
- Die Updateleiste ist in allen Reitern sichtbar. „Check for updates“ speichert die Einstellung und prüft beim Start sowie alle fünf Minuten, auch minimiert. „Jetzt prüfen“ startet eine einzelne Suche.
- „Update now“ erscheint bei einer neueren Version. Ein Klick startet die Installation. Während Matchannahme und Championwahl bleibt sie gesperrt. Die App speichert die Einstellungen und startet nach dem Update in der Vorschau neu.

### Geändert und behoben

- Die Reiter zeigen kurze Erklärungen. „Timing & Ordner“ heißt jetzt „Settings“.
- Jeder Champion ist nur einmal über Hauptrolle, Zweitrolle und Bans hinweg wählbar. Bei alten Doppelbelegungen bleibt der erste Eintrag erhalten. Bitte nach dem Update die übrigen Plätze prüfen.
- 88 gleichnamige Varianten konnten die reguläre Champion-ID überschreiben. Die App filtert sie aus. Bei 80 Varianten wich auch das Porträt ab. [Alle betroffenen Champions](Portraits.md)

### Entfallen

- Die weißen Standardvorschläge der Championfelder und der separate „Updates“-Knopf wurden ersetzt. Für die reine Updateprüfung ist keine Pause mehr nötig.

### Bekannte Einschränkung

Beim Start mit geschlossenem League-Client fehlen die Championvorschläge, bis der Client die Daten liefert.

## 1.0.2 · 21. Dezember 2026

[Quellcode](https://github.com/Suppini/DuoDraft/tree/5fa94523ad853fc67f847a3d5283cb2325f86f6b) · [Änderungen](https://github.com/Suppini/DuoDraft/commit/5fa94523ad853fc67f847a3d5283cb2325f86f6b) · [79 lokale Prüfungen](https://github.com/Suppini/DuoDraft/blob/5fa94523ad853fc67f847a3d5283cb2325f86f6b/Tests.txt) · [Version und SHA-256 der EXE](https://github.com/Suppini/DuoDraft/blob/5fa94523ad853fc67f847a3d5283cb2325f86f6b/dist/version.json)

### Neu

- Porträts aus dem lokalen League-Client erscheinen in der Auswahlliste und neben Picks und Bans. Sie laden im Hintergrund.
- „Duo & Chat“ zeigt die aktuelle Zweiergruppe und das Duo des letzten Spiels dieser Sitzung. Die App kann den Anzeigenamen nachladen. Das letzte Duo dient nur der Anzeige.

### Geändert und behoben

- Fehlt die erste Liste verfügbarer Bans, fragt DuoLink eine zweite Quelle ab. Fehlen beide, prüft die App den Draft und überlässt die endgültige Prüfung dem Client.
- Bei einer bloßen Vorauswahl versucht die App einmal nachzubestätigen, solange Aktion und Ziel noch passen. Sie schützt Team-Hover, belegte Champions und eine abweichende manuelle Ban-Auswahl.
- Das Protokoll trennt „Gesendet“ und „Bestätigt“. Erst die Rückmeldung des Clients bestätigt den Abschluss eines Picks oder Bans.

### Entfallen

Keine eigenständige Funktion entfernt. Eine fehlende erste Ban-Liste allein beendet den Ban-Versuch nicht mehr.

## 1.0.1 · 21. Dezember 2026

[Quellcode](https://github.com/Suppini/DuoDraft/tree/39a96220004882c3a42fc9ae382c359fe730f3fe) · [Änderungen](https://github.com/Suppini/DuoDraft/commit/39a96220004882c3a42fc9ae382c359fe730f3fe) · [64 lokale Prüfungen](https://github.com/Suppini/DuoDraft/blob/39a96220004882c3a42fc9ae382c359fe730f3fe/Tests.txt) · [Version und SHA-256 der EXE](https://github.com/Suppini/DuoDraft/blob/39a96220004882c3a42fc9ae382c359fe730f3fe/dist/version.json)

### Geändert und behoben

- Ein gemeinsamer Knopf wechselt direkt zwischen „Start“ und „Pause“.
- Beschriftungen und Felder bleiben während des Betriebs lesbar und bearbeitbar. Änderungen an der laufenden Konfiguration gelten nach Pause und erneutem Start.

### Entfallen

- Die Bezeichnungen „Live aktivieren“ und „Pausieren“, das Abdunkeln der Eingabefelder und der Bestätigungsdialog beim Aktivieren wurden entfernt. Die separate Windows-SmartScreen-Warnung kann weiterhin erscheinen.

## 1.0.0 · 21. Dezember 2026

[Quellcode](https://github.com/Suppini/DuoDraft/tree/a2c2f75b14e2ccd9b34cd25fbe80b5056182240c) · [Änderungen](https://github.com/Suppini/DuoDraft/commit/a2c2f75b14e2ccd9b34cd25fbe80b5056182240c) · [58 lokale Prüfungen](https://github.com/Suppini/DuoDraft/blob/a2c2f75b14e2ccd9b34cd25fbe80b5056182240c/Tests.txt) · [Version und SHA-256 der EXE](https://github.com/Suppini/DuoDraft/blob/a2c2f75b14e2ccd9b34cd25fbe80b5056182240c/dist/version.json)

### Erste Version

- Einzelne Windows-EXE für .NET Framework 4.8 mit lokaler Konfiguration, Vorschau, Live-Modus, Aktivitätsprotokoll und Betrieb im Infobereich. Über das Symbol lässt sich die App pausieren oder beenden.
- Rollenunabhängige automatische Matchannahme, beim ersten Start ausgeschaltet.
- Hover, Lock-in und automatische Ban-Bestätigung mit jeweils bis zu zwei Ersatzchampions für Picks und Bans. Eigene Picks für die Zweitrolle, gemeinsame Bans und Zauber. Im Übungsmodus entfällt der Rollenfilter.
- Einstellbare Verzögerungen und League-Ordner, zwei Beschwörerzauber und eine optionale Teamnachricht pro erkannter Championauswahl.
- Automatische Erkennung einer Zweiergruppe vor dem Draft ohne Namenseingabe. Anfragen für Rolle oder Pickreihenfolge können an den First Pick gehen. Automatische Annahme nur für das eindeutig erkannte Duo, sonst bleibt die Entscheidung manuell.
- Updateprüfung beim Start und über „Updates“. Nach manueller Bestätigung prüft die App die SHA-256-Prüfsumme, sichert die bisherige Datei und startet neu.

### Entfallen

Erste DuoLink-Version. Das ältere Projekt Duo Draft hat einen eigenen Versionsverlauf.
