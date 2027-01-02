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

## Food slots (per resident)

Seven raw internal food ids, `0xFFFF` = empty. Confirmed against the 03:00 dump: Bozza's and
Miguel's like slots all read as discovered foods, while the loves/dislikes slots hold real ids
that are *not* in the eaten bitmask, which is why the game shows `???` for them.

| Offset | Meaning |
| --- | --- |
| +0x2298 | Really loves |
| +0x229C | Loves |
| +0x22A0 | Like 1 |
| +0x22A2 | Like 2 |
| +0x22A4 | Like 3 |
| +0x229E | Dislikes |
| +0x229A | Really dislikes |
| +0x22A6 | foods-edited bitmask (bit 0 = really loves, 1 = loves, 2-4 = likes, 5 = dislikes, 6 = really dislikes) |
| +0x1F30 | eaten/discovered bitmask, 32 bytes |

## Phrases and gestures (per resident)

Five phrase slots of 32 bytes each (16 UTF-16 characters, zero padded), plus one gesture byte
for each. Verified against the 03:00 dump: Rec, Flyte, Matt and Bozza all have phrases set in
the slots below.

| Offset | Meaning |
| --- | --- |
| +0x1D20 | Catchphrase |
| +0x1DC4 | Happy phrase |
| +0x1DE6 | Mad phrase |
| +0x1E08 | Sad phrase |
| +0x1E2A | Worried phrase |
| +0x1F16 | Gesture for the catchphrase |
| +0x1F17..+0x1F1A | Gestures for happy, mad, sad, worried |

Gesture bytes read 0 for "no gesture" and 1..9 for the nine gestures in the game's own order.

## Island name and pronunciation

Two different fields, not two copies of the same one:

| Offset | Meaning |
| --- | --- |
| +0x1E4BCC | Island name, 10 UTF-16 characters |
| +0x1E4BF6 | How the island is pronounced, 20 UTF-16 characters |

Both read "Flyte" on his dump, which is why they looked like copies at first. v0.36 to v0.49
wrongly wrote the name into the pronunciation field; v0.50 writes them separately.

## Apartment assignment

The apartment is a single byte in the resident record at `+0x22A8`: an index 0..99.
Floor = index / 8 + 1, room = index % 8 + 1. Checked against the in-game apartment map:
Phony index 3 -> 104, Dyle index 8 -> 201, Charlie index 9 -> 202.

The two 100-byte tables at `0x1E4C20` and `0x1E4C78` are **not** the apartment assignment -
using them put Phony in 304 and Charlie in 208. They are only used now as part of the
"is this our layout" size check.

## Problem ids above 0x190 are not problems

The problem block holds `id, state, target1, target2` and a deadline eight bytes before it.
Ids 0x100..0x190 are the game's interaction list. Anything above that - seen as 0x236 and
0x244 on Miguel - is the game's record of what the resident is doing:

* the id changes on its own between saves with no editing (0x244 at 22:37, 0x236 at 03:00);
* the state word is 0x0C01 instead of 0x0C00 for every real problem;
* the resident's emotion byte (0x1F2C) stays 0, while residents with real problems read 1.

The editor shows these as "Away / busy (0xNNN)", gives them no problem dot, does not count
them as problems, never clears them, and random problems skip those residents.

## Voice and personality

| Offset | Field |
| --- | --- |
| +0x1D7A..+0x1D7E | Five voice values, 0..100 (pitch, speed, quality, tone, accent) |
| +0x1D7F | Not a voice value - reads 0 or 1 and is left untouched |
| +0x1D80..+0x1D84 | Five personality values, 1..8 |

Read on the 03:00 dump: Rec voice 26,44,73,0,100 with personality 7,8,2,4,1.

## Island buildings

24 bytes at `0x1E4C20`, one per building, in the game's own order (Mii Apartments, Town Hall,
Mii News, Ranking Board, Clothing Shop, Hat Shop, Food Mart, Interior Shop, Pawn Shop,
Import Wear, Fountain, Mii Homes, Port, Campground, Concert Hall, Compatibility Tester,
Photo Studio, Beach, Observation Tower, Park, Cafe, Amusement Park, Travel Agency,
Hat/SpotPass Network).

On the 03:00 dump: 23 of 24 are non-zero and the only 0 is the Campground. Five read 2
(Ranking Board, Interior Shop, Photo Studio, Cafe, Travel Agency) and the rest read 1; what
the 1/2 difference means is not established, so the editor shows both as built and writes
nothing here. The 10 bytes at `0x1E4C3E` are the ranking boards and `0x1E4C79` is the
apartment renovation level (0 on this save).

## Island statistics and flags

Base `0x1E4BBC`, six little-endian u16 counters, then the island name at +0x10 (which is the
same `0x1E4BCC` the editor already writes, a good cross-check):

| Offset | Counter |
| --- | --- |
| +0x00 | StreetPass encounters |
| +0x02 | Travelers received |
| +0x04 | Weddings |
| +0x06 | Children born |
| +0x08 | Travelers sent |
| +0x0A | Problems solved |

Flags: `0x1E4C70` bit 6 = babies allowed, `0x1E4C71` bit 1 = SpotPass, `0x1E4BE2` = StreetPass.

Checked on both dumps: weddings 2 on each; problems solved 77 on the 22:37 dump and 86 on the
03:00 dump, which is the kind of growth four hours of play would give.
