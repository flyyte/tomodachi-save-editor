# Save offsets (Tomodachi Life, EUR/USA)

Title ID `000400000008C400`. All offsets are into the decrypted `savedataArc.txt`.

| Data | Offset | Notes |
| --- | --- | --- |
| Resident records | `0x1C70 + i * 0x660` | 100 slots; name at `+0x1A`, UTF-16LE |
| Fullness | `0x2293 + i * 0x660` | one byte per resident |
| Problem block | `0x29AC0 + i * 0x100` | `u16` problem id, `u16` state at `+2`, target 1 at `+4`, target 2 at `+6` |
| Apartment floor | `0x1E4C20 + i` | 0-based, valid 0-12 |
| Apartment room | `0x1E4C78 + i` | 0-based, valid 0-7 |

`i` is the resident slot index (0-99).

The floor/room tables are accepted only if every occupied entry is inside the valid range and no two residents share a room; otherwise the app falls back to slot order.

Problem ids use `0x100 + index`, where the index maps to the in-game problem list.
