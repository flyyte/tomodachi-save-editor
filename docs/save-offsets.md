# Save offsets (Tomodachi Life, EUR/USA)

Title ID `000400000008C400`. All offsets are into the decrypted `savedataArc.txt`.
These were verified against real saves; TLSE's published offsets do not match this version in several places, so each one below was checked independently.

| Data | Offset | Notes |
| --- | --- | --- |
| Resident records | `0x1C70 + i * 0x660` | 100 slots; name at `+0x1A`, UTF-16LE |
| Happiness level | `0x1C70 + i * 0x660 + 0x2B3` | one byte, 1-99; confirmed against in-game status pages |
| Fullness | `0x2293 + i * 0x660` | one byte, 10% steps, up to 120 |
| Problem block | `0x29AC0 + i * 0x100` | `u16` problem id, `u16` state at `+2`, target 1 at `+4`, target 2 at `+6` |
| Problem end date | `0x29AB8 + i * 0x100` | `u32`, seconds since 2000-01-01 UTC |
| Relationships | `0x299F0 + i * 0x100` | 100 value bytes, then 100 type bytes at `+0x64` |
| Time penalty block | `0x1E4C70` | 16 bytes; byte `+1` is the StreetPass/SpotPass flag, `+14` is 1 or 2 |

`i` is the resident slot index (0-99).

## Relationship types

`0 None, 1 Friend, 2 Lover, 3 Ex, 4 Spouse, 5 Spouse (1), 6 Ex-spouse, 7 Parent/Child, 8 Sibling, 9 Friend (in conflict), 10 Lover (in conflict), 11 Spouse (in conflict), 12 Best friend`

Confirmed against a real island: 4 spouse, 2 lover, 12 best friend, 1 friend.

## Status words

The words on the relationship screen ("Fun", "A lot of fun", "Trustworthy") are not stored; the game derives them from the value. Confirmed pairs: friend at 100 is "Fun", friend at 140 is "A lot of fun", best friend at 100 is "Trustworthy".

## Problem ids

The problem list follows TLSE's table: list entry `i` (0-based, entry 0 is id 0) is stored as `0x100 + i - 1`. Problems whose entry needs a target (food, clothes, hats, another resident) must be written with that target or the game can hang.
