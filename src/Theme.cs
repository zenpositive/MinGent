using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MinGent
{
    static class Tk
    {
        public const byte Text = 0, Keyword = 1, Type = 2, Number = 3, String = 4, Comment = 5, Preproc = 6,
            Function = 7, Tag = 8, Attr = 9, Variable = 10, Constant = 11, Heading = 12, SelText = 13, Count = 14;
    }

    class Theme
    {
        public string Name;
        public bool Dark, HighContrast;

        public Color Back, Fore, LineNum, LineNumActive, CurLine, Sel, SelInactive, SelFore, Caret;
        public Color FindHi, FindBorder, FindMark, WordHi, BraceBack, BraceBorder, ModUnsaved, ModSaved;

        public Color Chrome, ChromeFore, ChromeDim, TabHover, TabBorder, Accent, Border;
        public Color MenuBack, MenuFore, MenuHover, MenuHoverFore, MenuDisabled;
        public Color StatusBack, StatusFore, StatusBorder;
        public Color InputBack, InputBorder, ButtonHover, ButtonPressed, ToggleOn;
        public Color Thumb, ThumbHover, Error;
        public Color Side, SideHover, SideSel, Pane;
        public Color Card, CardBorder, CardHover, Ctl, CtlHover, CtlBorder, Well, WellBorder, Track, OnAccent, Good;
        public Color Ground, Lit, Edge, EdgeTop, Shine, InputTop, Said;

        public Color Caption, CaptionText, WindowBorder;
        public Color Mark { get { return Dark && !HighContrast ? Good : Accent; } }
        public Color[] Syn = new Color[Tk.Count];

        void StatusLikeChrome()
        {
            StatusBack = HighContrast ? Chrome : Pane;
            StatusFore = ChromeDim;
            StatusBorder = Border;
        }

        static Color C(int rgb)
        {
            int r = (rgb >> 16) & 0xFF, g = (rgb >> 8) & 0xFF, b = rgb & 0xFF, high = Math.Max(r, Math.Max(g, b)), low = Math.Min(r, Math.Min(g, b));
            if (high - low <= 6) r = g = b = (int)Math.Round((r + g + b) / 3.0);
            return Color.FromArgb(255, r, g, b);
        }

        static double Light(int v) { double c = v / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }

        static Color OnTop(Color c) { return 1.05 / (0.2126 * Light(c.R) + 0.7152 * Light(c.G) + 0.0722 * Light(c.B) + 0.05) >= 3 ? C(0xFFFFFF) : C(0x0B0B0B); }

        public static Color Blend(Color a, Color b, double t)
        {
            return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Theme Light(Color accent)
        {
            Theme t = new Theme();
            t.Name = "light";
            t.Dark = false;
            t.Back = C(0xFFFFFF); t.Fore = C(0x1D1D1D);
            t.LineNum = C(0x9A9A9A); t.LineNumActive = C(0x2B2B2B);
            t.CurLine = C(0xF4F4F4); t.Sel = C(0xADD6FF); t.SelInactive = C(0xCFDDEE); t.SelFore = Color.Empty;
            t.Caret = C(0x000000);
            t.FindHi = C(0xFFE28A); t.WordHi = C(0xD5ECCB);
            t.BraceBack = C(0xDCEFD9); t.BraceBorder = C(0x8E8E8E);
            t.ModUnsaved = C(0xF0A030); t.ModSaved = C(0x4CAF50);
            t.Chrome = C(0xF5F5F5); t.ChromeFore = C(0x1D1D1D); t.ChromeDim = C(0x606060);
            t.TabHover = C(0xF1F1F1); t.TabBorder = C(0xE5E5E5); t.Border = C(0xE1E1E1);
            t.MenuBack = C(0xFFFFFF); t.MenuFore = C(0x1D1D1D); t.MenuHover = C(0xF0F0F0); t.MenuDisabled = C(0xA0A0A0);
            t.InputBack = C(0xFFFFFF); t.InputTop = C(0xFFFFFF); t.InputBorder = C(0xD5D5D5); t.ButtonHover = C(0xEFEFEF); t.ButtonPressed = C(0xE4E4E4);
            t.Thumb = C(0xCCCCCC); t.ThumbHover = C(0xA1A1A1); t.Error = C(0xC42B1C);
            t.Ground = C(0xF0F0F0); t.Lit = C(0xFFFFFF); t.Edge = t.EdgeTop = C(0xDFDFDF); t.Shine = Color.Empty; t.Said = C(0xF0F0F0);
            t.Accent = accent;
            t.ToggleOn = Blend(accent, C(0xFFFFFF), 0.78);
            t.FindMark = C(0xE2A400);
            t.Side = t.Ground; t.SideHover = C(0xE7E7E7); t.SideSel = C(0xFFFFFF); t.Pane = C(0xFFFFFF);
            t.Card = C(0xFFFFFF); t.CardBorder = C(0xE3E3E3); t.CardHover = C(0xF6F6F6);
            t.Ctl = C(0xFFFFFF); t.CtlHover = C(0xF3F3F3); t.CtlBorder = C(0xD0D0D0);
            t.Well = C(0xFBFBFB); t.WellBorder = C(0x8A8A8A); t.Track = C(0xE8E8E8);
            t.OnAccent = OnTop(accent); t.Good = C(0x16A34A);
            t.StatusLikeChrome();
            t.Caption = t.Ground; t.CaptionText = t.ChromeFore; t.WindowBorder = Color.Empty; t.FindBorder = Color.Empty;
            int[] s = { 0x1F1F1F, 0x0000FF, 0x267F99, 0x098658, 0xA31515, 0x008000, 0xAF00DB,
                        0x795E26, 0x800000, 0xE50000, 0x001080, 0x0000FF, 0x0451A5, 0x1F1F1F };
            for (int i = 0; i < s.Length; i++) t.Syn[i] = C(s[i]);
            return t;
        }

        public static Theme DarkTheme(Color accent)
        {
            Theme t = new Theme();
            t.Name = "dark";
            t.Dark = true;
            t.Back = C(0x1E1F1E); t.Fore = C(0xDCDEDB);
            t.LineNum = C(0x6E7681); t.LineNumActive = C(0xD0D0D0);
            t.CurLine = C(0x2A2A2A); t.Sel = C(0x264F78); t.SelInactive = C(0x3A4556); t.SelFore = Color.Empty;
            t.Caret = C(0xD8D8D8);
            t.FindHi = C(0x6B4E16); t.WordHi = C(0x36493A);
            t.BraceBack = C(0x2C3A2E); t.BraceBorder = C(0x8A8A8A);
            t.ModUnsaved = C(0xD99A33); t.ModSaved = C(0x57A64A);
            t.Chrome = C(0x222322); t.ChromeFore = C(0xE6E7E5); t.ChromeDim = C(0x9A9D99);
            t.TabHover = C(0x282928); t.TabBorder = C(0x303230); t.Border = C(0x343634);
            t.MenuBack = C(0x2C2D2C); t.MenuFore = C(0xE6E7E5); t.MenuHover = C(0x3B3D3B); t.MenuDisabled = C(0x777A77);
            t.InputBack = C(0x2A2C2A); t.InputTop = C(0x2E302E); t.InputBorder = C(0x3B3E3B); t.ButtonHover = C(0x343634); t.ButtonPressed = C(0x404340);
            t.Thumb = C(0x4A4C4A); t.ThumbHover = C(0x686B68); t.Error = C(0xF48771);
            t.Ground = C(0x141414); t.Lit = C(0x262626); t.Edge = C(0x252725); t.EdgeTop = C(0x343734); t.Shine = Color.FromArgb(20, 255, 255, 255); t.Said = C(0x313431);
            t.Accent = accent;
            t.ToggleOn = Blend(accent, C(0x202020), 0.62);
            t.FindMark = C(0xC8963E);
            t.Side = t.Ground; t.SideHover = C(0x202120); t.SideSel = C(0x282A28); t.Pane = C(0x1E1F1E);
            t.Card = C(0x292A29); t.CardBorder = C(0x343634); t.CardHover = C(0x303230);
            t.Ctl = C(0x353735); t.CtlHover = C(0x3E413E); t.CtlBorder = C(0x434643);
            t.Well = C(0x1C1D1C); t.WellBorder = C(0x767976); t.Track = C(0x1A1B1A);
            t.OnAccent = OnTop(accent); t.Good = C(0x4ADE80);
            t.StatusLikeChrome();
            t.Caption = t.Ground; t.CaptionText = t.ChromeFore; t.WindowBorder = Color.Empty; t.FindBorder = Color.Empty;
            int[] s = { 0xD4D4D4, 0x569CD6, 0x4EC9B0, 0xB5CEA8, 0xCE9178, 0x6A9955, 0xC586C0,
                        0xDCDCAA, 0x569CD6, 0x9CDCFE, 0x9CDCFE, 0x569CD6, 0x569CD6, 0xD4D4D4 };
            for (int i = 0; i < s.Length; i++) t.Syn[i] = C(s[i]);
            return t;
        }

        public static Theme HighContrastTheme()
        {
            Theme t = new Theme();
            t.Name = "highcontrast";
            t.HighContrast = true;
            t.Dark = SystemColors.Window.GetBrightness() < 0.5f;
            t.Back = SystemColors.Window; t.Fore = SystemColors.WindowText;
            t.LineNum = SystemColors.GrayText; t.LineNumActive = SystemColors.WindowText;
            t.CurLine = SystemColors.Window; t.Sel = SystemColors.Highlight; t.SelInactive = SystemColors.Highlight;
            t.SelFore = SystemColors.HighlightText; t.Caret = SystemColors.WindowText;
            t.FindHi = SystemColors.Window; t.WordHi = SystemColors.Window;
            t.BraceBack = SystemColors.Window; t.BraceBorder = SystemColors.WindowText;
            t.ModUnsaved = SystemColors.Highlight; t.ModSaved = SystemColors.GrayText;
            t.Chrome = SystemColors.Control; t.ChromeFore = SystemColors.ControlText; t.ChromeDim = SystemColors.ControlText;
            t.TabHover = SystemColors.Control; t.TabBorder = SystemColors.ControlText; t.Border = SystemColors.ControlText;
            t.MenuBack = SystemColors.Menu; t.MenuFore = SystemColors.MenuText; t.MenuHover = SystemColors.Highlight; t.MenuDisabled = SystemColors.GrayText;
            t.InputBack = SystemColors.Window; t.InputBorder = SystemColors.WindowText;
            t.ButtonHover = SystemColors.Control; t.ButtonPressed = SystemColors.ControlDark; t.ToggleOn = SystemColors.Highlight;
            t.Thumb = SystemColors.ControlDark; t.ThumbHover = SystemColors.ControlText; t.Error = SystemColors.WindowText;
            t.Accent = SystemColors.Highlight;
            for (int i = 0; i < Tk.Count; i++) t.Syn[i] = SystemColors.WindowText;
            t.Syn[Tk.SelText] = SystemColors.HighlightText;
            t.FindMark = SystemColors.WindowText;
            t.MenuHoverFore = SystemColors.HighlightText;
            t.StatusLikeChrome();
            t.StatusFore = SystemColors.ControlText;
            t.Side = SystemColors.Control; t.SideHover = SystemColors.Control; t.SideSel = SystemColors.Highlight; t.Pane = SystemColors.Window;
            t.Card = SystemColors.Window; t.CardBorder = SystemColors.WindowText; t.CardHover = SystemColors.Window;
            t.Ctl = SystemColors.ButtonFace; t.CtlHover = SystemColors.ButtonFace; t.CtlBorder = SystemColors.ControlText;
            t.Well = SystemColors.Window; t.WellBorder = SystemColors.WindowText; t.Track = SystemColors.Window;
            t.OnAccent = SystemColors.HighlightText; t.Good = SystemColors.WindowText;
            t.Ground = SystemColors.Control; t.Lit = t.Back; t.Edge = t.EdgeTop = SystemColors.WindowText; t.Shine = Color.Empty; t.InputTop = t.InputBack; t.Said = SystemColors.Window;
            return t;
        }

        public static bool SystemUsesDark()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("AppsUseLightTheme");
                        if (v is int) return (int)v == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static Color Brand(bool dark) { return dark ? C(0x16A34A) : C(0x15803D); }

        public static Color SystemAccent(bool dark)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                {
                    if (k != null)
                    {
                        byte[] pal = k.GetValue("AccentPalette") as byte[];
                        if (pal != null && pal.Length >= 32)
                        {
                            int i = (dark ? 1 : 4) * 4;
                            return Color.FromArgb(255, pal[i], pal[i + 1], pal[i + 2]);
                        }
                    }
                }
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("AccentColor");
                        if (v is int)
                        {
                            int c = (int)v;
                            Color col = Color.FromArgb(255, c & 0xFF, (c >> 8) & 0xFF, (c >> 16) & 0xFF);
                            return dark ? Blend(col, Color.White, 0.35) : col;
                        }
                    }
                }
            }
            catch { }
            return dark ? Color.FromArgb(0x4C, 0xC2, 0xFF) : Color.FromArgb(0x00, 0x67, 0xC0);
        }
    }

    class MenuColors : ProfessionalColorTable
    {
        readonly Theme t;
        public MenuColors(Theme t) { this.t = t; UseSystemColors = false; }
        public override Color MenuItemSelected { get { return t.MenuHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return t.MenuHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return t.MenuHover; } }
        public override Color MenuItemPressedGradientBegin { get { return t.MenuBack; } }
        public override Color MenuItemPressedGradientMiddle { get { return t.MenuBack; } }
        public override Color MenuItemPressedGradientEnd { get { return t.MenuBack; } }
        public override Color MenuItemBorder { get { return t.MenuHover; } }
        public override Color MenuBorder { get { return t.Border; } }
        public override Color ToolStripDropDownBackground { get { return t.MenuBack; } }
        public override Color ImageMarginGradientBegin { get { return t.MenuBack; } }
        public override Color ImageMarginGradientMiddle { get { return t.MenuBack; } }
        public override Color ImageMarginGradientEnd { get { return t.MenuBack; } }
        public override Color MenuStripGradientBegin { get { return t.Chrome; } }
        public override Color MenuStripGradientEnd { get { return t.Chrome; } }
        public override Color StatusStripGradientBegin { get { return t.StatusBack; } }
        public override Color StatusStripGradientEnd { get { return t.StatusBack; } }
        public override Color ToolStripGradientBegin { get { return t.Chrome; } }
        public override Color ToolStripGradientMiddle { get { return t.Chrome; } }
        public override Color ToolStripGradientEnd { get { return t.Chrome; } }
        public override Color ToolStripBorder { get { return t.Chrome; } }
        public override Color SeparatorDark { get { return t.Border; } }
        public override Color SeparatorLight { get { return t.Border; } }
        public override Color CheckBackground { get { return t.MenuBack; } }
        public override Color CheckSelectedBackground { get { return t.MenuHover; } }
        public override Color CheckPressedBackground { get { return t.MenuHover; } }
        public override Color ButtonSelectedHighlight { get { return t.MenuHover; } }
        public override Color ButtonSelectedGradientBegin { get { return t.MenuHover; } }
        public override Color ButtonSelectedGradientMiddle { get { return t.MenuHover; } }
        public override Color ButtonSelectedGradientEnd { get { return t.MenuHover; } }
        public override Color ButtonSelectedBorder { get { return t.MenuHover; } }
        public override Color ButtonPressedGradientBegin { get { return t.ButtonPressed; } }
        public override Color ButtonPressedGradientMiddle { get { return t.ButtonPressed; } }
        public override Color ButtonPressedGradientEnd { get { return t.ButtonPressed; } }
    }

    class DetailMenuItem : ToolStripMenuItem
    {
        public string Detail = "";

        public DetailMenuItem(string text, string detail) : base(text)
        {
            Detail = detail ?? "";
            if (Detail.Length > 0)
            {
                ShortcutKeyDisplayString = Detail;
                ShowShortcutKeys = true;
            }
        }
    }

    class ChoiceMenuItem : ToolStripMenuItem
    {
        public readonly string Below;
        public int TextLeft = -1;

        public ChoiceMenuItem(string text, string below) : base(text)
        {
            Below = below ?? "";
            AccessibleDescription = Below;
            ShortcutKeyDisplayString = Below;
            ShowShortcutKeys = Below.Length > 0;
        }

        public int Extra { get { return Fonts.Note.Height + UI.S(8); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            ThemedRenderer r = Owner != null ? Owner.Renderer as ThemedRenderer : null;
            if (r == null || TextLeft < 0) return;
            Theme t = r.Th;
            Color c = !Enabled ? t.MenuDisabled : !t.HighContrast ? t.ChromeDim : Selected ? t.MenuHoverFore : t.MenuFore;
            TextRenderer.DrawText(e.Graphics, Below, Fonts.Note, new Rectangle(TextLeft, Height - Padding.Bottom + UI.S(1), Math.Max(1, Width - TextLeft - UI.S(8)), Fonts.Note.Height + UI.S(2)), c,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    class NoteMenuItem : DetailMenuItem
    {
        public readonly bool Heading;

        public NoteMenuItem(string text, string detail, bool heading) : base(text, detail)
        {
            Heading = heading;
            Enabled = false;
            AccessibleRole = heading ? AccessibleRole.Grouping : AccessibleRole.StaticText;
        }

        public override bool CanSelect { get { return false; } }
    }

    class MeterMenuItem : DetailMenuItem
    {
        public readonly double Fraction;
        public readonly string Below;
        public int TextLeft = -1, TextRight = -1;

        public MeterMenuItem(string text, string detail, double fraction, string below) : base(text, detail)
        {
            Fraction = double.IsNaN(fraction) ? 0 : Math.Max(0, Math.Min(1, fraction));
            Below = below ?? "";
            Enabled = false;
            AccessibleRole = AccessibleRole.ProgressBar;
            AccessibleName = text;
            AccessibleDescription = detail + (Below.Length > 0 ? ", " + Below : "");
        }

        public override bool CanSelect { get { return false; } }

        int BarHeight { get { return Math.Max(4, UI.S(6)); } }

        public int Extra { get { return UI.S(5) + BarHeight + (Below.Length > 0 ? UI.S(4) + Fonts.Note.Height : 0) + UI.S(8); } }

        public static Color Level(Theme t, double fraction, Color normal)
        {
            if (t.HighContrast) return t.MenuFore;
            if (fraction >= 0.9) return t.Error;
            if (fraction >= 0.7) return t.Dark ? Color.FromArgb(0xF5, 0x9E, 0x0B) : Color.FromArgb(0xB4, 0x53, 0x09);
            return normal;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            ThemedRenderer r = Owner != null ? Owner.Renderer as ThemedRenderer : null;
            if (r == null || TextLeft < 0) return;
            Theme t = r.Th;
            int left = TextLeft, right = TextRight > TextLeft + UI.S(40) ? TextRight : Width - UI.S(12);
            Rectangle bar = new Rectangle(left, Height - Padding.Bottom + UI.S(5), Math.Max(1, right - left), BarHeight);
            Graphics g = e.Graphics;
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Glyphs.FillRound(g, t.HighContrast ? t.ChromeDim : Theme.Blend(t.ChromeDim, t.MenuBack, t.Dark ? 0.62 : 0.72), bar, bar.Height / 2);
            if (Fraction > 0)
            {
                int fw = Math.Max(bar.Height, (int)Math.Round(bar.Width * Fraction));
                Glyphs.FillRound(g, Level(t, Fraction, t.Accent), new Rectangle(bar.X, bar.Y, fw, bar.Height), bar.Height / 2);
            }
            g.SmoothingMode = old;
            if (Below.Length > 0)
                TextRenderer.DrawText(g, Below, Fonts.Note, new Rectangle(left, bar.Bottom + UI.S(4), bar.Width, Fonts.Note.Height + UI.S(2)), t.HighContrast ? t.MenuFore : t.ChromeDim,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        public static int Inset(Font f, TextFormatFlags flags, bool right)
        {
            if ((flags & TextFormatFlags.NoPadding) != 0) return 0;
            float over = f.Height / 6f;
            if ((flags & TextFormatFlags.LeftAndRightPadding) != 0) over *= 2;
            return (int)Math.Ceiling(right ? over + f.Height / 12f : over);
        }
    }

    class ThemedRenderer : ToolStripProfessionalRenderer
    {
        readonly Theme t;
        public ThemedRenderer(Theme t) : base(new MenuColors(t)) { this.t = t; RoundedEdges = false; }

        public Theme Th { get { return t; } }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            ToolStripItem it = e.Item;
            if (!it.IsOnDropDown) { base.OnRenderMenuItemBackground(e); return; }
            if (!it.Selected || it.Owner is ThemedMenu) return;
            Rectangle hr = new Rectangle(UI.S(3), 0, it.Width - UI.S(6), it.Height);
            if (it.Enabled) Glyphs.FillRound(e.Graphics, t.MenuHover, hr, Relief.Round);
            else Glyphs.DrawRound(e.Graphics, t.HighContrast ? t.MenuFore : t.Border, new Rectangle(hr.X, hr.Y, hr.Width - 1, hr.Height - 1), UI.S(9));
        }

        bool HoverFore(ToolStripItem item)
        {
            return item != null && item.Selected && !t.MenuHoverFore.IsEmpty;
        }

        static Rectangle Content(ToolStripItem it, Rectangle r)
        {
            int top = it.Padding.Top, h = Math.Max(1, it.Height - it.Padding.Vertical);
            return new Rectangle(r.X, top, r.Width, h);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            ToolStripItem it = e.Item;
            if (it is ToolStripMenuItem && it.IsOnDropDown)
            {
                DetailMenuItem dm = it as DetailMenuItem;
                NoteMenuItem note = it as NoteMenuItem;
                MeterMenuItem meter = it as MeterMenuItem;
                ChoiceMenuItem choice = it as ChoiceMenuItem;
                if (choice != null && e.Text == choice.Below && e.Text != choice.Text) return;
                bool detail = dm != null && dm.Detail.Length > 0 && e.Text == dm.Detail && e.Text != dm.Text;
                Color c;
                if (note != null) c = t.HighContrast ? t.MenuFore : t.ChromeDim;
                else if (meter != null) c = detail ? MeterMenuItem.Level(t, meter.Fraction, t.ChromeDim) : t.MenuFore;
                else if (!it.Enabled) c = t.MenuDisabled;
                else if (HoverFore(it)) c = t.MenuHoverFore;
                else c = detail ? t.ChromeDim : t.MenuFore;
                Rectangle box = e.TextRectangle;
                if (!detail && it.Owner is ThemedMenu) box.X += UI.S(6);
                Font font = detail ? Fonts.Note : e.TextFont ?? it.Font;
                TextFormatFlags fl = (detail ? TextFormatFlags.Right | TextFormatFlags.NoPrefix : (e.TextFormat & ~(TextFormatFlags.Top | TextFormatFlags.Bottom | TextFormatFlags.WordBreak)) | TextFormatFlags.EndEllipsis) | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
                if (meter != null)
                {
                    if (detail) meter.TextRight = box.Right - MeterMenuItem.Inset(font, fl, true);
                    else meter.TextLeft = box.X + MeterMenuItem.Inset(font, fl, false);
                }
                int left = box.X + MeterMenuItem.Inset(font, fl, false);
                if (choice != null) choice.TextLeft = left;
                if (((ToolStripMenuItem)it).Checked && !detail)
                {
                    Rectangle row = Content(it, box);
                    int edge = (it.Owner is ThemedMenu ? UI.S(6) : UI.S(3)) - it.Bounds.X, size = UI.S(16);
                    Tick(e.Graphics, new Rectangle(edge + (left - edge - size) / 2, row.Y + (row.Height - size) / 2, size, size), HoverFore(it));
                }
                TextRenderer.DrawText(e.Graphics, e.Text, font, Content(it, box), c, fl);
                return;
            }
            if (it is ToolStripStatusLabel) e.TextColor = t.StatusFore;
            else if (it is ToolStripLabel && it.IsOnDropDown && !t.HighContrast) e.TextColor = it.ForeColor;
            else if (!it.Enabled) e.TextColor = t.MenuDisabled;
            else if (it.IsOnDropDown) e.TextColor = HoverFore(it) ? t.MenuHoverFore : t.MenuFore;
            else e.TextColor = (HoverFore(it) && !it.Pressed) ? t.MenuHoverFore : t.ChromeFore;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = HoverFore(e.Item) ? t.MenuHoverFore : t.MenuFore;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            if (!(e.Item is ToolStripMenuItem && e.Item.IsOnDropDown)) Tick(e.Graphics, e.ImageRectangle, HoverFore(e.Item));
        }

        void Tick(Graphics g, Rectangle r, bool hot)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(hot ? t.MenuHoverFore : t.HighContrast ? t.MenuFore : t.Mark, Math.Max(1.6f, r.Height / 9f)))
            {
                g.DrawLines(p, new PointF[] {
                    new PointF(r.Left + r.Width * 0.22f, r.Top + r.Height * 0.52f),
                    new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.72f),
                    new PointF(r.Left + r.Width * 0.80f, r.Top + r.Height * 0.30f) });
            }
            g.SmoothingMode = old;
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            if (e.Vertical) { base.OnRenderSeparator(e); return; }
            int y = e.Item.Height / 2;
            using (Pen p = new Pen(t.Border))
                e.Graphics.DrawLine(p, UI.S(8), y, e.Item.Width - UI.S(8), y);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { if (!(e.ToolStrip is ThemedMenu)) base.OnRenderImageMargin(e); }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is StatusStrip)
            {
                using (SolidBrush b = new SolidBrush(t.StatusBack)) e.Graphics.FillRectangle(b, e.AffectedBounds);
                return;
            }
            ThemedMenu menu = e.ToolStrip as ThemedMenu;
            if (menu != null) { e.Graphics.Clear(t.MenuBack); menu.Glow(e.Graphics, t); return; }
            base.OnRenderToolStripBackground(e);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is ToolStripDropDown)
            {
                if (Halo.Possible) return;
                using (Pen p = new Pen(t.Border))
                    e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            }
            else if (e.ToolStrip is StatusStrip)
            {
                using (Pen p = new Pen(t.StatusBorder))
                    e.Graphics.DrawLine(p, 0, 0, e.ToolStrip.Width, 0);
            }
        }
    }
}
