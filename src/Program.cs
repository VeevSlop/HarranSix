using System;
using System.IO;
using System.Windows.Forms;
using System.Reflection;
[assembly: AssemblyTitle("Harran Six")]
[assembly: AssemblyProduct("Harran Six private co-op")]
[assembly: AssemblyVersion("0.1.0.0")]
namespace HarranSix
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                string game = Release.FindGame();
                if (!String.IsNullOrEmpty(game) && TemporaryInstall.Pending(Path.GetDirectoryName(game)))
                {
                    using(var guard=Session.Guard())
                    {
                        string error=Session.CheckRunning();
                        if (error!=null) throw new InvalidOperationException(error);
                        Release.ValidateGame(game);
                        TemporaryInstall.Recover(Path.GetDirectoryName(game));
                    }
                }
#if HOST
                Application.Run(new Window(true));
#else
                Application.Run(new Window(false));
#endif
            }
            catch(Exception ex) { MessageBox.Show(ex.Message,"Harran Six",MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }
}
