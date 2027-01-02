using System;
using System.Collections.Generic;
using System.IO;

namespace TomodachiWindows
{
    /// <summary>
    /// Every write goes through here: check the file on disk has not moved under us,
    /// copy it aside, patch the loaded bytes, then replace the file in one step.
    /// </summary>
    public static class SaveEditor
    {
        public static readonly DateTime SaveEpoch = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static uint NowStamp()
        {
            return (uint)Math.Max(0, (DateTime.UtcNow - SaveEpoch).TotalSeconds);
        }

        static void Guard(SaveFile save)
        {
            if (save == null) throw new InvalidOperationException("No save is loaded.");
            if (!save.KnownLayout)
                throw new InvalidOperationException(
                    "This save is " + save.Data.Length + " bytes, and the editor only writes to the " +
                    SaveFile.KnownSize + "-byte EUR/USA save it has verified.\n" +
                    "It will open read-only so nothing is damaged.");
            if (save.ChangedOnDisk())
                throw new InvalidOperationException(
                    "The save changed on disk since it was loaded.\nClose the game, press Reload, then try again.");
        }

        public static string Commit(SaveFile save, string reason)
        {
            string backup = BackupManager.Create(save.Path, reason);

            string dir = Path.GetDirectoryName(save.Path);
            string temp = Path.Combine(dir, Path.GetFileName(save.Path) + ".tmp");
            File.WriteAllBytes(temp, save.Data);
            File.Replace(temp, save.Path, null);

            var fi = new FileInfo(save.Path);
            save.LoadedWriteTime = fi.LastWriteTimeUtc;
            save.LoadedSize = fi.Length;
            return backup;
        }

        // ---- problems -------------------------------------------------------

        public static string SetProblem(SaveFile save, int slot, ushort problemId, ushort target1, ushort target2)
        {
            Guard(save);
            int block = SaveFile.ProblemBase + slot * SaveFile.ProblemStride;
            int end = block - 8;

            if (problemId == 0)
            {
                WriteU16(save, block, 0);
                WriteU16(save, block + 4, 0xFFFF);
                WriteU16(save, block + 6, 0xFFFF);
                WriteU32(save, end, 0);
                return Commit(save, "clear-problem");
            }

            WriteU16(save, block, problemId);
            WriteU16(save, block + 4, target1);
            WriteU16(save, block + 6, target2);
            WriteU32(save, end, NowStamp() + 2 * 86400);
            return Commit(save, "set-problem");
        }

        static readonly ushort[] ItemIds = { 0x101, 0x126, 0x137 };
        // Anything that wants data the app does not supply: food, clothes, hats, items,
        // and anything social. A problem outside this net is safe to write bare.
        static readonly string[] UnsafeWords =
        {
            "mii", "friend", "feelings", "propose", "date", "baby", "divorce", "broke up",
            "rejected", "couple", "fight", "make up", "conflict", "introduce", "someone",
            "eat", "food", "dessert", "thirsty", "drink", "sweet", "spicy", "salty", "sour",
            "greasy", "fruit", "vegetable", "rice", "bread", "meat", "seefood", "seafood",
            "egg", "japanese", "american", "chinese", "italian", "noodle", "posh", "british",
            "french", "german", "spanish", "korean", "hungry", "starving", "tummy",
            "clothes", "hat", "wear", "hair", "outfit", "accessory", "camera", "bath",
            "sneeze", "_", "{", "room", "correspondence", "heart", "head", "look"
        };

        /// <summary>
        /// The pool random problems draw from: everyday needs (food, clothes, hats, room,
        /// body and play) and plain friendship tasks. Nothing that only sets up an island
        /// event, nothing about love, and nothing that needs a parameter the app cannot
        /// supply (the generic "I'd like {foods}" entries and the "say nothing" placeholders).
        /// </summary>
        /// <summary>
        /// Problems that can end or damage a relationship: fights, divorce, break-ups and the
        /// sadness that follows a rejection. Never offered and never drawn at random - the owner
        /// does not want a resident's relationships changed by anything but the game itself.
        /// </summary>
        public static bool IsRelationshipDangerous(ushort id)
        {
            return id >= 0x158 && id <= 0x166;
        }

        public static List<ushort> SafePool()
        {
            var pool = new List<ushort>();
            // food, minus the generic entry and the three "say nothing" placeholders
            for (ushort id = 0x100; id <= 0x124; id++)
                if (id != 0x101 && id != 0x119 && id != 0x11A && id != 0x11F) pool.Add(id);
            // clothes and hats, minus their generic entries
            for (ushort id = 0x125; id <= 0x147; id++)
                if (id != 0x126 && id != 0x137) pool.Add(id);
            pool.Add(0x148);                                   // a new look for the room
            foreach (var id in new ushort[] { 0x16B, 0x173, 0x174, 0x175, 0x17F, 0x180, 0x181, 0x184, 0x185, 0x186, 0x18F })
                pool.Add(id);
            pool.RemoveAll(IsRelationshipDangerous);
            return pool;
        }

        /// <summary>Friendship problems, which are safe once a real resident is written as the target.</summary>
        public static List<ushort> FriendPool()
        {
            var pool = new List<ushort> { 0x149, 0x14A, 0x177 };
            pool.RemoveAll(IsRelationshipDangerous);
            return pool;
        }

        public static string ClearAllProblems(SaveFile save)
        {
            Guard(save);
            int cleared = 0;
            foreach (var m in save.Miis)
            {
                int block = SaveFile.ProblemBase + m.Slot * SaveFile.ProblemStride;
                ushort existing = BitConverter.ToUInt16(save.Data, block);
                if (existing == 0 || existing > 0x190) continue;   // leave activity states alone
                WriteU16(save, block, 0);
                WriteU16(save, block + 4, 0xFFFF);
                WriteU16(save, block + 6, 0xFFFF);
                WriteU32(save, block - 8, 0);
                cleared++;
            }
            if (cleared == 0) return null;
            return Commit(save, "clear-all-problems");
        }

        public static string RandomProblems(SaveFile save, int seed)
        {
            Guard(save);
            var pool = SafePool();
            var friends = FriendPool();
            if (pool.Count == 0) throw new InvalidOperationException("No safe problems to pick from.");
            var rng = new Random(seed);
            var bag = new List<ushort>(pool);
            for (int i = bag.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = bag[i]; bag[i] = bag[j]; bag[j] = t; }
            int at = 0;
            foreach (var m in save.Miis)
            {
                if (m.IsStateEntry) continue;   // never stomp what the game has them doing
                int block = SaveFile.ProblemBase + m.Slot * SaveFile.ProblemStride;
                ushort id;
                ushort t1 = 0xFFFF;
                if (rng.Next(4) == 0 && friends.Count > 0 && save.Miis.Count > 1)
                {
                    // a friendship task aimed at another resident
                    id = friends[rng.Next(friends.Count)];
                    var others = save.Miis.FindAll(o => o.Slot != m.Slot);
                    t1 = (ushort)others[rng.Next(others.Count)].Slot;
                }
                else
                {
                    id = bag[at % bag.Count];
                    at++;
                }
                WriteU16(save, block, id);
                WriteU16(save, block + 4, t1);
                WriteU16(save, block + 6, 0xFFFF);
                WriteU32(save, block - 8, NowStamp() + 2 * 86400);
            }
            return Commit(save, "random-problems");
        }

        // ---- simple Mii fields ---------------------------------------------

        // slot offset -> bit in the resident's foods-edited byte at 0x22A6
        static readonly System.Collections.Generic.Dictionary<int, int> FoodDirtyBits =
            new System.Collections.Generic.Dictionary<int, int>
            {
                { 0x2298, 0 }, { 0x229C, 1 }, { 0x22A0, 2 }, { 0x22A2, 3 }, { 0x22A4, 4 }, { 0x229E, 5 }, { 0x229A, 6 }
            };

        public static string SetFoods(SaveFile save, int slot, int[] offsets, ushort[] rawFoodIds)
        {
            Guard(save);
            int baseOff = SaveFile.MiiBase + slot * SaveFile.MiiStride;
            byte dirty = save.Data[baseOff + (0x22A6 - SaveFile.MiiBase)];
            for (int i = 0; i < offsets.Length; i++)
            {
                WriteU16(save, baseOff + (offsets[i] - SaveFile.MiiBase), rawFoodIds[i]);
                if (rawFoodIds[i] != 0xFFFF) SetFoodDiscovered(save, slot, rawFoodIds[i]);
                int bit;
                if (FoodDirtyBits.TryGetValue(offsets[i], out bit)) dirty = (byte)(dirty | (1 << bit));
            }
            save.Data[baseOff + (0x22A6 - SaveFile.MiiBase)] = dirty;
            return Commit(save, "foods");
        }

        public static string SetFavourites(SaveFile save, int slot, ushort[] rawFoodIds)
        {
            Guard(save);
            for (int i = 0; i < rawFoodIds.Length; i++)
            {
                int off = SaveFile.FavouriteBase + slot * SaveFile.MiiStride + i * 2;
                WriteU16(save, off, rawFoodIds[i]);
                if (rawFoodIds[i] != 0xFFFF) SetFoodDiscovered(save, slot, rawFoodIds[i]);
            }
            return Commit(save, "favourite-foods");
        }

        public static string SetFavourite(SaveFile save, int slot, int index, ushort rawFoodId)
        {
            Guard(save);
            int off = SaveFile.FavouriteBase + slot * SaveFile.MiiStride + index * 2;
            WriteU16(save, off, rawFoodId);
            if (rawFoodId != 0xFFFF) SetFoodDiscovered(save, slot, rawFoodId);
            return Commit(save, "favourite-food");
        }

        /// <summary>Mark a food as eaten so the game shows its name instead of "???".</summary>
        static void SetFoodDiscovered(SaveFile save, int slot, ushort rawFoodId)
        {
            int packed = Array.IndexOf(Foods.RawIds, rawFoodId);
            if (packed < 0 || packed >= 231) return;
            int bit = packed;
            int off = SaveFile.DiscoveredFoods + slot * SaveFile.MiiStride + (bit / 8);
            if (off < save.Data.Length) save.Data[off] |= (byte)(1 << (bit % 8));
        }

        public static string SetLevel(SaveFile save, int slot, int level)
        {
            Guard(save);
            int off = SaveFile.MiiBase + slot * SaveFile.MiiStride + SaveFile.LevelOffset;
            save.Data[off] = (byte)Math.Max(1, Math.Min(99, level));
            return Commit(save, "level");
        }

        /// <summary>
        /// Writes the catchphrase, the four mood phrases and their five gesture bytes in one go.
        /// Each phrase slot is a 32-byte field (16 UTF-16 characters), zero-filled before writing.
        /// </summary>
        /// <summary>
        /// Writes the island name and, separately, the pronunciation the game keeps beside it.
        /// These are two different fields: 0x1E4BCC is the name, 0x1E4BF6 is how it is pronounced.
        /// </summary>
        public static string SetIslandInfo(SaveFile save, string name, string pronun)
        {
            Guard(save);
            string n = (name ?? "").Trim();
            if (n.Length == 0) throw new InvalidOperationException("The island needs a name.");
            if (n.Length > SaveFile.IslandNameChars) n = n.Substring(0, SaveFile.IslandNameChars);
            string p = (pronun ?? "").Trim();
            if (p.Length > SaveFile.IslandPronunChars) p = p.Substring(0, SaveFile.IslandPronunChars);
            for (int k = 0; k < SaveFile.IslandNameChars; k++)
                WriteU16(save, SaveFile.IslandNameOffset + k * 2, k < n.Length ? (ushort)n[k] : (ushort)0);
            for (int k = 0; k < SaveFile.IslandPronunChars; k++)
                WriteU16(save, SaveFile.IslandPronunOffset + k * 2, k < p.Length ? (ushort)p[k] : (ushort)0);
            return Commit(save, "island-name");
        }

        public static string SetIslandName(SaveFile save, string name)
        {
            return SetIslandInfo(save, name, save.IslandPronun);
        }

        /// <summary>Writes the five voice values (0..100) and five personality values (1..8).</summary>
        public static string SetVoice(SaveFile save, int slot, int[] voice, int[] personality)
        {
            Guard(save);
            int rec = SaveFile.MiiBase + slot * SaveFile.MiiStride;
            for (int k = 0; k < 5; k++)
            {
                save.Data[rec + (SaveFile.VoiceOffset - SaveFile.MiiBase) + k] = (byte)Math.Max(0, Math.Min(100, voice[k]));
                save.Data[rec + (SaveFile.PersonalityOffset - SaveFile.MiiBase) + k] = (byte)Math.Max(1, Math.Min(8, personality[k]));
            }
            return Commit(save, "voice");
        }

        public static string SetPhrases(SaveFile save, int slot, string[] phrases, byte[] gestures)
        {
            Guard(save);
            int rec = SaveFile.MiiBase + slot * SaveFile.MiiStride;
            int[] slots = new int[5];
            slots[0] = rec + (SaveFile.CatchphraseOffset - SaveFile.MiiBase);
            for (int k = 0; k < 4; k++) slots[k + 1] = rec + (SaveFile.MoodPhraseBase - SaveFile.MiiBase) + k * SaveFile.MoodPhraseStep;
            for (int k = 0; k < 5; k++)
            {
                string t = phrases[k] ?? "";
                if (t.Length > SaveFile.CatchphraseChars) t = t.Substring(0, SaveFile.CatchphraseChars);
                for (int c = 0; c < SaveFile.CatchphraseChars; c++)
                    WriteU16(save, slots[k] + c * 2, c < t.Length ? (ushort)t[c] : (ushort)0);
            }
            int gb = rec + (SaveFile.GestureBase - SaveFile.MiiBase);
            for (int k = 0; k < 5; k++) save.Data[gb + k] = gestures[k];
            return Commit(save, "phrases");
        }

        public static string SetCatchphrase(SaveFile save, int slot, string text)
        {
            Guard(save);
            string t = (text ?? "").Trim();
            if (t.Length > SaveFile.CatchphraseChars) t = t.Substring(0, SaveFile.CatchphraseChars);
            int off = SaveFile.MiiBase + slot * SaveFile.MiiStride + (SaveFile.CatchphraseOffset - SaveFile.MiiBase);
            for (int k = 0; k < SaveFile.CatchphraseChars; k++)
            {
                ushort ch = k < t.Length ? (ushort)t[k] : (ushort)0;
                save.Data[off + k * 2] = (byte)(ch & 0xFF);
                save.Data[off + k * 2 + 1] = (byte)(ch >> 8);
            }
            return Commit(save, "catchphrase");
        }

        public static string SetMoney(SaveFile save, int slot, int amount)
        {
            Guard(save);
            int off = SaveFile.MoneyOffset + slot * SaveFile.MiiStride;
            int value = Math.Max(0, Math.Min(99999, amount));
            save.Data[off] = (byte)(value & 0xFF);
            save.Data[off + 1] = (byte)((value >> 8) & 0xFF);
            save.Data[off + 2] = (byte)((value >> 16) & 0xFF);
            save.Data[off + 3] = (byte)((value >> 24) & 0xFF);
            return Commit(save, "pocket-money");
        }

        public static string SetFullness(SaveFile save, int slot, int value)
        {
            Guard(save);
            int off = SaveFile.FullnessBase + slot * SaveFile.MiiStride;
            save.Data[off] = (byte)Math.Max(0, Math.Min(255, value));
            return Commit(save, "fullness");
        }

        public static string MoveResident(SaveFile save, int slot, int floor, int room)
        {
            Guard(save);
            foreach (var m in save.Miis)
            {
                if (m.Slot == slot) continue;
                if (m.Floor == floor && m.Room == room)
                    throw new InvalidOperationException(m.Name + " already lives in " + (floor * 100 + room) + ".");
            }
            save.Data[SaveFile.FloorTable + slot] = (byte)(floor - 1);
            save.Data[SaveFile.RoomTable + slot] = (byte)(room - 1);
            return Commit(save, "move-apartment");
        }

        // ---- island --------------------------------------------------------

        // Time-travel penalty block (EUR/USA). Byte 0 keeps the "babies allowed" flag
        // the save already has; the reference patch (TomoEditor, C#) clears the
        // streetpass/spotpass flag at +1 and sets +14 to 2.
        public const int TimePenaltyBlock = 0x1E4C70;

        public static string ClearTimePenalty(SaveFile save)
        {
            Guard(save);
            int off = TimePenaltyBlock;
            if (off + 15 >= save.Data.Length)
                throw new InvalidOperationException("This save does not have the time penalty block.");

            save.Data[off + 1] = 0;
            save.Data[off + 14] = 2;
            return Commit(save, "clear-time-penalty");
        }

        public static string TimePenaltyState(SaveFile save)
        {
            int off = TimePenaltyBlock;
            if (save == null || off + 15 >= save.Data.Length) return "unknown";
            return "flag " + save.Data[off + 1] + ", byte " + save.Data[off + 14];
        }

        // ---- relationships -------------------------------------------------

        public static string SetRelationship(SaveFile save, int from, int to, int value, int type)
        {
            Guard(save);
            int row = SaveFile.RelationshipBase + from * SaveFile.RelationshipStride;
            save.Data[row + to] = (byte)Math.Max(0, Math.Min(255, value));
            save.Data[row + SaveFile.RelationshipTypeOffset + to] = (byte)Math.Max(0, Math.Min(255, type));
            return Commit(save, "relationship");
        }

        // ---- helpers -------------------------------------------------------

        static void WriteU16(SaveFile save, int off, ushort value)
        {
            save.Data[off] = (byte)(value & 0xFF);
            save.Data[off + 1] = (byte)(value >> 8);
        }

        static void WriteU32(SaveFile save, int off, uint value)
        {
            save.Data[off] = (byte)(value & 0xFF);
            save.Data[off + 1] = (byte)((value >> 8) & 0xFF);
            save.Data[off + 2] = (byte)((value >> 16) & 0xFF);
            save.Data[off + 3] = (byte)((value >> 24) & 0xFF);
        }
    }
}
