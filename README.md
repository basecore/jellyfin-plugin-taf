# Jellyfin TAF Importer

Inoffizielles Server-Plugin für lokale Tonie Audio Format-Dateien. Es kann TAF-Dateien in Jellyfin nutzbar machen und passende PNG-Cover übernehmen.

## Status

Experimentell. Zielplattform: Jellyfin 12.x (.NET 10), kompiliert gegen die Jellyfin-12.0-API. Nicht auf Home Assistant OS oder Android TV getestet.

## Installation

1. Im Jellyfin-Dashboard unter **Plugins → Repositories** diese Manifest-URL hinzufügen: `https://github.com/basecore/jellyfin-plugin-taf/releases/latest/download/manifest.json`.
2. **TAF Importer** aus dem Katalog installieren und Jellyfin neu starten.

## Streaming-Test ohne Audiokopie

Eine TAF besteht aus einem 4096-Byte-Header mit anschließendem Ogg/Opus-Stream. Das Plugin stellt unter `/TafImporter/Stream` einen signierten Link bereit, der die Tonspur ab Byte 4096 mit Bereichsanfragen ausliefert. Für den Test wird nur eine kleine `.strm`-Datei angelegt, die auf diesen Link zeigt.

1. Unter **Plugins → TAF Importer** den absoluten Pfad einer einzelnen TAF-Datei eintragen und speichern.
2. Unter **Dashboard → Geplante Aufgaben** den Import `Import local TAF audiobooks` starten.
3. Den angezeigten Ausgabeordner als Testbibliothek hinzufügen und mit Jellyfin-Web sowie dem Fire TV prüfen: Titel, Cover, Wiedergabe und Spulen.

Ob Jellyfin `.strm`-Dateien in Bibliotheken für Hörbücher oder Musik so verarbeitet und alle Clients den Stream abspielen, ist ungetestet.

## Ogg-Extraktion

Die Extraktion kopiert die Tonspur als `.ogg` und braucht zusätzlichen Speicher. Sie ist standardmäßig deaktiviert und muss in den Plugin-Einstellungen eingeschaltet werden.

## Cover

Ein PNG mit exakt gleichem Namen im selben Ordner wird als `cover.png` neben den Teststub bzw. die extrahierte Datei gelegt. Fehlt es, wird kein anderes Cover verwendet. Die Originale bleiben unverändert.

## Sicherheit

Der Stream-Link ist signiert und wird nur für TAF-Dateien ausgeliefert, für die das Plugin einen Link erzeugt hat. Der Link funktioniert ohne Jellyfin-Anmeldung, wer ihn kennt, kann die Datei anhören. Verwende nur Dateien, die du nutzen darfst.

## Entwicklung

Voraussetzung: .NET 10 SDK. Build: `dotnet build src/Jellyfin.Plugin.Taf.csproj -c Release`. Ein Tag im Format `v0.3.0.0` baut ZIP und `manifest.json` und hängt sie an das Release. Formatbeschreibung: https://tonies-wiki.revvox.de/docs/wiki/general/audio-file-format/
