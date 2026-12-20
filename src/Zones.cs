using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace HarranSix
{
    // The original archives stay in place. Return just the map key and eligible
    // object IDs for the host. This layout is specific to Steam 1.55, build 24076292.
    internal static class Zones
    {
        private const string ArchiveHash = "D414F89C6AFEBA64E33B9001C3D5F96E365A3213ACEBC8682CF0DB3893F2AD3D";
        private static readonly byte[] ClassName = Encoding.ASCII.GetBytes("CrowdSpawner=");

        public static byte[] Build(string exe)
        {
            if (String.IsNullOrEmpty(exe) || !Path.IsPathRooted(exe) ||
                !String.Equals(Path.GetFileName(exe), "DyingLightGame.exe", StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(exe))
                throw new FileNotFoundException("Select the installed DyingLightGame.exe.", exe);

            string file = Path.Combine(Path.GetDirectoryName(exe), "DW", "Data2.pak");
            using (FileStream input = File.OpenRead(file))
            {
                VerifyArchive(input);
                using (var archive = new ZipArchive(input, ZipArchiveMode.Read))
                {
                    var list = new StringBuilder();
                    var seen = new HashSet<int>();
                    AddMap(archive, "slums", 'S', 16078067, 1272, 12, 1056, 164, seen, list);
                    AddMap(archive, "old_town", 'T', 13227909, 1180, 10, 787, 217, seen, list);
                    return Encoding.ASCII.GetBytes(list.ToString());
                }
            }
        }

        internal static void VerifyArchive(Stream input)
        {
            using (SHA256 hash = SHA256.Create())
                if (input.Length != 67836532 ||
                    BitConverter.ToString(hash.ComputeHash(input)).Replace("-", "") != ArchiveHash)
                    throw new InvalidDataException("DW\\Data2.pak differs from the supported Dying Light 1.55 maps. " +
                        "No crowd list was generated.");
            input.Position = 0;
        }

        private static byte[] Read(ZipArchive archive, string name, int length)
        {
            ZipArchiveEntry item = archive.GetEntry(name);
            Require(item != null && item.Length == length);
            using (var reader = new BinaryReader(item.Open()))
            {
                byte[] data = reader.ReadBytes(length);
                Require(data.Length == length && reader.BaseStream.ReadByte() < 0);
                return data;
            }
        }

        private static void AddMap(ZipArchive archive, string map, char key, int mapSize, int scriptSize,
            int fill, int expectedBoxes, int expectedSelected, HashSet<int> seen, StringBuilder list)
        {
            string prefix = "data/maps/" + map + "/" + map;
            string script = Encoding.ASCII.GetString(Read(archive, prefix + "_spawn.scr", scriptSize));
            string setting = "CrowdDynamicPatternFill(" + fill.ToString(CultureInfo.InvariantCulture) + ")";
            int found = 0;
            foreach (string line in script.Split('\n'))
                if (line.Trim() == setting) found++;
            Require(found == 1);
            var ids = Parse(Read(archive, prefix + ".exp", mapSize), expectedBoxes);
            Require(ids.Count == expectedSelected);
            foreach (int id in ids)
            {
                Require(seen.Add(id));
                list.Append(key).Append(' ').Append(id.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
        }

        private static void Require(bool ok)
        {
            if (!ok) throw new InvalidDataException("Unexpected or ambiguous Dying Light crowd map data.");
        }

        // EXP object records have a 16-bit tag and a 32-bit little-endian payload length.
        // Return the end of this payload and position the cursor at its first byte.
        private static int Tag(BinaryReader r, int limit, int tag, int length = -1)
        {
            Require(r.BaseStream.Position + 6 <= limit && r.ReadUInt16() == tag);
            int size = r.ReadInt32();
            Require(size >= 0 && (length == -1 || size == length) && r.BaseStream.Position + size <= limit);
            return (int)r.BaseStream.Position + size;
        }

        private static string Name(BinaryReader r, int end)
        {
            Require(r.BaseStream.Position + 2 <= end);
            int length = r.ReadUInt16();
            Require(r.BaseStream.Position + length <= end);
            byte[] text = r.ReadBytes(length);
            foreach (byte b in text) Require(b >= 32 && b < 127);
            return Encoding.ASCII.GetString(text);
        }

        private static bool Ordinary(BinaryReader r, int end)
        {
            bool eligible = true;
            int day = -1;
            var fields = new HashSet<string>(StringComparer.Ordinal);
            while (r.BaseStream.Position + 1 < end)
            {
                int type = r.ReadByte();
                string field = Name(r, end);
                Require(fields.Add(field) && r.BaseStream.Position + 4 <= end);
                int length = r.ReadInt32();
                Require(length == (type == 11 ? 1 : 4) && r.BaseStream.Position + length < end);
                int value = type == 11 ? r.ReadByte() : r.ReadInt32();
                if (type == 11) Require(value <= 1);
                switch (field)
                {
                    // The presence of an explicit quest or level toggle is enough
                    // to disqualify a box, even if the toggle currently says true.
                    case "m_QEnableState": case "m_LEnableState":
                        Require(type == 11); eligible = false; break;
                    case "m_ExcludedFromDynamicModulate": case "m_RefreshCrowdOnEnabled":
                        Require(type == 11); eligible &= value == 0; break;
                    case "m_Type": Require(type == 20); eligible &= value == 0; break;
                    case "m_Difficult": Require(type == 20); day = value; break;
                    case "m_NightDifficult": Require(type == 20); break;
                    case "m_Attribute1": case "m_Attribute2": case "m_Attribute3":
                        Require(type == 20); eligible &= (value & ~255) == 0; break;
                    case "m_IsFlatSurface": case "m_AllowedForPigeons": case "m_GroupingAIs":
                        Require(type == 11); break;
                    case "m_Seed": Require(type == 6); break;
                    default: Require(false); break;
                }
            }
            Require(r.BaseStream.Position + 1 == end && r.ReadByte() == 255);
            // These are density tiers. In particular 10 is empty and 11 is a dead zone.
            return eligible && (day == 1 || day == 2 || day == 5 || day == 8);
        }

        internal static SortedSet<int> Parse(byte[] map, int expectedBoxes)
        {
            var selected = new SortedSet<int>();
            var ids = new HashSet<int>();
            var guids = new HashSet<ulong>();
            using (var reader = new BinaryReader(new MemoryStream(map, false)))
            {
                Stream s = reader.BaseStream;
                int start = 0;
                while ((start = Array.IndexOf(map, ClassName[0], start)) >= 0)
                {
                    int n = 1;
                    while (n < ClassName.Length && start + n < map.Length && map[start + n] == ClassName[n]) n++;
                    if (n != ClassName.Length) { start++; continue; }
                    Require(start >= 14);
                    s.Position = start - 14;
                    int end = Tag(reader, map.Length, 118);
                    Tag(reader, end, 119, 14);
                    Require(Name(reader, end) == "CrowdSpawner");
                    s.Position = Tag(reader, end, 61, 4);
                    s.Position = Tag(reader, end, 5210, 24);
                    s.Position = Tag(reader, end, 223, 48);
                    s.Position = Tag(reader, end, 190, 8);
                    Tag(reader, end, 20, 4);
                    int id = reader.ReadInt32();
                    Tag(reader, end, 125, 8);
                    ulong guid = reader.ReadUInt64();
                    Require(id != 0 && guid != 0 && ids.Add(id) && guids.Add(guid));
                    int nameEnd = Tag(reader, end, 22);
                    string name = Name(reader, nameEnd);
                    Require(s.Position == nameEnd);
                    bool standard = Ordinary(reader, Tag(reader, end, 121));
                    s.Position = Tag(reader, end, 124, 4);
                    Require(s.Position == end);
                    if (standard && (name == "" || name == "easy" || name == "medium" ||
                        name == "hard" || name == "very_hard"))
                        selected.Add(id);
                    start = end;
                }
            }
            Require(expectedBoxes > 0 && ids.Count == expectedBoxes);
            return selected;
        }
    }
}
