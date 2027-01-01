using System;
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

        // ---- simple Mii fields ---------------------------------------------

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
