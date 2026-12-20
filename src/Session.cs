using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace HarranSix
{
    internal static class Session
    {
        internal static readonly string Home = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HarranSix");
        public static string NewCode()
        {
            byte[] b = new byte[8];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return BitConverter.ToString(b).Replace("-", "");
        }

        public static string Invite(string address, string code)
        {
            if (address == "") return "H6-LAN";
            string token = "H6-" + address + "-" + code;
            Address(token);
            return token;
        }

        public static string Address(string invite)
        {
            if (invite == "H6-LAN") return "";
            if (String.IsNullOrEmpty(invite) || invite.Length > 280 || !invite.StartsWith("H6-",StringComparison.Ordinal)
                || invite.Length < 21 || invite[invite.Length-17] != '-' ||
                !Regex.IsMatch(invite.Substring(invite.Length-16), @"\A[A-F0-9]{16}\z"))
                throw new ArgumentException("Use the complete invite copied from the host.");
            string address = invite.Substring(3,invite.Length-20);
            string[] parts = address.Split(':');
            int port;
            if (parts.Length > 2 || (parts.Length == 2 &&
                (!Regex.IsMatch(parts[1],@"\A[0-9]{1,5}\z") || !Int32.TryParse(parts[1],out port) || port<1 || port>65535)))
                throw new ArgumentException("Use an IPv4 or DNS address with an optional port from 1 to 65535.");
            string h = parts[0];
            IPAddress ip;
            if (h.Length > 253 || h.Split('.').Any(x=>!Regex.IsMatch(x,@"\A[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\z"))
                || (Regex.IsMatch(h,@"\A[0-9.]+\z") && (!IPAddress.TryParse(h,out ip) || ip.ToString()!=h
                    || ip.GetAddressBytes()[0]==0 || ip.GetAddressBytes()[0]>=224)))
                throw new ArgumentException("Enter a relay IPv4 address or DNS name without a URL prefix.");
            return address;
        }

        internal static byte[] Plugin()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("HarranCrowds.dll"))
            {
                if (stream == null) throw new InvalidOperationException("This is the guest build. Use the host launcher for scaling.");
                using (var memory = new MemoryStream()) { stream.CopyTo(memory); return memory.ToArray(); }
            }
        }

        internal static ProcessStartInfo Prepare(string exe, string run, int slot, int percent)
        {
            var info = new ProcessStartInfo(exe, "-nologos") {
                WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false };
            var vars = info.EnvironmentVariables;
            foreach (string s in vars.Keys.Cast<string>().ToArray())
                if (Regex.IsMatch(s, @"^(DLF_|COOP6_|H6_)",RegexOptions.IgnoreCase)) vars.Remove(s);
            vars["SteamAppId"] = vars["SteamGameId"] = "239140";
            vars["DLF_INDEX"] = "0";
            vars["DLF_LOOPBACK"] = slot < 0 ? "0" : "1";
            if (slot >= 0) vars["DLF_ADRESSE"] = slot.ToString();
            vars["DLF_LOG"] = Path.Combine(run,"network.log");
            vars["COOP6_Places"] = "7"; // Six humans plus the engine's separate Night Hunter slot.
            vars["COOP6_Difficulte"] = vars["COOP6_Couleurs"] = vars["COOP6_Hud"] = "1";
            vars["COOP6_Diagnostic"] = vars["COOP6_ForcerLan"] = "1";
            if (percent > 0)
            {
                vars["H6_HOST"] = "yes";
                vars["H6_STEP"] = percent.ToString();
                vars["H6_LOG"] = Path.Combine(run,"population.log");
                vars["H6_ZONES"] = Path.Combine(run,"zones.txt");
            }
            return info;
        }

        internal static string CheckRunning()
        {
            if (Process.GetProcessesByName("DyingLightGame").Length > 0)
                return "Close Dying Light before starting or recovering a session.";
            if (Process.GetProcessesByName("DLCoop").Length > 0)
                return "Close the separate DLCoop launcher first.";
            return null;
        }

        internal static string ReadLog(string path, long offset)
        {
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    file.Position = Math.Max(file.Length < offset ? 0 : offset, file.Length - 65536);
                    using (var reader = new StreamReader(file)) return reader.ReadToEnd();
                }
            }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }

        internal static bool CoopReady(string log)
        {
            return log.Contains("Places=7") && log.Contains("installation termin") &&
                !log.Contains("ERREUR") && !log.Contains("mod inactif") && !log.Contains("octet inattendu");
        }
        // DLCoop 1.3.10 can report a seven-place lobby while loading, then
        // switch to one slot for a solo quest. Inspect the latest session only.
        internal static string GameStatus(bool host, string coop, string detail, int? relay)
        {
            string suffix = !relay.HasValue ? "" : relay.Value < 0 ? "\nRelay lost. Reconnecting..." :
                "\nRelay connections    " + relay.Value;
            if (!host) return "Co-op loaded. Use LAN and Quick Match." + suffix;
            var group = Regex.Match(detail,
                @"^map=(.) host=(\d) humans=(\d+) active=(\d+) target=(\d+) checked=(\d+) eligible=(\d+) enabled=(\d+) restored=(\d+)",
                RegexOptions.Multiline | RegexOptions.RightToLeft);
            var session = Regex.Match(coop, @"session \+0xd0=\d+ \+0x50=(\d+) \+0x54=(\d+)(?= )",
                RegexOptions.RightToLeft);
            bool solo = session.Success && session.Groups[1].Value == "0" && session.Groups[2].Value == "1";
            if (solo && (!group.Success || group.Groups[3].Value == "1" || group.Groups[3].Value == "0"))
                return "Solo session. Check the co-op unlock and LAN.\nAllow human co-ops before guests join." + suffix;
            if (!group.Success) return "Co-op loaded. Confirm LAN in the campaign." + suffix;
            if (group.Groups[1].Value == "-") return "Outside the Slums and Old Town. Extra crowds off." + suffix;
            string state = group.Groups[2].Value == "1" ? "Hosting" :
                group.Groups[3].Value == "1" ? "Waiting for group" : "No host authority";
            return state + "    " + group.Groups[3].Value + "/6 survivors    Target +" + group.Groups[5].Value + "%" +
                "\nCrowd changes " + group.Groups[8].Value + "    Restored " + group.Groups[9].Value + suffix;
        }

        static void Play(ProcessStartInfo info, string run, bool host, int step, Release.Lease link, Action<string> notify)
        {
            string coop = Path.Combine(info.WorkingDirectory,"coop6_instance_0.log");
            long offset = File.Exists(coop) ? new FileInfo(coop).Length : 0;
            bool loaded = false, controller = step == 0, ready = false;
            string status = "";
            int result;
            using (var p = Process.Start(info))
            {
                if (p == null) throw new InvalidOperationException("Steam could not start the game.");
                var timer = Stopwatch.StartNew();
                try
                {
                    File.WriteAllText(Path.Combine(run,"session.txt"), "Role " + (host ? "host" : "guest") +
                        "\nStep " + step + "\nGame PID " + p.Id + "\n");
                    while (!p.WaitForExit(1000))
                    {
                        string lobby = loaded && !host ? "" : ReadLog(coop,offset);
                        if (!loaded) loaded = CoopReady(lobby);
                        string detail = step == 0 ? "" : ReadLog(Path.Combine(run,"population.log"),0);
                        if (!controller) controller = detail.Contains("READY host");
                        ready = loaded && controller;
                        string current = ready ? GameStatus(host, lobby, detail, link == null ? (int?)null : link.ConnectedSlots)
                            : timer.Elapsed.TotalSeconds < 30 ? "Waiting for the game's co-op startup log..."
                            : "Mod unconfirmed. Exit the game and check the session logs.";
                        if (status != current)
                        {
                            status = current;
                            notify(status);
                            // Save just the displayed counters, never the invite, player names or server.
                            try { File.AppendAllText(Path.Combine(run,"status.txt"),
                                DateTime.Now.ToString("HH:mm:ss") + "  " + current.Replace("\n","    ") + Environment.NewLine); }
                            catch (IOException) { }
                            catch (UnauthorizedAccessException) { }
                        }
                    }
                }
                finally { p.WaitForExit(); }
                result = p.ExitCode;
            }
            string finalLog = ReadLog(coop,offset);
            File.WriteAllText(Path.Combine(run,"coop.log"),finalLog);
            if (!loaded) loaded = CoopReady(finalLog);
            if (!controller) controller = ReadLog(Path.Combine(run,"population.log"),0).Contains("READY host");
            if (!loaded || !controller || result != 0)
                throw new InvalidOperationException((!loaded ? "Six-player co-op did not report a successful start." :
                    !controller ? "Population controller did not start." : "Game exited with code " + result + ".") +
                    "\nReview the private logs in\n" + run);
        }

        public static void Run(bool host, string exe, string invite, int percent, Action<string> status)
        {
            if ((!host && percent != 0) || percent < 0 || percent > 30) throw new ArgumentOutOfRangeException("percent");
            string address = Address(invite);
            exe = Path.GetFullPath(exe);
            string folder = Path.GetDirectoryName(exe);
            using (var single = Guard())
            {
                string error = CheckRunning();
                if (error != null) throw new InvalidOperationException(error);
                status("Verifying the Steam 1.55 build...");
                Release.ValidateGame(exe);
                TemporaryInstall.Recover(folder);
                TemporaryInstall.CheckClear(folder);
                if (Process.GetProcessesByName("steam").Length == 0) throw new InvalidOperationException("Open Steam and sign in first.");
                byte[] zones = percent > 0 ? Zones.Build(exe) : null;
                status("Checking DLCoop 1.3.10 and its published checksum...");
                string release = Release.Ensure(Path.Combine(Home,"cache"));
                string run = Path.Combine(Home, "sessions", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + NewCode().Substring(0,6));
                Directory.CreateDirectory(run);
                if (zones != null)
                {
                    File.WriteAllBytes(Path.Combine(run,"zones.txt"),zones);
                    File.WriteAllBytes(Path.Combine(run,"population.log"),new byte[0]);
                }
                int slot = -1;
                if (address.Length > 0) status("Connecting to the selected relay...");
                using (var link = address == "" ? null : Release.Connect(release,address,invite.Substring(invite.Length-16),out slot))
                {
                    status("Starting private LAN co-op. Keep this window open.");
                    error = CheckRunning();
                    if (error != null) throw new InvalidOperationException(error);
                    using (var stage = new TemporaryInstall(folder))
                    {
                        stage.Install(release,percent > 0 ? Plugin() : null);
                        Play(Prepare(exe,run,slot,percent),run,host,percent,link,status);
                        status("Removing temporary session files...");
                    }
                }
            }
        }
        public static Mutex Guard()
        {
            bool fresh;
            var single = new Mutex(false,@"Local\HarranSixLaunch",out fresh);
            if (fresh) return single;
            single.Dispose();
            throw new InvalidOperationException("A Harran Six session is already starting or running.");
        }
    }
}
