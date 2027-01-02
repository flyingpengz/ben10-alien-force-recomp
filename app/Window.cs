// The app's window: choose the disc image, watch the installation, play.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Ben 10: Alien Force for PC (unofficial)")]
[assembly: AssemblyProduct("Ben 10: Alien Force for PC (unofficial)")]
[assembly: AssemblyVersion("0.3.1.0")]

namespace Ben10
{
    class Window : Form
    {
        static readonly Color Back = Color.FromArgb(24, 28, 26), Field = Color.FromArgb(40, 46, 43), Green = Color.FromArgb(120, 220, 60), Soft = Color.FromArgb(175, 185, 180);
        const string DefaultFolder = @"C:\Games\Ben 10 Alien Force";

        readonly Panel setup = new Panel(), working = new Panel(), ready = new Panel();
        readonly TextBox iso = new TextBox(), folder = new TextBox();
        readonly Label problem = new Label(), stage = new Label(), percent = new Label(), where = new Label();
        readonly CheckBox shortcut = new CheckBox(), hd = new CheckBox();
        readonly ComboBox icons = new ComboBox();
        readonly ProgressBar bar = new ProgressBar();
        readonly Button install, cancelButton, play, pack;
        CancellationTokenSource stop;
        Game game;

        Window()
        {
            Text = "Ben 10: Alien Force";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = new Font("Segoe UI", 10f);
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(600, 460);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Back; ForeColor = Color.White;

            foreach (Panel p in new[] { setup, working, ready }) { p.Dock = DockStyle.Fill; p.Visible = false; Controls.Add(p); }

            // 1. Choose
            Put(setup, Title("Install Ben 10: Alien Force"), 30, 22, 540, 36);
            Put(setup, Note("You need a disc image (.iso or .chd) made from your own copy of the US PS2 version. The app gets the rest, about 380 MB, and builds the game on your PC."), 30, 62, 540, 44);
            Put(setup, Caption("Your disc image"), 30, 118, 300, 22);
            Put(setup, iso, 30, 142, 420, 28); Put(setup, Small("Browse...", PickIso), 460, 141, 110, 29);
            Put(setup, Caption("Install to"), 30, 182, 300, 22);
            Put(setup, folder, 30, 206, 420, 28); Put(setup, Small("Change...", PickFolder), 460, 205, 110, 29);
            shortcut.Text = "Put a shortcut on the desktop"; shortcut.Checked = true;
            Put(setup, shortcut, 30, 246, 400, 26);
            problem.ForeColor = Color.FromArgb(255, 150, 110);
            Put(setup, problem, 30, 278, 540, 46);
            install = Big("Install", delegate { Begin(); });
            Put(setup, install, 390, 334, 180, 44);
            foreach (TextBox box in new[] { iso, folder }) { box.BackColor = Field; box.ForeColor = Color.White; box.BorderStyle = BorderStyle.FixedSingle; }
            iso.AccessibleName = "Disc image"; folder.AccessibleName = "Install folder";
            iso.ReadOnly = folder.ReadOnly = true;
            folder.Text = DefaultFolder;

            // 2. Install
            Put(working, Title("Installing"), 30, 22, 540, 36);
            Put(working, Note("This takes a few minutes, longer on a slower PC. Your PC will be busy meanwhile. You can leave this window in the background."), 30, 62, 540, 44);
            Put(working, stage, 30, 150, 440, 26);
            percent.TextAlign = ContentAlignment.TopRight;
            Put(working, percent, 480, 150, 90, 26);
            bar.Maximum = 1000; bar.Style = ProgressBarStyle.Continuous;
            Put(working, bar, 30, 180, 540, 22);
            cancelButton = Small("Cancel", delegate { AskCancel(); });
            Put(working, cancelButton, 460, 344, 110, 32);

            // 3. Play
            Put(ready, Title("Ready to play"), 30, 22, 540, 36);
            play = Big("Play", delegate { Play(); });
            Put(ready, play, 30, 72, 220, 56);
            Put(ready, Note("The first time, the game says the memory card is unformatted. Choose Format, and you can save.\r\n\r\n" +
                "F1 opens the menu for keys, controller and picture. F11 is full screen.\r\n\r\n" +
                "For the full 120 FPS, set your monitor to 120 Hz or more in the Windows display settings."), 30, 232, 540, 124);
            hd.Text = "HD textures";
            hd.CheckedChanged += delegate { if (!filling) Choose(delegate(Options o) { o.HdTextures = hd.Checked; }); };
            Put(ready, hd, 30, 147, 130, 26);
            pack = Small("Choose pack...", delegate { PickPack(); });
            Put(ready, pack, 170, 145, 170, 29);
            var get = new LinkLabel { Text = "Where to get it", LinkColor = Green, ActiveLinkColor = Color.White };
            get.LinkClicked += delegate { Process.Start(Textures.PackPage); };
            Put(ready, get, 354, 150, 200, 24);
            Put(ready, Caption("Button icons"), 30, 188, 130, 24);
            icons.DropDownStyle = ComboBoxStyle.DropDownList; icons.FlatStyle = FlatStyle.Flat; icons.BackColor = Field; icons.ForeColor = Color.White;
            icons.AccessibleName = "Button icons";
            icons.Items.AddRange(new object[] { "Match my controller", "Xbox", "PlayStation" });
            icons.SelectedIndexChanged += delegate { if (!filling) Choose(delegate(Options o) { o.Buttons = IconNames[icons.SelectedIndex]; }); };
            Put(ready, icons, 170, 185, 170, 28);
            Put(ready, where, 30, 366, 540, 38); where.ForeColor = Soft;
            Put(ready, Small("Open folder", delegate { Process.Start("explorer.exe", "\"" + game.Root + "\""); }), 30, 408, 120, 32);

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (stop == null || e.CloseReason == CloseReason.WindowsShutDown) return;
                if (AskCancel()) return;
                e.Cancel = true;
                closeAfterCancel = stop.IsCancellationRequested;
            };
        }

        // Pieces of the window
        static void Put(Control parent, Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); parent.Controls.Add(c); }
        static Label Title(string t) { return new Label { Text = t, Font = new Font("Segoe UI Semibold", 16f), ForeColor = Green }; }
        static Label Note(string t) { return new Label { Text = t, ForeColor = Soft }; }
        static Label Caption(string t) { return new Label { Text = t }; }
        static Button Small(string t, EventHandler click)
        {
            var b = new Button { Text = t, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = Color.White };
            b.FlatAppearance.BorderColor = Color.FromArgb(90, 100, 95);
            b.Click += click;
            return b;
        }
        static Button Big(string t, EventHandler click)
        {
            Button b = Small(t, click);
            b.Font = new Font("Segoe UI Semibold", 13f); b.BackColor = Green; b.ForeColor = Color.Black;
            return b;
        }
        void Show(Panel page) { foreach (Panel p in new[] { setup, working, ready }) p.Visible = p == page; }
        void ShowReady() { where.Text = "Installed in " + game.Root; ShowOptions(); Show(ready); play.Focus(); }

        // HD textures and button icons. They count from the next start of the game.
        static readonly string[] IconNames = { "auto", "xbox", "playstation" };
        bool filling;
        void ShowOptions()
        {
            filling = true;
            var options = new Options(game);
            bool there = Textures.HasPack(game);
            hd.Enabled = there; hd.Checked = there && options.HdTextures;
            pack.Text = there ? "Change pack..." : "Choose pack...";
            icons.SelectedIndex = Math.Max(0, Array.IndexOf(IconNames, options.Buttons));
            filling = false;
        }

        void Choose(Action<Options> change)
        {
            if (game == null) return;   // no game on this page yet
            try { change(new Options(game)); }
            catch (Exception e) { MessageBox.Show(this, "The choice could not be saved: " + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void PickPack()
        {
            string zip;
            using (var d = new OpenFileDialog { Title = "Choose the .zip of an HD texture pack for the US version", Filter = "Texture pack (*.zip)|*.zip" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                zip = d.FileName;
            }
            play.Enabled = pack.Enabled = hd.Enabled = false;
            pack.Text = "Adding...";
            int shown = -1;
            var thread = new Thread(delegate()
            {
                string failed = null;
                try
                {
                    Textures.Install(game, zip, CancellationToken.None, delegate(double at)
                    {
                        int now = (int)(at * 100);
                        if (now == shown) return;
                        shown = now;
                        BeginInvoke((Action)delegate { pack.Text = "Adding... " + now + "%"; });
                    });
                    new Options(game).HdTextures = true;
                }
                catch (SetupError e) { failed = e.Message; }
                catch (Exception e) { failed = "Something went wrong: " + e.Message; }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        play.Enabled = pack.Enabled = true;
                        ShowOptions();
                        if (failed != null) MessageBox.Show(this, failed, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    });
                }
                catch (InvalidOperationException) { }   // the window was closed meanwhile
            });
            thread.IsBackground = true;
            thread.Start();
        }

        void PickIso(object sender, EventArgs e)
        {
            string file = AskForIso();
            if (file != null) { iso.Text = file; problem.Text = ""; }
        }

        // The chosen file, or null. A wrong disc image is refused here, before anything is downloaded.
        string AskForIso()
        {
            using (var d = new OpenFileDialog { Title = "Choose your Ben 10: Alien Force disc image", Filter = "Disc image (*.iso, *.chd)|*.iso;*.chd" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return null;
                string wrong = Disc.Problem(d.FileName);
                if (wrong == null) return d.FileName;
                MessageBox.Show(this, wrong, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }

        void PickFolder(object sender, EventArgs e)
        {
            using (var d = new FolderBrowserDialog { Description = "The game gets its own folder inside the one you choose." })
                if (d.ShowDialog(this) == DialogResult.OK) { folder.Text = Path.Combine(d.SelectedPath, "Ben 10 Alien Force"); problem.Text = ""; }
        }

        string WhatIsMissing()
        {
            if (iso.Text == "") return "Choose your disc image first.";
            string wrong = Disc.Problem(iso.Text);
            if (wrong != null) return wrong;
            // Beyond this, files in the game's folder would pass the 260 letters that File Explorer can handle
            if (folder.Text.Length > 144) return "The install folder's path is too long (" + folder.Text.Length + " letters, and 144 is the most). Choose a shorter one.";
            if (!Regex.IsMatch(folder.Text, @"^[A-Za-z]:\\")) return "Choose a folder on a drive of this PC.";
            if (Environment.OSVersion.Platform != PlatformID.Win32NT || !Environment.Is64BitOperatingSystem || WindowsBuild() < 18362)
                return "This needs a 64-bit Windows 10 (version 1903 or later) or Windows 11.";
            try
            {
                Directory.CreateDirectory(folder.Text);
                string probe = Path.Combine(folder.Text, "write-test.tmp");
                File.WriteAllText(probe, ""); File.Delete(probe);
                if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder.Text))).AvailableFreeSpace < Installer.NeededBytes(iso.Text))
                    return "That drive needs at least " + (Installer.NeededBytes(iso.Text) >> 30) + " GB of free space.";
            }
            catch (Exception e) { return "The game cannot be installed there (" + e.Message.TrimEnd('.') + "). Choose another folder."; }
            return null;
        }

        static int WindowsBuild()
        {
            object build = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0");
            int n; return int.TryParse(build as string, out n) ? n : 0;
        }

        void Begin()
        {
            problem.Text = WhatIsMissing() ?? "";
            if (problem.Text != "") return;
            game = new Game(folder.Text);
            if (game.Installed && Installer.UpToDate(game)) { ShowReady(); return; }

            stage.Text = "Starting"; percent.Text = ""; bar.Value = 0; cancelButton.Enabled = true;
            Show(working);
            stop = new CancellationTokenSource();
            string image = iso.Text;
            bool wantShortcut = shortcut.Checked;
            int shown = -1; string shownText = null;
            var installer = new Installer(game, image, stop.Token, delegate(double at, string text)
            {
                int now = (int)(at * 1000);
                if (now == shown && text == shownText) return;
                shown = now; shownText = text;
                BeginInvoke((Action)delegate { bar.Value = Math.Min(1000, now); stage.Text = text; percent.Text = now / 10 + "%"; });
            });
            var thread = new Thread(delegate()
            {
                string failed = null;
                try { installer.Run(); }
                catch (OperationCanceledException) { failed = "The installation was cancelled. Press Install to go on where it stopped."; }
                catch (SetupError e) { failed = e.Message; }
                catch (Exception e) { failed = "Something went wrong: " + e.Message + " Press Try again."; }
                BeginInvoke((Action)delegate { Finish(failed, wantShortcut); });
            });
            thread.IsBackground = true;
            thread.Start();
            Native.StayAwake(true);
        }

        void Finish(string failed, bool wantShortcut)
        {
            Native.StayAwake(false);
            bool closing = stop.IsCancellationRequested && closeAfterCancel;
            stop = null;
            if (closing) { Close(); return; }
            if (failed != null)
            {
                problem.Text = failed;
                install.Text = "Try again";
                Show(setup);
                return;
            }
            if (Launcher.Data != null) { ShowReady(); return; }
            try { game.TakeSavesFrom(new Game(DefaultFolder)); }
            catch (Exception e) { MessageBox.Show(this, "The game is installed, but your saves from " + DefaultFolder + " could not be copied: " + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information); }
            try
            {
                string app = Path.Combine(game.Root, Game.AppFile);
                if (!string.Equals(app, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) File.Copy(Application.ExecutablePath, app, true);
                if (wantShortcut) MakeShortcut(app);
            }
            catch (Exception e)
            {
                MessageBox.Show(this, "The game is installed, but the shortcut could not be made: " + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            ShowReady();
            Native.FlashWindow(Handle, true);
        }

        bool closeAfterCancel;
        bool AskCancel()
        {
            if (stop == null) return true;
            if (MessageBox.Show(this, "Stop the installation? You can go on later where it stopped.", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            if (stop == null) return true;   // it finished while the question was open
            cancelButton.Enabled = false; stage.Text = "Stopping";
            stop.Cancel();
            return false;   // the window goes back to the first page when everything has ended
        }

        static void MakeShortcut(string app)
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Ben 10 Alien Force.lnk"));
            link.TargetPath = app;
            link.WorkingDirectory = Path.GetDirectoryName(app);
            link.Save();
        }

        void Play()
        {
            if (!File.Exists(game.DiscPath))
            {
                MessageBox.Show(this, "Your disc image is not where it was. Please show the app where it is now.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                string file = AskForIso();
                if (file == null) return;
                game.SetDisc(file);
            }
            play.Enabled = pack.Enabled = false; play.Text = "Playing";
            Process process;
            ShortDrive drive = null;
            try { drive = new ShortDrive(game.Root); process = game.Play(drive); }
            catch (Exception e)
            {
                if (drive != null) drive.Dispose();
                play.Enabled = pack.Enabled = true; play.Text = "Play";
                MessageBox.Show(this, "The game could not be started: " + e.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            WindowState = FormWindowState.Minimized;
            process.EnableRaisingEvents = true;
            process.Exited += delegate
            {
                int code = process.ExitCode;
                drive.Dispose();   // when this window is closed first, the letter stays until the next sign-out: the game still needs it
                try { BeginInvoke((Action)delegate { Played(code); }); } catch (InvalidOperationException) { }   // the window was closed meanwhile
            };
        }

        void Played(int code)
        {
            play.Enabled = pack.Enabled = true; play.Text = "Play";
            WindowState = FormWindowState.Normal;
            if (code != 0)
                MessageBox.Show(this, "The game stopped with an error. What it said is in the newest file in\r\n" + Path.Combine(game.Folder, "logs"), Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        [STAThread]
        static int Main(string[] args)
        {
            int? code = Launcher.Run(args);
            if (code != null) return code.Value;
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var window = new Window();
            // Started from the folder of an installed game: straight to Play. A downloaded copy always offers to install, also to update or to use another folder.
            var here = new Game(Launcher.Data ?? Path.GetDirectoryName(Application.ExecutablePath));
            if (Launcher.Data != null)   // a game launcher looks after the folder, the shortcut and the saves
            {
                window.folder.Text = Launcher.Data;
                window.shortcut.Checked = window.shortcut.Visible = false;
            }
            if (here.Installed) { window.game = here; window.ShowReady(); } else window.Show(window.setup);
            Application.Run(window);
            return 0;
        }
    }

    static class Native
    {
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool FlashWindow(IntPtr window, bool invert);
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        // Keeps the PC from going to sleep during the installation
        public static void StayAwake(bool on) { SetThreadExecutionState(on ? 0x80000001u : 0x80000000u); }
    }
}
