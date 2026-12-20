using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace HarranSix
{
    internal sealed class TemporaryInstall : IDisposable
    {
        private const string Marker = ".harran-six-session-v1";
        private const string Header = "Harran Six temporary session files v1";
        private static readonly string[] Names = {
            "dlmods.ini", "dlcoop_reseau.dll", "coop6.dll", "HarranCrowds.dll", "winmm.dll" };
        private readonly string dir;
        private bool responsible;
        public TemporaryInstall(string directory) { dir = Path.GetFullPath(directory); }
        private static string Digest(byte[] data)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");
        }
        public static void CheckClear(string dir)
        {
            foreach (string name in Names.Concat(new [] {Marker,"dsound.dll","coop6.ini"}))
            {
                string path = Path.Combine(dir,name);
                if (File.Exists(path) || Directory.Exists(path))
                    throw new IOException("Existing mod or configuration detected. Nothing will be overwritten.\n" + path +
                        "\nUse a clean Steam installation or uninstall the existing mod with its own launcher.");
            }
        }

        internal static byte[] Config(bool scale)
        {
            return Encoding.ASCII.GetBytes("[loader]\nMods=dlcoop_reseau.dll;coop6.dll" +
                (scale ? ";HarranCrowds.dll" : "") +
                "\n[env]\nCOOP6_Places=7\nCOOP6_ForcerLan=1\nCOOP6_Difficulte=1\nCOOP6_Couleurs=1\nCOOP6_Hud=1\nCOOP6_Diagnostic=1\n");
        }
        public void Install(string release, byte[] plugin)
        {
            CheckClear(dir);
            var files = new Dictionary<string,byte[]>();
            files.Add(Names[0],Config(plugin != null));
            foreach (int index in new int[]{1,2,4}) files.Add(Names[index],File.ReadAllBytes(Path.Combine(release,Names[index])));
            if (plugin != null) files.Add(Names[3],plugin);
            Release.VerifyCopied(files);
            // Write the journal first, then create files exclusively, loader last.
            // The previous session can be recovered even after a power failure.
            using (var journal = new FileStream(Path.Combine(dir,Marker),FileMode.CreateNew,FileAccess.Write))
            {
                var text = new StringBuilder(Header + "\n");
                foreach (string name in Names)
                    if (files.ContainsKey(name)) text.AppendLine(name+" "+Digest(files[name]));
                byte[] data = Encoding.ASCII.GetBytes(text.ToString());
                journal.Write(data,0,data.Length);
                journal.Flush(true);
            }
            responsible=true;
            foreach (string name in Names)
                if (files.ContainsKey(name))
                    using (var output = new FileStream(Path.Combine(dir,name),FileMode.CreateNew,FileAccess.Write))
                        output.Write(files[name],0,files[name].Length);
        }

        public static bool Pending(string dir) { return File.Exists(Path.Combine(dir,Marker)); }
        public static void Recover(string dir)
        {
            string journal = Path.Combine(dir,Marker);
            if (!File.Exists(journal)) return;
            var metadata = new FileInfo(journal);
            if (metadata.Length>1024 || (metadata.Attributes & FileAttributes.ReparsePoint)!=0)
                throw new IOException("Review unexpected session journal\n"+journal);
            string[] lines = File.ReadAllLines(journal);
            if ((lines.Length != 5 && lines.Length != 6) || lines[0]!=Header)
                throw new IOException("Review incomplete session journal\n"+journal);
            var records = new Dictionary<string,string>();
            foreach (string line in lines.Skip(1))
            {
                string[] pair=line.Split(' ');
                if (pair.Length!=2 || pair[1].Length!=64 || !Names.Contains(pair[0]) || records.ContainsKey(pair[0]))
                    throw new IOException("Unexpected recovery entry in\n"+journal);
                records.Add(pair[0],pair[1]);
            }
            if (Names.Any(n=>n!=Names[3] && !records.ContainsKey(n)) ||
                records[Names[0]] != Digest(Config(records.ContainsKey(Names[3]))))
                throw new IOException("Unrecognized session configuration in\n"+journal);
            foreach (int i in new int[]{1,2,4})
                if (!Release.MatchesRelease(Names[i],records[Names[i]]))
                    throw new IOException("Unrecognized co-op file hash in\n"+journal);
            if (records.ContainsKey(Names[3]))
            {
                string expected;
                using (var pin=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("plugin.sha256"))
                {
                    if (pin!=null)
                        using (var reader=new StreamReader(pin)) expected=reader.ReadToEnd().Trim();
                    else expected=Digest(Session.Plugin());
                }
                if (records[Names[3]]!=expected)
                    throw new IOException("Reopen the host build that created this session to recover its files.\n"+journal);
            }
            var conflicts=new List<string>();
            foreach (string name in Names.Reverse())
            {
                if (!records.ContainsKey(name)) continue;
                string path = Path.Combine(dir,name);
                if (!File.Exists(path)) continue;
                var file=new FileInfo(path);
                if ((file.Attributes & FileAttributes.ReparsePoint)!=0 || file.Length > 4*1024*1024 ||
                    Digest(File.ReadAllBytes(path)) != records[name])
                { conflicts.Add(name); continue; }
                File.Delete(path);
            }
            if (conflicts.Count>0)
                throw new IOException("Preserved changed files. Check before playing again.\n"+dir+"\n"+String.Join(", ",conflicts));
            File.Delete(journal);
        }
        public void Dispose() { if (responsible) { Recover(dir); responsible=false; } }
    }
}
