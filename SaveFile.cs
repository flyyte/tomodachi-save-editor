using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TomodachiWindows
{
    public class MiiInfo
    {
        public int Slot;
        public string Name = "";
        public int Fullness;
        public int Level;
        public int Experience;
        public int Money;
        public string Catchphrase = "";
        public int ClothesId, HatId, InteriorId;
        public int[] Voice = new int[5];        // 0..100 each
        public int[] Personality = new int[5];  // 1..8 each
        public string[] MoodPhrases = new string[4];   // happy, mad, sad, worried
        public byte[] Gestures = new byte[5];          // catchphrase, happy, mad, sad, worried
        public uint ProblemEnd;
        public ushort ProblemId;
        public ushort ProblemState;
        public ushort Target1;
        public ushort Target2;
        public int Floor;   // 1-based
        public int Room;    // 1..8 within the floor
        public int ApartmentIndex;

        /// <summary>
        /// Anything above 0x190 is not a problem: it is the game's own record of what the
        /// resident is doing (out, busy). The game's emotion flag stays neutral for these and
        /// the id changes on its own between saves, so the editor leaves them alone.
        /// </summary>
        public bool IsStateEntry => ProblemId > 0x190;

        public bool HasProblem => ProblemId >= 0x100 && !IsStateEntry;

        public string StateText => IsStateEntry ? "Away / busy (0x" + ProblemId.ToString("X") + ")" : "";
        public int Apartment => Floor * 100 + Room;

        public string ProblemName
        {
            get
            {
                if (IsStateEntry) return StateText;
                if (!HasProblem) return "none";
                int idx = ProblemId - 0x100 + 1;
                if (idx >= 0 && idx < Problems.Names.Length) return Problems.Names[idx];
                return "problem 0x" + ProblemId.ToString("X");
            }
        }
    }

    public class SaveFile
    {
        public const int MiiBase = 0x1C70;
        public const int MiiStride = 0x660;
        public const int MiiCount = 100;
        public const int NameOffset = 0x1A;
        public const int FullnessBase = 0x2293;
        public const int LevelOffset = 0x2B3;
        public const int ExperienceOffset = 0x2B2;
        public const int MoneyOffset = 0x1F28;
        public const int CatchphraseOffset = 0x1D20;
        public const int CatchphraseChars = 16;
        public const int MoodPhraseBase = 0x1DC4;      // happy, then 0x22 apart: mad, sad, worried
        public const int MoodPhraseStep = 0x22;
        public const int IslandStatsBase = 0x1E4BBC;   // six u16 counters, then the name at +0x10
        public const int BabiesFlagOffset = 0x1E4C70;  // bit 6
        public const int SpotPassFlagOffset = 0x1E4C71; // bit 1
        public const int StreetPassFlagOffset = 0x1E4BE2;
        public const int BuildingsOffset = 0x1E4C20;   // 24 bytes, one state per building
        public const int RankingsOffset = 0x1E4C3E;    // 10 bytes
        public const int RenovationOffset = 0x1E4C79;  // apartment renovation level
        public static readonly string[] BuildingNames =
        {
            "Mii Apartments", "Town Hall", "Mii News", "Ranking Board", "Clothing Shop", "Hat Shop",
            "Food Mart", "Interior Shop", "Pawn Shop", "Import Wear", "Fountain", "Mii Homes",
            "Port", "Campground", "Concert Hall", "Compatibility Tester", "Photo Studio", "Beach",
            "Observation Tower", "Park", "Cafe", "Amusement Park", "Travel Agency", "Hat/SpotPass Network"
        };
        public const int IslandNameOffset = 0x1E4BCC;   // 10 UTF-16 characters
        public const int IslandNameAlt = 0x1E4BF6;      // NOT a second copy: this is the pronunciation
        public const int IslandPronunOffset = 0x1E4BF6;
        public const int IslandPronunChars = 20;
        public const int IslandNameChars = 10;
        public const int ClothesOffset = 0x1D42;      // raw item id, 0 = none
        public const int HatOffset = 0x1D44;          // raw item id, 0xFFFF = none
        public const int InteriorOffset = 0x1F20;     // room interior id
        public const int VoiceOffset = 0x1D7A;      // five values, 0..100
        public const int PersonalityOffset = 0x1D80; // five values, 1..8
        public const int GestureBase = 0x1F16;         // 5 bytes: catchphrase + four moods
        public const int ProblemBase = 0x29AC0;
        public const int ProblemStride = 0x100;
        public const int FloorTable = 0x1E4C20;   // not the apartment assignment; kept for the size check only
        public const int RoomTable = 0x1E4C78;
        public const int ApartmentOffset = 0x22A8; // apartment index 0..99, floor/room follow from it
        public const int FavouriteBase = 0x22A0;   // Favourite #1..#3, 2 bytes each
        public const int WorstBase = 0x229C;       // Worst / Worst Ever (unverified order)
        public const int DiscoveredFoods = 0x1F30; // 32-byte bitmask of foods this Mii has eaten
        public const int RelationshipBase = 0x299F0;
        public const int RelationshipStride = 0x100;
        public const int RelationshipTypeOffset = 0x64;
        public const int RoomsPerFloor = 8;
        public const int Floors = 13;

        public const int KnownSize = 0x1E4C98;

        public byte[] Data;

        /// <summary>The editor only writes to the save size it has verified. Anything else opens read-only.</summary>
        public bool KnownLayout => Data != null && Data.Length == KnownSize;
        public string Path;
        public DateTime LoadedWriteTime;
        public long LoadedSize;
        public List<MiiInfo> Miis = new List<MiiInfo>();
        public string IslandName = "";
        public string IslandPronun = "";
        public byte[] IslandBuildings = new byte[24];
        public int StreetPassEncounters, TravelersReceived, Weddings, ChildrenBorn, TravelersSent, ProblemsSolved;
        public bool BabiesAllowed, SpotPassActive, StreetPassActive;
        public int IslandRenovation;

        public static SaveFile Load(string path)
        {
            var sf = new SaveFile();
            sf.Path = path;
            sf.Data = File.ReadAllBytes(path);
            var fi = new FileInfo(path);
            sf.LoadedWriteTime = fi.LastWriteTimeUtc;
            sf.LoadedSize = fi.Length;
            sf.Parse();
            return sf;
        }

        void Parse()
        {
            Miis.Clear();
            IslandName = ReadUtf16(Data, IslandNameOffset, IslandNameChars);
            IslandPronun = ReadUtf16(Data, IslandPronunOffset, IslandPronunChars);
            if (IslandStatsBase + 12 <= Data.Length)
            {
                StreetPassEncounters = BitConverter.ToUInt16(Data, IslandStatsBase + 0x00);
                TravelersReceived = BitConverter.ToUInt16(Data, IslandStatsBase + 0x02);
                Weddings = BitConverter.ToUInt16(Data, IslandStatsBase + 0x04);
                ChildrenBorn = BitConverter.ToUInt16(Data, IslandStatsBase + 0x06);
                TravelersSent = BitConverter.ToUInt16(Data, IslandStatsBase + 0x08);
                ProblemsSolved = BitConverter.ToUInt16(Data, IslandStatsBase + 0x0A);
            }
            if (BabiesFlagOffset < Data.Length) BabiesAllowed = (Data[BabiesFlagOffset] & 0x40) != 0;
            if (SpotPassFlagOffset < Data.Length) SpotPassActive = (Data[SpotPassFlagOffset] & 0x02) != 0;
            if (StreetPassFlagOffset < Data.Length) StreetPassActive = Data[StreetPassFlagOffset] != 0;
            for (int i = 0; i < 24 && BuildingsOffset + i < Data.Length; i++) IslandBuildings[i] = Data[BuildingsOffset + i];
            if (RenovationOffset < Data.Length) IslandRenovation = Data[RenovationOffset];
            bool tablesSane = TablesLookSane();
            _ = tablesSane;
            for (int i = 0; i < MiiCount; i++)
            {
                int rec = MiiBase + i * MiiStride;
                if (rec + MiiStride > Data.Length) break;
                var m = new MiiInfo { Slot = i };
                m.Name = ReadName(rec + NameOffset);
                if (string.IsNullOrWhiteSpace(m.Name)) continue;
                int full = FullnessBase + i * MiiStride;
                if (full < Data.Length) m.Fullness = Data[full];
                int lvl = rec + LevelOffset;
                if (lvl < Data.Length) m.Level = Data[lvl];
                int exp = rec + ExperienceOffset;
                if (exp < Data.Length) m.Experience = Data[exp];
                int cp = rec + (CatchphraseOffset - MiiBase);
                if (cp + CatchphraseChars * 2 <= Data.Length)
                {
                    var sb = new System.Text.StringBuilder();
                    for (int k = 0; k < CatchphraseChars; k++)
                    {
                        char c = (char)BitConverter.ToUInt16(Data, cp + k * 2);
                        if (c == 0) break;
                        sb.Append(c);
                    }
                    m.Catchphrase = sb.ToString();
                }
                for (int k = 0; k < 4; k++)
                {
                    int mo = rec + (MoodPhraseBase - MiiBase) + k * MoodPhraseStep;
                    if (mo + CatchphraseChars * 2 > Data.Length) break;
                    var sb2 = new System.Text.StringBuilder();
                    for (int c = 0; c < CatchphraseChars; c++)
                    {
                        char ch = (char)BitConverter.ToUInt16(Data, mo + c * 2);
                        if (ch == 0) break;
                        sb2.Append(ch);
                    }
                    m.MoodPhrases[k] = sb2.ToString();
                }
                int cl = rec + (ClothesOffset - MiiBase);
                if (cl + 2 <= Data.Length) m.ClothesId = BitConverter.ToUInt16(Data, cl);
                int ha = rec + (HatOffset - MiiBase);
                if (ha + 2 <= Data.Length) m.HatId = BitConverter.ToUInt16(Data, ha);
                int it = rec + (InteriorOffset - MiiBase);
                if (it + 2 <= Data.Length) m.InteriorId = BitConverter.ToUInt16(Data, it);
                for (int k = 0; k < 5; k++)
                {
                    int vo = rec + (VoiceOffset - MiiBase) + k;
                    if (vo < Data.Length) m.Voice[k] = Data[vo];
                    int pe = rec + (PersonalityOffset - MiiBase) + k;
                    if (pe < Data.Length) m.Personality[k] = Data[pe];
                }
                int gb = rec + (GestureBase - MiiBase);
                if (gb + 5 <= Data.Length) for (int k = 0; k < 5; k++) m.Gestures[k] = Data[gb + k];
                int money = MoneyOffset + i * MiiStride;
                if (money + 4 <= Data.Length) m.Money = BitConverter.ToInt32(Data, money);
                int pr = ProblemBase + i * ProblemStride;
                if (pr + 8 <= Data.Length)
                {
                    m.ProblemId = BitConverter.ToUInt16(Data, pr);
                    m.ProblemState = BitConverter.ToUInt16(Data, pr + 2);
                    m.Target1 = BitConverter.ToUInt16(Data, pr + 4);
                    m.Target2 = BitConverter.ToUInt16(Data, pr + 6);
                    if (pr - 8 >= 0) m.ProblemEnd = BitConverter.ToUInt32(Data, pr - 8);
                }
                // The apartment is the byte at 0x22A8: 0..99, floor = index / 8 + 1, room = index % 8 + 1.
                // Checked against the in-game map: Phony 104, Dyle 201, Charlie 202 all land right.
                int apt = rec + (ApartmentOffset - MiiBase);
                int idx = apt < Data.Length ? Data[apt] : i;
                if (idx > 99) idx = i;
                m.ApartmentIndex = idx;
                m.Floor = idx / RoomsPerFloor + 1;
                m.Room = idx % RoomsPerFloor + 1;
                if (m.Floor < 1 || m.Floor > Floors) m.Floor = i / RoomsPerFloor + 1;
                if (m.Room < 1 || m.Room > RoomsPerFloor) m.Room = i % RoomsPerFloor + 1;
                Miis.Add(m);
            }
        }

        bool TablesLookSane()
        {
            if (Data.Length < RoomTable + MiiCount) return false;
            int used = 0, bad = 0;
            var seen = new HashSet<int>();
            for (int i = 0; i < MiiCount; i++)
            {
                int f = Data[FloorTable + i];
                int r = Data[RoomTable + i];
                if (f == 0 && r == 0) continue;
                used++;
                if (f >= Floors || r >= RoomsPerFloor) bad++;
                if (!seen.Add(f * 100 + r)) bad++;
            }
            return used > 0 && bad == 0;
        }

        string ReadName(int off)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 24; i += 2)
            {
                if (off + i + 1 >= Data.Length) break;
                char c = (char)BitConverter.ToUInt16(Data, off + i);
                if (c == 0) break;
                if (c < 32) break;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        public ushort FavouriteRaw(int slot, int index)
        {
            int off = FavouriteBase + slot * MiiStride + index * 2;
            return off + 1 < Data.Length ? BitConverter.ToUInt16(Data, off) : (ushort)0;
        }

        public string FoodName(ushort raw)
        {
            for (int i = 0; i < Foods.RawIds.Length; i++)
                if (Foods.RawIds[i] == raw) return Foods.Names[i];
            return null;
        }

        public int RelationshipValue(int from, int to)
        {
            int off = RelationshipBase + from * RelationshipStride + to;
            return off < Data.Length ? Data[off] : 0;
        }

        public int RelationshipType(int from, int to)
        {
            int off = RelationshipBase + from * RelationshipStride + RelationshipTypeOffset + to;
            return off < Data.Length ? Data[off] : 0;
        }

        public MiiInfo MiiAt(int floor, int room)
        {
            foreach (var m in Miis) if (m.Floor == floor && m.Room == room) return m;
            return null;
        }

        public static string ReadUtf16(byte[] data, int offset, int chars)
        {
            if (offset < 0 || offset + chars * 2 > data.Length) return "";
            var sb = new System.Text.StringBuilder();
            for (int k = 0; k < chars; k++)
            {
                char c = (char)BitConverter.ToUInt16(data, offset + k * 2);
                if (c == 0) break;
                sb.Append(c);
            }
            return sb.ToString();
        }

        public void Refresh()
        {
            Parse();
        }

        public bool ChangedOnDisk()
        {
            try
            {
                var fi = new FileInfo(Path);
                return !fi.Exists || fi.Length != LoadedSize || fi.LastWriteTimeUtc != LoadedWriteTime;
            }
            catch { return true; }
        }
    }
}
