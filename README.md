# Tomodachi Life Save Editor

A small Windows app for reading and editing **Tomodachi Life** (3DS) save files, aimed at saves dumped by Azahar or Citra.

Single executable, no install, no Python, no spreadsheets.

## What it does

- Finds your save automatically under `%APPDATA%\Azahar`, or opens one you pick, and remembers it next time
- Apartment view: 13 floors of 8 rooms, one window per resident, with a coloured dot for the kind of problem they have
- Resident panel:
  - set or clear a problem, with the other resident it needs where one is required
  - happiness level
  - fullness (the stomach fills in 10% steps, up to 120%)
- Relationships window: how the selected resident feels about every other resident, with the friendship value, the relationship type, and the word the game shows where it is confirmed
- Relationship types follow the game's own ladder: friends, then lovers, then spouses, then a baby - the editor greys out a step the pair has not reached
- All residents: clear every problem in one go, or give everyone a random safe one

## Backups

Nothing is ever written without a copy first. Before every change the app copies the save to:

```
%APPDATA%\TomodachiSaveEditor\backups\<save name>-<hash>\
```

The **Backups** window lists them (when, size, why), restores any of them, and deletes them. Restoring copies the current save aside first, so a restore can be undone too.

If the save changed on disk since it was loaded (the game wrote it, for instance), the app refuses to write and asks you to reload.

## Requirements

- Windows 10/11 x64
- A decrypted Tomodachi Life save (`savedataArc.txt`)

The release build is self-contained, so .NET does not need to be installed.

## Usage

1. Run `TomodachiWindows.exe`.
2. It looks for a save under `%APPDATA%\Azahar`. If it does not find one, it tells you where to look and lets you pick the file.
3. Pick a resident to edit them in the right-hand panel.

Close the game before writing to a save, and reload if the app says the file changed.

## Building from source

Requires the .NET 8 SDK.

```
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true
```

The exe lands in `bin/Release/net8.0-windows/win-x64/publish/`.

## Save format notes

Offsets are for the EUR/USA `savedataArc.txt` (title `000400000008C400`) and were checked against real saves. See [docs/save-offsets.md](docs/save-offsets.md).

## Roadmap

- likes, favourite foods and inventory (needs a before/after save pair to locate the fields)
- apartment assignment
- more polish and a first-run tour

## Credits

Save offsets were cross-checked against the open-source [Tomodachi Life Save Editor (TLSE)](https://github.com/Brionjv/Tomodachi-Life-Save-Editor) and [TomoEditor](https://github.com/KushinaAtori/TomoEditor), both MIT licensed. This project is an independent rewrite.

## License

MIT. See [LICENSE](LICENSE).
