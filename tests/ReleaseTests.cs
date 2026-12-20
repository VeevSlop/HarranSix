// Build from the project root with Framework64 csc using
// /platform:x64 /r:System.IO.Compression.dll src\Release.cs tests\ReleaseTests.cs
// Pass the original DLCoop ZIP path. "--download" also tests first-run HTTPS.
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace HarranSix
{
    internal static class ReleaseTests
    {
        private static void Check(bool ok, string description)
        {
            if (!ok) throw new Exception("Failed " + description);
            Console.WriteLine("PASS " + description);
        }

        private static void Reject<T>(Action action, string description) where T : Exception
        {
            try { action(); }
            catch (T) { Check(true, description); return; }
            throw new Exception("Unexpected acceptance of " + description);
        }

        // Local fake relay only. Exercise the actual verified assembly's public
        // claim and release behavior without starting Steam, WPF or the game.
        private static void CheckRelay(string directory)
        {
            using (var server = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                server.Client.ReceiveTimeout = 5000;
                string address = server.Client.LocalEndPoint.ToString();
                var simulation = Task.Run(() =>
                {
                    IPEndPoint peer = null;
                    var hello = server.Receive(ref peer);
                    Check(IPAddress.IsLoopback(peer.Address) && hello.Length == 24 && hello[4] == 1 &&
                        Encoding.ASCII.GetString(hello, 20, 4) == "demo", "join on loopback");
                    var answer = new byte[20];
                    Array.Copy(hello, answer, 4);
                    answer[4] = 2; // Welcome
                    answer[12] = 42;
                    server.Send(answer, answer.Length, peer);
                    var claim = server.Receive(ref peer);
                    Check(claim[4] == 4 && claim[12] == 42, "claim");
                    answer[4] = 5; // Slot
                    answer[5] = 5;
                    answer[7] = claim[7];
                    server.Send(answer, answer.Length, peer);
                    var release = server.Receive(ref peer);
                    Check(release[4] == 6 && release[5] == 5, "release");
                    Check(server.Receive(ref peer)[4] == 10, "disconnect");
                });
                int slot;
                IDisposable connection = Release.Connect(directory, address, "demo", out slot);
                connection.Dispose();
                connection.Dispose();
                simulation.GetAwaiter().GetResult();
                Check(slot == 5, "returned slot and idempotent disposal");
            }
        }

        private static void Main(string[] args)
        {
            string root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),
                "HarranSix-ReleaseTests-" + Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                string zip = Path.Combine(root, "DLCoop_1.3.10.zip");
                File.WriteAllText(zip, "broken");
                Reject<InvalidDataException>(() => Release.Ensure(root), "incomplete ZIP");
                byte[] bad = File.ReadAllBytes(args[0]);
                bad[32] ^= 1;
                File.WriteAllBytes(zip, bad);
                Reject<InvalidDataException>(() => Release.Ensure(root), "altered ZIP of correct length");
                File.Copy(args[0], zip, true);
                string folder = Release.Ensure(root);
                Check(Directory.GetFiles(folder).Length == 5, "offline ZIP install");
                File.Delete(zip);
                Check(Release.Ensure(root) == folder, "offline cache reuse without ZIP");
                int slot;
                Reject<ArgumentException>(() => Release.Connect(folder, "127.0.0.1", new string('x', 65), out slot), "oversized code");
                CheckRelay(folder);
                File.AppendAllText(Path.Combine(folder, "DLCoop.exe"), "changed");
                Reject<InvalidDataException>(() => Release.Ensure(root), "cache tamper");
                Reject<InvalidDataException>(() => Release.Connect(folder, "127.0.0.1", "demo", out slot), "tamper before connection");
                string fake = Path.Combine(root, "DyingLightGame.exe");
                File.WriteAllText(fake, "wrong version");
                Reject<InvalidDataException>(() => Release.ValidateGame(fake), "unknown game");
                string game = Release.FindGame();
                if (game.Length > 0)
                {
                    Release.ValidateGame(game);
                    Check(Path.IsPathRooted(game), "Steam discovery and supported game hashes");
                }
                else Console.WriteLine("SKIP No Steam copy detected");
                if (Array.IndexOf(args, "--download") >= 0)
                    Check(Directory.GetFiles(Release.Ensure(Path.Combine(root, "online"))).Length == 5,
                        "first-run HTTPS acquisition");
            }
            finally
            {
                if (Path.GetDirectoryName(root).TrimEnd('\\').Equals(Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\'),
                        StringComparison.OrdinalIgnoreCase) && Path.GetFileName(root).StartsWith("HarranSix-ReleaseTests-"))
                    Directory.Delete(root, true);
            }
        }
    }
}
