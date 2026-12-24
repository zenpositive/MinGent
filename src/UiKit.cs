using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MinGent
{
    static partial class Glyphs
    {
        static Pen StrokePen(Color c, float w)
        {
            Pen p = new Pen(c, w);
            p.StartCap = p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        public static bool Draw(string name, Graphics g, Rectangle r, Color c)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (LineIcons.Draw(name, g, r, c)) return true;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(r.Width, r.Height);
            float u = Math.Min(s, UI.S(16)) / 16f;
            float cx = r.Left + r.Width / 2f, cy = r.Top + r.Height / 2f;
            float w = Math.Max(1.25f, 1.4f * UI.Scale);
            bool done = true;
            using (Pen p = StrokePen(c, w))
            using (SolidBrush b = new SolidBrush(c))
            {
                switch (name)
                {
                    case "stop":
                        FillRound(g, c, new Rectangle((int)(cx - 4.5f * u), (int)(cy - 4.5f * u), (int)(9 * u), (int)(9 * u)), Math.Max(1, (int)(2 * u)));
                        break;
                    case "play":
                        {
                            PointF[] tri = { new PointF(cx - 3.2f * u, cy - 5f * u), new PointF(cx + 5f * u, cy), new PointF(cx - 3.2f * u, cy + 5f * u) };
                            g.FillPolygon(b, tri);
                            g.DrawPolygon(p, tri);
                            break;
                        }
                    case "pause":
                        FillRound(g, c, new Rectangle((int)Math.Round(cx - 4.6f * u), (int)Math.Round(cy - 5.5f * u), Math.Max(2, (int)Math.Round(3.2f * u)), (int)Math.Round(11f * u)), 1);
                        FillRound(g, c, new Rectangle((int)Math.Round(cx + 1.4f * u), (int)Math.Round(cy - 5.5f * u), Math.Max(2, (int)Math.Round(3.2f * u)), (int)Math.Round(11f * u)), 1);
                        break;
                    case "dot":
                        g.FillEllipse(b, cx - 2.5f * u, cy - 2.5f * u, 5f * u, 5f * u);
                        break;
                    case "more":
                        for (int i = -1; i <= 1; i++)
                            g.FillEllipse(b, cx + i * 5f * u - 1.5f * u, cy - 1.5f * u, 3f * u, 3f * u);
                        break;
                    default:
                        done = false;
                        break;
                }
            }
            g.SmoothingMode = old;
            return done;
        }

        static void DrawRoundF(Graphics g, Pen p, RectangleF r, float rad)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                float d = rad * 2;
                path.AddArc(r.Left, r.Top, d, d, 180, 90);
                path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
                path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                g.DrawPath(p, path);
            }
        }

        public const int FaceIdle = 0, FaceThinking = 1, FaceWorking = 2, FaceWaiting = 3;

        static readonly string[] FaceBig = {
            "................................",
            ".......................GGGG.....",
            "......................GLLGGG....",
            "......................GLGGGG....",
            "......................GGGGGG....",
            ".....................KGGGGGD....",
            "....................KKKGGGD.....",
            "...................KKK..........",
            "..................KKK...........",
            ".................KKK............",
            "..........KKKKKKKKKKKK..........",
            "........KKKKKKKKKKKKKKKK........",
            ".......KKKWWWWWWWWWWWWKKK.......",
            "......KKKWWWWWWWWWWWWWWKKK......",
            "......KKWWWWWWWWWWWWWWWWKK......",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            ".....KKWWWWWWWWWWWWWWWWWWKK.....",
            ".....KKCCCWWWMWWWWMWWWCCCKK.....",
            "......KCCCWWWWMMMMWWWWCCCK......",
            "......KKKWWWWWWWWWWWWWWKKK......",
            ".......KKKWWWWWWWWWWWWKKK.......",
            "........KKKKKKKKKKKKKKKK........",
            "..........KKKKKKKKKKKK..........",
            "................................",
            "................................"
        };

        static readonly string[] FaceMid = {
            "........................",
            "..................GGG...",
            ".................GLLGG..",
            ".................GLGGG..",
            ".................GGGGD..",
            "................KKGGD...",
            "...............KK.......",
            ".......KKKKKKKKKK.......",
            ".....KKKKKKKKKKKKKK.....",
            "....KKWWWWWWWWWWWWKK....",
            "...KKWWWWWWWWWWWWWWKK...",
            "...KKWWWWWWWWWWWWWWKK...",
            "...KKWWWWWWWWWWWWWWKK...",
            "...KKWWWWWWWWWWWWWWKK...",
            "...KKWWWWWWWWWWWWWWKK...",
            "...KKWWWWWWWWWWWWWWKK...",
            "...KKWWWWWWWWWWWWWWKK...",
            "...KKWWWWWWWWWWWWWWKK...",
            "...KKCCWWWMWWMWWWCCKK...",
            "....KCCWWWWMMWWWWCCK....",
            "....KKKWWWWWWWWWWKKK....",
            ".....KKKKKKKKKKKKKK.....",
            ".......KKKKKKKKKK.......",
            "........................"
        };

        static readonly string[] EyeBig = { ".GG.", "GLGG", "GLGG", "GGGG", "GGGG", "GGGG", ".GG." };
        static readonly string[] EyeMid = { "GGG", "LGG", "LGG", "GGG", "GGG" };

        static Color FaceColor(char c, Theme th)
        {
            if (th.HighContrast) return c == 'W' || c == 'C' ? th.Back : th.Fore;
            switch (c)
            {
                case 'K': return th.Dark ? Color.FromArgb(0xF0, 0xF3, 0xF0) : Color.FromArgb(0x14, 0x17, 0x1A);
                case 'W': return th.Dark ? Color.FromArgb(0xDC, 0xE1, 0xDC) : Color.White;
                case 'G': return Color.FromArgb(0x16, 0xA3, 0x4A);
                case 'L': return Color.FromArgb(0x4A, 0xDE, 0x80);
                case 'D': return Color.FromArgb(0x0E, 0x7A, 0x36);
                case 'C': return th.Dark ? Color.FromArgb(0xF4, 0x8F, 0xA2) : Color.FromArgb(0xFF, 0x9F, 0xB0);
                default: return Color.FromArgb(0x14, 0x17, 0x1A);
            }
        }

        static void PaintPixels(Graphics g, string[] rows, int col, int row, float x0, float y0, float u, Theme th, Dictionary<char, SolidBrush> brushes)
        {
            for (int y = 0; y < rows.Length; y++)
            {
                string line = rows[y];
                int x = 0;
                while (x < line.Length)
                {
                    char c = line[x];
                    if (c == '.') { x++; continue; }
                    int run = x;
                    while (x < line.Length && line[x] == c) x++;
                    SolidBrush b;
                    if (!brushes.TryGetValue(c, out b)) { b = new SolidBrush(FaceColor(c, th)); brushes[c] = b; }
                    g.FillRectangle(b, x0 + (col + run) * u, y0 + (row + y) * u, (x - run) * u, u);
                }
            }
        }

        public static void Face(Graphics g, RectangleF r, Theme th, int mood, int phase, bool blink)
        {
            float s = Math.Min(r.Width, r.Height);
            int ub = (int)(s / 32f), um = (int)(s / 24f);
            string[] grid, eye;
            int top, blinkAt;
            int[] lefts;
            float u;
            if (32 * ub >= 24 * um) { grid = FaceBig; eye = EyeBig; top = 15; lefts = new[] { 10, 18 }; blinkAt = 4; u = ub; }
            else { grid = FaceMid; eye = EyeMid; top = 11; lefts = new[] { 7, 14 }; blinkAt = 3; u = um; }
            float size = grid.Length * u;
            float x0 = (float)Math.Round(r.X + (r.Width - size) / 2f), y0 = (float)Math.Round(r.Y + (r.Height - size) / 2f);
            int dx = 0, dy = 0;
            if (mood == FaceThinking)
            {
                int c = phase % 36;
                if (c < 11) { dx = -1; dy = -1; }
                else if (c >= 18 && c < 29) { dx = 1; dy = -1; }
            }
            else if (mood == FaceWorking) { dx = 1; dy = 1; }
            else if (mood == FaceWaiting) { dx = 1; dy = -1; }
            SmoothingMode oldSmooth = g.SmoothingMode;
            PixelOffsetMode oldOffset = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Dictionary<char, SolidBrush> brushes = new Dictionary<char, SolidBrush>();
            try
            {
                PaintPixels(g, grid, 0, 0, x0, y0, u, th, brushes);
                if (blink)
                {
                    string[] shut = new string[grid == FaceBig ? 2 : 1];
                    for (int i = 0; i < shut.Length; i++) shut[i] = new string('G', eye[0].Length);
                    eye = shut;
                    dy += blinkAt;
                }
                foreach (int left in lefts)
                    PaintPixels(g, eye, left + dx, top + dy, x0, y0, u, th, brushes);
            }
            finally
            {
                foreach (SolidBrush b in brushes.Values) b.Dispose();
                g.SmoothingMode = oldSmooth;
                g.PixelOffsetMode = oldOffset;
            }
        }

        static readonly string[] NapBig = { "GGGG", "GGGG" }, JoyBig = { ".GG.", "GGGG", "G..G" };
        static readonly string[] NapMid = { "GGG" }, JoyMid = { ".G.", "G.G" };

        static readonly string[][] MouthBig = { null, new[] { "MMMMMM", ".MMMM." }, new[] { "MMMMMM", "MCCCCM", ".MMMM." } };
        static readonly string[][] MouthMid = { null, new[] { "MMMM", ".MM." }, new[] { "MMMM", "MCCM", ".MM." } };
        static readonly string[] BallBig = { ".LLLL.", "LLLLLL", "LLLLLL", "LLLLLG", ".LLLG." }, BallMid = { ".LLL.", "LLLLL", "LLLLL", "LLLLG" };

        public static void Bot(Graphics g, Rectangle r, Theme th, int dx, int dy, int eyes) { Bot(g, r, th, dx, dy, eyes, 0, false); }

        public static void Bot(Graphics g, Rectangle r, Theme th, int dx, int dy, int eyes, int mouth, bool lit)
        {
            int s = Math.Min(r.Width, r.Height), ub = s / 32, um = s / 24, u;
            bool big = 32 * ub >= 24 * um;
            string[] grid = big ? FaceBig : FaceMid;
            u = Math.Max(1, big ? ub : um);
            int size = grid.Length * u, x0 = r.X + (r.Width - size) / 2, y0 = r.Y + (r.Height - size) / 2;
            if (!big) { dx = Math.Sign(dx); dy = Math.Sign(dy); }
            string[] eye = eyes == 1 ? big ? NapBig : NapMid : eyes == 2 ? big ? JoyBig : JoyMid : big ? EyeBig : EyeMid;
            int top = (big ? 15 : 11) + (eyes == 1 ? big ? 4 : 3 : eyes == 2 ? big ? 2 : 1 : 0);
            SmoothingMode sm = g.SmoothingMode;
            PixelOffsetMode pm = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.None;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            Dictionary<char, SolidBrush> brushes = new Dictionary<char, SolidBrush>();
            PaintPixels(g, grid, 0, 0, x0, y0, u, th, brushes);
            foreach (int left in big ? new[] { 10, 18 } : new[] { 7, 14 }) PaintPixels(g, eye, left + dx, top + dy, x0, y0, u, th, brushes);
            if (mouth > 0) PaintPixels(g, (big ? MouthBig : MouthMid)[Math.Min(2, mouth)], big ? 13 : 10, big ? 24 : 18, x0, y0, u, th, brushes);
            if (lit) PaintPixels(g, big ? BallBig : BallMid, big ? 22 : 17, 1, x0, y0, u, th, brushes);
            foreach (SolidBrush b in brushes.Values) b.Dispose();
            g.SmoothingMode = sm;
            g.PixelOffsetMode = pm;
        }

        static readonly Dictionary<string, Bitmap> logos = new Dictionary<string, Bitmap>();

        public static void Logo(Graphics g, Rectangle r, Theme th, int mood, int phase, bool blink)
        {
            int s = Math.Min(r.Width, r.Height);
            if (s % 32 == 0) { Face(g, r, th, mood, phase, blink); return; }
            int look = mood == FaceThinking ? (phase % 36 < 11 ? 0 : phase % 36 >= 18 && phase % 36 < 29 ? 18 : 12) : 0;
            string key = s + "|" + mood + "|" + look + "|" + blink + "|" + th.Dark + "|" + th.HighContrast + "|" + th.Fore.ToArgb() + "|" + th.Back.ToArgb();
            Bitmap b;
            if (!logos.TryGetValue(key, out b))
            {
                if (logos.Count > 60) { foreach (Bitmap old in logos.Values) old.Dispose(); logos.Clear(); }
                logos[key] = b = Scaled(s, th, mood, look, blink, false);
            }
            g.DrawImageUnscaled(b, r.X + (r.Width - s) / 2, r.Y + (r.Height - s) / 2);
        }

        static Bitmap Scaled(int s, Theme th, int mood, int phase, bool blink, bool full)
        {
            const int Fine = 256;
            using (Bitmap big = new Bitmap(Fine, Fine, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(big)) { g.Clear(Color.Transparent); Face(g, new Rectangle(0, 0, Fine, Fine), th, mood, phase, blink); }
                Bitmap b = new Bitmap(s, s, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(big, new Rectangle(0, 0, s, s), full ? new Rectangle(16, 8, 232, 232) : new Rectangle(0, 0, Fine, Fine), GraphicsUnit.Pixel);
                }
                return b;
            }
        }

        static readonly Dictionary<int, Icon> appIcons = new Dictionary<int, Icon>();
        static readonly int[] IconSizes = { 16, 20, 24, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96 };

        public static Icon AppIcon()
        {
            return AppIcon(0);
        }

        public static Icon AppIcon(int size)
        {
            lock (appIcons)
            {
                Icon ic;
                if (appIcons.TryGetValue(size, out ic)) return ic;
                Theme th = Theme.DarkTheme(Theme.Brand(true));
                int[] sizes = size > 0 ? new[] { size } : IconSizes;
                byte[][] images = new byte[sizes.Length][];
                for (int i = 0; i < sizes.Length; i++) images[i] = IconImage(sizes[i], th);
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
                {
                    System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms);
                    w.Write((short)0);
                    w.Write((short)1);
                    w.Write((short)sizes.Length);
                    int offset = 6 + 16 * sizes.Length;
                    for (int i = 0; i < sizes.Length; i++)
                    {
                        w.Write((byte)sizes[i]);
                        w.Write((byte)sizes[i]);
                        w.Write((byte)0);
                        w.Write((byte)0);
                        w.Write((short)1);
                        w.Write((short)32);
                        w.Write(images[i].Length);
                        w.Write(offset);
                        offset += images[i].Length;
                    }
                    foreach (byte[] b in images) w.Write(b);
                    w.Flush();
                    ms.Position = 0;
                    ic = new Icon(ms);
                }
                appIcons[size] = ic;
                return ic;
            }
        }

        static Icon blankIcon;

        public static Icon BlankIcon()
        {
            if (blankIcon != null) return blankIcon;
            using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
            {
                System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms);
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)1);
                w.Write((byte)16);
                w.Write((byte)16);
                w.Write((byte)0);
                w.Write((byte)0);
                w.Write((short)1);
                w.Write((short)32);
                w.Write(40 + 16 * 16 * 4 + 16 * 4);
                w.Write(22);
                w.Write(40);
                w.Write(16);
                w.Write(32);
                w.Write((short)1);
                w.Write((short)32);
                w.Write(0);
                w.Write(16 * 16 * 4 + 16 * 4);
                w.Write(0);
                w.Write(0);
                w.Write(0);
                w.Write(0);
                w.Write(new byte[16 * 16 * 4]);
                for (int i = 0; i < 16 * 4; i++) w.Write((byte)0xFF);
                w.Flush();
                ms.Position = 0;
                blankIcon = new Icon(ms);
            }
            return blankIcon;
        }

        static byte[] IconImage(int s, Theme th)
        {
            using (Bitmap bm = s < 24 ? Scaled(s, th, FaceIdle, 0, false, true) : new Bitmap(s, s, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                if (s >= 24)
                    using (Graphics g = Graphics.FromImage(bm))
                    {
                        g.Clear(Color.Transparent);
                        Face(g, new Rectangle(0, 0, s, s), th, FaceIdle, 0, false);
                    }
                int maskRow = (s + 31) / 32 * 4;
                using (System.IO.MemoryStream ms = new System.IO.MemoryStream())
                {
                    System.IO.BinaryWriter w = new System.IO.BinaryWriter(ms);
                    w.Write(40);
                    w.Write(s);
                    w.Write(s * 2);
                    w.Write((short)1);
                    w.Write((short)32);
                    w.Write(0);
                    w.Write(s * s * 4 + maskRow * s);
                    w.Write(0);
                    w.Write(0);
                    w.Write(0);
                    w.Write(0);
                    for (int y = s - 1; y >= 0; y--)
                        for (int x = 0; x < s; x++)
                        {
                            Color c = bm.GetPixel(x, y);
                            w.Write(c.B);
                            w.Write(c.G);
                            w.Write(c.R);
                            w.Write(c.A);
                        }
                    for (int y = s - 1; y >= 0; y--)
                    {
                        byte[] row = new byte[maskRow];
                        for (int x = 0; x < s; x++) if (bm.GetPixel(x, y).A == 0) row[x >> 3] |= (byte)(0x80 >> (x & 7));
                        w.Write(row);
                    }
                    w.Flush();
                    return ms.ToArray();
                }
            }
        }

        public const int Still = 14;

        public static void Lit(string name, Graphics g, Rectangle r, Color c, bool on, int phase, bool moving)
        {
            if (on && moving) c = Color.FromArgb((int)Math.Round(255 * (0.7 + 0.3 * Math.Cos(phase * Math.PI / 8))), c);
            Draw(name, g, r, c);
        }

        public static void Spinner(Graphics g, Rectangle r, Color c, int phase)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(r.Width, r.Height) - UI.S(4);
            float x = r.Left + (r.Width - s) / 2f, y = r.Top + (r.Height - s) / 2f;
            using (Pen bg = new Pen(Color.FromArgb(50, c), Math.Max(1.5f, 1.6f * UI.Scale)))
                g.DrawEllipse(bg, x, y, s, s);
            using (Pen p = StrokePen(c, Math.Max(1.5f, 1.6f * UI.Scale)))
                g.DrawArc(p, x, y, s, s, (phase * 30) % 360, 100);
            g.SmoothingMode = old;
        }
    }

    class GlyphToolButton : ToolStripButton
    {
        readonly string glyph;
        Theme th;

        public GlyphToolButton(string glyph, string name, string shortcut)
        {
            this.glyph = glyph;
            DisplayStyle = ToolStripItemDisplayStyle.None;
            AutoSize = false;
            Size = new Size(UI.S(28), UI.S(22));
            ToolTipText = shortcut == null ? name : name + " (" + shortcut + ")";
            AccessibleName = name;
            AccessibleRole = AccessibleRole.PushButton;
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Color c;
            if (th == null) c = Enabled ? SystemColors.ControlText : SystemColors.GrayText;
            else if (!Enabled) c = th.MenuDisabled;
            else if (Selected && !Pressed && !th.MenuHoverFore.IsEmpty) c = th.MenuHoverFore;
            else c = th.ChromeFore;
            Glyphs.Draw(glyph, e.Graphics, new Rectangle(0, 0, Width, Height), c);
        }
    }

    sealed class AccPart
    {
        public readonly Rectangle Area;
        public readonly string Name;
        public readonly AccessibleRole Role;
        public readonly Action Press;
        public AccessibleStates State;

        public AccPart(Rectangle area, string name, AccessibleRole role, Action press) { Area = area; Name = name; Role = role; Press = press; }
    }

    sealed class PartsAccessible : Control.ControlAccessibleObject
    {
        readonly Control owner;
        readonly Func<List<AccPart>> read;
        List<AccPart> now = new List<AccPart>();

        public PartsAccessible(Control c, Func<List<AccPart>> parts) : base(c) { owner = c; read = parts; }

        public override int GetChildCount()
        {
            now = read();
            foreach (Control c in owner.Controls) if (c.Visible) { Control k = c; now.Add(new AccPart(c.Bounds, null, AccessibleRole.None, delegate { k.Focus(); })); }
            return now.Count;
        }

        public override AccessibleObject GetChild(int index)
        {
            if (now.Count == 0) GetChildCount();
            if (index < 0 || index >= now.Count) return null;
            AccPart p = now[index];
            if (p.Name != null) return new One(this, owner, p, index);
            foreach (Control c in owner.Controls) if (c.Visible && c.Bounds == p.Area) return c.AccessibilityObject;
            return null;
        }

        public override AccessibleObject HitTest(int x, int y)
        {
            Point at = owner.PointToClient(new Point(x, y));
            GetChildCount();
            for (int i = now.Count - 1; i >= 0; i--) if (now[i].Press != null && now[i].Area.Contains(at)) return GetChild(i);
            for (int i = 0; i < now.Count; i++) if (now[i].Area.Contains(at)) return GetChild(i);
            return owner.ClientRectangle.Contains(at) ? this : null;
        }

        sealed class One : AccessibleObject
        {
            readonly PartsAccessible parent;
            readonly Control owner;
            readonly AccPart part;
            readonly int index;

            public One(PartsAccessible a, Control c, AccPart p, int i) { parent = a; owner = c; part = p; index = i; }
            public override string Name { get { return part.Name; } set { } }
            public override AccessibleRole Role { get { return part.Role; } }
            public override AccessibleObject Parent { get { return parent; } }
            public override Rectangle Bounds { get { return owner.IsHandleCreated ? owner.RectangleToScreen(part.Area) : Rectangle.Empty; } }
            public override AccessibleStates State { get { return part.State | (owner.ClientRectangle.IntersectsWith(part.Area) ? 0 : AccessibleStates.Offscreen); } }
            public override string DefaultAction { get { return part.Press == null ? null : part.Role == AccessibleRole.Link ? "Open" : "Press"; } }
            public override void DoDefaultAction() { if (part.Press != null && owner.IsHandleCreated) owner.BeginInvoke(part.Press); }
            public override void Select(AccessibleSelection how) { if ((how & AccessibleSelection.TakeSelection) != 0) DoDefaultAction(); }
            public override AccessibleObject Navigate(AccessibleNavigation to)
            {
                if (to == AccessibleNavigation.Next || to == AccessibleNavigation.Down) return parent.GetChild(index + 1);
                if (to == AccessibleNavigation.Previous || to == AccessibleNavigation.Up) return parent.GetChild(index - 1);
                return base.Navigate(to);
            }
        }
    }

    class ToggleChip : Control
    {
        bool on, hover, keyDown, compact;
        Theme th = Theme.Light(Color.SteelBlue);
        public Color Surface = Color.Empty;
        public string Icon;
        public event EventHandler Changed;

        public ToggleChip(string text, string icon)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Text = text;
            Icon = icon;
            Font = UI.Font;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleDescription = "Off";
        }

        public bool On
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                AccessibleDescription = on ? "On" : "Off";
                Invalidate();
                if (IsHandleCreated) AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
            }
        }

        public void Flip()
        {
            On = !on;
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        public int PreferredWidth { get { return UI.S(32) + TextRenderer.MeasureText(Text, Font).Width + UI.S(8); } }

        public const int CompactWidth = 32;

        public bool Compact
        {
            get { return compact; }
            set { if (compact == value) return; compact = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); Flip(); }
        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Space || keyData == Keys.Enter || base.IsInputKey(keyData); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && e.Modifiers == Keys.None) { keyDown = true; e.Handled = e.SuppressKeyPress = true; }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && keyDown) { keyDown = false; Flip(); e.Handled = true; }
        }

        protected override void OnLeave(EventArgs e) { base.OnLeave(e); keyDown = false; }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Acc(this); }

        class Acc : ControlAccessibleObject
        {
            readonly ToggleChip o;
            public Acc(ToggleChip t) : base(t) { o = t; }
            public override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
            public override string Name { get { return o.Text; } set { } }
            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates s = base.State;
                    if (o.on) s |= AccessibleStates.Checked;
                    return s;
                }
            }
            public override string DefaultAction { get { return o.on ? "Turn off" : "Turn on"; } }
            public override void DoDefaultAction() { o.Flip(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color surface = !Surface.IsEmpty ? Surface : Parent != null ? Parent.BackColor : th.Chrome;
            g.Clear(surface);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fg;
            if (th.HighContrast)
            {
                if (on) Glyphs.FillRound(g, th.Accent, r, UI.S(8));
                else if (hover) Glyphs.DrawRound(g, th.Fore, r, UI.S(8));
                fg = on ? SystemColors.HighlightText : th.Fore;
            }
            else
            {
                if (on)
                {
                    Glyphs.FillRound(g, Theme.Blend(surface, th.Accent, hover ? (th.Dark ? 0.30 : 0.18) : (th.Dark ? 0.22 : 0.12)), r, UI.S(8));
                    Glyphs.DrawRound(g, Theme.Blend(surface, th.Accent, th.Dark ? 0.55 : 0.40), r, UI.S(8));
                }
                else if (hover) Glyphs.Hover(g, th, th.ButtonHover, r, UI.S(8));
                fg = on ? (th.Dark ? Theme.Blend(th.Accent, Color.White, 0.25) : th.Accent) : hover ? th.Fore : th.ChromeDim;
            }
            if (compact) Glyphs.Draw(Icon, g, new Rectangle((Width - UI.S(18)) / 2, r.Y, UI.S(18), r.Height), fg);
            else
            {
                Glyphs.Draw(Icon, g, new Rectangle(UI.S(7), r.Y, UI.S(18), r.Height), fg);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(UI.S(27), r.Y, Math.Max(1, Width - UI.S(29)), r.Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            if (Focused && ShowFocusCues) Glyphs.Ring(g, th.Accent, Rectangle.Inflate(r, -UI.S(1), -UI.S(1)), UI.S(8), Glyphs.FocusWidth);
        }
    }

    class ToggleSwitch : Control
    {
        bool on, hover, danger, chevron, downOnMenu, overMenu;
        Theme th = Theme.Light(Color.SteelBlue);
        readonly Tween knob;
        public Color Surface = Color.Empty;
        public string DangerText = "";
        public event EventHandler Changed, MenuRequested;

        public bool Danger
        {
            get { return danger; }
            set { if (danger == value) return; danger = value; AccessibleDescription = danger ? "On, " + DangerText : on ? "On" : "Off"; Invalidate(); }
        }

        public bool Chevron
        {
            get { return chevron; }
            set { if (chevron == value) return; chevron = value; Invalidate(); }
        }

        int ChevronW { get { return chevron ? UI.S(18) : 0; } }
        string Label { get { return danger && DangerText.Length > 0 ? DangerText : Text; } }

        public ToggleSwitch(string text)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Text = text;
            Font = UI.Font;
            AccessibleRole = AccessibleRole.CheckButton;
            Cursor = Cursors.Hand;
            knob = new Tween(this, 0f, Invalidate);
        }

        public bool On
        {
            get { return on; }
            set { Set(value, false); }
        }

        void Set(bool v, bool animate)
        {
            if (on == v) return;
            on = v;
            AccessibleDescription = on ? "On" : "Off";
            knob.To(on ? 1f : 0f, 170, animate && IsHandleCreated && Visible);
            AccessibilityNotifyClients(AccessibleEvents.StateChange, -1);
        }

        public void SetTheme(Theme t) { th = t; Invalidate(); }

        static Size TrackSize { get { return new Size(UI.S(34), UI.S(18)); } }

        public int PreferredWidth { get { return TrackSize.Width + UI.S(8) + TextRenderer.MeasureText(Label, Font).Width + UI.S(6) + ChevronW; } }

        int MenuLeft { get { return UI.S(2) + TrackSize.Width + UI.S(4); } }

        bool InMenu(int x) { return chevron && x >= MenuLeft; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            downOnMenu = InMenu(e.X);
            if (e.Button == MouseButtons.Right && chevron && MenuRequested != null) MenuRequested(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool m = InMenu(e.X);
            if (m != overMenu) { overMenu = m; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; overMenu = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            MouseEventArgs me = e as MouseEventArgs;
            if (me != null && me.Button == MouseButtons.Right) return;
            if (downOnMenu && MenuRequested != null) { downOnMenu = false; MenuRequested(this, EventArgs.Empty); return; }
            Flip();
        }

        void Flip()
        {
            Set(!on, true);
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        bool spaceDown;

        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Space || (chevron && (keyData == Keys.Down || keyData == (Keys.Alt | Keys.Down))) || base.IsInputKey(keyData); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space && e.Modifiers == Keys.None) { spaceDown = true; e.Handled = e.SuppressKeyPress = true; }
            else if (chevron && e.KeyCode == Keys.Down && MenuRequested != null) { e.Handled = e.SuppressKeyPress = true; MenuRequested(this, EventArgs.Empty); }
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            if (e.KeyCode == Keys.Space && spaceDown) { spaceDown = false; Flip(); e.Handled = true; }
        }

        protected override void OnLeave(EventArgs e) { base.OnLeave(e); spaceDown = false; }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Acc(this); }

        class Acc : ControlAccessibleObject
        {
            readonly ToggleSwitch o;
            public Acc(ToggleSwitch t) : base(t) { o = t; }
            public override AccessibleRole Role { get { return AccessibleRole.CheckButton; } }
            public override string Name { get { return o.Text; } set { } }
            public override AccessibleStates State
            {
                get
                {
                    AccessibleStates s = base.State;
                    if (o.on) s |= AccessibleStates.Checked;
                    return s;
                }
            }
            public override string DefaultAction { get { return o.on ? "Turn off" : "Turn on"; } }
            public override void DoDefaultAction() { o.Flip(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(!Surface.IsEmpty ? Surface : Parent != null ? Parent.BackColor : th.Chrome);
            Size ts = TrackSize;
            Rectangle track = new Rectangle(UI.S(2), (Height - ts.Height) / 2, ts.Width, ts.Height);
            Color red = th.HighContrast ? SystemColors.Highlight : th.Error;
            bool menuHot = hover && overMenu, trackHot = hover && !overMenu;
            if (menuHot && !th.HighContrast) Glyphs.Hover(g, th, th.ButtonHover, new Rectangle(MenuLeft, UI.S(2), Width - MenuLeft, Height - UI.S(4)), UI.S(6));
            if (danger)
            {
                System.Drawing.Drawing2D.SmoothingMode old = g.SmoothingMode;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                RectangleF tf = new RectangleF(track.X + 0.5f, track.Y + 0.5f, track.Width - 1f, track.Height - 1f);
                using (System.Drawing.Drawing2D.GraphicsPath p = Glyphs.Pill(tf))
                using (SolidBrush b = new SolidBrush(trackHot ? Theme.Blend(red, th.Dark ? Color.White : Color.Black, 0.12) : red))
                    g.FillPath(b, p);
                float h = track.Height, d = h - UI.S(6) + (trackHot ? UI.S(1) : 0), cx = track.Right - h / 2f, cy = track.Y + h / 2f;
                using (SolidBrush kb = new SolidBrush(Color.White)) g.FillEllipse(kb, cx - d / 2f, cy - d / 2f, d, d);
                g.SmoothingMode = old;
            }
            else SwitchPaint.Draw(g, track, knob.Value, chevron ? trackHot : hover, Enabled, th);
            Rectangle tr = new Rectangle(track.Right + UI.S(8), 0, Math.Max(1, Width - track.Right - UI.S(8) - ChevronW), Height);
            TextRenderer.DrawText(g, Label, Font, tr, danger ? red : on || menuHot ? th.ChromeFore : th.ChromeDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            if (chevron) Glyphs.Chevron(g, new Rectangle(Width - ChevronW - UI.S(1), 0, ChevronW, Height), danger ? red : menuHot ? th.ChromeFore : th.ChromeDim, UI.S(3), false);
            if (Focused && ShowFocusCues)
            {
                Rectangle ring = Rectangle.Inflate(track, UI.S(2), UI.S(2));
                Glyphs.Ring(g, th.Accent, ring, ring.Height / 2, Glyphs.FocusWidth);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) knob.Dispose();
            base.Dispose(disposing);
        }
    }

    static class Menus
    {
        public static ContextMenuStrip Create(Theme t)
        {
            ContextMenuStrip m = new ThemedMenu();
            m.Renderer = new ThemedRenderer(t);
            m.BackColor = t.MenuBack;
            m.Font = UI.Font;
            m.ShowImageMargin = false;
            m.ShowCheckMargin = true;
            Prepare(m);
            return m;
        }

        static readonly List<ToolStripDropDown> open = new List<ToolStripDropDown>();

        public static void Track(ToolStripDropDown m)
        {
            m.Opened += delegate { if (!open.Contains(m)) open.Add(m); };
            m.Closed += delegate { open.Remove(m); };
            m.Disposed += delegate { open.Remove(m); };
        }

        public static void CloseAll()
        {
            foreach (ToolStripDropDown m in open.ToArray())
            {
                try { m.Close(); } catch { }
            }
            open.Clear();
        }

        public static void Prepare(ToolStripDropDown m)
        {
            Track(m);
            new PopupSkin(m, delegate { ThemedRenderer r = m.Renderer as ThemedRenderer; return r != null ? r.Th : Theme.Light(Color.SteelBlue); });
            if (!(m is ThemedMenu)) m.Padding = new Padding(UI.S(2), UI.S(4), UI.S(2), UI.S(4));
            foreach (ToolStripItem it in m.Items) Pad(it);
            m.ItemAdded += delegate (object o, ToolStripItemEventArgs e) { Pad(e.Item); };
        }

        public static void Round(ToolStripDropDown m)
        {
            ThemedRenderer r = m.Renderer as ThemedRenderer;
            if (r != null) m.BackColor = r.Th.MenuBack;
        }

        static void Pad(ToolStripItem it)
        {
            NoteMenuItem note = it as NoteMenuItem;
            MeterMenuItem meter = it as MeterMenuItem;
            if (note != null) it.Padding = new Padding(it.Padding.Left, note.Heading ? UI.S(6) : 0, it.Padding.Right, note.Heading ? UI.S(2) : UI.S(4));
            else if (meter != null) it.Padding = new Padding(it.Padding.Left, UI.S(4), it.Padding.Right, meter.Extra);
            else if (it is ChoiceMenuItem) it.Padding = new Padding(it.Padding.Left, UI.S(7), it.Padding.Right, ((ChoiceMenuItem)it).Extra);
            else if (it is ToolStripMenuItem) it.Padding = new Padding(it.Padding.Left, UI.S(6), it.Padding.Right, UI.S(6));
            else if (it is ToolStripSeparator) it.Margin = new Padding(0, UI.S(3), 0, UI.S(3));
        }

        public static ToolStripMenuItem Item(string text, bool check, EventHandler click)
        {
            ToolStripMenuItem mi = new ToolStripMenuItem(text);
            mi.Checked = check;
            if (click != null) mi.Click += click;
            return mi;
        }

        public static ToolStripMenuItem Detail(string text, string detail, bool check, EventHandler click)
        {
            DetailMenuItem mi = new DetailMenuItem(text, detail);
            mi.Checked = check;
            if (click != null) mi.Click += click;
            return mi;
        }

        public static ToolStripMenuItem Choice(string text, string below, bool check, EventHandler click)
        {
            ChoiceMenuItem mi = new ChoiceMenuItem(text, below);
            mi.Checked = check;
            if (click != null) mi.Click += click;
            return mi;
        }

        public static ToolStripItem Header(string text, Theme t)
        {
            return Header(text, "", t);
        }

        public static ToolStripItem Header(string text, string detail, Theme t)
        {
            NoteMenuItem l = new NoteMenuItem(text, detail, true);
            l.ForeColor = t.ChromeDim;
            l.Font = Fonts.SmallSemi;
            return l;
        }

        public static ToolStripItem Hint(string text, Theme t)
        {
            NoteMenuItem l = new NoteMenuItem(text, "", false);
            l.ForeColor = t.ChromeDim;
            l.Font = Fonts.Note;
            return l;
        }
    }

    static class CopyBoard
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        static extern bool OpenClipboard(IntPtr owner);
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        static extern bool EmptyClipboard();
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetClipboardData(uint format, IntPtr data);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool CloseClipboard();
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GlobalLock(IntPtr mem);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool GlobalUnlock(IntPtr mem);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GlobalFree(IntPtr mem);

        public static bool SetText(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n").Replace('\0', ' ');
            for (int i = 0; i < 40; i++)
            {
                if (Put(s)) return true;
                System.Threading.Thread.Sleep(i < 10 ? 10 : 30);
            }
            try { Clipboard.SetText(s); return true; } catch (Exception) { return false; }
        }

        static bool Put(string s)
        {
            try
            {
                Form own = Form.ActiveForm ?? (Application.OpenForms.Count > 0 ? Application.OpenForms[0] : null);
                if (!OpenClipboard(own != null && own.IsHandleCreated && !own.InvokeRequired ? own.Handle : IntPtr.Zero)) return false;
                IntPtr mem = IntPtr.Zero;
                try
                {
                    if (!EmptyClipboard()) return false;
                    byte[] raw = System.Text.Encoding.Unicode.GetBytes(s + "\0");
                    mem = GlobalAlloc(0x0002, new UIntPtr((uint)raw.Length));
                    if (mem == IntPtr.Zero) return false;
                    IntPtr at = GlobalLock(mem);
                    if (at == IntPtr.Zero) return false;
                    System.Runtime.InteropServices.Marshal.Copy(raw, 0, at, raw.Length);
                    GlobalUnlock(mem);
                    if (SetClipboardData(13, mem) == IntPtr.Zero) return false;
                    mem = IntPtr.Zero;
                    return true;
                }
                finally
                {
                    if (mem != IntPtr.Zero) GlobalFree(mem);
                    CloseClipboard();
                }
            }
            catch (Exception) { return false; }
        }
    }

    class WheelAcc
    {
        int rem;

        public int Take(int delta, int unit)
        {
            if ((rem > 0 && delta < 0) || (rem < 0 && delta > 0)) rem = 0;
            long total = (long)delta * unit + rem;
            long n = total / 120;
            rem = (int)(total - n * 120);
            return (int)n;
        }

        public int Notches(int delta) { return Take(delta, 1); }
    }

    class ThemedMenu : ContextMenuStrip
    {
        readonly Tween top, tall, seen;
        ToolStripItem lit;

        public ThemedMenu()
        {
            top = new Tween(this, 0, Invalidate);
            tall = new Tween(this, 0, Invalidate);
            seen = new Tween(this, 0, Invalidate);
        }

        protected override Padding DefaultPadding { get { return new Padding(UI.S(6), UI.S(6), UI.S(6), UI.S(6)); } }

        void Aim()
        {
            ToolStripItem on = null;
            foreach (ToolStripItem it in Items) if (it.Selected && it.CanSelect && it is ToolStripMenuItem) on = it;
            if (on == lit) return;
            bool was = lit != null && seen.Target > 0;
            lit = on;
            ThemedRenderer r = Renderer as ThemedRenderer;
            bool move = r == null || !r.Th.HighContrast;
            if (on == null) { seen.To(0, 120, move); return; }
            top.To(on.Bounds.Top, was ? 160 : 0, was && move);
            tall.To(on.Bounds.Height, was ? 160 : 0, was && move);
            seen.To(1, 90, move);
        }

        protected override void OnClosed(ToolStripDropDownClosedEventArgs e) { base.OnClosed(e); lit = null; seen.To(0, 0, false); }

        protected override void OnPaint(PaintEventArgs e) { Aim(); base.OnPaint(e); }

        public void Glow(Graphics g, Theme t)
        {
            if (seen.Value <= 0.01f || lit == null && seen.Target > 0) return;
            Rectangle r = new Rectangle(UI.S(6), (int)Math.Round(top.Value), Width - UI.S(12), (int)Math.Round(tall.Value));
            Color c = Theme.Blend(t.MenuBack, t.MenuHover, seen.Value);
            if (lit != null && !lit.Enabled) Glyphs.DrawRound(g, t.HighContrast ? t.MenuFore : t.Border, new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1), UI.S(9));
            else Glyphs.FillRound(g, c, r, UI.S(9));
        }

        protected override void Dispose(bool disposing) { if (disposing) { top.Dispose(); tall.Dispose(); seen.Dispose(); } base.Dispose(disposing); }
    }

    static class Dialogs
    {
        public static Button MakeButton(string text, Theme t, bool primary)
        {
            if (!t.HighContrast) return new PillButton(text, t, primary);
            Button b = new Button();
            b.Text = text;
            b.Font = UI.Font;
            b.UseMnemonic = false;
            b.BackColor = SystemColors.ButtonFace;
            b.ForeColor = SystemColors.ControlText;
            b.Height = UI.S(32);
            b.Width = Math.Max(UI.S(80), TextRenderer.MeasureText(text, UI.Font).Width + UI.S(32));
            return b;
        }

        public static Label MakeLabel(string text, Theme t, bool dim)
        {
            Label l = new Words();
            l.Text = text;
            l.AutoSize = false;
            l.Font = UI.Font;
            l.ForeColor = dim ? t.ChromeDim : t.ChromeFore;
            l.BackColor = Color.Transparent;
            l.UseMnemonic = false;
            return l;
        }
    }
}

namespace MinGent
{
    class ButtonBar : Control
    {
        readonly List<FlatButton> buttons = new List<FlatButton>();
        readonly List<int> gaps = new List<int>();
        readonly ThemedTip tip = new ThemedTip();
        Theme th = Theme.Light(Color.SteelBlue);

        public ButtonBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) tip.Dispose();
            base.Dispose(disposing);
        }

        public FlatButton Add(string glyph, string tipText, EventHandler click)
        {
            FlatButton b = new FlatButton("", glyph, false);
            b.Click += click;
            tip.SetToolTip(b, tipText);
            b.AccessibleName = tipText;
            buttons.Add(b);
            gaps.Add(0);
            Controls.Add(b);
            return b;
        }

        public void AddGap() { if (gaps.Count > 0) gaps[gaps.Count - 1] = UI.S(8); }

        readonly HashSet<FlatButton> hidden = new HashSet<FlatButton>();

        public void SetShown(FlatButton b, bool on)
        {
            if (on) hidden.Remove(b); else hidden.Add(b);
            b.Visible = on;
            PerformLayout();
        }

        public int PreferredWidth
        {
            get
            {
                int w = UI.S(10);
                for (int i = 0; i < buttons.Count; i++) if (!hidden.Contains(buttons[i])) w += UI.S(32) + UI.S(2) + gaps[i];
                return w;
            }
        }

        public void SetTheme(Theme t)
        {
            th = t;
            tip.Th = t;
            BackColor = t.Pane;
            foreach (FlatButton b in buttons) b.SetTheme(t);
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int b = UI.S(32), y = Math.Max(0, (Height - b) / 2);
            int x = UI.S(4);
            for (int i = 0; i < buttons.Count; i++)
            {
                if (hidden.Contains(buttons[i])) continue;
                buttons[i].SetBounds(x, y, b, b);
                x += b + UI.S(2) + gaps[i];
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Backdrop.Behind(e.Graphics, this, th);
        }

        protected override void WndProc(ref Message m)
        {
            if (WindowFrame.Through(this, ref m, null)) return;
            base.WndProc(ref m);
        }
    }

    static class FolderPicker
    {
        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        class OpenDialog { }

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [System.Runtime.InteropServices.PreserveSig] int Show(IntPtr parent);
            void SetFileTypes(uint count, IntPtr specs);
            void SetFileTypeIndex(uint index);
            void GetFileTypeIndex(out uint index);
            void Advise(IntPtr events, out uint cookie);
            void Unadvise(uint cookie);
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder(IShellItem item);
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection(out IShellItem item);
            void SetFileName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string name);
            void GetFileName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] out string name);
            void SetTitle([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string text);
            void SetFileNameLabel([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
            void AddPlace(IShellItem item, int place);
            void SetDefaultExtension([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string extension);
            void Close(int result);
            void SetClientGuid(ref Guid guid);
            void ClearClientData();
            void SetFilter(IntPtr filter);
        }

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler(IntPtr context, ref Guid handler, ref Guid iid, out IntPtr result);
            void GetParent(out IShellItem parent);
            void GetDisplayName(uint form, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] out string name);
            void GetAttributes(uint mask, out uint attributes);
            void Compare(IShellItem other, uint hint, out int order);
        }

        [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName([System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPWStr)] string path, IntPtr context, ref Guid iid, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Interface)] out IShellItem item);

        const int Cancelled = unchecked((int)0x800704C7);

        public static string Pick(IWin32Window owner, string title, string description, string start)
        {
            bool shown = false;
            try
            {
                IFileDialog d = (IFileDialog)new OpenDialog();
                try
                {
                    uint options;
                    d.GetOptions(out options);
                    d.SetOptions(options | 0x20 | 0x40 | 0x800);
                    if (!string.IsNullOrEmpty(title)) d.SetTitle(title);
                    try
                    {
                        if (!string.IsNullOrEmpty(start) && System.IO.Directory.Exists(start))
                        {
                            Guid iid = typeof(IShellItem).GUID;
                            IShellItem at;
                            SHCreateItemFromParsingName(start, IntPtr.Zero, ref iid, out at);
                            if (at != null) d.SetFolder(at);
                        }
                    }
                    catch { }
                    shown = true;
                    int hr = d.Show(owner != null ? owner.Handle : IntPtr.Zero);
                    if (hr == Cancelled) return null;
                    if (hr != 0) throw new System.Runtime.InteropServices.COMException("folder dialog", hr);
                    IShellItem picked;
                    d.GetResult(out picked);
                    string path;
                    picked.GetDisplayName(0x80058000, out path);
                    return string.IsNullOrEmpty(path) ? null : path;
                }
                finally { try { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(d); } catch { } }
            }
            catch
            {
                if (shown) return null;
            }
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = description ?? title ?? "";
                d.ShowNewFolderButton = true;
                try { if (!string.IsNullOrEmpty(start) && System.IO.Directory.Exists(start)) d.SelectedPath = start; } catch { }
                return d.ShowDialog(owner) == DialogResult.OK ? d.SelectedPath : null;
            }
        }
    }
}
