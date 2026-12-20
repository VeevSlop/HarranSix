using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace HarranSix
{
    // The package is obtained directly from its author. No upstream binaries are
    // embedded here. Both the compressed download and individual files are pinned.
    internal static class Release
    {
        private const string Package = "DLCoop_1.3.10";
        private const string DownloadUrl = "https://github.com/Gyom03/DLCoop/releases/download/v1.3.10/" + Package + ".zip";
        private const string ArchiveHash = "FEDC9411EA252A9EF6173A38575125756DBA05BFD5E54EF4530172DBF9459FA1";
        private const int ArchiveSize = 285623;
        private const string Launcher = "DLCoop.exe";
        private const string GameName = "DyingLightGame.exe";
        private static readonly Dictionary<string, string> Files = new Dictionary<string, string>
        {
            { Launcher, "819CB4330FAC56F043EF0FC5D1E88A8EF1E902D1A11CAF4708DED3FE0720755B" },
            { "winmm.dll", "5E2E6519A2E2F2C4253CBF093AD43E5BDD246D8473D65BA3668B3F91E9D2707C" },
            { "dlcoop_reseau.dll", "F835304D7D569E0D190BC05FF3FD8B4713E110B9FA0BE82817E39EEF9710E625" },
            { "coop6.dll", "AB28AA322E5EA3218A58ABEC3F2F3AE50488E5BA95EB65C8A8706B06CB0A0666" },
            { "README.txt", "6488D436CE748C2DAD0AD1CD31405D9D8B002A1DD15B6135C1345C9FEE922520" }
        };

        private static bool Matches(Stream stream, string expected)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "") == expected;
        }

        internal static bool MatchesRelease(string name,string hex)
        {
            return Files.ContainsKey(name) && Files[name]==hex;
        }

        internal static void VerifyCopied(Dictionary<string,byte[]> files)
        {
            foreach (string name in new [] { "winmm.dll", "dlcoop_reseau.dll", "coop6.dll" })
                if (!Matches(new MemoryStream(files[name],false),Files[name]))
                    throw new InvalidDataException("Release changed while staging " + name);
        }

        private static void VerifyPackage(string directory)
        {
            foreach (var item in Files)
            {
                string path = Path.Combine(directory, item.Key);
                if (File.Exists(path))
                    using (FileStream input = File.OpenRead(path))
                        if (Matches(input, item.Value)) continue;
                throw new InvalidDataException("Missing or changed DLCoop file " + item.Key +
                    ". Close the game, move this cache folder aside and retry.\n" + directory);
            }
        }

        private static byte[] ReadArchive(Stream source)
        {
            byte[] bytes;
            using (var reader = new BinaryReader(source))
            {
                bytes = reader.ReadBytes(ArchiveSize);
                if (bytes.Length != ArchiveSize || source.ReadByte() != -1 ||
                    !Matches(new MemoryStream(bytes, false), ArchiveHash))
                    throw new InvalidDataException("DLCoop 1.3.10 ZIP did not match its published SHA-256. Nothing was extracted.");
            }
            return bytes;
        }

        private static byte[] Download(string archive)
        {
            try
            {
                if (ServicePointManager.SecurityProtocol != 0)
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var request = (HttpWebRequest)WebRequest.Create(DownloadUrl);
                request.UserAgent = "HarranSix/1.0";
                request.Timeout = request.ReadWriteTimeout = 30000;
                using (var response = (HttpWebResponse)request.GetResponse())
                {
                    if (response.StatusCode != HttpStatusCode.OK || response.ResponseUri.Scheme != Uri.UriSchemeHttps)
                        throw new InvalidDataException("Expected the official DLCoop ZIP over HTTPS.");
                    return ReadArchive(response.GetResponseStream());
                }
            }
            catch (WebException ex)
            {
                if (ex.Response != null) ex.Response.Dispose();
                throw new IOException("Could not download DLCoop from GitHub. Retry online or save the original file from\n" +
                    DownloadUrl + "\nto\n" + archive + "\nand retry.\n" + ex.Message, ex);
            }
        }

        public static string Ensure(string cache)
        {
            if (String.IsNullOrWhiteSpace(cache)) throw new ArgumentException("Choose a DLCoop cache folder.");
            cache = Path.GetFullPath(cache);
            string directory = Path.Combine(cache, Package);
            if (Directory.Exists(directory))
            {
                VerifyPackage(directory);
                return directory;
            }

            Directory.CreateDirectory(cache);
            string zip = directory + ".zip";
            byte[] bytes = File.Exists(zip) ? ReadArchive(File.OpenRead(zip)) : Download(zip);
            // A partial extraction must never be considered an installed release.
            string staging = directory + ".tmp-" + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(staging);
            try
            {
                using (var archive = new ZipArchive(new MemoryStream(bytes, false), ZipArchiveMode.Read))
                {
                    foreach (string name in Files.Keys)
                    {
                        ZipArchiveEntry entry = archive.GetEntry(name);
                        if (entry == null) throw new InvalidDataException("DLCoop ZIP lacks " + name);
                        using (Stream source = entry.Open())
                        using (var destination = new FileStream(Path.Combine(staging, name), FileMode.CreateNew, FileAccess.Write))
                            source.CopyTo(destination);
                    }
                }
                VerifyPackage(staging);
                try { Directory.Move(staging, directory); }
                catch (IOException) { if (!Directory.Exists(directory)) throw; }
                VerifyPackage(directory);
                return directory;
            }
            finally
            {
                // Only remove this call's known staged files, never existing caches.
                if (Directory.Exists(staging))
                {
                    foreach (string name in Files.Keys) File.Delete(Path.Combine(staging, name));
                    Directory.Delete(staging);
                }
            }
        }

        private static string RegistryPath(string key, string field)
        {
            try { return Registry.GetValue(key, field, null) as string; }
            catch (System.Security.SecurityException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static string ReadSteamFile(string path)
        {
            try { return File.ReadAllText(path); }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }

        public static string FindGame()
        {
            const string uninstall = @"\Microsoft\Windows\CurrentVersion\Uninstall\Steam App 239140";
            foreach (string key in new[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node", @"HKEY_LOCAL_MACHINE\SOFTWARE" })
            {
                string folder = RegistryPath(key + uninstall, "InstallLocation");
                if (String.IsNullOrEmpty(folder)) continue;
                string exe = Path.Combine(folder, GameName);
                if (File.Exists(exe)) return Path.GetFullPath(exe);
            }

            var roots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            roots.Add(RegistryPath(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"));
            roots.Add(RegistryPath(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"));
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string root in roots)
            {
                if (String.IsNullOrEmpty(root)) continue;
                libraries.Add(root);
                string list = ReadSteamFile(Path.Combine(root, "steamapps", "libraryfolders.vdf"));
                foreach (Match match in Regex.Matches(list, @"""path""\s+""([^""]+)""", RegexOptions.IgnoreCase))
                    libraries.Add(match.Groups[1].Value.Replace(@"\\", @"\"));
            }
            foreach (string library in libraries)
            {
                string apps = Path.Combine(library, "steamapps");
                string manifest = ReadSteamFile(Path.Combine(apps, "appmanifest_239140.acf"));
                Match match = Regex.Match(manifest, @"""installdir""\s+""([^""\\/:]+)""", RegexOptions.IgnoreCase);
                if (!match.Success) continue;
                string exe = Path.Combine(apps, "common", match.Groups[1].Value, GameName);
                if (File.Exists(exe)) return Path.GetFullPath(exe);
            }
            return "";
        }

        // Steam 239140 build 24076292. A version string alone cannot identify an
        // exact game build, so fail closed when any one of the three files changes.
        public static void ValidateGame(string exe)
        {
            if (String.IsNullOrWhiteSpace(exe) || !String.Equals(Path.GetFileName(exe), GameName, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Choose DyingLightGame.exe from the Steam installation.");
            string dir = Path.GetDirectoryName(Path.GetFullPath(exe));
            CheckGameFile(dir, GameName, "F3F8A3B0841DCBC41A16A221DA9935B6D70738700F5E46600F77F41D993D0835");
            CheckGameFile(dir, "engine_x64_rwdi.dll", "24C8BC14D65EFE282E4CDAE678D0230D71167AFA37F8611715E5084F9733B361");
            CheckGameFile(dir, "gamedll_x64_rwdi.dll", "76F20D27C45C0B807D2F099022AD0ABC42CA90A8ADE7F761641518AF346D26A0");
        }

        private static void CheckGameFile(string dir, string name, string hash)
        {
            string path = Path.Combine(dir, name);
            if (File.Exists(path))
                using (FileStream input = File.OpenRead(path))
                    if (Matches(input, hash)) return;
            throw new InvalidDataException(name + " is missing or differs from Steam Dying Light 1.55 build 24076292. " +
                "Use that supported build or wait for a compatible update.");
        }

        // Use the author's public relay API. Loading the exact bytes we just checked
        // avoids path-based assembly substitution and never starts the upstream UI.
        public static Lease Connect(string directory, string address, string code, out int slot)
        {
            slot = -1;
            if (String.IsNullOrWhiteSpace(address)) throw new ArgumentException("Enter a relay address.");
            if (String.IsNullOrWhiteSpace(code) || Encoding.UTF8.GetByteCount(code) > 64)
                throw new ArgumentException("Use a nonempty session code up to 64 UTF-8 bytes.");
            VerifyPackage(directory);
            byte[] image = File.ReadAllBytes(Path.Combine(directory, Launcher));
            if (!Matches(new MemoryStream(image, false), Files[Launcher]))
                throw new InvalidDataException("DLCoop.exe changed during verification.");
            Type type = Assembly.Load(image).GetType("DLCoop.Relay", true);
            IDisposable relay = null;
            try
            {
                relay = (IDisposable)type.GetMethod("Connect").Invoke(null, new object[] { address, code });
                slot = (int)type.GetMethod("Claim").Invoke(relay, null);
                if (slot < 0 || slot > 32) throw new InvalidOperationException("Relay returned an invalid slot.");
                var lease = new Lease(relay, slot);
                relay = null; // lease now owns the live connection
                return lease;
            }
            catch (TargetInvocationException ex)
            {
                throw new InvalidOperationException("DLCoop relay failed. " + ex.GetBaseException().Message, ex);
            }
            finally
            {
                if (relay != null) relay.Dispose();
            }
        }

        internal sealed class Lease : IDisposable
        {
            private IDisposable connection;
            private readonly int slot;
            public Lease(IDisposable relay, int number) { connection = relay; slot = number; }
            // A PC can be on the relay while its campaign is still single-player.
            // Do not use this count for difficulty or to declare a successful join.
            internal int ConnectedSlots
            {
                get
                {
                    var link = connection;
                    if (link == null) return -1;
                    Type type = link.GetType();
                    if (!(bool)type.GetProperty("Connected").GetValue(link, null)) return -1;
                    return (int)type.GetProperty("PlayersInSession").GetValue(link, null);
                }
            }
            public void Dispose()
            {
                IDisposable relay = Interlocked.Exchange(ref connection, null);
                if (relay == null) return;
                try { relay.GetType().GetMethod("Release").Invoke(relay, new object[] { slot }); }
                finally { relay.Dispose(); }
            }
        }
    }
}
