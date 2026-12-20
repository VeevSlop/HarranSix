using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HarranSix
{
    internal sealed class Window : Form
    {
        private static readonly Color Back = Color.FromArgb(24, 27, 31);
        private static readonly Color Ink = Color.FromArgb(240, 242, 243);
        private static readonly Color Muted = Color.FromArgb(183, 191, 199);
        private static readonly Color Tile = Color.FromArgb(36, 40, 46);
        private static readonly Color Dark = Color.FromArgb(16, 19, 22);
        private static readonly Color Edge = Color.FromArgb(73, 80, 88);
        private static readonly Color Amber = Color.FromArgb(255, 183, 73);
        private static readonly Color Green = Color.FromArgb(124, 211, 168);
        private const string AuthorRelay = "51.79.69.69";
        private const int W = 664, LeftEdge = 24, Inner = W - 2 * LeftEdge;
        private readonly bool host;
        private readonly Panel page = new Panel();
        private readonly ToolTip info = new ToolTip { AutoPopDelay = 20000, InitialDelay = 400 };
        private readonly Font normal = MakeFont(14, false);
        private readonly Font bold = MakeFont(14, true);
        private readonly Font small = MakeFont(13, false);
        private readonly Font hero = MakeFont(28, true);
        private readonly Font mono = new Font("Consolas", 13, FontStyle.Regular, GraphicsUnit.Pixel);
        private readonly Font eyebrow = MakeFont(12, true);
        private ComboBox connection;
        private TextBox server, invite, game;
        private Label route, status, values, addressTitle, lanNote, codeNotice;
        private Button usePublic, rotate, copy, paste, browse, launch;
        private NumericUpDown percent;
        private string code, inviteError;
        private bool running;

        public Window(bool host)
        {
            this.host = host;
            Text = "Harran Six  /  " + (host ? "Host" : "Guest");
            Font = normal;
            BackColor = Back;
            ForeColor = Ink;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            AutoScaleMode = AutoScaleMode.None;
            AutoScroll = true;
            SuspendLayout();
            page.SuspendLayout();
            page.Size = new Size(W, host ? 592 : 422);
            page.BackColor = Back;
            Controls.Add(page);
            page.Controls.Add(new Skyline { Bounds = new Rectangle(0, 0, W, 90),
                Title = host ? "Host a session" : "Join a session", Hero = hero, Eyebrow = eyebrow });
            if (host) BuildHost(); else BuildGuest();
            BuildLaunch(host ? 383 : 213);
            page.ResumeLayout(false);
            // Work in design pixels, including the banner art. Small desktops can scroll.
            float scale;
            using (Graphics g = CreateGraphics()) scale = g.DpiX / 96f;
            if (Math.Abs(scale - 1f) > 0.001f)
            {
                page.Scale(new SizeF(scale, scale));
                ScaleText(page, scale);
                if (connection != null) connection.ItemHeight = (int)Math.Round(29 * scale);
            }
            Size room = Screen.FromControl(this).WorkingArea.Size;
            int h = Math.Min(page.Height, room.Height - SystemInformation.CaptionHeight - 36);
            int w = page.Width + (h < page.Height ? SystemInformation.VerticalScrollBarWidth : 0);
            ClientSize = new Size(Math.Min(w, room.Width - 24), h);
            ResumeLayout(true);
            try { game.Text = Release.FindGame() ?? ""; }
            catch (Exception ex) { info.SetToolTip(browse, ex.Message); }
            RefreshForm();
            AcceptButton = launch;
            Shown += delegate { if (host) server.Focus(); else invite.Focus(); };
        }

        private static Font MakeFont(int pixels, bool semibold)
        {
            return new Font(semibold ? "Segoe UI Semibold" : "Segoe UI", pixels, FontStyle.Regular, GraphicsUnit.Pixel);
        }

        private void ScaleText(Control parent, float scale)
        {
            foreach (Control control in parent.Controls)
            {
                if (control is Skyline) continue;
                Font f = control.Font;
                control.Font = new Font(f.FontFamily, f.Size * scale, f.Style, f.Unit);
                if (control is Panel) ScaleText(control, scale);
            }
        }

        private Label Caption(string text, int x, int y, int width, int height, Font font, Color color)
        {
            var label = new Label { Text = text, Font = font, ForeColor = color, BackColor = Back,
                UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft,
                Bounds = new Rectangle(x, y, width, height), AutoEllipsis = true };
            page.Controls.Add(label);
            return label;
        }

        private Button ActionButton(string text, int x, int y, int width, EventHandler onClick, bool primary = false)
        {
            var b = new LauncherButton { Text = text, Font = bold, FlatStyle = FlatStyle.Flat,
                Bounds = new Rectangle(x, y, width, primary ? 42 : 36),
                UseVisualStyleBackColor = false, Cursor = Cursors.Hand, UseMnemonic = false,
                BackColor = primary ? Amber : Tile, ForeColor = primary ? Dark : Ink };
            b.FlatAppearance.BorderColor = primary ? Amber : Edge;
            b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(255, 202, 115) : Color.FromArgb(54, 60, 67);
            b.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(232, 152, 35) : Dark;
            b.Click += onClick;
            page.Controls.Add(b);
            return b;
        }

        private Panel Frame(int x, int y, int w)
        {
            var p = new Panel { Bounds = new Rectangle(x, y, w, 36), BackColor = Dark };
            p.Paint += delegate(object sender, PaintEventArgs args)
            {
                using (Pen pen = new Pen(p.ContainsFocus ? Amber : Edge))
                    args.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
            p.Enter += delegate { p.Invalidate(); };
            p.Leave += delegate { p.Invalidate(); };
            page.Controls.Add(p);
            return p;
        }

        private TextBox Field(string name, int x, int y, int w, bool readOnly, bool useMono)
        {
            Panel frame = Frame(x, y, w);
            var box = new TextBox { AccessibleName = name, ReadOnly = readOnly, TabStop = !readOnly,
                Font = useMono ? mono : normal, ForeColor = Ink, BackColor = Dark, BorderStyle = BorderStyle.None,
                MaxLength = 320, Bounds = new Rectangle(10, 8, w - 20, 20) };
            frame.Controls.Add(box);
            frame.Click += delegate { box.Focus(); };
            return box;
        }

        private void BuildHost()
        {
            code = Session.NewCode();
            Caption("Connection", 22, 102, 200, 22, bold, Ink);
            addressTitle = Caption("Relay address", 234, 102, 240, 22, bold, Ink);
            connection = new Selector { AccessibleName = "Connection", Bounds = new Rectangle(24, 127, 200, 36),
                BackColor = Tile, ForeColor = Ink, Font = normal, FlatStyle = FlatStyle.Flat,
                DropDownStyle = ComboBoxStyle.DropDownList, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 29 };
            connection.Items.AddRange(new object[] { "Internet relay", "LAN / virtual LAN" });
            connection.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool selected = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                using (var b = new SolidBrush(selected ? Amber : Tile)) e.Graphics.FillRectangle(b, e.Bounds);
                var r = e.Bounds;
                r.X += 5;
                TextRenderer.DrawText(e.Graphics, (string)connection.Items[e.Index], e.Font, r,
                    selected ? Dark : Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            };
            connection.SelectedIndex = 0;
            page.Controls.Add(connection);
            server = Field("Relay address", 236, 127, 246, false, false);
            usePublic = ActionButton("Use public relay", 494, 127, 146, delegate { server.Text = AuthorRelay; });
            info.SetToolTip(usePublic, "Choose the DLCoop author's relay at " + AuthorRelay + ". The operator can see game traffic.");
            lanNote = Caption("Everyone must use the same LAN or virtual LAN.", 237, 125, 403, 37, normal, Ink);
            route = Caption("", 22, 166, Inner + 4, 23, small, Muted);
            Caption("Session invite", 22, 195, 140, 23, bold, Ink);
            codeNotice = Caption("", 166, 195, 476, 23, small, Green);
            codeNotice.TextAlign = ContentAlignment.MiddleRight;
            invite = Field("Session invite", 24, 222, 352, true, true);
            rotate = ActionButton("New code", 388, 222, 108, delegate
            {
                code = Session.NewCode();
                RefreshForm();
                codeNotice.Text = "Send this new invite to all guests.";
            });
            copy = ActionButton("Copy invite", 508, 222, 132, delegate
            {
                try { Clipboard.SetText(invite.Text); codeNotice.Text = "Copied. Share privately with your group."; }
                catch (Exception) { invite.Focus(); invite.SelectAll(); codeNotice.Text = "Select the invite and press Ctrl+C."; }
            });

            var band = new Panel { Bounds = new Rectangle(24, 276, Inner, 92), BackColor = Tile };
            page.Controls.Add(band);
            var heading = Caption("Crowd target per survivor above four", 39, 284, 410, 22, bold, Ink);
            values = Caption("", 39, 309, 425, 21, bold, Amber);
            var note = Caption("Experimental. Selected Slums and Old Town crowds only.", 39, 335, 577, 22, small, Muted);
            var number = Frame(498, 291, 94);
            percent = new NumericUpDown { AccessibleName = "Extra zombies per player over four, percent",
                Bounds = new Rectangle(9, 8, 77, 21), Font = bold, BorderStyle = BorderStyle.None,
                BackColor = Dark, ForeColor = Ink, Minimum = 0, Maximum = 30, Value = 20, Increment = 1 };
            number.Controls.Add(percent);
            var unit = Caption("%", 598, 291, 33, 36, bold, Ink);
            foreach (Control item in new Control[] { heading, values, note, number, unit })
            {
                item.Location = new Point(item.Left - band.Left, item.Top - band.Top);
                if (item is Label) item.BackColor = Tile;
                band.Controls.Add(item);
            }
            percent.ValueChanged += delegate { ShowScaling(); };
            ShowScaling();
            connection.SelectedIndexChanged += delegate { RefreshForm(); };
            server.TextChanged += delegate { RefreshForm(); };
        }

        private void ShowScaling()
        {
            int p = (int)percent.Value;
            values.Text = p == 0 ? "Extra spawns off" :
                "5 survivors   +" + p + "%          6 survivors   +" + (p * 2) + "%";
        }

        private void BuildGuest()
        {
            Caption("Invite from the host", 22, 102, 410, 22, bold, Ink);
            invite = Field("Invite from the host", 24, 127, 483, false, true);
            paste = ActionButton("Paste invite", 519, 127, 121, delegate
            {
                try { invite.Text = Clipboard.GetText().Trim(); }
                catch (Exception) { invite.Focus(); status.Text = "Paste the invite with Ctrl+V."; }
            });
            route = Caption("", 22, 166, Inner + 4, 42, small, Muted);
            route.TextAlign = ContentAlignment.TopLeft;
            invite.TextChanged += delegate { RefreshForm(); };
        }

        private void BuildLaunch(int y)
        {
            Caption("Dying Light game file", 22, y, Inner, 22, bold, Ink);
            game = Field("Dying Light game executable", LeftEdge, y + 27, 482, true, false);
            game.TextChanged += delegate { info.SetToolTip(game, game.Text); RefreshForm(); };
            browse = ActionButton("Browse...", 518, y + 27, 122, delegate
            {
                using (var dialog = new OpenFileDialog { Title = "Choose DyingLightGame.exe",
                    Filter = "Dying Light (DyingLightGame.exe)|DyingLightGame.exe", CheckFileExists = true,
                    RestoreDirectory = true, FileName = "DyingLightGame.exe" })
                {
                    if (File.Exists(game.Text)) dialog.InitialDirectory = Path.GetDirectoryName(game.Text);
                    if (dialog.ShowDialog(this) == DialogResult.OK) game.Text = dialog.FileName;
                }
            });
            Caption("Launch downloads verified DLCoop from GitHub and adds temporary mod files.", 22, y + 76, Inner + 4, 21, small, Muted);
            Caption(host ? "In game, host in LAN mode. Never use public matchmaking." :
                "In game, choose LAN and then Quick Match. Never use public matchmaking.",
                22, y + 98, Inner + 4, 21, small, Ink);
            var line = new Panel { Bounds = new Rectangle(24, y + 132, Inner, 1), BackColor = Edge };
            page.Controls.Add(line);
            status = Caption("", 22, y + 142, 404, 56, normal, Muted);
            launch = ActionButton("Install and launch", 440, y + 149, 200, RunClicked, true);
            info.SetToolTip(launch, "Keep this window open during play. Temporary files are removed after the game closes.");
        }

        private void RefreshForm()
        {
            if (host)
            {
                bool relay = connection.SelectedIndex == 0;
                server.Parent.Visible = usePublic.Visible = addressTitle.Visible = relay;
                lanNote.Visible = !relay;
                codeNotice.Text = "";
                route.ForeColor = relay && server.Text.Trim() == AuthorRelay ? Amber : Muted;
                route.Text = !relay ? "LAN invites do not contain a private code. Only use a trusted network."
                    : server.Text.Trim() == AuthorRelay ? "The public relay is run by a third party who can see game traffic."
                    : "Use the same relay for everyone. The operator can see game traffic.";
            }
            inviteError = null;
            try
            {
                if (host)
                {
                    string address = connection.SelectedIndex == 0 ? server.Text.Trim() : "";
                    if (connection.SelectedIndex == 0 && address.Length == 0)
                        throw new ArgumentException("Enter a relay address or choose LAN.");
                    invite.Text = Session.Invite(address, code);
                }
                else
                {
                    if (invite.Text.Trim().Length == 0) throw new ArgumentException("Paste your host's invite to get started.");
                    string address = Session.Address(invite.Text.Trim());
                    route.Text = String.IsNullOrEmpty(address) ? "LAN session. Use the same local network or virtual LAN as the host."
                        : "Relay   " + address + "\nThe relay operator can see game traffic. Only join a host you trust.";
                    route.ForeColor = address == AuthorRelay ? Amber : Muted;
                }
            }
            catch (Exception ex)
            {
                inviteError = ex.Message;
                if (host) invite.Clear();
                else { route.ForeColor = Muted; route.Text = "The host manages the six-player limit and zombie scaling."; }
            }
            info.SetToolTip(route, route.Text);
            if (host)
            {
                copy.Enabled = inviteError == null;
                rotate.Enabled = copy.Enabled && connection.SelectedIndex == 0 && !running;
            }
            bool present = File.Exists(game.Text);
            if (!running)
            {
                launch.Enabled = present && inviteError == null;
                Report(!present ? "Choose DyingLightGame.exe from your Steam folder." :
                    inviteError ?? (host ? "Ready to host up to six survivors." : "Ready to join the host."), launch.Enabled ? Green : Muted);
            }
        }

        private void Report(string message, Color color)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string, Color>(Report), message, color);
                return;
            }
            status.ForeColor = color;
            status.Text = message;
            info.SetToolTip(status, message);
        }

        private async void RunClicked(object sender, EventArgs args)
        {
            if (running) return;
            RefreshForm();
            if (!launch.Enabled) return;
            string path = game.Text, token = invite.Text.Trim();
            int extra = host ? (int)percent.Value : 0;
            running = true;
            launch.Enabled = browse.Enabled = false;
            if (host) connection.Enabled = server.Enabled = usePublic.Enabled = rotate.Enabled = percent.Enabled = false;
            else { invite.ReadOnly = true; paste.Enabled = false; }
            launch.Text = "Session active";
            Report("Preparing your game...", Amber);
            Exception failure = null;
            try
            {
                await Task.Run(delegate
                {
                    Session.Run(host, path, token, extra, delegate(string message) { Report(message, Amber); });
                });
            }
            catch (Exception ex) { failure = ex; }
            finally
            {
                running = false;
                browse.Enabled = true;
                if (host) connection.Enabled = server.Enabled = usePublic.Enabled = percent.Enabled = true;
                else { invite.ReadOnly = false; paste.Enabled = true; }
                launch.Text = "Install and launch";
                RefreshForm();
            }
            if (failure == null) Report("Session ended. You can close this window.", Green);
            else
            {
                Report("Session failed. Review the error before retrying.", Amber);
                MessageBox.Show(this, failure.Message, "Harran Six", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (running && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Report("Close the game first. Minimize this window to keep playing.", Amber);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { info.Dispose(); normal.Dispose(); small.Dispose(); bold.Dispose(); hero.Dispose(); mono.Dispose(); eyebrow.Dispose(); }
            base.Dispose(disposing);
        }

        private sealed class LauncherButton : Button
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                if (Enabled) { base.OnPaint(e); return; }
                e.Graphics.Clear(Tile);
                using (var pen = new Pen(Edge)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, Color.FromArgb(150, 158, 168),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }

        private sealed class Selector : ComboBox
        {
            public Selector() { SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true); }
            protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
            protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
            protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Tile);
                using (var pen = new Pen(Focused ? Amber : Edge))
                    g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
                int h = Height / 2, x = Width - h, tip = h / 4;
                using (var pen = new Pen(Ink, Math.Max(1, h / 10)))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawLines(pen, new[] { new Point(x - tip, h - tip / 2), new Point(x, h + tip / 2), new Point(x + tip, h - tip / 2) });
                }
                TextRenderer.DrawText(g, Text, Font, new Rectangle(h / 2, 0, Width - h * 2, Height),
                    Enabled ? Ink : Muted, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            }
        }

        private sealed class Skyline : Control
        {
            public string Title;
            public Font Hero, Eyebrow;
            public Skyline() { DoubleBuffered = true; TabStop = false; }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.ScaleTransform(Width / (float)W, Height / 90f);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var sky = new LinearGradientBrush(new Rectangle(0, 0, W, 90), Color.FromArgb(32, 36, 40), Color.FromArgb(70, 53, 43), 0f))
                    g.FillRectangle(sky, 0, 0, W, 90);
                using (var sun = new SolidBrush(Amber))
                using (var white = new SolidBrush(Ink))
                using (var far = new SolidBrush(Color.FromArgb(49, 48, 47)))
                using (var near = new SolidBrush(Back))
                using (var tower = new Pen(Back, 2))
                {
                    g.FillEllipse(sun, 526, 17, 84, 84);
                    for (int i = 0; i < 21; ++i)
                    {
                        int h = 22 + (17 * i % 26);
                        g.FillRectangle(far, 350 + i * 16, 90 - h, 17, h);
                    }
                    g.FillPolygon(near, new[] { new Point(290, 90), new Point(387, 75), new Point(422, 78),
                        new Point(485, 63), new Point(593, 78), new Point(664, 58), new Point(664, 90) });
                    for (int i = 0; i < 14; ++i)
                    {
                        int h = 10 + (i * 19 % 24);
                        g.FillRectangle(near, 373 + i * 22, 90 - h, 19, h);
                    }
                    g.DrawLines(tower, new[] { new Point(545, 78), new Point(557, 19), new Point(568, 78) });
                    g.DrawLine(tower, 557, 10, 557, 25);
                    g.DrawLine(tower, 545, 39, 569, 39);
                    g.DrawLine(tower, 542, 51, 572, 51);
                    g.DrawLine(tower, 550, 52, 567, 70);
                    g.DrawLine(tower, 564, 52, 547, 70);
                    g.DrawLine(tower, 482, 36, 482, 66);
                    g.DrawLine(tower, 455, 40, 500, 40);
                    g.DrawArc(tower, 482, 19, 74, 48, 22, 140);
                    g.DrawArc(tower, 562, 12, 94, 46, 25, 136);
                    g.DrawString("HARRAN SIX    /    DYING LIGHT 1.55", Eyebrow, sun, 23, 16);
                    g.DrawString(Title, Hero, white, 20, 34);
                }
            }
        }
    }
}
