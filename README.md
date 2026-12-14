# Jellyfin TAF Importer

Inoffizielles Server-Plugin für lokale Tonie Audio Format-Dateien. Es importiert gängige TAF-Dateien als Ogg/Opus ohne erneute Audiokodierung und übernimmt passende PNG-Cover.

## Status

Experimenteller Erstentwurf. Zielplattform: Jellyfin 12.x (.NET 10), kompiliert gegen die Jellyfin-12.0-API. Nicht auf Home Assistant OS oder Android TV getestet. Es gibt erst nach einem erfolgreichen getaggten Release einen installierbaren Katalogeintrag.

## Installation nach dem ersten Release

1. Im Jellyfin-Dashboard unter **Plugins → Repositories** diese Manifest-URL hinzufügen: `https://github.com/basecore/jellyfin-plugin-taf/releases/latest/download/manifest.json`.
2. **TAF Importer** aus dem Katalog installieren und Jellyfin neu starten.
3. Unter **Plugins → TAF Importer** die beiden absoluten Pfade aus Sicht des Jellyfin-Servers eintragen. Beispiel: `/share/music/Tonies/TAF` als Quelle und `/share/Audiobooks/Tonies` als separates, beschreibbares Ziel. Der Quellpfad darf schreibgeschützt sein. Das Ziel muss für den Jellyfin-Prozess beschreibbar sein; eine nur lesbar eingebundene Synology-Freigabe reicht dafür nicht.
4. Unter **Geplante Aufgaben** einmal **Import local TAF audiobooks** starten. Standardmäßig gibt es keinen automatischen Zeitplan.
5. Das Ausgabeverzeichnis einer Bibliothek vom Typ **Bücher** hinzufügen und die Bibliothek scannen. Zunächst mit zwei Testtiteln prüfen: einer mit und einer ohne Cover. Im TV-Client die Sichtbarkeit und Wiedergabe getrennt testen.

## Dateien und Cover

`Bluey – Bingo.taf` neben `Bluey – Bingo.png` ergibt einen eigenen Titelordner mit `Bluey – Bingo.ogg` und `cover.png`. Nur ein PNG mit exakt passendem Stamm im selben Quellordner wird übernommen; fehlt es, wird kein anderes Cover untergeschoben. Unterordner werden durchsucht und im Ziel beibehalten. Die Originale bleiben unverändert. Bereits vorhandene Titelordner werden übersprungen; ein später ergänztes Cover wird nicht automatisch nachgezogen.

## Grenzen

Kein nativer `.taf`-Direktstream. Importiert wird die dokumentierte TAF-Variante mit Ogg/Opus nach 4096 Byte; andere Varianten werden übersprungen und protokolliert. TAF-Kapitelmarken werden nicht übertragen. Kein Online-Abgleich und keine Downloads von Tonie-Inhalten. Nur mit Dateien verwenden, die du verwenden darfst.

## Entwicklung

Voraussetzung: .NET 10 SDK. Build: `dotnet build src/Jellyfin.Plugin.Taf.csproj -c Release`. Pull Requests und Änderungen in `main` bauen das Projekt. Ein Tag im Format `v0.1.0.0` veröffentlicht ZIP und `manifest.json`, wenn der Build erfolgreich war. Ein erfolgreicher Build ersetzt keinen Wiedergabe- oder Installationstest.

Formatbeschreibung: https://tonies-wiki.revvox.de/docs/wiki/general/audio-file-format/
