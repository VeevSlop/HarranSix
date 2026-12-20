// Framework64 csc /platform:x64 /r:System.IO.Compression.dll /out:work\zones\ZoneTests.exe src\Zones.cs tests\ZoneTests.cs
// Pass the full path of DyingLightGame.exe. This reads the installed map archive only.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace HarranSix
{
    internal static class ZoneTests
    {
        private static void Check(bool pass, string label)
        {
            if (!pass) throw new Exception("Failed " + label);
            Console.WriteLine("PASS " + label);
        }

        private static void Reject(Action test, string label)
        {
            try { test(); }
            catch (InvalidDataException) { Check(true, label); return; }
            throw new Exception("Accepted " + label);
        }

        private static byte[] Join(params byte[][] chunks)
        {
            return chunks.SelectMany(bytes => bytes).ToArray();
        }

        private static byte[] Text(string value)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(value);
            return Join(BitConverter.GetBytes((ushort)bytes.Length), bytes);
        }

        private static byte[] Tag(ushort number, byte[] payload)
        {
            return Join(BitConverter.GetBytes(number), BitConverter.GetBytes(payload.Length), payload);
        }

        private static byte[] Field(string name, int value, byte type = 11)
        {
            byte[] data = type == 11 ? new byte[] { (byte)value } : BitConverter.GetBytes(value);
            return Join(new byte[] { type }, Text(name), BitConverter.GetBytes(data.Length), data);
        }

        // Minimal synthetic records. Never write a replacement game archive.
        private static byte[] Box(int id, ulong guid, string name = "", int tier = 2, params byte[][] extra)
        {
            var fields = Join(Field("m_Difficult", tier, 20), Join(extra), new byte[] { 255 });
            return Tag(118, Join(Tag(119, Text("CrowdSpawner")), Tag(61, new byte[4]),
                Tag(5210, new byte[24]), Tag(223, new byte[48]), Tag(190, new byte[8]),
                Tag(20, BitConverter.GetBytes(id)), Tag(125, BitConverter.GetBytes(guid)),
                Tag(22, Text(name)), Tag(121, fields), Tag(124, new byte[4])));
        }

        private static void Fixtures()
        {
            var list = new List<byte[]> {
                Box(8, 1, "hard", 8), Box(-42, 2, "medium", 5), Box(7, 3, "easy", 1),
                Box(5, 4, "", 2, Field("m_ExcludedFromDynamicModulate", 0), Field("m_Attribute1", 32, 20)),
                Box(6, 5, "crowd_quest"), Box(9, 6, "safezone_init_zombie02"),
                Box(10, 7, "easy", 10), Box(11, 8, "", 11), Box(12, 9, "", 0),
                Box(13, 10, "", 2, Field("m_QEnableState", 1)),
                Box(14, 11, "", 2, Field("m_LEnableState", 0)),
                Box(15, 12, "", 2, Field("m_ExcludedFromDynamicModulate", 1)),
                Box(16, 13, "", 2, Field("m_RefreshCrowdOnEnabled", 1)),
                Box(17, 14, "", 2, Field("m_Type", 1, 20)),
                Box(18, 15, "", 2, Field("m_Attribute1", 8192, 20))
            };
            var selected = Zones.Parse(Join(list.ToArray()), list.Count);
            Check(selected.SequenceEqual(new int[] { -42, 5, 7, 8 }), "only ordinary, unscripted crowd tiers");
            byte[] good = Box(1, 1);
            Reject(() => Zones.Parse(Box(0, 1), 1), "zero ID");
            Reject(() => Zones.Parse(Box(1, 0), 1), "zero GUID");
            Reject(() => Zones.Parse(Join(good, Box(1, 2, "quest")), 2), "duplicate ID on excluded box");
            Reject(() => Zones.Parse(Join(good, Box(2, 1)), 2), "duplicate GUID");
            Reject(() => Zones.Parse(good, 2), "missing record");
            Reject(() => Zones.Parse(good.Take(good.Length - 1).ToArray(), 1), "truncated record");
            Reject(() => Zones.Parse(Box(1, 1, "", 2, Field("m_Difficult", 5, 20)), 1), "duplicate field");
            Reject(() => Zones.Parse(Box(1, 1, "", 2, Field("m_QEnableState", 2)), 1), "invalid Boolean");
            Reject(() => Zones.Parse(Box(1, 1, "", 2, Field("m_Type", 0, 5)), 1), "wrong property type");
            byte[] bad = (byte[])good.Clone();
            Array.Copy(BitConverter.GetBytes(Int32.MaxValue), 0, bad, 2, 4);
            Reject(() => Zones.Parse(bad, 1), "oversized object length");
            Reject(() => Zones.VerifyArchive(new MemoryStream(good)), "unexpected archive size");
            using (var sameSize = new MemoryStream(new byte[67836532], false))
                Reject(() => Zones.VerifyArchive(sameSize), "wrong SHA-256 at correct size");
        }

        private static void Main(string[] args)
        {
            Fixtures();
            if (args.Length != 1) throw new ArgumentException("Pass the full DyingLightGame.exe path.");
            byte[] bytes = Zones.Build(args[0]); File.WriteAllBytes("work/test-zones.txt",bytes);
            // The digest came from an independent PowerShell scan of both stock maps.
            using (SHA256 hash = SHA256.Create())
                Check(BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "") ==
                    "AE818AA6E00A60F075BDE9990E595D75CB55C21449FA1B592A30A5CEA65B9E98",
                    "exact agreement with independent map inspection");
            string[] lines = Encoding.ASCII.GetString(bytes).Split('\n');
            Check(bytes.Length == 4572 && lines.Length == 382 && lines[381] == "", "381 LF-terminated records");
            var ids = new HashSet<int>();
            int previous = 0;
            for (int i = 0; i < 381; i++)
            {
                string line = lines[i];
                int id = Int32.Parse(line.Substring(2), CultureInfo.InvariantCulture);
                if (line != (i < 164 ? "S " : "T ") + id.ToString(CultureInfo.InvariantCulture) ||
                    id == 0 || !ids.Add(id) || (i != 0 && i != 164 && id <= previous))
                    throw new Exception("Bad record " + line);
                previous = id;
            }
            Check(lines[0] == "S 878408531" && lines[164] == "T 712211813", "164 Slums and 217 Old Town, sorted and unique");
        }
    }
}
