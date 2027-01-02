// Replacement textures, both optional: an HD texture pack that the player brings, and Xbox button icons that this app draws.
// The engine reads one folder of PCSX2 texture replacements (PS2_TEX_PACK), with the folders in it. In the game's folder:
//   textures\hd        the pack's files
//   textures\buttons   the icons, as .dds files, which the engine prefers to a pack's .png of the same name
// so each can be used alone, or both by naming the folder above them.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Ben10
{
    // options.ini in the game's folder: what the app's window and the game launchers' settings page choose. Read when the game starts.
    class Options
    {
        readonly string file;
        readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public Options(Game game)
        {
            file = Path.Combine(game.Root, "options.ini");
            if (!File.Exists(file)) return;
            foreach (Match m in Regex.Matches(File.ReadAllText(file), @"^[ \t]*(\w+)[ \t]*=[ \t]*(.*?)[ \t\r]*$", RegexOptions.Multiline)) values[m.Groups[1].Value] = m.Groups[2].Value;
        }
        string Get(string key, string normal) { string value; return values.TryGetValue(key, out value) ? value.ToLowerInvariant() : normal; }
        void Set(string key, string value)
        {
            values[key] = value;
            var text = new StringBuilder();
            foreach (KeyValuePair<string, string> v in values) text.Append(v.Key + " = " + v.Value + "\r\n");
            File.WriteAllText(file, text.ToString(), new UTF8Encoding(false));
        }

        // On unless switched off: without a pack it changes nothing
        public bool HdTextures { get { return Get("hd_textures", "on") != "off"; } set { Set("hd_textures", value ? "on" : "off"); } }
        // auto, xbox or playstation
        public string Buttons { get { return Get("buttons", "auto"); } set { Set("buttons", value); } }
    }

    // The chosen texture pack cannot be used. Its text is meant for the player.
    class WrongPack : SetupError { public WrongPack(string message) : base(message) { } }

    static class Textures
    {
        // Where a pack for this game can be found. It is its maker's work and has no license, so it is neither included nor downloaded.
        public const string PackPage = "https://github.com/Atreus171/Ben10-Alien-Force-PS2-HD-Textures/releases";

        static string All(Game game) { return Path.Combine(game.Root, "textures"); }
        static string Hd(Game game) { return Path.Combine(All(game), "hd"); }
        static string Icons(Game game) { return Path.Combine(All(game), "buttons"); }
        static string Note(Game game) { return Path.Combine(All(game), "pack.txt"); }   // written last
        public static bool HasPack(Game game) { return File.Exists(Note(game)) && Directory.Exists(Hd(game)); }

        // The folder for PS2_TEX_PACK, or null for the game's own textures. `work` is the game's folder under its short name.
        public static string Folder(Game work)
        {
            var options = new Options(work);
            bool hd = options.HdTextures && HasPack(work);
            bool xbox = options.Buttons == "xbox" || (options.Buttons != "playstation" && Pad.IsXbox());
            if (xbox)
                try { ButtonIcons.Write(Icons(work)); }
                catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; xbox = false; }   // no reason not to play
            return hd && xbox ? All(work) : hd ? Hd(work) : xbox ? Icons(work) : null;
        }

        // PCSX2's names: the hash of the texture, of its palette and of a part of it, its format, and the level of a smaller copy
        static readonly Regex Name = new Regex(@"^[0-9a-f]{1,16}(-[0-9a-f]{1,16})?(-r[0-9a-f]{1,16})?-[0-9a-f]{8}(-mip[0-9]{1,2})?\.(png|dds)$", RegexOptions.IgnoreCase);

        // Takes the textures out of a pack's .zip. A pack that is there stays until the new one is complete.
        public static void Install(Game game, string zip, CancellationToken cancel, Action<double> progress)
        {
            string stamp, fresh = Path.Combine(game.Root, "textures-new");
            try
            {
                var file = new FileInfo(zip);
                if (!file.Exists) throw new WrongPack("The texture pack is not there any more: " + zip);
                stamp = file.Name + " " + file.Length + " " + file.LastWriteTimeUtc.Ticks;
                if (HasPack(game) && File.ReadAllText(Note(game)) == stamp) return;
                using (ZipArchive archive = ZipFile.OpenRead(zip))
                {
                    var found = new List<ZipArchiveEntry>();
                    bool sorted = false;   // a pack with a folder "replacements" can have other pictures beside it
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string path = "/" + entry.FullName.Replace('\\', '/').ToLowerInvariant();
                        if (!Name.IsMatch(path.Substring(path.LastIndexOf('/') + 1)) || path.Contains("/dumps/")) continue;
                        bool inside = path.Contains("/replacements/");
                        if (inside && !sorted) { sorted = true; found.Clear(); }
                        if (inside == sorted) found.Add(entry);
                    }
                    if (found.Count == 0) throw new WrongPack("That .zip has no PCSX2 texture replacements in it. Choose the pack's .zip as you downloaded it.");
                    long size = 0, done = 0;
                    foreach (ZipArchiveEntry entry in found) size += entry.Length;
                    if (new DriveInfo(Path.GetPathRoot(game.Root)).AvailableFreeSpace < size + (200L << 20))
                        throw new SetupError("The HD textures need " + (size + (200L << 20) >> 20) + " MB of free space on the game's drive.");

                    if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                    Directory.CreateDirectory(fresh);
                    foreach (ZipArchiveEntry entry in found)
                    {
                        cancel.ThrowIfCancellationRequested();
                        string target = Path.Combine(fresh, entry.FullName.Substring(entry.FullName.LastIndexOfAny(new[] { '/', '\\' }) + 1));
                        if (!File.Exists(target))
                            using (Stream input = entry.Open())
                            using (FileStream output = File.Create(target)) input.CopyTo(output);
                        done += entry.Length;
                        progress((double)done / Math.Max(1, size));
                    }
                }
                Directory.CreateDirectory(All(game));
                Remove(game);
                Directory.Move(fresh, Hd(game));
                File.WriteAllText(Note(game), stamp);
            }
            catch (InvalidDataException) { throw new WrongPack("The texture pack is not a .zip file, or it is damaged. Download it again."); }
            catch (UnauthorizedAccessException e) { throw new SetupError("The HD textures could not be added: " + e.Message, e); }
            catch (IOException e) { throw new SetupError("The HD textures could not be added: " + e.Message, e); }
            finally { try { if (Directory.Exists(fresh)) Directory.Delete(fresh, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        }

        public static void Remove(Game game)
        {
            File.Delete(Note(game));
            if (Directory.Exists(Hd(game))) Directory.Delete(Hd(game), true);
        }
    }

    // Which buttons the player's controller has
    static class Pad
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Caps
        {
            public ushort Maker, Product;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 19)] public uint[] Numbers;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Key;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Driver;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct State { public uint Size, Flags, X, Y, Z, R, U, V, Buttons, Number, Hat, Reserved1, Reserved2; }
        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "joyGetDevCapsW")] static extern uint GetCaps(UIntPtr id, out Caps caps, int size);
        [DllImport("winmm.dll", EntryPoint = "joyGetPosEx")] static extern uint GetState(uint id, ref State state);

        // A game launcher says which one is there. Otherwise the first connected controller counts; without one the icons stay as they are.
        public static bool IsXbox()
        {
            string told = Environment.GetEnvironmentVariable("RECOMPLAUNCHER_PAD");
            if (!string.IsNullOrEmpty(told)) return told == "xbox";
            for (uint id = 0; id < 16; id++)
            {
                var state = new State { Size = (uint)Marshal.SizeOf(typeof(State)), Flags = 0xFF };
                Caps caps;
                if (GetState(id, ref state) != 0 || GetCaps((UIntPtr)id, out caps, Marshal.SizeOf(typeof(Caps))) != 0) continue;
                return caps.Maker != 0x054C && caps.Maker != 0x057E;   // Sony's; Nintendo's have the same letters in other places
            }
            return false;
        }
    }

    // Draws the two pictures in which the game keeps its button icons, with the names of an Xbox controller's buttons. Nothing in them is from the
    // game or from a texture pack: only the places of the icons and the files' names, which the engine finds the game's pictures by, are given.
    static class ButtonIcons
    {
        const string Version = "1";   // raise it when the drawings change
        static readonly Color Dark = Color.FromArgb(34, 35, 36), Rim = Color.FromArgb(92, 96, 98), White = Color.FromArgb(240, 240, 240), Line = Color.FromArgb(54, 205, 60);
        static readonly Color A = Color.FromArgb(40, 190, 70), B = Color.FromArgb(226, 48, 44), X = Color.FromArgb(40, 140, 235), Y = Color.FromArgb(250, 200, 30);

        public static void Write(string folder)
        {
            string note = Path.Combine(folder, "version.txt");
            if (File.Exists(note) && File.ReadAllText(note) == Version) return;
            Directory.CreateDirectory(folder);
            // four times the size of the game's own, which both of the engine's renderers take
            Save(Path.Combine(folder, "dcbd03bb1a2b4f9c-88175cd36c1eda8e-00001dd3.dds"), 128, Sheet);
            Save(Path.Combine(folder, "2717a17589efbbfb-d4bbc1521a6d263c-00002213.dds"), 256, Controller);
            File.WriteAllText(note, Version);
        }

        static void Save(string file, int size, Action<Graphics> draw)
        {
            const int Scale = 4;
            int side = size * Scale;
            var pixels = new byte[side * side * 4];
            using (var picture = new Bitmap(side, side, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(picture))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.ScaleTransform(Scale, Scale);
                    draw(g);
                }
                BitmapData data = picture.LockBits(new Rectangle(0, 0, side, side), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
                picture.UnlockBits(data);
            }
            for (int i = 3; i < pixels.Length; i += 4) pixels[i] = (byte)((pixels[i] * 128 + 127) / 255);   // the PS2's alpha: 128 is solid
            using (var w = new BinaryWriter(File.Create(file)))
            {
                // a .dds header: one uncompressed picture, 8 bits each of blue, green, red and alpha
                var header = new uint[32];
                header[0] = 0x20534444; header[1] = 124; header[2] = 0x100F; header[3] = header[4] = (uint)side; header[5] = (uint)side * 4;
                header[19] = 32; header[20] = 0x41; header[22] = 32; header[23] = 0xFF0000; header[24] = 0xFF00; header[25] = 0xFF; header[26] = 0xFF000000;
                header[27] = 0x1000;
                foreach (uint value in header) w.Write(value);
                w.Write(pixels);
            }
        }

        // The icons beside texts, on 128 x 128
        static void Sheet(Graphics g)
        {
            string[] shoulders = { "LB", "LT", "RB", "RT" };
            for (int i = 0; i < 4; i++)
            {
                float y = 2f + 17.25f * i;
                using (GraphicsPath pill = Round(4.4f, y, 36.8f, 14.8f, 5.5f)) Plate(g, pill);
                Text(g, shoulders[i], 22.8f, y + 7.4f, 9.4f, 1.9f, White);
            }
            using (var dark = new SolidBrush(Dark)) g.FillPolygon(dark, Points(49.2f, 3f, 65.8f, 3f, 65.8f, 17f, 57.5f, 24.2f, 49.2f, 17f));   // a direction of the D-pad
            using (var white = new SolidBrush(White)) g.FillPolygon(white, Points(51.5f, 31.2f, 65f, 44.5f, 51.5f, 57f));
            Face(g, "Y", 83f, 15.1f, 12.3f, 14f, Y); Face(g, "A", 111.9f, 15.1f, 12.3f, 14f, A);
            Face(g, "B", 84f, 42f, 12.3f, 14f, B); Face(g, "X", 110.9f, 42.8f, 12.3f, 14f, X);
            using (GraphicsPath pill = Round(68.6f, 59.2f, 14f, 10.4f, 4.4f)) Plate(g, pill);
            Menu(g, 75.6f, 64.4f, 6.4f, 1.1f);
            using (GraphicsPath pill = Round(91.2f, 60.3f, 18.2f, 9.4f, 4.4f)) Plate(g, pill);
            View(g, 100.3f, 65f, 6.4f, 0.9f);
            using (GraphicsPath arrow = Shape(116f, 61.8f, 125.6f, 70.3f, 116f, 79f))
            using (var fill = new SolidBrush(Color.Black))
            using (Pen white = Pencil(White, 1.6f)) { g.FillPath(fill, arrow); g.DrawPath(white, arrow); }
            Face(g, "L", 15.6f, 110.6f, 14f, 15f, White); Face(g, "LS", 47.2f, 110.6f, 14f, 13f, White);
            Face(g, "RS", 80.5f, 110.6f, 14f, 13f, White); Face(g, "R", 113.3f, 110.6f, 14f, 15f, White);
        }

        // The controller on the Control Layout screen, on 256 x 256
        static void Controller(Graphics g)
        {
            // the game shows the part from 47 to 208 from the top
            g.TranslateTransform(128f * 0.08f, 12.5f); g.ScaleTransform(0.92f, 0.92f);
            using (var body = new GraphicsPath())
            using (var shade = new LinearGradientBrush(new RectangleF(0, 44, 256, 170), Color.FromArgb(74, 75, 77), Color.FromArgb(30, 31, 32), 90f))
            using (Pen edge = Pencil(Color.FromArgb(12, 12, 12), 2f))
            {
                // the left half from the top down, then its mirror image upwards
                PointF[] left = Points(128f, 58f, 110f, 58f, 96f, 58f, 86f, 56f, 62f, 52f, 46f, 60f, 40f, 76f, 30f, 104f, 16f, 150f, 15f, 184f,
                    15f, 204f, 32f, 216f, 46f, 204f, 60f, 190f, 66f, 168f, 90f, 168f, 104f, 168f, 116f, 168f, 128f, 168f);
                var right = new PointF[left.Length];
                for (int i = 0; i < left.Length; i++) right[left.Length - 1 - i] = new PointF(256f - left[i].X, left[i].Y);
                foreach (bool mirrored in new[] { false, true })   // the triggers, behind the body
                    Half(g, mirrored, 60f, 54f, 62f, 43f, 70f, 39f, 79f, 42f, 82f, 54f);
                body.AddBeziers(left); body.AddBeziers(right); body.CloseFigure();
                g.FillPath(shade, body); g.DrawPath(edge, body);
                foreach (bool mirrored in new[] { false, true })   // the bumpers, on it
                    Half(g, mirrored, 45f, 62f, 52f, 53f, 66f, 48.5f, 84f, 51f, 92f, 57.5f, 91f, 60f, 70f, 56f, 54f, 60f, 46f, 67f);
            }
            Stick(g, 62f, 92f); Stick(g, 158f, 134f);
            using (var well = new SolidBrush(Color.FromArgb(40, 41, 42))) g.FillEllipse(well, 75f, 113f, 42f, 42f);
            using (GraphicsPath cross = Shape(90.5f, 117f, 101.5f, 117f, 101.5f, 128.5f, 113f, 128.5f, 113f, 139.5f, 101.5f, 139.5f, 101.5f, 151f, 90.5f, 151f, 90.5f, 139.5f, 79f, 139.5f, 79f, 128.5f, 90.5f, 128.5f)) Lit(g, cross);
            Ring(g, 110f, 92f, 6f); View(g, 110f, 92f, 5f, 0.8f);
            Ring(g, 142f, 92f, 6f); Menu(g, 142f, 92f, 5f, 0.9f);
            Key(g, "Y", 188f, 74f, Y); Key(g, "X", 170f, 92f, X); Key(g, "B", 206f, 92f, B); Key(g, "A", 188f, 110f, A);
        }

        static void Half(Graphics g, bool mirrored, params float[] xy)
        {
            if (mirrored) for (int i = 0; i < xy.Length; i += 2) xy[i] = 256f - xy[i];
            using (var part = new GraphicsPath()) { part.AddClosedCurve(Points(xy), 0.35f); Lit(g, part); }
        }
        static void Key(Graphics g, string letter, float x, float y, Color color) { Ring(g, x, y, 9f); Text(g, letter, x, y, 9.5f, 2f, color); }
        static void Stick(Graphics g, float x, float y)
        {
            using (var well = new SolidBrush(Color.FromArgb(24, 25, 26))) g.FillEllipse(well, x - 20f, y - 20f, 40f, 40f);
            Ring(g, x, y, 13f);
        }
        static void Ring(Graphics g, float x, float y, float r) { using (var circle = new GraphicsPath()) { circle.AddEllipse(x - r, y - r, 2 * r, 2 * r); Lit(g, circle); } }
        static void Lit(Graphics g, GraphicsPath part)
        {
            using (var fill = new SolidBrush(Color.FromArgb(58, 60, 62)))
            using (Pen green = Pencil(Line, 1.5f)) { g.FillPath(fill, part); g.DrawPath(green, part); }
        }
        static void Face(Graphics g, string text, float x, float y, float r, float height, Color color)
        {
            using (var circle = new GraphicsPath()) { circle.AddEllipse(x - r, y - r, 2 * r, 2 * r); Plate(g, circle); }
            Text(g, text, x, y, height, 2.7f, color);
        }
        static void Plate(Graphics g, GraphicsPath shape)
        {
            using (var fill = new SolidBrush(Dark))
            using (Pen rim = Pencil(Rim, 0.7f)) { g.FillPath(fill, shape); g.DrawPath(rim, shape); }
        }
        static void Menu(Graphics g, float x, float y, float width, float thick)
        {
            using (Pen p = Pencil(White, thick)) for (int i = -1; i <= 1; i++) g.DrawLine(p, x - width / 2, y + i * width * 0.36f, x + width / 2, y + i * width * 0.36f);
        }
        static void View(Graphics g, float x, float y, float width, float thick)
        {
            float w = width * 0.62f, h = width * 0.5f;
            using (Pen p = Pencil(White, thick))
            {
                g.DrawLines(p, Points(x - width / 2 + w, y - h * 0.35f, x - width / 2 + w, y - h * 0.85f, x - width / 2, y - h * 0.85f, x - width / 2, y + h * 0.15f, x - width * 0.3f, y + h * 0.15f));
                g.DrawRectangle(p, x + width / 2 - w, y - h * 0.15f, w, h);
            }
        }

        // The letters are lines and curves of their own, so that they look the same whichever fonts a PC has. Each is `height` high.
        static void Text(Graphics g, string text, float x, float y, float height, float thick, Color color)
        {
            float wide = height * (text.Length == 1 ? 0.84f : 0.66f), gap = thick + height * 0.16f, top = -0.5f * (height - thick), w = wide - thick, h = height - thick;
            x -= (text.Length * w + (text.Length - 1) * gap) / 2;
            using (Pen p = Pencil(color, thick))
                foreach (char letter in text)
                {
                    using (var path = new GraphicsPath())
                    {
                        switch (letter)
                        {
                            case 'A': path.AddLines(Points(0, 1, .5f, 0, 1, 1)); path.StartFigure(); path.AddLine(.19f, .66f, .81f, .66f); break;
                            case 'B':
                                path.AddLine(0, 0, .5f, 0); path.AddBezier(.5f, 0, 1, 0, 1, .47f, .5f, .47f); path.AddLine(.5f, .47f, 0, .47f); path.StartFigure();
                                path.AddLine(0, .47f, .5f, .47f); path.AddBezier(.5f, .47f, 1.15f, .47f, 1.15f, 1, .5f, 1); path.AddLine(.5f, 1, 0, 1); path.AddLine(0, 1, 0, 0); path.CloseFigure(); break;
                            case 'L': path.AddLines(Points(0, 0, 0, 1, .95f, 1)); break;
                            case 'R':
                                path.AddLine(0, 1, 0, 0); path.AddLine(0, 0, .5f, 0); path.AddBezier(.5f, 0, 1.1f, 0, 1.1f, .55f, .5f, .55f); path.AddLine(.5f, .55f, 0, .55f);
                                path.StartFigure(); path.AddLine(.5f, .55f, 1, 1); break;
                            case 'S': path.AddBeziers(Points(.95f, .14f, .7f, -.06f, 0, -.08f, .03f, .26f, .06f, .55f, 1, .42f, .97f, .74f, .94f, 1.1f, .2f, 1.05f, 0, .84f)); break;
                            case 'T': path.AddLine(0, 0, 1, 0); path.StartFigure(); path.AddLine(.5f, 0, .5f, 1); break;
                            case 'X': path.AddLine(0, 0, 1, 1); path.StartFigure(); path.AddLine(1, 0, 0, 1); break;
                            case 'Y': path.AddLines(Points(0, 0, .5f, .5f, 1, 0)); path.StartFigure(); path.AddLine(.5f, .5f, .5f, 1); break;
                        }
                        using (var place = new Matrix(w, 0, 0, h, x, y + top)) path.Transform(place);
                        g.DrawPath(p, path);
                    }
                    x += w + gap;
                }
        }

        static Pen Pencil(Color color, float width) { return new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }; }
        static PointF[] Points(params float[] xy) { var p = new PointF[xy.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new PointF(xy[2 * i], xy[2 * i + 1]); return p; }
        static GraphicsPath Shape(params float[] xy) { var path = new GraphicsPath(); path.AddPolygon(Points(xy)); return path; }
        static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            var path = new GraphicsPath();
            path.AddArc(x, y, 2 * r, 2 * r, 180, 90); path.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
            path.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90); path.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
