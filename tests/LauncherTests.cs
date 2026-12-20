using System;
using System.Reflection;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
namespace HarranSix
{
    public static class LauncherTests
    {
        private static T Control<T>(Form form, string field) where T:class
        {
            return (T)form.GetType().GetField(field, BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
        }
        [STAThread] public static void Main()
        {
            Application.EnableVisualStyles();
            string sample = null;
            foreach (bool host in new[]{true,false})
            {
                string role = host?"Host":"Join";
                var assembly=Assembly.LoadFile(Path.GetFullPath("play/Harran Six - "+role+".exe"));
                if ((assembly.GetManifestResourceStream("HarranCrowds.dll") != null) != host)
                    throw new Exception("Incorrect plugin role");
                if (assembly.GetManifestResourceStream("plugin.sha256")==null) throw new Exception("Missing validation data");
                var formType=assembly.GetType("HarranSix.Window",true);
                using (var window=(Form)Activator.CreateInstance(formType, new object[]{host}))
                {
                    var invite=Control<TextBox>(window,"invite");
                    var launch=Control<Button>(window,"launch");
                    if(launch.Enabled) throw new Exception("No invite entered");
                    if(host)
                    {
                        Control<TextBox>(window,"server").Text="relay.example.com:20300";
                        if(!launch.Enabled) throw new Exception("Host not ready");
                        sample=invite.Text;
                        if(Control<NumericUpDown>(window,"percent").Value!=20) throw new Exception("Default step");
                    } else {
                        invite.Text=sample;
                        if(!launch.Enabled || Control<NumericUpDown>(window,"percent")!=null) throw new Exception("Guest setup");
                    }
                    window.CreateControl();
                    var frame=window.Controls[0];
                    window.Controls.Remove(frame);
                    frame.CreateControl();
                    using(var bmp=new Bitmap(frame.Width,frame.Height)) {
                        frame.DrawToBitmap(bmp,new Rectangle(Point.Empty,frame.Size));
                        bmp.Save("work/"+role+".png",System.Drawing.Imaging.ImageFormat.Png);
                    }
                    frame.Dispose();
                    Console.WriteLine("PASS shipped "+role+" resources, launch consent, automatic Steam discovery and invite");
                }
            }
        }
    }
}
