# Jellyfin TAF Importer

Inoffizielles Server-Plugin für lokale Tonie Audio Format-Dateien. Es sucht TAF-Dateien in deinen Jellyfin-Bibliotheksordnern, übernimmt die Ogg/Opus-Tonspur ohne erneute Kodierung und kopiert passende PNG-Cover.

## Status

Experimentell. Zielplattform: Jellyfin 12.x (.NET 10), kompiliert gegen die Jellyfin-12.0-API. Nicht auf Home Assistant OS oder Android TV getestet.

## Installation

1. Im Jellyfin-Dashboard unter **Plugins → Repositories** diese Manifest-URL hinzufügen: `https://github.com/basecore/jellyfin-plugin-taf/releases/latest/download/manifest.json`.
2. **TAF Importer** aus dem Katalog installieren und Jellyfin neu starten.
3. Unter **Dashboard → Geplante Aufgaben → TAF Importer** den Import `Import local TAF audiobooks` einmal starten.
4. Unter **Plugins → TAF Importer** den angezeigten **Letzten Ausgabeordner** notieren und diesen Ordner einmalig als Bibliothek vom Typ **Bücher** hinzufügen.

## Funktionsweise

Ohne Einstellungen liest das Plugin die Ordner der vorhandenen Jellyfin-Bibliotheken, sucht dort rekursiv nach `.taf`-Dateien und legt je Titel einen Ordner im Jellyfin-Datenordner unter `taf-audiobooks` an. Der Import läuft täglich und lässt sich manuell starten. Optional kannst du einen einzelnen Quellordner oder einen anderen beschreibbaren Ausgabeordner festlegen.

## Cover

`Bluey – Bingo.taf` neben `Bluey – Bingo.png` ergibt `Bluey – Bingo/Bluey – Bingo.ogg` und `cover.png`. Nur ein PNG mit exakt gleichem Namen im selben Ordner wird verwendet. Fehlt es, bekommt der Titel kein fremdes Cover. Ein später hinzugefügtes Cover wird beim nächsten Import nachgezogen. Die Originale bleiben unverändert.

## Grenzen

Die Audiodateien liegen zusätzlich im Ausgabeordner und belegen dort Speicherplatz. Importiert wird nur die dokumentierte TAF-Variante mit Ogg/Opus nach 4096 Byte, andere Dateien werden übersprungen und protokolliert. TAF-Kapitelmarken werden nicht übertragen. Die Bibliothek wird nicht automatisch angelegt. Das Plugin lädt keine Tonie-Inhalte herunter. Verwende nur Dateien, die du nutzen darfst.

## Entwicklung

Voraussetzung: .NET 10 SDK. Build: `dotnet build src/Jellyfin.Plugin.Taf.csproj -c Release`. Ein Tag im Format `v0.2.0.0` baut ZIP und `manifest.json` und hängt sie an das Release. Formatbeschreibung: https://tonies-wiki.revvox.de/docs/wiki/general/audio-file-format/
