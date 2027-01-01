# Tomodachi Life Save Editor

A small Windows app for inspecting and editing **Tomodachi Life** (3DS) save files, aimed at saves dumped by Azahar/Citra emulators.

Clean, fast, single executable. No install, no Python, no spreadsheets.

## What it does today (v0.4, read-only)

- Finds `savedataArc.txt` automatically under `%APPDATA%\Azahar`, or open one by hand
- Apartment view: 13 floors x 8 rooms, residents placed using the save's own floor/room tables
- Vacant rooms drawn dark, so the building matches what you see in game
- Scales to the window: cells shrink and the panel text wraps instead of getting cut off
- A resident with an open problem gets a small amber dot in the corner of their window
- Resident panel: name, apartment number, current problem, needs, fullness
- Double-buffered drawing: no flicker on hover or resize
- **Backups**: a timestamped copy of the save before anything is written, plus a Backups window that lists them and can put any of them back (the current save is copied aside first, so a restore can be undone too)

Editing is next: problems and prompts, Mii details, friendship and relationships, then items, island data and money.

## Requirements

- Windows 10/11 x64
- A decrypted Tomodachi Life save (`savedataArc.txt`)

The release build is self-contained, so .NET does not need to be installed.

## Usage

1. Run `TomodachiWindows.exe`.
2. The app looks for a save in `%APPDATA%\Azahar`. If it does not find one, use **Open save...**.
3. Pick a resident to see their details in the right-hand panel.

## Building from source

Requires the .NET 8 SDK.

```
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
```

The exe lands in `bin/Release/net8.0-windows/win-x64/publish/`.

## Save format notes

Offsets are for the EUR/USA `savedataArc.txt` (title `000400000008C400`). See [docs/save-offsets.md](docs/save-offsets.md).

## Roadmap

- v0.3: responsive layout, quieter problem indicator
- v0.4: backup system with a restore window
- v0.5: editing core (problem set/clear, friendship and relationship values), timestamped backups before every write
- v0.5: items, island settings, money
- later: concerts, photos, exports

## Credits

Save offsets were cross-checked against the open-source [Tomodachi Life Save Editor (TLSE)](https://github.com/Brionjv/Tomodachi-Life-Save-Editor), which is MIT licensed. This project is an independent, modern rewrite.

## License

MIT. See [LICENSE](LICENSE).
