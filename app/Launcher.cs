// Starting the app from a game launcher (RecompLauncher, Quiver) or a script, without its window:
//   --prepare --game <disc image> [--data <folder>] [--textures <.zip>]
//                                                     installs the game, or updates it, and prints "progress 0.4 What is happening" lines;
//                                                     with a texture pack, adds its HD textures afterwards
//   --play [--game <disc image>] [--data <folder>]    starts the installed game and ends when it does
//   --bundle <folder>                                 downloads what the portable release brings along (used by app/package.sh)
// recomplauncher.json in the top folder tells the launchers about it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace Ben10
{
    static class Launcher
    {
        // Exit codes, explained to the player in recomplauncher.json. 1 is anything else.
        const int WrongUse = 2, WrongCopy = 20, NotInstalled = 21, DiscGone = 22, WrongTextures = 23;

        // The folder a launcher gives the game for everything it writes, or null when none started this.
        public static string Data
        {
            get { string folder = Environment.GetEnvironmentVariable("RECOMPLAUNCHER_DATA"); return string.IsNullOrEmpty(folder) ? null : Path.GetFullPath(folder); }
        }

        static TextWriter output;

        // The exit code, or null when the app's window was asked for.
        public static int? Run(string[] args)
        {
            string mode = null, disc = null, folder = Data ?? Path.GetDirectoryName(typeof(Launcher).Assembly.Location), bundle = null, textures = null;
            output = TextWriter.Synchronized(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
            for (int i = 0; i < args.Length; i++)
            {
                string name = args[i], value = null;
                int equals = name.IndexOf('=');
                if (equals > 0) { value = name.Substring(equals + 1); name = name.Substring(0, equals); }
                if (name == "--prepare" || name == "--play") { mode = name; continue; }
                if (name != "--game" && name != "--data" && name != "--bundle" && name != "--textures") { if (mode == null) continue; return Fail(WrongUse, "Unknown option: " + name); }
                if (value == null && i + 1 < args.Length) value = args[++i];
                if (string.IsNullOrEmpty(value)) return Fail(WrongUse, name + " needs a path.");
                if (name == "--game") disc = value; else if (name == "--data") folder = value; else if (name == "--textures") textures = value; else { mode = name; bundle = value; }
            }
            if (mode == null) return null;
            try
            {
                if (mode == "--bundle") { Installer.MakeBundle(bundle); return 0; }
                var game = new Game(folder);
                if (mode == "--play") return Play(game, disc);
                int code = Prepare(game, disc, textures == null ? 1 : 0.9);
                return code != 0 || textures == null ? code : AddTextures(game, textures);
            }
            catch (WrongDisc e) { return Refuse(e.Message); }
            catch (SetupError e) { return Fail(1, e.Message.Replace("Press Try again", "Try again")); }
            catch (Exception e) { return Fail(1, "Something went wrong: " + e.Message); }
        }

        static int Fail(int code, string reason) { output.WriteLine(reason); return code; }
        static int Refuse(string reason) { output.WriteLine("wrong-input game " + reason); return WrongCopy; }

        // The game is complete by now, so a pack that cannot be used costs the player nothing else.
        static int AddTextures(Game game, string zip)
        {
            string shown = null;
            try
            {
                Textures.Install(game, zip, CancellationToken.None, delegate(double at)
                {
                    string line = "progress " + (0.9 + 0.09 * at).ToString("0.000", CultureInfo.InvariantCulture) + " Adding the HD textures";
                    if (line != shown) output.WriteLine(shown = line);
                });
            }
            catch (WrongPack e) { output.WriteLine("wrong-input textures " + e.Message); return WrongTextures; }
            output.WriteLine("progress 1 " + (shown == null ? "Already built" : "Ready to play"));
            return 0;
        }

        // `end` is where the progress of this part ends.
        static int Prepare(Game game, string disc, double end)
        {
            output.WriteLine("progress 0.01 Checking your copy");
            if (disc == null)
            {
                disc = game.DiscPath;
                if (disc == "") return Fail(DiscGone, "Your disc image of the game is needed.");
            }
            string wrong = Disc.Problem(disc);
            if (wrong != null) return Refuse(wrong);
            if (game.Installed && Installer.UpToDate(game))
            {
                TakeDisc(game, disc);
                if (File.Exists(game.DiscPath)) { if (end == 1) output.WriteLine("progress 1 Already built"); return 0; }
            }
            if (game.Root.Length > 144) return Fail(1, "The game's folder has a path that is too long (" + game.Root.Length + " letters, and 144 is the most). Move the game to a folder with a shorter one.");
            long needed = Installer.NeededBytes(disc);
            if (!File.Exists(game.Runner) && new DriveInfo(Path.GetPathRoot(game.Root)).AvailableFreeSpace < needed)
                return Fail(1, "The game's drive needs at least " + (needed >> 30) + " GB of free space.");

            string shown = null;
            Native.StayAwake(true);
            new Installer(game, disc, CancellationToken.None, delegate(double at, string text)
            {
                // above the number of the check, so that the launcher sees a build
                string line = "progress " + (0.02 + (end - 0.03) * at).ToString("0.000", CultureInfo.InvariantCulture) + " " + text;
                if (line == shown) return;
                shown = line;
                output.WriteLine(line);
            }).Run();
            if (end == 1) output.WriteLine("progress 1 Ready to play");
            return 0;
        }

        static int Play(Game game, string disc)
        {
            if (!game.Installed) return Fail(NotInstalled, "The game is not built yet.");
            if (disc != null) TakeDisc(game, disc);
            if (!File.Exists(game.DiscPath)) return Fail(DiscGone, "Your disc image is not where it was: " + game.DiscPath);
            bool fullScreen = Environment.GetEnvironmentVariable("RECOMPLAUNCHER_MODE") == "bigpicture";
            using (var drive = new ShortDrive(game.Root))
            using (var job = new Job())   // the launcher's Stop ends this app, and the game with it
            using (Process process = game.Play(drive, fullScreen))
            {
                job.Add(process);
                process.WaitForExit();
                return process.ExitCode;
            }
        }

        // The player's file may have moved since. A game that has the disc image in its own folder does not need it.
        static void TakeDisc(Game game, string disc)
        {
            if (File.Exists(game.LinkedDisc) || Disc.Packed(disc) || Disc.Problem(disc) != null) return;
            disc = Path.GetFullPath(disc);
            if (disc != game.DiscPath) game.SetDisc(disc);
        }
    }
}
