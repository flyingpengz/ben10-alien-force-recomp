// The Windows app: pick your disc image, press Install, then Play.
// It does what setup.ps1 does for the 120 FPS widescreen version, without Git, PowerShell or a command window.
// Written for the C# compiler that is part of Windows (C# 5, .NET Framework 4), so the app is one small file that needs nothing installed.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Ben10
{
    // An error whose text is meant for the player.
    class SetupError : Exception
    {
        public SetupError(string message) : base(message) { }
        public SetupError(string message, Exception inner) : base(message, inner) { }
    }

    class Tool
    {
        public string Name, Url, Sha256, Top, Probe;
        public long Size;
        public string File { get { return Url.Substring(Url.LastIndexOf('/') + 1); } }
    }

    static class Disc
    {
        const int Sector = 2048;
        public const uint WantedCrc = 0xDB2DE310;

        // Null when this is the disc image the patches were made for, otherwise what is wrong with it.
        public static string Problem(string path)
        {
            if (!File.Exists(path)) return "That file is not there any more.";
            if (Packed(path)) return null;
            try
            {
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] volume = Read(f, 16L * Sector, Sector);
                    if (volume == null || Encoding.ASCII.GetString(volume, 1, 5) != "CD001")
                        return "This is not a disc image in the .iso or .chd format.";
                    // the root folder: its first sector and its length are in the volume descriptor
                    long at = BitConverter.ToUInt32(volume, 156 + 2);
                    int length = (int)Math.Min(BitConverter.ToUInt32(volume, 156 + 10), 1u << 20);
                    byte[] folder = Read(f, at * Sector, length);
                    if (folder == null) return "The disc image is damaged or incomplete.";
                    for (int i = 0; i < folder.Length; )
                    {
                        int size = folder[i];
                        if (size == 0) { i = (i / Sector + 1) * Sector; continue; }
                        if (i + size > folder.Length || i + 33 + folder[i + 32] > folder.Length) break;
                        string name = Encoding.ASCII.GetString(folder, i + 33, folder[i + 32]);
                        if (name.StartsWith("SLUS_218.15", StringComparison.OrdinalIgnoreCase))
                        {
                            byte[] program = Read(f, (long)BitConverter.ToUInt32(folder, i + 2) * Sector, (int)Math.Min(BitConverter.ToUInt32(folder, i + 10), 64u << 20));
                            if (program == null) return "The disc image is damaged or incomplete.";
                            uint crc = 0;
                            for (int w = 0; w + 4 <= program.Length; w += 4) crc ^= BitConverter.ToUInt32(program, w);
                            return crc == WantedCrc ? null : "This disc image has a changed or damaged copy of the game. An unmodified one is needed.";
                        }
                        i += size;
                    }
                    return "This is not the US version of Ben 10: Alien Force for the PS2 (SLUS-21815). Other versions and games do not work.";
                }
            }
            catch (IOException e) { return "The file cannot be read: " + e.Message; }
            catch (UnauthorizedAccessException) { return "Windows does not allow reading that file."; }
        }

        // A .chd is compressed: which game it holds shows once the installation has unpacked it.
        public static bool Packed(string path)
        {
            try
            {
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] start = Read(f, 0, 8);
                    return start != null && Encoding.ASCII.GetString(start) == "MComprHD";
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        static byte[] Read(FileStream f, long at, int length)
        {
            var data = new byte[length];
            f.Position = at;
            for (int have = 0; have < length; )
            {
                int got = f.Read(data, have, length - have);
                if (got == 0) return null;
                have += got;
            }
            return data;
        }
    }

    // The disc image is not the right game. Its text is meant for the player too.
    class WrongDisc : SetupError { public WrongDisc(string message) : base(message) { } }

    // The installed game: where its files are and how it is started.
    class Game
    {
        public const string Name = "ben10-120-wide";
        public const string AppFile = "Ben 10 Alien Force.exe";
        public readonly string Root;
        public Game(string root) { Root = Path.GetFullPath(root); }
        public string Engine { get { return Path.Combine(Root, "engine"); } }
        public string Folder { get { return Path.Combine(Engine, "games", Name); } }
        public string Runner { get { return Path.Combine(Engine, "build", "native-" + Name, "ps2run.exe"); } }
        public string LinkedDisc { get { return Path.Combine(Folder, "disc.iso"); } }
        string DiscNote { get { return Path.Combine(Root, "disc-image.txt"); } }
        // written last, so it is only there when everything before it worked
        public bool Installed { get { return File.Exists(DiscNote) && File.Exists(Runner); } }

        public string Card { get { return Path.Combine(Folder, "ben10.ps2"); } }

        // The game's own saves and the key settings of another copy, for a player who installs it again in another folder.
        public void TakeSavesFrom(Game other)
        {
            if (string.Equals(other.Root.TrimEnd('\\'), Root.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) || File.Exists(Card) || !File.Exists(other.Card)) return;
            File.Copy(other.Card, Card);
            string keys = Path.Combine(other.Folder, "keys.ini");
            if (File.Exists(keys)) File.Copy(keys, Path.Combine(Folder, "keys.ini"), true);
        }

        public void SetDisc(string iso) { File.WriteAllText(DiscNote, iso, new UTF8Encoding(false)); }

        // On the same drive the build links the disc image into the game's folder; on another drive the game reads the player's file.
        public string DiscPath
        {
            get
            {
                if (File.Exists(LinkedDisc)) return LinkedDisc;
                return File.Exists(DiscNote) ? File.ReadAllText(DiscNote).Trim() : "";
            }
        }

        // `drive` is the short name for the game's folder, see ShortDrive.
        public Process Play(ShortDrive drive, bool fullScreen = false)
        {
            Game work = new Game(drive.Path);
            string disc = DiscPath.StartsWith(Engine, StringComparison.OrdinalIgnoreCase) ? "games/" + Name + "/disc.iso" : DiscPath;
            string g = "games/" + Name;
            var start = new ProcessStartInfo(work.Runner,
                g + "/patched/SLUS_218.15 --disc \"" + disc + "\" " + (fullScreen ? "--fullscreen" : "--window") + " --game-dir " + g + " --memcard " + g + "/ben10.ps2" +
                " --widescreen --refresh 120 --patches " + g + "/patches.txt");
            start.WorkingDirectory = work.Engine;
            start.UseShellExecute = false;
            start.EnvironmentVariables["PS2_GS_API"] = "d3d12";
            string textures = Textures.Folder(work);
            if (textures != null) start.EnvironmentVariables["PS2_TEX_PACK"] = textures;
            return Process.Start(start);
        }
    }

    // The build tools stop working when a path passes 260 letters, and some stumble over characters such as an apostrophe. A folder that is
    // long or has such characters gets a spare drive letter for as long as it is used, so that every tool sees X:\engine\... instead.
    // Windows keeps the letter for this user only, without administrator rights, and forgets it at the next sign-out at the latest.
    class ShortDrive : IDisposable
    {
        const uint Remove = 2, ExactMatch = 4, NoBroadcast = 8;
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DefineDosDevice(uint flags, string device, string target);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint QueryDosDevice(string device, StringBuilder target, int size);

        readonly string folder;
        string letter;   // "X:", or null when the folder is used as it is
        public string Path { get { return letter == null ? folder : letter + "\\"; } }
        public bool Used { get { return letter != null; } }

        public ShortDrive(string folder)
        {
            this.folder = System.IO.Path.GetFullPath(folder).TrimEnd('\\');
            if (this.folder.Length <= 80 && Regex.IsMatch(this.folder, @"^[A-Za-z]:\\[A-Za-z0-9 ._()\\-]+$")) return;
            for (char c = 'Z'; c > 'C'; c--)   // left behind by a run that was ended from outside
            {
                var target = new StringBuilder(1024);
                if (QueryDosDevice(c + ":", target, target.Capacity) == 0 || !string.Equals(target.ToString(), @"\??\" + this.folder, StringComparison.OrdinalIgnoreCase)) continue;
                letter = c + ":";
                return;
            }
            string taken = string.Join("", Environment.GetLogicalDrives()).ToUpperInvariant();
            for (char c = 'Z'; c > 'C'; c--)
            {
                if (taken.IndexOf(c) >= 0 || QueryDosDevice(c + ":", new StringBuilder(1024), 1024) != 0) continue;
                if (!DefineDosDevice(NoBroadcast, c + ":", this.folder)) continue;
                letter = c + ":";
                return;
            }
            throw new SetupError("This folder's path is long or has special characters, which needs a free drive letter, and there is none.");
        }

        public void Dispose()
        {
            if (letter != null) DefineDosDevice(Remove | ExactMatch | NoBroadcast, letter, folder);
            letter = null;
        }
    }

    class Installer
    {
        // The engine version the patches were made for
        const string Commit = "8e7b63b14a41a3b0996bb54e551362510e2cef4e";
        const string EngineUrl = "https://github.com/exoteric33/ps2-native-recomp/archive/" + Commit + ".zip";
        // Free space for a new installation; an unpacked .chd stays in the game's folder
        public static long NeededBytes(string iso) { return (Disc.Packed(iso) ? 8L : 4L) << 30; }

        // The same files, with the same checksums, as the engine's own scripts/portable.ps1
        static readonly Tool[] Tools = {
            new Tool { Name = "mingit", Url = "https://github.com/git-for-windows/git/releases/download/v2.56.0.windows.2/MinGit-2.56.0.2-64-bit.zip",
                Sha256 = "da35e72aa21c005a5a0d298cfbae110bc1609a815730ea0dde84b01a1b3cd3be", Size = 39806486, Top = "", Probe = @"usr\bin\sh.exe" },
            new Tool { Name = "ninja", Url = "https://github.com/ninja-build/ninja/releases/download/v1.13.2/ninja-win.zip",
                Sha256 = "07fc8261b42b20e71d1720b39068c2e14ffcee6396b76fb7a795fb460b78dc65", Size = 291570, Top = "", Probe = "ninja.exe" },
            new Tool { Name = "python", Url = "https://www.python.org/ftp/python/3.13.16/python-3.13.16-embed-amd64.zip",
                Sha256 = "97dae5274cc54867065e8d5a3226e48c35017ed332a0fdb0e27d5b5821961297", Size = 11439094, Top = "", Probe = "python.exe" },
            new Tool { Name = "busybox", Url = "https://frippery.org/files/busybox/busybox-w64u-FRP-6075-g169694ebd.exe",
                Sha256 = "6e263d154d8548d1eb936f65d1d8312c80df31c45974e48d6335e4dcc0f4f34c", Size = 675840, Top = "", Probe = "busybox.exe" },
            new Tool { Name = "cmake", Url = "https://github.com/Kitware/CMake/releases/download/v4.4.4/cmake-4.4.4-windows-x86_64.zip",
                Sha256 = "bace36e94b31c68ab6fa295f26dfa11219e0701cf7c94b0284a7d1cb13dac536", Size = 54400562, Top = "cmake-4.4.4-windows-x86_64", Probe = @"bin\cmake.exe" },
            new Tool { Name = "llvm-mingw", Url = "https://github.com/mstorsjo/llvm-mingw/releases/download/20260908/llvm-mingw-20260908-ucrt-x86_64.zip",
                Sha256 = "1bcf74d06b724aeecaa6412ca85f5b26fb1da770e7cdcefa9263c9c5c3ad34b6", Size = 190677197, Top = "llvm-mingw-20260908-ucrt-x86_64", Probe = @"bin\clang++.exe" },
        };
        // Libraries that the engine's setup downloads, with the checksums from its scripts. It takes them from its downloads folder when they are there.
        static readonly Tool[] Libraries = {
            new Tool { Name = "sdl2", Url = "https://github.com/libsdl-org/SDL/releases/download/release-2.32.10/SDL2-devel-2.32.10-mingw.zip",
                Sha256 = "f15cff5fca62ec9381a016ef1d42a95c638cd72d2f226ba5781c76fe43dbd1ac", Size = 14260563 },
            new Tool { Name = "wgpu-native", Url = "https://github.com/gfx-rs/wgpu-native/releases/download/v29.0.1.1/wgpu-windows-x86_64-gnu-release.zip",
                Sha256 = "d471e3614733c1d4ddd61bfd19868356477d0d37bf531bf8c6cb64a7f579bd2a", Size = 15532029 },
        };
        // The portable download brings the engine, the tools and the libraries in this folder next to the app, so they are not downloaded.
        static readonly string Bundle = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "bundle");
        const string EngineFile = "ps2-native-recomp-" + Commit + ".zip";
        static string Bundled(string file) { string path = Path.Combine(Bundle, file); return File.Exists(path) ? path : null; }

        // MinGit lacks these small commands; BusyBox is all of them, told apart by its file name
        static readonly string[] Applets = { "ln", "realpath", "sha256sum", "sha1sum", "md5sum", "cksum", "sleep", "tee", "stat", "seq", "nproc" };

        readonly Game game;   // the folder as the player knows it
        Game work;            // the same folder under its short name
        string iso;
        string portable;
        readonly CancellationToken cancel;
        readonly Action<double, string> progress;   // 0 to 1, and what is happening
        StreamWriter log;
        static readonly string[] EnginePatches = { "refresh-120.patch", "faster.patch" };
        static readonly string[] GamePatches = { "ben10-120fps.pnach", "ben10-widescreen-2d.pnach", "settings-fast.ini" };

        // Whether an installed game was built with the changes this version of the app brings. If not, installing again updates it and keeps the saves.
        public static bool UpToDate(Game game)
        {
            string patched = Path.Combine(game.Engine, ".ben10-patched");
            if (!File.Exists(patched) || File.ReadAllText(patched) != EngineStamp()) return false;
            foreach (string[] names in new[] { EnginePatches, GamePatches })
                foreach (string name in names)
                {
                    string file = Path.Combine(game.Root, "patches", name);
                    if (!File.Exists(file) || !Same(File.ReadAllBytes(file), Resource(name))) return false;
                }
            return true;
        }
        static bool Same(byte[] a, byte[] b) { return a.Length == b.Length && Convert.ToBase64String(a) == Convert.ToBase64String(b); }

        // What the engine's source files were last made from
        static string EngineStamp()
        {
            var all = new List<byte>();
            foreach (string name in EnginePatches) all.AddRange(Resource(name));
            using (var sha = SHA256.Create()) return Commit + " " + BitConverter.ToString(sha.ComputeHash(all.ToArray())).Replace("-", "");
        }

        public string LogPath { get { return Path.Combine(game.Root, "install-log.txt"); } }

        public Installer(Game game, string iso, CancellationToken cancel, Action<double, string> progress)
        {
            this.game = game; this.iso = Path.GetFullPath(iso); this.cancel = cancel; this.progress = progress;
        }

        public void Run()
        {
            Directory.CreateDirectory(game.Root);
            using (log = new StreamWriter(LogPath, false, new UTF8Encoding(false)))
            {
                log.AutoFlush = true;
                try
                {
                    using (var drive = new ShortDrive(game.Root))
                    {
                        work = new Game(drive.Path);
                        portable = Path.Combine(work.Engine, "tools", "portable");
                        if (drive.Used) Say(drive.Path + " stands for " + game.Root);
                        Steps();
                        if (drive.Used) DropDeepFiles();
                    }
                    game.SetDisc(File.Exists(game.LinkedDisc) ? game.LinkedDisc : iso);
                }
                catch (Exception e) { lock (log) log.WriteLine(e); throw; }
            }
        }

        void Steps()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            string patched = Path.Combine(work.Engine, ".ben10-patched");
            progress(0, "Getting ready");
            // Without the marker the source files are laid out afresh, so a stopped install never leaves half-patched ones
            bool fresh = !File.Exists(patched) || File.ReadAllText(patched) != EngineStamp();
            File.Delete(Path.Combine(work.Root, "disc-image.txt"));   // not installed until the end is reached
            if (fresh)
            {
                Directory.CreateDirectory(work.Engine);
                File.Delete(patched);
                string bundled = Bundled(EngineFile), zip = bundled ?? Path.Combine(work.Root, "engine.zip");
                if (bundled == null)
                {
                    File.Delete(zip);
                    Download(EngineUrl, zip, 0, 0, 0.01, "Downloading the engine");
                }
                Unzip(zip, work.Engine, "ps2-native-recomp-" + Commit, 0.01, 0.02, "Unpacking the engine");
                if (bundled == null) File.Delete(zip);
            }

            long total = 0, done = 0;
            foreach (Tool t in Tools) total += t.Size;
            foreach (Tool t in Tools)
            {
                InstallTool(t, 0.02 + 0.33 * done / total, 0.02 + 0.33 * (done + t.Size) / total);
                done += t.Size;
            }

            foreach (Tool t in Libraries)
            {
                string bundled = Bundled(t.File), wanted = Path.Combine(work.Engine, "downloads", t.File);
                if (bundled == null || File.Exists(wanted)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(wanted));
                File.Copy(bundled, wanted);
            }

            string patches = Path.Combine(work.Root, "patches");
            Directory.CreateDirectory(patches);
            foreach (string[] names in new[] { EnginePatches, GamePatches })
                foreach (string name in names) File.WriteAllBytes(Path.Combine(patches, name), Resource(name));
            if (fresh)
            {
                progress(0.35, "Applying the 120 FPS and speed changes");
                Execute(Path.Combine(portable, @"mingit\cmd\git.exe"), "apply " + Quote(Path.Combine(patches, "refresh-120.patch")) + " " + Quote(Path.Combine(patches, "faster.patch")), null);
                File.WriteAllText(patched, EngineStamp());
            }

            if (Disc.Packed(iso)) UnpackDisc();

            progress(0.40, "Downloading the widescreen patch");
            string community = Path.Combine(work.Engine, "isos", "patches", "SLUS-21815_DB2DE310.pnach");
            if (!File.Exists(community))
                Execute(Path.Combine(portable, @"python\python.exe"), "-I -X utf8 scripts/pnach.py fetch " + Quote(iso) + " --out isos/patches", null);
            if (!File.Exists(community)) throw new SetupError("The widescreen patch could not be downloaded.");

            Build(patches, community);

            string settings = Path.Combine(work.Folder, "keys.ini");
            if (!File.Exists(settings)) File.Copy(Path.Combine(patches, "settings-fast.ini"), settings);
            if (!File.Exists(work.Runner)) throw new SetupError("The build ended without making the game.");
            progress(0.99, "Finishing");
        }

        // Makes an .iso of a .chd in the game's folder, where the build and the game look for it first.
        void UnpackDisc()
        {
            if (!File.Exists(work.LinkedDisc) || Disc.Problem(work.LinkedDisc) != null)
            {
                string bash = Path.Combine(portable, @"mingit\usr\bin\bash.exe"), tools = Path.Combine(work.Engine, @"build\tools");
                progress(0.36, "Preparing to unpack your disc image");
                // The engine's own setup, which the build would run later. It makes the fast unpacker possible.
                if (!File.Exists(Path.Combine(tools, "chdunpack.exe")))
                {
                    Execute(bash, "scripts/setup.sh --native-only", null);
                    Execute(Path.Combine(portable, @"ninja\ninja.exe"), "-C " + Quote(Slashes(tools)) + " chdunpack", null);
                }
                Directory.CreateDirectory(work.Folder);
                File.Delete(work.LinkedDisc);
                heard = delegate(string line)
                {
                    Match at = Regex.Match(line, @"^Unpacking the \.chd disc image: +(\d+) ?%");
                    if (at.Success) progress(0.36 + 0.04 * int.Parse(at.Groups[1].Value) / 100, "Unpacking your disc image");
                };
                try { Execute(Path.Combine(portable, @"python\python.exe"), "-I -X utf8 scripts/chd.py iso " + Quote(iso) + " " + Quote(work.LinkedDisc), null); }
                finally { heard = null; }
                string wrong = Disc.Problem(work.LinkedDisc);
                if (wrong != null) { File.Delete(work.LinkedDisc); throw new WrongDisc(wrong); }
            }
            iso = work.LinkedDisc;
        }

        // Puts everything the portable download brings into a folder: run with --bundle when a release is made.
        public static void MakeBundle(string folder)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            Directory.CreateDirectory(folder);
            var maker = new Installer(new Game(folder), folder, CancellationToken.None, delegate { });
            using (maker.log = new StreamWriter(Stream.Null))
            {
                maker.Download(EngineUrl, Path.Combine(folder, EngineFile), 0, 0, 1, "");
                foreach (Tool[] list in new[] { Tools, Libraries })
                    foreach (Tool t in list)
                    {
                        string file = Path.Combine(folder, t.File);
                        maker.Download(t.Url, file, t.Size, 0, 1, "");
                        if (Hash(file) != t.Sha256) throw new SetupError(t.File + " does not have the expected checksum.");
                    }
            }
        }

        // In a long folder these would leave paths of more than 260 letters behind, which File Explorer cannot delete. The build is done with them.
        void DropDeepFiles()
        {
            foreach (string folder in Directory.GetDirectories(Path.Combine(work.Engine, "build"), "renderer-native-*"))
            {
                string objects = Path.Combine(folder, "CMakeFiles");
                if (Directory.Exists(objects)) Directory.Delete(objects, true);
            }
        }

        // Manuals, the debugger's Python and libraries for other processors: not needed here, and the longest paths in the build tools
        static bool Unneeded(string name)
        {
            return Regex.IsMatch(name, "^(cmake-[^/]+/(doc|share/cmake-[^/]+/Help)|llvm-mingw-[^/]+/(python|armv7-w64-mingw32|aarch64-w64-mingw32|i686-w64-mingw32))/");
        }

        void Build(string patches, string community)
        {
            progress(0.41, "Getting ready to build");
            string arguments = "scripts/port.sh " + Game.Name + " " + Quote(Slashes(iso)) + " --native-only --no-explore" +
                " --pnach " + Quote(Slashes(Path.Combine(patches, "ben10-120fps.pnach"))) +
                " --pnach " + Quote(Slashes(Path.Combine(patches, "ben10-widescreen-2d.pnach"))) +
                " --pnach " + Quote(Slashes(community)) + " --pnach-section \"Widescreen 16:9\"";
            // The build writes its progress, "[12/345] Building ...", into a ninja.log in the folder it is working on
            var stages = new[] {
                new { Folder = "runtime-native-*", From = 0.45, To = 0.60, Text = "Building the engine" },
                new { Folder = "renderer-native-*", From = 0.60, To = 0.80, Text = "Building the graphics" },
                new { Folder = "native-" + Game.Name, From = 0.80, To = 0.98, Text = "Building the game" },
            };
            string build = Path.Combine(work.Engine, "build");
            DateTime began = DateTime.UtcNow;
            double reached = 0.41;
            Execute(Path.Combine(portable, @"mingit\usr\bin\bash.exe"), arguments, delegate
            {
                if (!Directory.Exists(build)) return;
                foreach (var s in stages)
                    foreach (string folder in Directory.GetDirectories(build, s.Folder))
                    {
                        string ninja = Path.Combine(folder, "ninja.log");
                        if (!File.Exists(ninja) || File.GetLastWriteTimeUtc(ninja) < began) continue;
                        MatchCollection steps = Regex.Matches(ReadShared(ninja), @"^\[(\d+)/(\d+)\]", RegexOptions.Multiline);
                        if (steps.Count == 0) continue;
                        Match last = steps[steps.Count - 1];
                        double at = s.From + (s.To - s.From) * double.Parse(last.Groups[1].Value) / Math.Max(1, double.Parse(last.Groups[2].Value));
                        if (at > reached) { reached = at; progress(at, s.Text); }
                    }
            });
        }

        void InstallTool(Tool tool, double from, double to)
        {
            string target = Path.Combine(portable, tool.Name), marker = Path.Combine(target, ".installed");
            // what the engine's own script writes there, so it sees these tools as its own
            string stamp = tool.Name == "busybox" ? tool.Sha256 + " " + string.Join(",", Applets) : tool.Sha256;
            if (File.Exists(marker) && File.ReadAllText(marker).Trim() == stamp && File.Exists(Path.Combine(target, tool.Probe))) return;

            string bundled = Bundled(tool.File), archive = bundled ?? Path.Combine(portable, "downloads", tool.File);
            if (bundled != null && Hash(bundled) != tool.Sha256) throw new SetupError("A file of the download (" + tool.File + ") is damaged. Install the app again.");
            Directory.CreateDirectory(Path.GetDirectoryName(archive));
            double unpackFrom = from + (to - from) * 0.75;
            if (!File.Exists(archive) || Hash(archive) != tool.Sha256)
            {
                File.Delete(archive);
                Download(tool.Url, archive, tool.Size, from, unpackFrom, "Downloading the build tools");
                if (Hash(archive) != tool.Sha256)
                {
                    File.Delete(archive);
                    throw new SetupError("A downloaded file (" + tool.File + ") arrived damaged and was not used. Press Try again.");
                }
            }
            if (Directory.Exists(target)) Directory.Delete(target, true);
            Directory.CreateDirectory(target);
            if (tool.Name == "busybox")
            {
                File.Copy(archive, Path.Combine(target, "busybox.exe"));
                foreach (string applet in Applets) File.Copy(archive, Path.Combine(target, applet + ".exe"));
            }
            else Unzip(archive, target, tool.Top, unpackFrom, to, "Unpacking the build tools");
            // MinGit has bash under the name sh.exe only
            if (tool.Name == "mingit") File.Copy(Path.Combine(target, @"usr\bin\sh.exe"), Path.Combine(target, @"usr\bin\bash.exe"), true);
            File.WriteAllText(marker, stamp);
            if (bundled == null) File.Delete(archive);
        }

        void Download(string url, string file, long size, double from, double to, string text)
        {
            string part = file + ".part";
            for (int attempt = 1; ; attempt++)
            {
                try { DownloadOnce(url, part, size, from, to, text); break; }
                catch (Exception e)
                {
                    if (!(e is WebException || e is IOException)) throw;
                    Say("download of " + url + ", try " + attempt + ": " + e.Message);
                    if (IsDiskFull(e)) throw new SetupError("The drive is full. Free some space and press Try again.", e);
                    if (attempt == 5) throw new SetupError("A download from " + new Uri(url).Host + " did not work. Check your internet connection and press Try again.", e);
                    if (cancel.WaitHandle.WaitOne(3000)) cancel.ThrowIfCancellationRequested();
                }
            }
            File.Delete(file);
            File.Move(part, file);
        }

        // Goes on where an earlier try stopped when the size is known; the checksum is checked afterwards.
        void DownloadOnce(string url, string part, long size, double from, double to, string text)
        {
            cancel.ThrowIfCancellationRequested();
            long have = size > 0 && File.Exists(part) ? new FileInfo(part).Length : 0;
            if (size > 0 && have == size) return;
            if (have > size) have = 0;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "ben10-setup";
            request.Timeout = request.ReadWriteTimeout = 30000;
            if (have > 0) request.AddRange(have);
            using (var response = (HttpWebResponse)request.GetResponse())
            {
                if (response.StatusCode != HttpStatusCode.PartialContent) have = 0;
                using (Stream input = response.GetResponseStream())
                using (var output = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create))
                {
                    var buffer = new byte[1 << 17];
                    for (int got; (got = input.Read(buffer, 0, buffer.Length)) > 0; )
                    {
                        cancel.ThrowIfCancellationRequested();
                        output.Write(buffer, 0, got);
                        have += got;
                        if (size > 0) progress(from + (to - from) * Math.Min(1, (double)have / size), text);
                    }
                }
            }
            if (size > 0 && have < size) throw new IOException("the connection ended early");
        }

        // Unpacks the files under `top` (or all of them) into `into`.
        void Unzip(string zip, string into, string top, double from, double to, string text)
        {
            string root = Path.GetFullPath(into).TrimEnd('\\') + "\\";
            string prefix = top == "" ? "" : top + "/";
            using (ZipArchive archive = ZipFile.OpenRead(zip))
            {
                int n = 0;
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    cancel.ThrowIfCancellationRequested();
                    if (++n % 50 == 0) progress(from + (to - from) * n / archive.Entries.Count, text);
                    string name = entry.FullName.Replace('\\', '/');
                    if (!name.StartsWith(prefix) || name.EndsWith("/") || Unneeded(name)) continue;
                    string path = Path.GetFullPath(root + name.Substring(prefix.Length).Replace('/', '\\'));
                    if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new SetupError("A downloaded file is not what was expected: " + zip);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (Stream input = entry.Open())
                    using (FileStream output = File.Create(path)) input.CopyTo(output);
                }
            }
        }

        static byte[] Resource(string name)
        {
            using (Stream input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var output = new MemoryStream()) { input.CopyTo(output); return output.ToArray(); }
        }

        // Runs a program without a window, in the engine folder, with only the downloaded tools and Windows itself on the PATH.
        void Execute(string program, string arguments, Action everySecond)
        {
            cancel.ThrowIfCancellationRequested();
            Say("> " + Path.GetFileName(program) + " " + arguments);
            var start = new ProcessStartInfo(program, arguments);
            start.WorkingDirectory = work.Engine;
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            start.RedirectStandardOutput = start.RedirectStandardError = true;
            start.StandardOutputEncoding = start.StandardErrorEncoding = Encoding.UTF8;
            var keep = new HashSet<string>(("SystemRoot SystemDrive windir ComSpec PATHEXT TEMP TMP USERNAME USERPROFILE APPDATA LOCALAPPDATA ProgramData " +
                "ProgramFiles ProgramFiles(x86) ProgramW6432 CommonProgramFiles CommonProgramFiles(x86) CommonProgramW6432 ALLUSERSPROFILE PUBLIC HOMEDRIVE " +
                "HOMEPATH OS NUMBER_OF_PROCESSORS PROCESSOR_ARCHITECTURE PROCESSOR_IDENTIFIER PROCESSOR_LEVEL PROCESSOR_REVISION COMPUTERNAME DriverData").Split(' '),
                StringComparer.OrdinalIgnoreCase);
            foreach (string name in new System.Collections.ArrayList(start.EnvironmentVariables.Keys))
                if (!keep.Contains(name)) start.EnvironmentVariables.Remove(name);
            var path = new List<string>();
            foreach (string folder in new[] { @"llvm-mingw\bin", @"cmake\bin", "ninja", "python", @"mingit\cmd", @"mingit\usr\bin", "busybox" })
                path.Add(Path.Combine(portable, folder));
            path.Add(Environment.SystemDirectory);
            start.EnvironmentVariables["Path"] = string.Join(";", path);
            // `git apply` would skip every file if the game were installed somewhere inside another Git folder
            start.EnvironmentVariables["GIT_CEILING_DIRECTORIES"] = Slashes(work.Root);

            using (var job = new Job())
            using (var process = new Process())
            {
                process.StartInfo = start;
                process.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { Say(e.Data); };
                process.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { Say(e.Data); };
                process.Start();
                job.Add(process);
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                while (!process.WaitForExit(1000))
                {
                    cancel.ThrowIfCancellationRequested();   // leaving the block closes the job, which ends everything started here
                    if (everySecond != null) everySecond();
                }
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    long free = new DriveInfo(Path.GetPathRoot(work.Root)).AvailableFreeSpace;
                    throw new SetupError(free < (200L << 20) ? "The drive is full. Free some space and press Try again."
                        : "A step of the installation failed. Press Try again. If it keeps failing, install-log.txt in the install folder has the details.");
                }
            }
        }

        Action<string> heard;   // gets every line a program prints, while it is set
        void Say(string line)
        {
            if (line == null) return;
            lock (log) { try { log.WriteLine(line); } catch (ObjectDisposedException) { } }
            Action<string> listener = heard;
            if (listener != null) listener(line);
        }

        static string ReadShared(string file)
        {
            try
            {
                using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(f)) return r.ReadToEnd();
            }
            catch (IOException) { return ""; }
        }

        static string Hash(string file)
        {
            using (var sha = SHA256.Create())
            using (FileStream f = File.OpenRead(file)) return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        }

        static bool IsDiskFull(Exception e) { int code = Marshal.GetHRForException(e) & 0xFFFF; return e is IOException && (code == 112 || code == 39); }
        static string Slashes(string path) { return path.Replace('\\', '/'); }
        static string Quote(string text) { return "\"" + text + "\""; }   // a Windows path cannot hold a quotation mark
    }

    // A Windows job object: when it is closed, or this app ends, every program in it ends too.
    class Job : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Limits
        {
            public long ProcessTime, JobTime; public uint Flags; public UIntPtr MinSet, MaxSet; public uint Active; public UIntPtr Affinity; public uint Priority, Scheduling;
            public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
            public UIntPtr ProcessMemory, JobMemory, PeakProcess, PeakJob;
        }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateJobObject(IntPtr security, string name);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int kind, ref Limits limits, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        IntPtr handle;

        public Job()
        {
            handle = CreateJobObject(IntPtr.Zero, null);
            var limits = new Limits { Flags = 0x2000 };   // end the programs when the job is closed
            if (!SetInformationJobObject(handle, 9, ref limits, Marshal.SizeOf(typeof(Limits)))) throw new Win32Exception();
        }
        public void Add(Process process) { if (!AssignProcessToJobObject(handle, process.Handle) && !process.HasExited) throw new Win32Exception(); }
        public void Dispose() { if (handle != IntPtr.Zero) { CloseHandle(handle); handle = IntPtr.Zero; } }
    }
}
