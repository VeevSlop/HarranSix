// No game, process launch, registry, network, or real installation required.
// Build with the host resource to exercise both roles. Use a private scratch
// folder per run and stage only into synthetic directories inside that folder.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace HarranSix
{
    internal static class SessionTests
    {
        private const string Journal = ".harran-six-session-v1";
        private static readonly string[] Core = { "dlcoop_reseau.dll", "coop6.dll", "winmm.dll" };
        private static string root, upstream;
        private static int checks;

        private static void Require(bool value, string description)
        {
            if (!value) throw new Exception("FAIL " + description);
            ++checks;
        }

        private static void Reject<T>(Action action, string description) where T : Exception
        {
            try { action(); }
            catch (T) { ++checks; return; }
            throw new Exception("Unexpectedly accepted " + description);
        }

        private static string Fixture(string label)
        {
            return Directory.CreateDirectory(Path.Combine(root, label)).FullName;
        }

        private static void Invitations()
        {
            string code = Session.NewCode();
            Require(Regex.IsMatch(code, "^[A-F0-9]{16}$") && Session.NewCode() != code, "invite code format and rollover");
            Require(Session.Invite("", code) == "H6-LAN" && Session.Address("H6-LAN") == "", "LAN round trip");
            foreach (string address in new[] { "relay-2.example.com", "relay-2.example.com:20300", "192.0.2.5",
                "192.0.2.5:1", "one:65535", "a", "harran-six.example" })
            {
                string invite = Session.Invite(address, code);
                Require(Session.Address(invite) == address && invite.EndsWith("-" + code), "round trip " + address);
            }
            foreach (string bad in new[] {null, "", "H6-LAN-", "H6--" + code, "H6-a-0123456789ABCDEF\n",
                "H6-x-123456789012345", "h6-host-" + code, "H6-a-0123456789ABCDEG"})
                Reject<ArgumentException>(() => Session.Address(bad), "malformed invite");
            foreach (string bad in new[] { "https://relay.example", "a:0", "a:65536", "a:2:3", "a:20f",
                "-a", "a-", "a..b", "a b", "0.0.0.0", "224.0.0.1", "999.1.2.3", "127.1", "a/z", "[::1]",
                new string('x',64) + ".net", "example.com\n" })
                Reject<ArgumentException>(() => Session.Invite(bad,code), "malformed relay address");
            // Null exe and invalid invite ensure there is no path to launching.
            Reject<ArgumentOutOfRangeException>(() => Session.Run(false, null, null, 1, null), "guest scaling");
            Reject<ArgumentOutOfRangeException>(() => Session.Run(true, null, null, 31, null), "step over maximum");
            Reject<ArgumentOutOfRangeException>(() => Session.Run(true, null, null, -1, null), "negative step");
            Console.WriteLine("PASS LAN, DNS, IPv4, ports, invite validation and host-only controls");
        }

        private static void Stage(string label, int slot, int step)
        {
            bool scaling = step > 0;
            string dir = Fixture(label), run = Fixture(label + " logs");
            string exe = Path.Combine(dir, "DyingLightGame.exe");
            File.WriteAllText(exe, "fixture");
            using (var stage = new TemporaryInstall(dir))
            {
                stage.Install(upstream, scaling ? Session.Plugin() : null);
                Require(TemporaryInstall.Pending(dir), "journal present");
                Require(Directory.GetFiles(dir).Length == (scaling ? 7 : 6), "exclusive staging");
                foreach (string dll in Core)
                    Require(File.ReadAllBytes(Path.Combine(dir, dll)).SequenceEqual(File.ReadAllBytes(Path.Combine(upstream,dll))),
                        "untouched upstream file " + dll);
                string plugin = Path.Combine(dir,"HarranCrowds.dll");
                Require(File.Exists(plugin) == scaling, "population plugin only on enabled host");
                if (scaling)
                    Require(File.ReadAllBytes(plugin).SequenceEqual(File.ReadAllBytes("work/HarranCrowds.dll")), "host resource");
                string[] config = File.ReadAllLines(Path.Combine(dir,"dlmods.ini"));
                Require(config[0] == "[loader]" && config[1] == "Mods=dlcoop_reseau.dll;coop6.dll" +
                    (scaling ? ";HarranCrowds.dll" : ""), "loader order");
                Require(config.Contains("COOP6_Places=7") && config.Contains("COOP6_ForcerLan=1"),
                    "six humans, separate Night Hunter, LAN default");
                var start = Session.Prepare(exe,run,slot,step);
                Require(start.FileName == exe && start.WorkingDirectory == dir && !start.UseShellExecute &&
                    start.Arguments == "-nologos", "process description only");
                var env = start.EnvironmentVariables;
                Require(env["SteamAppId"] == "239140" && env["SteamGameId"] == "239140", "game identity");
                Require(env["COOP6_Places"] == "7" && env["COOP6_ForcerLan"] == "1" &&
                    env["COOP6_Diagnostic"] == "1" && env["DLF_INDEX"] == "0", "private launch defaults");
                Require(env["DLF_LOOPBACK"] == (slot < 0 ? "0" : "1") &&
                    env["DLF_ADRESSE"] == (slot < 0 ? null : slot.ToString()), "relay or LAN");
                Require(env["DLF_LOG"] == Path.Combine(run,"network.log"), "session log isolation");
                Require(env["DLF_NOM"] == null && env["COOP6_TEST"] == null && env["H6_OTHER"] == null,
                    "clear inherited options");
                Require(env["SESSION_TEST_UNRELATED"] == "untouched", "keep unrelated environment");
                Require(env["H6_HOST"] == (scaling ? "yes" : null) && env["H6_STEP"] == (scaling ? step.ToString() : null),
                    "host-only step");
                Require(env["H6_LOG"] == (scaling ? Path.Combine(run,"population.log") : null) &&
                    env["H6_ZONES"] == (scaling ? Path.Combine(run,"zones.txt") : null), "host-only zones");
                Reject<IOException>(() => TemporaryInstall.CheckClear(dir), "second install during active session");
            }
            Require(Directory.GetFiles(dir).Length == 1 && File.ReadAllText(exe) == "fixture", "cleanup preserves fixture");
            TemporaryInstall.CheckClear(dir);
            Console.WriteLine("PASS " + label + " staging, child environment and cleanup");
        }

        private static void EnvironmentCases()
        {
            string[] dirty = { "DLF_NOM", "DLF_ADRESSE", "COOP6_TEST", "COOP6_Places", "H6_HOST", "H6_STEP", "H6_LOG",
                "H6_ZONES", "h6_Other", "SteamAppId", "SteamGameId", "SESSION_TEST_UNRELATED" };
            string[] before = dirty.Select(key => Environment.GetEnvironmentVariable(key)).ToArray();
            try
            {
                foreach (string key in dirty) Environment.SetEnvironmentVariable(key,"untouched");
                Stage("host relay",5,20);
                Stage("host scaling off",-1,0);
                Stage("guest relay",0,0);
                Stage("guest LAN",-1,0);
                Stage("host LAN",-1,30);
                Require(dirty.All(key => Environment.GetEnvironmentVariable(key) == "untouched"), "parent environment untouched");
            }
            finally
            {
                for (int i = 0; i < dirty.Length; ++i) Environment.SetEnvironmentVariable(dirty[i],before[i]);
            }
        }

        private static void Conflicts()
        {
            foreach (string name in Core.Concat(new[] { "dlmods.ini", "HarranCrowds.dll", Journal, "dsound.dll", "coop6.ini" }))
            {
                string dir = Fixture("existing " + name);
                string path = Path.Combine(dir, name);
                File.WriteAllText(path,"keep");
                using (var stage = new TemporaryInstall(dir))
                    Reject<IOException>(() => stage.Install(upstream, null), "existing " + name);
                Require(File.ReadAllText(path) == "keep" && Directory.GetFiles(dir).Length == 1, "existing file preserved");
                File.Delete(path);
                Directory.CreateDirectory(path);
                Reject<IOException>(() => TemporaryInstall.CheckClear(dir), "directory collision " + name);
            }
            string changed = Fixture("altered package"), target = Fixture("before install");
            foreach (string name in Core) File.Copy(Path.Combine(upstream, name),Path.Combine(changed, name));
            File.AppendAllText(Path.Combine(changed, "winmm.dll"), "changed");
            using (var stage = new TemporaryInstall(target))
                Reject<InvalidDataException>(() => stage.Install(changed, null), "changed release");
            Require(!Directory.EnumerateFileSystemEntries(target).Any(), "no partial install after hash rejection");
            Console.WriteLine("PASS file and directory conflicts, damaged release rejection");
        }

        private static void Recovery()
        {
            string dir = Fixture("exception");
            Reject<OperationCanceledException>(() => {
                using (var stage = new TemporaryInstall(dir))
                {
                    stage.Install(upstream, Session.Plugin());
                    throw new OperationCanceledException("synthetic exception after staging");
                }
            }, "synthetic failure");
            Require(!Directory.EnumerateFileSystemEntries(dir).Any(), "automatic rollback on exception");
            dir = Fixture("interrupted");
            new TemporaryInstall(dir).Install(upstream,Session.Plugin()); // no Dispose simulates an interrupted launcher
            File.Delete(Path.Combine(dir,"winmm.dll"));
            File.Delete(Path.Combine(dir,"HarranCrowds.dll"));
            TemporaryInstall.Recover(dir);
            TemporaryInstall.Recover(dir);
            Require(!Directory.EnumerateFileSystemEntries(dir).Any(), "partial install and repeat recovery");
            dir = Fixture("changed");
            new TemporaryInstall(dir).Install(upstream,null);
            string modified = Path.Combine(dir,"coop6.dll");
            File.WriteAllText(modified,"user replacement");
            Reject<IOException>(() => TemporaryInstall.Recover(dir), "changed DLL");
            Require(File.ReadAllText(modified) == "user replacement" && TemporaryInstall.Pending(dir) &&
                !File.Exists(Path.Combine(dir, "winmm.dll")), "preserve changed file and journal, remove unmodified loader");
            File.Move(modified,Path.Combine(dir,"kept"));
            TemporaryInstall.Recover(dir);
            Require(!TemporaryInstall.Pending(dir) && File.ReadAllText(Path.Combine(dir,"kept")) == "user replacement",
                "recovery after change resolution");
            dir = Fixture("invalid journal");
            new TemporaryInstall(dir).Install(upstream,null);
            string journal = Path.Combine(dir,Journal);
            string original = File.ReadAllText(journal);
            foreach (string bad in new[] { "truncated", new string('a',1025), original.Replace("winmm.dll","../other"),
                original.Replace("winmm.dll","coop6.dll"), Regex.Replace(original,@"coop6\.dll [A-F0-9]{64}", "coop6.dll " + new string('A',64)), Regex.Replace(original, @"dlmods\.ini [A-F0-9]{64}", "dlmods.ini " + new string('0',64)) })
            {
                File.WriteAllText(journal,bad);
                Reject<IOException>(() => TemporaryInstall.Recover(dir), "invalid journal");
                Require(Directory.GetFiles(dir).Length == 5, "invalid journal does not remove anything");
            }
            File.WriteAllText(journal,original);
            TemporaryInstall.Recover(dir);
            Require(!Directory.EnumerateFileSystemEntries(dir).Any(), "recovery after correcting journal");
            Console.WriteLine("PASS exception, abandoned install, changed-file preservation and damaged journals");
        }

        private static void Logs()
        {
            string log = Path.Combine(root,"coop.log");
            string ok = "Places=7 Difficulte=1\ninstallation termin\u00e9e\n";
            File.WriteAllText(log,ok,Encoding.UTF8);
            long previous = new FileInfo(log).Length;
            File.AppendAllText(log,"new session\n");
            Require(!Session.CoopReady(Session.ReadLog(log,previous)), "stale success rejected");
            File.AppendAllText(log,ok);
            Require(Session.CoopReady(Session.ReadLog(log,previous)), "fresh success");
            foreach (string error in new[] { "ERREUR", "mod inactif", "octet inattendu" })
                Require(!Session.CoopReady(ok + error), "error blocks success");
            Require(!Session.CoopReady("Places=5\ninstallation terminée"), "wrong cap");
            string lan = "diag UpdateZombieCanJoin ; session +0xd0=0 +0x50=2 +0x54=7 +0x58=0 +0x5c=1\n";
            string solo = "diag UpdateZombieCanJoin ; session +0xd0=0 +0x50=0 +0x54=1 +0x58=0 +0x5c=1\n";
            string one = "map=S host=0 humans=1 active=0 target=0 checked=2832 eligible=432 enabled=8 restored=8\n";
            string six = "map=S host=1 humans=6 active=6 target=40 checked=3216 eligible=454 enabled=18 restored=8\n";
            Require(Session.GameStatus(true,lan+solo,one,6).Contains("Solo session"),"prologue restricts hosting despite relay");
            Require(Session.GameStatus(true,lan+solo,"",null).Contains("Solo session"),"solo while scaling off");
            Require(Session.GameStatus(true,solo+lan,one,6).Contains("1/6 survivors"),"relay count does not replace survivor count");
            Require(Session.GameStatus(true,solo+lan,one,6).Contains("Relay connections    6"),"relay status");
            Require(!Session.GameStatus(true,solo+lan,one,null).Contains("Relay"),"LAN has no relay");
            string playing = Session.GameStatus(true,lan,one+six,6);
            Require(playing.Contains("6/6 survivors") && playing.Contains("+40%") && playing.Contains("changes 18"),
                "latest gameplay counters");
            Require(Session.GameStatus(true,solo,one+six,6).Contains("6/6 survivors"),"live group overrides old solo diagnostic");
            Require(Session.GameStatus(true,lan,six+one,-1).Contains("Relay lost"),"relay network warning");
            Require(Session.GameStatus(true,lan,six+one,null).Contains("Target +0%"),"counter reduction");
            Require(Session.GameStatus(false,solo,one+six,null).Contains("Quick Match"),"guest instructions");
            Require(Session.GameStatus(true,lan,one.Replace("map=S","map=-"),null).Contains("Extra crowds off"),"unsupported map");
            Console.WriteLine("PASS session log offsets and startup checks");
        }

        public static void Main()
        {
            upstream = Path.GetFullPath("work/upstream");
            string parent = Path.GetFullPath("work/session-tests");
            root = Directory.CreateDirectory(Path.Combine(parent,"run-" + Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                Invitations();
                EnvironmentCases();
                Conflicts();
                Recovery();
                Logs();
                Console.WriteLine("PASS " + checks + " dry-run checks");
            }
            finally
            {
                if (Path.GetDirectoryName(root) == parent && Regex.IsMatch(Path.GetFileName(root), @"\Arun-[a-f0-9]{32}\z"))
                    Directory.Delete(root,true);
            }
        }
    }
}
