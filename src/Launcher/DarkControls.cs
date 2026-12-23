using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using SpeedModCore;

namespace SpeedModLauncher
{
    internal static class Theme
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyDarkScrollbars(Control c)
        {
            if (c == null || !c.IsHandleCreated)
            {
                return;
            }
            try
            {
                SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
            }
            catch
            {
            }
        }

        /// <summary>Quiet dark obsidian caption for windows that keep the standard frame (Win10 1809+ / Win11).</summary>
        public static void ApplyWoodTitleBar(Form f)
        {
            if (f == null || !f.IsHandleCreated)
            {
                return;
            }
            try
            {
                int on = 1;
                DwmSetWindowAttribute(f.Handle, 20, ref on, 4);
                int caption = (19 << 16) | (17 << 8) | 17;  // COLORREF 0x00BBGGRR: #111113
                DwmSetWindowAttribute(f.Handle, 35, ref caption, 4);
                int text = (247 << 16) | (245 << 8) | 245;  // #F5F5F7
                DwmSetWindowAttribute(f.Handle, 36, ref text, 4);
                int border = (44 << 16) | (42 << 8) | 42;   // #2A2A2C
                DwmSetWindowAttribute(f.Handle, 34, ref border, 4);
            }
            catch
            {
            }
        }

        // Midnight blue, brass and ice
        public static readonly Color Bg = Color.FromArgb(12, 25, 43);
        public static readonly Color HeaderBg = Color.FromArgb(16, 31, 53);
        public static readonly Color SidebarBg = Color.FromArgb(7, 20, 41);
        public static readonly Color CardBg = Color.FromArgb(20, 38, 61);
        public static readonly Color CardBorder = Color.FromArgb(132, 102, 68);
        public static readonly Color CardBorderSolid = Color.FromArgb(102, 84, 62);
        public static readonly Color InputBg = Color.FromArgb(9, 23, 41);
        public static readonly Color InputBorder = Color.FromArgb(64, 90, 118);

        public static readonly Color TextPrimary = Color.FromArgb(255, 245, 221);
        public static readonly Color TextMuted = Color.FromArgb(177, 198, 219);
        public static readonly Color TextDim = Color.FromArgb(141, 166, 192);

        public static readonly Color Gold = Color.FromArgb(240, 184, 96);
        public static readonly Color GoldBright = Color.FromArgb(255, 218, 137);
        public static readonly Color GoldBg = Color.FromArgb(38, 34, 26);
        public static readonly Color GoldBorder = Color.FromArgb(182, 148, 86);

        public static readonly Color Teal = Color.FromArgb(35, 139, 219);
        public static readonly Color TealHover = Color.FromArgb(84, 202, 255);
        public static readonly Color TealDown = Color.FromArgb(21, 91, 154);

        public static readonly Color Blue = Teal;
        public static readonly Color BlueHover = TealHover;
        public static readonly Color BlueDown = TealDown;

        public static readonly Color Green = Color.FromArgb(85, 226, 161);
        public static readonly Color GreenSoft = Color.FromArgb(126, 196, 148);   // calm sage for status metadata
        public static readonly Color Amber = Color.FromArgb(245, 179, 76);        // #F5B34C soft amber
        public static readonly Color Red = Color.FromArgb(245, 108, 102);         // #F56C66 soft coral

        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (bounds.Width <= 0f || bounds.Height <= 0f)
            {
                return path;
            }

            float r = Math.Min(radius, Math.Min(bounds.Width, bounds.Height) * 0.5f);
            if (r <= 0.1f)
            {
                path.AddRectangle(bounds);
                return path;
            }

            float d = r * 2f;
            path.AddArc(bounds.X, bounds.Y, d, d, 180f, 90f);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270f, 90f);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0f, 90f);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        public static Color Shade(Color c, float k)
        {
            if (k >= 0f)
            {
                return Color.FromArgb(c.A,
                    (int)(c.R + (255 - c.R) * k), (int)(c.G + (255 - c.G) * k), (int)(c.B + (255 - c.B) * k));
            }
            float m = 1f + k;
            return Color.FromArgb(c.A, (int)(c.R * m), (int)(c.G * m), (int)(c.B * m));
        }
    }

    internal enum ButtonStyle
    {
        PrimaryBlue,
        GoldAccent,
        Secondary,
        Subtle,
        Danger,
        IconCompact,
        WindowChrome,
        NavItem,
        NavActive,
        Play
    }

    internal enum IconKind
    {
        None,
        Minus,
        Plus,
        Reconnect,
        Refresh,
        Folder,
        Minimize,
        Close,
        PlayTriangle
    }

    internal enum PlateKind
    {
        Gold,
        Teal,
        Red,
        Bronze,
        NavActive,
        NavHover,
        Play
    }

    internal enum PillLook
    {
        Pill,
        PlainStatus,
        Medallion,
        GoldPlate,
        TealPlate,
        BronzePlate
    }

    /// <summary>
    /// Tavern skin: loads embedded art ("ui.launcher.&lt;file&gt;"),
    /// caches crisp 3-slice bitmaps, and provides razor-sharp procedural fallbacks.
    /// </summary>
    internal static class Skin
    {
        private static readonly Dictionary<string, Bitmap> RawCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>();
        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();
        private static readonly Dictionary<string, int[]> SliceCaps = BuildSliceCaps();

        public static readonly Color TextOnPlate = Theme.TextPrimary;
        public static readonly Color TextOnGold = Color.FromArgb(244, 217, 158);
        public static readonly Color TextShadow = Color.Empty;

        private static Dictionary<string, int[]> BuildSliceCaps()
        {
            Dictionary<string, int[]> d = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
            string[] tints = new string[] { "gold", "teal", "red", "bronze" };
            string[] states = new string[] { "normal", "hover", "pressed" };
            for (int t = 0; t < tints.Length; t++)
            {
                for (int s = 0; s < states.Length; s++)
                {
                    d["btn_" + tints[t] + "_" + states[s] + ".png"] = new int[] { 34, 34 };
                }
            }
            for (int s = 0; s < states.Length; s++)
            {
                d["btn_play_" + states[s] + ".png"] = new int[] { 42, 42 };
            }
            d["nav_active.png"] = new int[] { 36, 36 };
            d["nav_hover.png"] = new int[] { 36, 36 };
            return d;
        }

        // ------------------------------------------------------------ fonts (display and body fonts)

        public static Font Serif(float size)
        {
            return GetFont("Georgia", size, FontStyle.Bold);
        }

        public static Font Display(float size)
        {
            return GetFont("Georgia", size, FontStyle.Bold);
        }

        public static Font Body(float size)
        {
            return GetFont("Segoe UI", size, FontStyle.Regular);
        }

        public static Font BodySemibold(float size)
        {
            return GetFont("Segoe UI Semibold", size, FontStyle.Regular);
        }

        private static Font GetFont(string family, float size, FontStyle style)
        {
            string key = family + "|" + size.ToString("0.00", CultureInfo.InvariantCulture) + "|" + ((int)style).ToString(CultureInfo.InvariantCulture);
            Font f;
            if (!FontCache.TryGetValue(key, out f))
            {
                try
                {
                    f = new Font(family, size, style);
                }
                catch
                {
                    f = new Font(FontFamily.GenericSansSerif, size, style);
                }
                FontCache[key] = f;
            }
            return f;
        }

        /// <summary>Largest Segoe UI Semibold font (down to minSize) whose single-line text fits maxWidth.</summary>
        public static Font FitText(IDeviceContext dc, string text, float size, int maxWidth, float minSize)
        {
            if (string.IsNullOrEmpty(text))
            {
                return BodySemibold(size);
            }
            float s = size;
            while (s > minSize)
            {
                Font f = BodySemibold(s);
                if (Measure(dc, text, f).Width <= maxWidth)
                {
                    return f;
                }
                s -= 0.25f;
            }
            return BodySemibold(minSize);
        }

        public static Font FitSerif(IDeviceContext dc, string text, float size, int maxWidth, float minSize)
        {
            while (size > minSize && Measure(dc, text, Serif(size)).Width > maxWidth)
            {
                size -= 0.25f;
            }
            return Serif(Math.Max(size, minSize));
        }

        public static Size Measure(IDeviceContext dc, string text, Font f)
        {
            return TextRenderer.MeasureText(dc, text ?? string.Empty, f, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static void DrawText(Graphics g, string text, Font f, Rectangle r, Color color, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            TextRenderer.DrawText(g, text, f, r, color, flags);
        }

        public static void ShadowText(Graphics g, string text, Font f, Rectangle r, Color color, Color shadow, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            if (shadow.A > 0)
            {
                Rectangle s = r;
                s.Offset(0, 1);
                TextRenderer.DrawText(g, text, f, s, shadow, flags);
            }
            TextRenderer.DrawText(g, text, f, r, color, flags);
        }

        // ------------------------------------------------------------ bitmaps

        public static Bitmap Raw(string file)
        {
            Bitmap b;
            if (RawCache.TryGetValue(file, out b))
            {
                return b;
            }
            b = null;
            try
            {
                byte[] data = EmbeddedAssets.ReadAll(EmbeddedAssets.LauncherUiPrefix + file);
                if (data != null && data.Length > 0)
                {
                    using (MemoryStream ms = new MemoryStream(data))
                    using (Image img = Image.FromStream(ms))
                    {
                        b = NewBitmap(img.Width, img.Height);
                        using (Graphics g = Graphics.FromImage(b))
                        {
                            g.CompositingMode = CompositingMode.SourceOver;
                            g.InterpolationMode = InterpolationMode.NearestNeighbor;
                            g.PixelOffsetMode = PixelOffsetMode.Half;
                            g.DrawImage(img, new Rectangle(0, 0, img.Width, img.Height));
                        }
                    }
                }
            }
            catch
            {
                b = null;
            }
            RawCache[file] = b;
            return b;
        }

        public static bool Has(string file)
        {
            return Raw(file) != null;
        }

        public static Bitmap NewBitmap(int w, int h)
        {
            Bitmap b = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppArgb);
            b.SetResolution(96f, 96f);
            return b;
        }

        public static void HighQuality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingQuality = CompositingQuality.Default;
        }

        /// <summary>1:1 copy of a cached bitmap.</summary>
        public static void Blit(Graphics g, Bitmap bmp, int x, int y)
        {
            if (bmp == null)
            {
                return;
            }
            InterpolationMode im = g.InterpolationMode;
            PixelOffsetMode pm = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(bmp, new Rectangle(x, y, bmp.Width, bmp.Height), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel);
            g.InterpolationMode = im;
            g.PixelOffsetMode = pm;
        }

        private static ImageAttributes MakeAttributes(int fx)
        {
            ImageAttributes ia = new ImageAttributes();
            ia.SetWrapMode(WrapMode.TileFlipXY);
            if (fx == 1)
            {
                // disabled: quiet fade
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix00 = 0.72f;
                cm.Matrix11 = 0.72f;
                cm.Matrix22 = 0.72f;
                cm.Matrix33 = 0.48f;
                ia.SetColorMatrix(cm);
            }
            else if (fx == 2)
            {
                // dimmed tint
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix00 = 0.78f;
                cm.Matrix11 = 0.78f;
                cm.Matrix22 = 0.78f;
                cm.Matrix33 = 0.72f;
                ia.SetColorMatrix(cm);
            }
            return ia;
        }

        private static ImageAttributes MakeTintAttributes(Color tint, float alphaScale)
        {
            ImageAttributes ia = new ImageAttributes();
            ia.SetWrapMode(WrapMode.TileFlipXY);
            ColorMatrix cm = new ColorMatrix(new float[][]
            {
                new float[] { tint.R / 255f, 0f, 0f, 0f, 0f },
                new float[] { 0f, tint.G / 255f, 0f, 0f, 0f },
                new float[] { 0f, 0f, tint.B / 255f, 0f, 0f },
                new float[] { 0f, 0f, 0f, alphaScale, 0f },
                new float[] { 0f, 0f, 0f, 0f, 1f }
            });
            ia.SetColorMatrix(cm);
            return ia;
        }

        private static Bitmap FromCache(string key)
        {
            Bitmap b;
            return Cache.TryGetValue(key, out b) ? b : null;
        }

        private static Bitmap Store(string key, Bitmap b)
        {
            Cache[key] = b;
            return b;
        }

        public static Bitmap ApplyFx(Bitmap src, int fx)
        {
            if (fx == 0 || src == null)
            {
                return src;
            }
            Bitmap dst = NewBitmap(src.Width, src.Height);
            using (Graphics g = Graphics.FromImage(dst))
            using (ImageAttributes ia = MakeAttributes(fx))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
            return dst;
        }

        /// <summary>Asset scaled to exactly w x h (null if missing).</summary>
        public static Bitmap Scaled(string file, int w, int h)
        {
            string key = "s|" + file + "|" + w + "|" + h;
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            Bitmap src = Raw(file);
            if (src == null || w <= 0 || h <= 0)
            {
                return null;
            }
            Bitmap b = NewBitmap(w, h);
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = MakeAttributes(0))
            {
                HighQuality(g);
                g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
            return Store(key, b);
        }

        /// <summary>Asset scaled to w x h and softly tinted (for monochrome SF-Symbols-style icons).</summary>
        public static Bitmap TintedGlyph(string file, int size, Color tint, float alphaScale)
        {
            string key = "tg|" + file + "|" + size + "|" + tint.ToArgb() + "|" + ((int)Math.Round(alphaScale * 100f));
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            Bitmap src = Raw(file);
            if (src == null || size <= 0)
            {
                return null;
            }
            Bitmap b = NewBitmap(size, size);
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = MakeTintAttributes(tint, alphaScale))
            {
                HighQuality(g);
                g.DrawImage(src, new Rectangle(0, 0, size, size), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
            }
            return Store(key, b);
        }

        /// <summary>Asset scaled to cover w x h (center crop), null if missing.</summary>
        public static Bitmap Cover(string file, int w, int h)
        {
            string key = "c|" + file + "|" + w + "|" + h;
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            Bitmap src = Raw(file);
            if (src == null || w <= 0 || h <= 0)
            {
                return null;
            }
            float scale = Math.Max(w / (float)src.Width, h / (float)src.Height);
            float sw = w / scale;
            float sh = h / scale;
            Bitmap b = NewBitmap(w, h);
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = MakeAttributes(0))
            {
                HighQuality(g);
                g.DrawImage(src, new Rectangle(0, 0, w, h), (src.Width - sw) * 0.5f, (src.Height - sh) * 0.5f, sw, sh, GraphicsUnit.Pixel, ia);
            }
            return Store(key, b);
        }

        private static int CapOf(string file, Bitmap src, int side)
        {
            int[] caps;
            if (SliceCaps.TryGetValue(file, out caps) && caps[side] > 0)
            {
                return Math.Min(caps[side], src.Width / 2 - 1);
            }
            return (int)Math.Min(src.Height * 0.45f, src.Width * 0.25f);
        }

        /// <summary>Horizontal 3-slice of an asset into w x h (null if missing).</summary>
        public static Bitmap Sliced(string file, int w, int h, int fx)
        {
            string key = "3|" + file + "|" + w + "|" + h + "|" + fx;
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            Bitmap src = Raw(file);
            if (src == null || w <= 0 || h <= 0)
            {
                return null;
            }
            int srcL = CapOf(file, src, 0);
            int srcR = CapOf(file, src, 1);
            float scale = h / (float)src.Height;
            int capL = (int)Math.Round(srcL * scale);
            int capR = (int)Math.Round(srcR * scale);
            if (capL + capR > w)
            {
                float k = w / (float)(capL + capR);
                capL = (int)(capL * k);
                capR = w - capL;
            }
            Bitmap b = NewBitmap(w, h);
            using (Graphics g = Graphics.FromImage(b))
            using (ImageAttributes ia = MakeAttributes(fx))
            {
                HighQuality(g);
                g.DrawImage(src, new Rectangle(0, 0, capL, h), 0, 0, srcL, src.Height, GraphicsUnit.Pixel, ia);
                if (w - capL - capR > 0)
                {
                    g.DrawImage(src, new Rectangle(capL, 0, w - capL - capR, h), srcL, 0, src.Width - srcL - srcR, src.Height, GraphicsUnit.Pixel, ia);
                }
                g.DrawImage(src, new Rectangle(w - capR, 0, capR, h), src.Width - srcR, 0, srcR, src.Height, GraphicsUnit.Pixel, ia);
            }
            return Store(key, b);
        }

        private static string StateName(int state)
        {
            return state == 2 ? "pressed" : (state == 1 ? "hover" : "normal");
        }

        private static string PlateFile(PlateKind kind, int state)
        {
            switch (kind)
            {
                case PlateKind.Gold: return "btn_gold_" + StateName(state) + ".png";
                case PlateKind.Teal: return "btn_teal_" + StateName(state) + ".png";
                case PlateKind.Red: return "btn_red_" + StateName(state) + ".png";
                case PlateKind.NavActive: return "nav_active.png";
                case PlateKind.NavHover: return "nav_hover.png";
                case PlateKind.Play: return "btn_play_" + StateName(state) + ".png";
                default: return "btn_bronze_" + StateName(state) + ".png";
            }
        }

        /// <summary>Quiet frosted glass button/nav plate (embedded 3-slice asset or procedural fallback).</summary>
        public static Bitmap Plate(PlateKind kind, int state, int w, int h, int fx)
        {
            string key = "p|" + (int)kind + "|" + state + "|" + w + "|" + h + "|" + fx;
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            string file = PlateFile(kind, state);
            Bitmap b = Sliced(file, w, h, fx);
            if (b != null)
            {
                return Store(key, b);
            }
            Bitmap proc = NewBitmap(w, h);
            using (Graphics g = Graphics.FromImage(proc))
            {
                HighQuality(g);
                PaintProcPlate(g, kind, state, new Rectangle(0, 0, w, h));
            }
            b = ApplyFx(proc, fx);
            if (!ReferenceEquals(b, proc))
            {
                proc.Dispose();
            }
            return Store(key, b);
        }

        public static Bitmap Gem(int state, int d, int fx)
        {
            string key = "gem|" + state + "|" + d + "|" + fx;
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            Bitmap b = Scaled("gem_round_" + StateName(state) + ".png", d, d);
            if (b != null)
            {
                b = ApplyFx(b, fx);
            }
            else
            {
                Bitmap proc = NewBitmap(d, d);
                using (Graphics g = Graphics.FromImage(proc))
                {
                    HighQuality(g);
                    PaintProcOrb(g, state, new RectangleF(0.5f, 0.5f, d - 1.5f, d - 1.5f));
                }
                b = ApplyFx(proc, fx);
                if (!ReferenceEquals(b, proc))
                {
                    proc.Dispose();
                }
            }
            return Store(key, b);
        }

        public static Bitmap Knob(int d, bool enabled)
        {
            string key = "knob|" + d + "|" + enabled;
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            Bitmap b = Scaled("slider_knob.png", d, d);
            if (b == null)
            {
                b = NewBitmap(d, d);
                using (Graphics g = Graphics.FromImage(b))
                {
                    HighQuality(g);
                    PaintProcKnob(g, new RectangleF(1f, 1f, d - 2f, d - 2f));
                }
            }
            if (!enabled)
            {
                b = ApplyFx(b, 1);
            }
            return Store(key, b);
        }

        public static Bitmap Glyph(string file, int size)
        {
            return Scaled(file, size, size);
        }

        /// <summary>Whisper-thin 1px horizontal hairline fading gently at both ends.</summary>
        public static void DrawDivider(Graphics g, int x, int y, int w)
        {
            if (w <= 4)
            {
                return;
            }
            using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(x, y - 1, w, 2),
                Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 0f))
            {
                ColorBlend cb = new ColorBlend(4);
                cb.Colors = new Color[]
                {
                    Color.FromArgb(0, 255, 255, 255),
                    Color.FromArgb(95, 226, 174, 100),
                    Color.FromArgb(95, 226, 174, 100),
                    Color.FromArgb(0, 255, 255, 255)
                };
                cb.Positions = new float[] { 0f, 0.08f, 0.92f, 1f };
                lb.InterpolationColors = cb;
                using (Pen p = new Pen(lb, 1f))
                {
                    g.DrawLine(p, x, y, x + w, y);
                }
            }
        }

        // ------------------------------------------------------------ procedural Apple frosted fallbacks

        private static void PaintProcPlate(Graphics g, PlateKind kind, int state, Rectangle r)
        {
            RectangleF o = new RectangleF(r.X + 0.5f, r.Y + 0.5f, Math.Max(2f, r.Width - 1.5f), Math.Max(2f, r.Height - 1.5f));
            float rad = Math.Min(10f, o.Height * 0.48f);

            if (kind == PlateKind.Play)
            {
                Color top = state == 1 ? Color.FromArgb(46, 206, 198) : (state == 2 ? Color.FromArgb(24, 152, 146) : Color.FromArgb(34, 186, 178));
                Color bot = state == 1 ? Color.FromArgb(18, 136, 134) : (state == 2 ? Color.FromArgb(12, 96, 96) : Color.FromArgb(14, 118, 118));
                Color rim = state == 1 ? Color.FromArgb(180, 140, 245, 238) : Color.FromArgb(135, 92, 224, 218);
                using (GraphicsPath p = Theme.RoundedRect(o, rad))
                using (LinearGradientBrush fb = new LinearGradientBrush(RectangleF.Inflate(o, 0f, 1f), top, bot, 90f))
                using (Pen rp = new Pen(rim, 1f))
                {
                    g.FillPath(fb, p);
                    g.DrawPath(rp, p);
                }
                using (Pen spec = new Pen(Color.FromArgb(95, 220, 255, 252), 1f))
                {
                    g.DrawLine(spec, o.X + rad, o.Y + 1f, o.Right - rad, o.Y + 1f);
                }
                return;
            }

            if (kind == PlateKind.NavActive)
            {
                rad = Math.Min(10f, o.Height * 0.35f);
                using (GraphicsPath p = Theme.RoundedRect(o, rad))
                using (LinearGradientBrush fb = new LinearGradientBrush(o,
                    Color.FromArgb(46, 216, 177, 104), Color.FromArgb(14, 255, 255, 255), 0f))
                using (Pen rp = new Pen(Color.FromArgb(88, 216, 177, 104), 1f))
                {
                    g.FillPath(fb, p);
                    g.DrawPath(rp, p);
                }
                return;
            }

            if (kind == PlateKind.NavHover)
            {
                rad = Math.Min(10f, o.Height * 0.35f);
                using (GraphicsPath p = Theme.RoundedRect(o, rad))
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(14, 255, 255, 255)))
                using (Pen rp = new Pen(Color.FromArgb(95, 226, 174, 100), 1f))
                {
                    g.FillPath(fb, p);
                    g.DrawPath(rp, p);
                }
                return;
            }

            Color fillTop, fillBot, border;
            if (kind == PlateKind.Gold)
            {
                fillTop = state == 1 ? Color.FromArgb(56, 48, 34) : (state == 2 ? Color.FromArgb(36, 31, 22) : Color.FromArgb(46, 40, 28));
                fillBot = state == 1 ? Color.FromArgb(42, 36, 25) : (state == 2 ? Color.FromArgb(28, 24, 18) : Color.FromArgb(34, 30, 22));
                border = state == 1 ? Color.FromArgb(222, 186, 114) : Color.FromArgb(182, 148, 86);
            }
            else if (kind == PlateKind.Teal)
            {
                fillTop = state == 1 ? Color.FromArgb(30, 66, 64) : (state == 2 ? Color.FromArgb(20, 46, 45) : Color.FromArgb(24, 54, 53));
                fillBot = state == 1 ? Color.FromArgb(22, 50, 49) : (state == 2 ? Color.FromArgb(16, 36, 36) : Color.FromArgb(18, 42, 42));
                border = state == 1 ? Color.FromArgb(150, 56, 204, 196) : Color.FromArgb(115, 44, 181, 172);
            }
            else if (kind == PlateKind.Red)
            {
                fillTop = state == 1 ? Color.FromArgb(72, 38, 42) : (state == 2 ? Color.FromArgb(48, 26, 29) : Color.FromArgb(58, 32, 36));
                fillBot = state == 1 ? Color.FromArgb(54, 28, 32) : (state == 2 ? Color.FromArgb(36, 20, 22) : Color.FromArgb(42, 24, 27));
                border = state == 1 ? Color.FromArgb(148, 232, 122, 132) : Color.FromArgb(108, 212, 108, 118);
            }
            else
            {
                // Neutral quiet frosted glass
                fillTop = state == 1 ? Color.FromArgb(48, 48, 54) : (state == 2 ? Color.FromArgb(30, 30, 34) : Color.FromArgb(38, 38, 42));
                fillBot = state == 1 ? Color.FromArgb(38, 38, 44) : (state == 2 ? Color.FromArgb(24, 24, 28) : Color.FromArgb(30, 30, 34));
                border = state == 1 ? Color.FromArgb(48, 255, 255, 255) : Color.FromArgb(26, 255, 255, 255);
            }

            using (GraphicsPath p = Theme.RoundedRect(o, rad))
            using (LinearGradientBrush fb = new LinearGradientBrush(RectangleF.Inflate(o, 0f, 1f), fillTop, fillBot, 90f))
            using (Pen rp = new Pen(border, 1f))
            {
                g.FillPath(fb, p);
                g.DrawPath(rp, p);
            }
        }

        private static void PaintProcOrb(Graphics g, int state, RectangleF o)
        {
            Color top = state == 1 ? Color.FromArgb(48, 48, 54) : (state == 2 ? Color.FromArgb(28, 28, 32) : Color.FromArgb(36, 36, 40));
            Color bot = state == 1 ? Color.FromArgb(36, 36, 42) : (state == 2 ? Color.FromArgb(22, 22, 26) : Color.FromArgb(28, 28, 32));
            Color rim = state == 1 ? Color.FromArgb(140, 216, 177, 104) : Color.FromArgb(28, 255, 255, 255);
            using (LinearGradientBrush fb = new LinearGradientBrush(RectangleF.Inflate(o, 0f, 1f), top, bot, 90f))
            using (Pen rp = new Pen(rim, 1f))
            {
                g.FillEllipse(fb, o);
                g.DrawEllipse(rp, o);
            }
        }

        public static void PaintProcKnob(Graphics g, RectangleF o)
        {
            RectangleF sh = new RectangleF(o.X, o.Y + 1f, o.Width, o.Height);
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(72, 0, 0, 0)))
            {
                g.FillEllipse(sb, sh);
            }
            using (LinearGradientBrush fb = new LinearGradientBrush(RectangleF.Inflate(o, 0f, 1f),
                Color.FromArgb(252, 252, 255), Color.FromArgb(228, 228, 234), 90f))
            using (Pen rp = new Pen(Color.FromArgb(40, 0, 0, 0), 0.75f))
            {
                g.FillEllipse(fb, o);
                g.DrawEllipse(rp, o);
            }
        }

        public static void PaintProcContent(Graphics g, Rectangle r)
        {
            using (SolidBrush bg = new SolidBrush(Theme.Bg))
            {
                g.FillRectangle(bg, r);
            }
            // Whisper-quiet ambient top-center glow
            using (GraphicsPath ep = new GraphicsPath())
            {
                RectangleF glow = new RectangleF(r.X + r.Width * 0.1f, r.Y - r.Height * 0.35f, r.Width * 0.8f, r.Height * 0.8f);
                ep.AddEllipse(glow);
                using (PathGradientBrush pb = new PathGradientBrush(ep))
                {
                    pb.CenterColor = Color.FromArgb(16, 140, 175, 190);
                    pb.SurroundColors = new Color[] { Color.FromArgb(0, 20, 20, 22) };
                    GraphicsState st = g.Save();
                    g.SetClip(r);
                    g.FillPath(pb, ep);
                    g.Restore(st);
                }
            }
        }

        public static void PaintProcSidebar(Graphics g, Rectangle r)
        {
            using (SolidBrush bg = new SolidBrush(Theme.SidebarBg))
            {
                g.FillRectangle(bg, r);
            }
        }

        /// <summary>Blue enamel panel with a brass rim.</summary>
        public static void DrawPanelFrame(Graphics g, Rectangle r, int radius)
        {
            RectangleF o = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1.5f, r.Height - 1.5f);
            if (o.Width < 8f || o.Height < 8f)
            {
                return;
            }
            using (GraphicsPath p = Theme.RoundedRect(o, radius))
            using (LinearGradientBrush fill = new LinearGradientBrush(o, Color.FromArgb(30, 54, 82), Theme.CardBg, 90f))
            using (Pen rim = new Pen(Theme.CardBorder, 1f))
            {
                g.FillPath(fill, p);
                g.DrawPath(rim, p);
            }
        }

        /// <summary>Sleek Apple dark-glass squircle fallback logo with glowing teal-to-champagne hourglass.</summary>
        public static void DrawLogoFallback(Graphics g, RectangleF r)
        {
            using (GraphicsPath sq = Theme.RoundedRect(r, r.Width * 0.24f))
            using (LinearGradientBrush bg = new LinearGradientBrush(RectangleF.Inflate(r, 0f, 1f),
                Color.FromArgb(30, 32, 36), Color.FromArgb(18, 19, 22), 90f))
            using (LinearGradientBrush rimBr = new LinearGradientBrush(RectangleF.Inflate(r, 1f, 1f),
                Color.FromArgb(145, 56, 204, 196), Color.FromArgb(145, 216, 177, 104), 135f))
            using (Pen rim = new Pen(rimBr, 1.1f))
            {
                g.FillPath(bg, sq);
                g.DrawPath(rim, sq);
            }
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            float dx = r.Width * 0.22f;
            float dy = r.Height * 0.28f;
            using (LinearGradientBrush hgBr = new LinearGradientBrush(r,
                Color.FromArgb(56, 216, 210), Color.FromArgb(234, 199, 132), 90f))
            using (Pen p = new Pen(hgBr, 1.6f))
            {
                p.LineJoin = LineJoin.Round;
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, cx - dx * 1.15f, cy - dy, cx + dx * 1.15f, cy - dy);
                g.DrawLine(p, cx - dx * 1.15f, cy + dy, cx + dx * 1.15f, cy + dy);
                g.DrawLine(p, cx - dx, cy - dy, cx + dx, cy + dy);
                g.DrawLine(p, cx + dx, cy - dy, cx - dx, cy + dy);
            }
        }

        /// <summary>Thin SF-Symbols-style procedural nav icon fallback (0 hourglass, 1 sliders+eye, 2 open book, 3 pulse).</summary>
        public static void DrawNavGlyph(Graphics g, int index, RectangleF r, Color color)
        {
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            float s = r.Width * 0.44f;
            using (Pen p = new Pen(color, 1.45f))
            {
                p.LineJoin = LineJoin.Round;
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                if (index == 0)
                {
                    g.DrawLine(p, cx - s * 0.85f, cy - s * 0.92f, cx + s * 0.85f, cy - s * 0.92f);
                    g.DrawLine(p, cx - s * 0.85f, cy + s * 0.92f, cx + s * 0.85f, cy + s * 0.92f);
                    g.DrawLine(p, cx - s * 0.65f, cy - s * 0.92f, cx + s * 0.65f, cy + s * 0.92f);
                    g.DrawLine(p, cx + s * 0.65f, cy - s * 0.92f, cx - s * 0.65f, cy + s * 0.92f);
                }
                else if (index == 1)
                {
                    g.DrawLine(p, cx - s * 0.95f, cy - s * 0.45f, cx + s * 0.95f, cy - s * 0.45f);
                    g.DrawEllipse(p, cx - s * 0.35f, cy - s * 0.72f, s * 0.54f, s * 0.54f);
                    g.DrawLine(p, cx - s * 0.95f, cy + s * 0.45f, cx + s * 0.95f, cy + s * 0.45f);
                    g.DrawEllipse(p, cx + s * 0.05f, cy + s * 0.18f, s * 0.54f, s * 0.54f);
                }
                else if (index == 2)
                {
                    PointF[] left = new PointF[]
                    {
                        new PointF(cx, cy - s * 0.62f),
                        new PointF(cx - s * 0.92f, cy - s * 0.78f),
                        new PointF(cx - s * 0.92f, cy + s * 0.62f),
                        new PointF(cx, cy + s * 0.78f)
                    };
                    PointF[] right = new PointF[]
                    {
                        new PointF(cx, cy - s * 0.62f),
                        new PointF(cx + s * 0.92f, cy - s * 0.78f),
                        new PointF(cx + s * 0.92f, cy + s * 0.62f),
                        new PointF(cx, cy + s * 0.78f)
                    };
                    g.DrawPolygon(p, left);
                    g.DrawPolygon(p, right);
                }
                else
                {
                    PointF[] pulse = new PointF[]
                    {
                        new PointF(cx - s * 1.0f, cy + s * 0.1f),
                        new PointF(cx - s * 0.45f, cy + s * 0.1f),
                        new PointF(cx - s * 0.18f, cy - s * 0.75f),
                        new PointF(cx + s * 0.18f, cy + s * 0.75f),
                        new PointF(cx + s * 0.46f, cy + s * 0.1f),
                        new PointF(cx + s * 1.0f, cy + s * 0.1f)
                    };
                    g.DrawLines(p, pulse);
                }
            }
        }

        public static void DrawVectorIcon(Graphics g, IconKind kind, RectangleF r, Color color)
        {
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            float stroke = kind == IconKind.Minimize || kind == IconKind.Close ? 1.25f : Math.Max(1.35f, r.Width * 0.105f);

            using (Pen pen = new Pen(color, stroke))
            using (SolidBrush brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                if (kind == IconKind.Minus || kind == IconKind.Minimize)
                {
                    float half = r.Width * 0.34f;
                    g.DrawLine(pen, cx - half, cy, cx + half, cy);
                }
                else if (kind == IconKind.Plus)
                {
                    float half = r.Width * 0.34f;
                    g.DrawLine(pen, cx - half, cy, cx + half, cy);
                    g.DrawLine(pen, cx, cy - half, cx, cy + half);
                }
                else if (kind == IconKind.Close)
                {
                    float half = r.Width * 0.27f;
                    g.DrawLine(pen, cx - half, cy - half, cx + half, cy + half);
                    g.DrawLine(pen, cx - half, cy + half, cx + half, cy - half);
                }
                else if (kind == IconKind.PlayTriangle)
                {
                    float halfH = r.Height * 0.38f;
                    float halfW = r.Width * 0.33f;
                    PointF[] tri = new PointF[]
                    {
                        new PointF(cx - halfW * 0.75f, cy - halfH),
                        new PointF(cx + halfW * 1.1f, cy),
                        new PointF(cx - halfW * 0.75f, cy + halfH)
                    };
                    g.DrawPolygon(pen, tri);
                }
                else if (kind == IconKind.Reconnect || kind == IconKind.Refresh)
                {
                    float rad = r.Width * 0.34f;
                    RectangleF arcRect = new RectangleF(cx - rad, cy - rad, rad * 2f, rad * 2f);
                    g.DrawArc(pen, arcRect, 22f, 282f);

                    double ang = -52.0 * Math.PI / 180.0;
                    float ex = cx + (float)Math.Cos(ang) * rad;
                    float ey = cy + (float)Math.Sin(ang) * rad;
                    float sz = r.Width * 0.20f;
                    PointF[] tri = new PointF[]
                    {
                        new PointF(ex + sz * 0.6f, ey + sz * 0.5f),
                        new PointF(ex - sz * 0.85f, ey + sz * 0.1f),
                        new PointF(ex + sz * 0.1f, ey - sz * 0.85f)
                    };
                    g.FillPolygon(brush, tri);
                }
                else if (kind == IconKind.Folder)
                {
                    float x = r.X + r.Width * 0.10f;
                    float y = r.Y + r.Height * 0.19f;
                    float w = r.Width * 0.80f;
                    float h = r.Height * 0.62f;
                    using (GraphicsPath fp = new GraphicsPath())
                    {
                        fp.AddLine(x, y + h * 0.16f, x, y);
                        fp.AddLine(x, y, x + w * 0.38f, y);
                        fp.AddLine(x + w * 0.38f, y, x + w * 0.48f, y + h * 0.18f);
                        fp.AddLine(x + w * 0.48f, y + h * 0.18f, x + w, y + h * 0.18f);
                        fp.AddLine(x + w, y + h * 0.18f, x + w, y + h);
                        fp.AddLine(x + w, y + h, x, y + h);
                        fp.CloseFigure();
                        using (Pen fpen = new Pen(color, 1.3f))
                        {
                            fpen.LineJoin = LineJoin.Round;
                            g.DrawPath(fpen, fp);
                        }
                    }
                }
            }
        }

        public static string GlyphFile(IconKind kind)
        {
            switch (kind)
            {
                case IconKind.Folder: return "ico_folder.png";
                case IconKind.Refresh: return "ico_refresh.png";
                case IconKind.Reconnect: return "ico_reconnect.png";
                case IconKind.Minimize: return "ico_minimize.png";
                case IconKind.Close: return "ico_close.png";
                default: return null;
            }
        }

        public static void DrawIcon(Graphics g, IconKind kind, Rectangle r, Color color, bool preferVector)
        {
            string file = GlyphFile(kind);
            if (!preferVector && file != null)
            {
                Bitmap b = TintedGlyph(file, r.Width, color, color.A / 255f);
                if (b != null)
                {
                    Blit(g, b, r.X, r.Y);
                    return;
                }
            }
            DrawVectorIcon(g, kind, r, color);
        }

        /// <summary>Quiet dark frosted-glass owner-drawn tooltip.</summary>
        public static void StyleToolTip(ToolTip tip)
        {
            if (tip == null)
            {
                return;
            }
            tip.OwnerDraw = true;
            tip.BackColor = Color.FromArgb(30, 30, 34);
            tip.ForeColor = Theme.TextPrimary;
            const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;
            tip.Popup += delegate(object s, PopupEventArgs e)
            {
                string text = tip.GetToolTip(e.AssociatedControl);
                Size sz = TextRenderer.MeasureText(text ?? string.Empty, Body(8.75f), new Size(330, 0), flags);
                e.ToolTipSize = new Size(Math.Min(354, sz.Width + 20), sz.Height + 14);
            };
            tip.Draw += delegate(object s, DrawToolTipEventArgs e)
            {
                Graphics g = e.Graphics;
                Rectangle r = e.Bounds;
                using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 30, 34)))
                using (Pen border = new Pen(Color.FromArgb(52, 52, 58), 1f))
                {
                    g.FillRectangle(b, r);
                    g.DrawRectangle(border, r.X, r.Y, r.Width - 1, r.Height - 1);
                }
                TextRenderer.DrawText(g, e.ToolTipText, Body(8.75f), new Rectangle(r.X + 10, r.Y + 7, r.Width - 18, r.Height - 10),
                    Theme.TextPrimary, flags);
            };
        }
    }

    internal sealed class KeyChoiceItem
    {
        public string Code;
        public string Display;

        public KeyChoiceItem(string code, string display)
        {
            Code = code;
            Display = display;
        }

        public override string ToString()
        {
            return Display;
        }
    }

    /// <summary>Transparent, double-buffered container (pages, sidebar).</summary>
    internal sealed class SkinPanel : Panel
    {
        public SkinPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
    }

    internal sealed class DarkCard : Panel
    {
        public string Title = string.Empty;
        public int CornerRadius = 8;
        public bool GoldHeaderAccent;
        public bool TitleAlignLeft = true;
        public int DividerY = -1;
        public int[] VerticalHairlines;
        public int VerticalHairlineTop;
        public int VerticalHairlineBottom;

        public DarkCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.HighQuality(g);

            Skin.DrawPanelFrame(g, new Rectangle(0, 0, Width, Height), CornerRadius);

            if (DividerY > 0)
            {
                Skin.DrawDivider(g, 18, DividerY, Width - 36);
            }

            if (VerticalHairlines != null && VerticalHairlineBottom > VerticalHairlineTop)
            {
                using (Pen vp = new Pen(Color.FromArgb(95, 226, 174, 100), 1f))
                {
                    for (int i = 0; i < VerticalHairlines.Length; i++)
                    {
                        g.DrawLine(vp, VerticalHairlines[i], VerticalHairlineTop, VerticalHairlines[i], VerticalHairlineBottom);
                    }
                }
            }

            if (!string.IsNullOrEmpty(Title))
            {
                string text = Title;
                int right = Width - 18;
                foreach (Control c in Controls)
                {
                    if (c.Visible && c.Top < 32 && c.Bottom > 10) right = Math.Min(right, c.Left - 8);
                }
                Font f = Skin.FitSerif(g, text, 10.5f, right - 42, 8f);
                Rectangle tr = new Rectangle(33, 10, Math.Max(40, right - 33), 22);
                using (SolidBrush gem = new SolidBrush(Theme.GoldBright))
                {
                    g.FillPolygon(gem, new Point[] { new Point(22, 15), new Point(26, 21), new Point(22, 27), new Point(18, 21) });
                }
                int start = tr.X + Skin.Measure(g, text, f).Width + 14;
                Skin.DrawDivider(g, start, 21, right - start);
                Skin.DrawText(g, text, f, tr, Theme.GoldBright,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
        }
    }

    internal sealed class RoundButton : Control
    {
        private ButtonStyle _style = ButtonStyle.Secondary;
        private IconKind _icon = IconKind.None;
        private int _cornerRadius = 9;
        private bool _hovered;
        private bool _pressed;

        /// <summary>Sidebar icon (manifest file, e.g. "nav_overview.png") and procedural fallback index.</summary>
        public string NavIconFile;
        public int NavIconIndex = -1;

        public ButtonStyle Style
        {
            get { return _style; }
            set
            {
                if (_style != value)
                {
                    _style = value;
                    Invalidate();
                }
            }
        }

        public IconKind IconKind
        {
            get { return _icon; }
            set { _icon = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public RoundButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 9.25f);
            ForeColor = Theme.TextPrimary;
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _pressed = true;
                Focus();
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_pressed)
            {
                _pressed = false;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            if (!Enabled)
            {
                _hovered = false;
                _pressed = false;
            }
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        private PlateKind PlateForStyle()
        {
            switch (_style)
            {
                case ButtonStyle.PrimaryBlue: return PlateKind.Teal;
                case ButtonStyle.GoldAccent: return PlateKind.Gold;
                case ButtonStyle.Danger: return PlateKind.Red;
                case ButtonStyle.Play: return PlateKind.Play;
                default: return PlateKind.Bronze;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.HighQuality(g);
            if (Width < 4 || Height < 4)
            {
                return;
            }

            int state = !Enabled ? 0 : (_pressed ? 2 : (_hovered ? 1 : 0));
            int fx = Enabled ? 0 : 1;
            bool hasText = !string.IsNullOrEmpty(Text);
            const TextFormatFlags centerFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;

            if (_style == ButtonStyle.NavItem || _style == ButtonStyle.NavActive)
            {
                PaintNav(g, hasText);
                return;
            }

            if (_style == ButtonStyle.WindowChrome)
            {
                PaintWindowChrome(g, state);
                return;
            }

            if (_style == ButtonStyle.IconCompact)
            {
                int d = Math.Min(Width, Height);
                Skin.Blit(g, Skin.Gem(state, d, fx), (Width - d) / 2, (Height - d) / 2);
                int gs = (int)Math.Round(d * 0.48f);
                Rectangle gr = new Rectangle((Width - gs) / 2, (Height - gs) / 2, gs, gs);
                Color gc = !Enabled ? Theme.TextDim : (_hovered ? Theme.TextPrimary : Color.FromArgb(214, 214, 220));
                if (_icon == IconKind.Minus || _icon == IconKind.Plus)
                {
                    Skin.DrawVectorIcon(g, _icon, gr, gc);
                }
                else if (_icon != IconKind.None)
                {
                    Skin.DrawIcon(g, _icon, gr, gc, false);
                }
                else if (hasText)
                {
                    Skin.DrawText(g, Text, Skin.BodySemibold(Font.Size), ClientRectangle, gc, centerFlags);
                }
                return;
            }

            PlateKind kind = PlateForStyle();
            Skin.Blit(g, Skin.Plate(kind, state, Width, Height, fx), 0, 0);

            if (kind == PlateKind.Play)
            {
                Color tc = Enabled ? Color.FromArgb(250, 252, 255) : Color.FromArgb(165, 185, 185);
                if (hasText)
                {
                    int triS = 14;
                    int gap = 7;
                    Font f = Skin.FitText(g, Text, 11f, Math.Max(20, Width - 36 - triS - gap), 8.5f);
                    Size ts = Skin.Measure(g, Text, f);
                    int total = triS + gap + ts.Width;
                    int sx = (Width - total) / 2;
                    Rectangle ir = new Rectangle(sx, (Height - triS) / 2, triS, triS);
                    Skin.DrawVectorIcon(g, IconKind.PlayTriangle, ir, tc);
                    Rectangle tr = new Rectangle(sx + triS + gap, 0, ts.Width + 4, Height);
                    Skin.DrawText(g, Text, f, tr, tc, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                }
                DrawFocus(g);
                return;
            }

            Color textColor;
            if (!Enabled)
            {
                textColor = Theme.TextDim;
            }
            else if (kind == PlateKind.Gold)
            {
                textColor = _hovered ? Color.FromArgb(252, 232, 184) : Skin.TextOnGold;
            }
            else if (kind == PlateKind.Teal)
            {
                textColor = Color.FromArgb(230, 248, 246);
            }
            else if (kind == PlateKind.Red)
            {
                textColor = Color.FromArgb(244, 214, 218);
            }
            else if (_style == ButtonStyle.Subtle)
            {
                textColor = _hovered ? Theme.TextPrimary : Color.FromArgb(212, 212, 218);
            }
            else
            {
                textColor = _hovered ? Color.FromArgb(255, 255, 255) : Color.FromArgb(236, 236, 240);
            }

            int padX = PadX;
            int iconSize = IconSize;
            if (_icon != IconKind.None && hasText)
            {
                int gap = 6;
                int maxText = Math.Max(10, Width - padX * 2 - iconSize - gap);
                Font f = Skin.FitText(g, Text, Font.Size, maxText, 7.25f);
                Size ts = Skin.Measure(g, Text, f);
                int total = iconSize + gap + Math.Min(ts.Width, maxText);
                int sx = (Width - total) / 2;
                Rectangle ir = new Rectangle(sx, (Height - iconSize) / 2, iconSize, iconSize);
                Skin.DrawIcon(g, _icon, ir, textColor, false);
                Rectangle tr = new Rectangle(sx + iconSize + gap, 0, Math.Min(ts.Width, maxText) + 4, Height);
                Skin.DrawText(g, Text, f, tr, textColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            }
            else if (_icon != IconKind.None)
            {
                Rectangle ir = new Rectangle((Width - iconSize) / 2, (Height - iconSize) / 2, iconSize, iconSize);
                Skin.DrawIcon(g, _icon, ir, textColor, false);
            }
            else if (hasText)
            {
                Font f = Skin.FitText(g, Text, Font.Size, Math.Max(10, Width - padX * 2), 7.25f);
                Skin.DrawText(g, Text, f, ClientRectangle, textColor, centerFlags);
            }
            DrawFocus(g);
        }

        private void PaintWindowChrome(Graphics g, int state)
        {
            bool isClose = _icon == IconKind.Close;
            if (state == 1 || state == 2)
            {
                RectangleF r = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
                Color bg = isClose
                    ? (state == 2 ? Color.FromArgb(140, 210, 68, 68) : Color.FromArgb(75, 224, 78, 78))
                    : (state == 2 ? Color.FromArgb(32, 255, 255, 255) : Color.FromArgb(95, 226, 174, 100));
                using (GraphicsPath p = Theme.RoundedRect(r, 7f))
                using (SolidBrush b = new SolidBrush(bg))
                {
                    g.FillPath(b, p);
                }
            }
            int gs = 14;
            Rectangle gr = new Rectangle((Width - gs) / 2, (Height - gs) / 2, gs, gs);
            Color gc = state > 0 ? Theme.TextPrimary : Theme.TextMuted;
            Skin.DrawVectorIcon(g, _icon, gr, gc);
        }

        private int PadX
        {
            get { return Math.Max(8, (int)(Height * 0.28f)); }
        }

        private int IconSize
        {
            get { return _icon != IconKind.None ? Math.Min(15, Math.Max(12, Height - 15)) : 0; }
        }

        private int NavIconSize
        {
            get { return 18; }
        }

        /// <summary>Width available for the caption (used to give button groups one uniform font size).</summary>
        public int TextMaxWidth()
        {
            if (_style == ButtonStyle.NavItem || _style == ButtonStyle.NavActive)
            {
                return Math.Max(10, Width - (14 + NavIconSize + 10) - 10);
            }
            int w = Width - PadX * 2;
            if (_icon != IconKind.None)
            {
                w -= IconSize + 6;
            }
            return Math.Max(10, w);
        }

        public float FitFontSize(float baseSize, float minSize)
        {
            string text = Text ?? string.Empty;
            int maxW = TextMaxWidth();
            float s = baseSize;
            while (s > minSize)
            {
                Size sz = TextRenderer.MeasureText(text, Skin.BodySemibold(s), new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                if (sz.Width <= maxW)
                {
                    return s;
                }
                s -= 0.25f;
            }
            return minSize;
        }

        private void DrawFocus(Graphics g)
        {
            if (Focused && Enabled && ShowFocusCues)
            {
                using (Pen fp = new Pen(Color.FromArgb(195, 85, 200, 255), 1f))
                using (GraphicsPath p = Theme.RoundedRect(new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f), Math.Min(10f, Height * 0.45f)))
                {
                    g.DrawPath(fp, p);
                }
            }
        }

        private void PaintNav(Graphics g, bool hasText)
        {
            bool active = _style == ButtonStyle.NavActive;
            if (active)
            {
                Skin.Blit(g, Skin.Plate(PlateKind.NavActive, 0, Width, Height, 0), 0, 0);
            }
            else if (_hovered)
            {
                Skin.Blit(g, Skin.Plate(PlateKind.NavHover, 0, Width, Height, 0), 0, 0);
            }

            int sz = NavIconSize;
            int ix = 14;
            int iy = (Height - sz) / 2;
            Color iconTint = active ? Theme.GoldBright : (_hovered ? Theme.TextPrimary : Color.FromArgb(176, 211, 251));
            float iconAlpha = active ? 1f : (_hovered ? 0.96f : 0.80f);
            Bitmap icon = string.IsNullOrEmpty(NavIconFile) ? null : Skin.TintedGlyph(NavIconFile, sz, iconTint, iconAlpha);
            if (icon != null)
            {
                Skin.Blit(g, icon, ix, iy);
            }
            else if (NavIconIndex >= 0)
            {
                Skin.DrawNavGlyph(g, NavIconIndex, new RectangleF(ix, iy, sz, sz), iconTint);
            }

            if (hasText)
            {
                int tx = ix + sz + 11;
                int maxW = TextMaxWidth();
                Font f = active ? Skin.FitText(g, Text, Font.Size, maxW, 7.75f) : Skin.Body(Font.Size);
                if (!active && Skin.Measure(g, Text, f).Width > maxW)
                {
                    f = Skin.FitText(g, Text, Font.Size, maxW, 7.75f);
                }
                Color c = active ? Theme.TextPrimary : (_hovered ? Color.FromArgb(236, 236, 240) : Color.FromArgb(207, 226, 247));
                Skin.DrawText(g, Text, f, new Rectangle(tx, 0, maxW + 6, Height), c,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }
            if (Focused && ShowFocusCues)
            {
                DrawFocus(g);
            }
        }
    }

    internal sealed class DarkSlider : Control
    {
        private const int Pad = 11;
        private float _min = 1f;
        private float _max = 10f;
        private float _step = 0.5f;
        private float _value = 3f;
        private bool _dragging;
        private bool _hovered;

        public event EventHandler ValueChanged;
        public event EventHandler DragCompleted;

        public float MinValue
        {
            get { return _min; }
            set { _min = value; Value = _value; Invalidate(); }
        }

        public float MaxValue
        {
            get { return _max; }
            set
            {
                _max = Math.Max(_min + 0.5f, value);
                Value = _value;
                Invalidate();
            }
        }

        public float StepSize
        {
            get { return _step; }
            set { _step = Math.Max(0.05f, value); }
        }

        public float Value
        {
            get { return _value; }
            set
            {
                float snapped = Snap(value);
                if (Math.Abs(snapped - _value) > 0.0001f)
                {
                    _value = snapped;
                    Invalidate();
                    if (ValueChanged != null)
                    {
                        ValueChanged(this, EventArgs.Empty);
                    }
                }
            }
        }

        public DarkSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
        }

        public void SetValueSilent(float value)
        {
            float snapped = Snap(value);
            if (Math.Abs(snapped - _value) > 0.0001f)
            {
                _value = snapped;
                Invalidate();
            }
        }

        private float Snap(float v)
        {
            if (v < _min) v = _min;
            if (v > _max) v = _max;
            float steps = (float)Math.Round((v - _min) / _step, MidpointRounding.AwayFromZero);
            float res = _min + steps * _step;
            if (res < _min) res = _min;
            if (res > _max) res = _max;
            return (float)Math.Round(res, 2);
        }

        private void UpdateFromMouse(int x)
        {
            int trackW = Math.Max(10, Width - Pad * 2);
            float t = (float)(x - Pad) / trackW;
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            Value = _min + t * (_max - _min);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                _dragging = true;
                Focus();
                UpdateFromMouse(e.X);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
            {
                UpdateFromMouse(e.X);
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging)
            {
                _dragging = false;
                Invalidate();
                if (DragCompleted != null)
                {
                    DragCompleted(this, EventArgs.Empty);
                }
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Enabled)
            {
                Value = _value + (e.Delta > 0 ? _step : -_step);
                if (DragCompleted != null)
                {
                    DragCompleted(this, EventArgs.Empty);
                }
            }
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.HighQuality(g);

            int trackW = Math.Max(10, Width - Pad * 2);
            float trackH = 6f;
            float trackY = (Height - trackH) * 0.5f;
            float ratio = (_max > _min) ? (_value - _min) / (_max - _min) : 0f;
            float fillW = Math.Max(0f, trackW * ratio);

            // Razor-thin matte track
            RectangleF trackRect = new RectangleF(Pad, trackY, trackW, trackH);
            using (GraphicsPath tp = Theme.RoundedRect(trackRect, trackH * 0.5f))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(57, 79, 104)))
            {
                g.FillPath(tb, tp);
            }

            // Ice blue fill
            if (fillW > 1.5f)
            {
                RectangleF activeRect = new RectangleF(Pad, trackY, fillW, trackH);
                using (GraphicsPath ap = Theme.RoundedRect(activeRect, trackH * 0.5f))
                using (LinearGradientBrush lgb = new LinearGradientBrush(
                    new PointF(Pad - 1f, trackY), new PointF(Pad + Math.Max(4f, fillW) + 1f, trackY),
                    Enabled ? Color.FromArgb(21, 136, 245) : Color.FromArgb(90, 90, 96),
                    Enabled ? Color.FromArgb(87, 226, 255) : Color.FromArgb(110, 110, 116)))
                {
                    g.FillPath(lgb, ap);
                }
            }

            // Faceted slider gem
            float thumbX = Pad + fillW;
            float thumbY = trackY + trackH * 0.5f;
            float kd = (_dragging || _hovered) && Enabled ? 21f : 19f;

            if ((_dragging || _hovered) && Enabled)
            {
                using (SolidBrush halo = new SolidBrush(Color.FromArgb(28, 255, 255, 255)))
                {
                    g.FillEllipse(halo, thumbX - kd * 0.5f - 3f, thumbY - kd * 0.5f - 3f, kd + 6f, kd + 6f);
                }
            }

            Bitmap knobAsset = Skin.Knob((int)Math.Round(kd), Enabled);
            if (knobAsset != null && Skin.Has("slider_knob.png"))
            {
                Skin.Blit(g, knobAsset, (int)Math.Round(thumbX - knobAsset.Width * 0.5f), (int)Math.Round(thumbY - knobAsset.Height * 0.5f));
            }
            else
            {
                Skin.PaintProcKnob(g, new RectangleF(thumbX - kd * 0.5f, thumbY - kd * 0.5f, kd, kd));
            }
        }
    }

    internal sealed class DarkToggle : Control
    {
        private bool _checked;
        private bool _hovered;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                    if (CheckedChanged != null)
                    {
                        CheckedChanged(this, EventArgs.Empty);
                    }
                }
            }
        }

        public DarkToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9f);
            ForeColor = Theme.TextPrimary;
            BackColor = Color.Transparent;
            Size = new Size(220, 24);
        }

        public void SetCheckedSilent(bool value)
        {
            if (_checked != value)
            {
                _checked = value;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                Checked = !Checked;
            }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.HighQuality(g);

            float swX = 0.5f;
            float swW = 36f;
            float swH = 20f;
            float swY = (Height - swH) * 0.5f;
            RectangleF swRect = new RectangleF(swX, swY, swW, swH);

            bool isOn = _checked && Enabled;
            bool isHot = _hovered && Enabled;

            // 1. Toggle track
            using (GraphicsPath trackPath = Theme.RoundedRect(swRect, swH * 0.5f))
            {
                Color trackFill = !Enabled
                    ? Color.FromArgb(36, 36, 40)
                    : (isOn
                        ? (isHot ? Color.FromArgb(31, 151, 225) : Color.FromArgb(12, 105, 192))
                        : (isHot ? Color.FromArgb(52, 52, 58) : Color.FromArgb(42, 42, 46)));
                Color trackRim = isOn
                    ? Color.FromArgb(42, 255, 255, 255)
                    : Color.FromArgb(isHot ? 44 : 30, 255, 255, 255);
                using (SolidBrush tb = new SolidBrush(trackFill))
                using (Pen tp = new Pen(trackRim, 1f))
                {
                    g.FillPath(tb, trackPath);
                    g.DrawPath(tp, trackPath);
                }
            }

            // 2. Ivory thumb with a drop shadow
            float thumbD = 16f;
            float pad = 2f;
            float tx = _checked ? (swX + swW - thumbD - pad) : (swX + pad);
            float ty = swY + pad;

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(65, 0, 0, 0)))
            {
                g.FillEllipse(sh, tx, ty + 1f, thumbD, thumbD);
            }
            Color thumbTop = Enabled ? Color.FromArgb(255, 251, 216) : Color.FromArgb(148, 148, 154);
            Color thumbBot = Enabled ? Color.FromArgb(241, 186, 92) : Color.FromArgb(132, 132, 138);
            using (LinearGradientBrush kb = new LinearGradientBrush(new RectangleF(tx, ty - 0.5f, thumbD, thumbD + 1f), thumbTop, thumbBot, 90f))
            {
                g.FillEllipse(kb, tx, ty, thumbD, thumbD);
            }

            // 3. Clean sans-serif label
            if (!string.IsNullOrEmpty(Text))
            {
                int textX = (int)(swX + swW) + 10;
                Rectangle textRect = new Rectangle(textX, 0, Math.Max(10, Width - textX), Height);
                Color tc = !Enabled ? Theme.TextDim : (isOn || isHot ? ForeColor : Color.FromArgb(214, 214, 220));
                Skin.DrawText(g, Text, Font, textRect, tc,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }
    }

    /// <summary>Quiet matte dark inset field with 1px translucent hairline (inputs, combos).</summary>
    internal static class InsetField
    {
        public static void Paint(Graphics g, RectangleF r, bool hot, bool focused)
        {
            float rad = 8f;
            using (GraphicsPath path = Theme.RoundedRect(r, rad))
            using (SolidBrush fill = new SolidBrush(Theme.InputBg))
            {
                g.FillPath(fill, path);
                Color border = focused
                    ? Color.FromArgb(190, 64, 176, 254)
                    : (hot ? Color.FromArgb(46, 255, 255, 255) : Theme.InputBorder);
                using (Pen rim = new Pen(border, 1f))
                {
                    g.DrawPath(rim, path);
                }
            }
        }
    }

    internal sealed class DarkStepper : Control
    {
        private decimal _min = 0.25m;
        private decimal _max = 2.0m;
        private decimal _increment = 0.25m;
        private decimal _value = 1.0m;
        private int _decimalPlaces = 2;
        private int _hoverZone; // 0 = none, -1 = minus, 1 = plus
        private int _pressZone;

        public event EventHandler ValueChanged;

        public decimal MinValue
        {
            get { return _min; }
            set { _min = value; Value = _value; Invalidate(); }
        }

        public decimal MaxValue
        {
            get { return _max; }
            set { _max = value; Value = _value; Invalidate(); }
        }

        public decimal Increment
        {
            get { return _increment; }
            set { _increment = value; }
        }

        public int DecimalPlaces
        {
            get { return _decimalPlaces; }
            set { _decimalPlaces = value; Invalidate(); }
        }

        public decimal Value
        {
            get { return _value; }
            set
            {
                decimal clamped = Clamp(value);
                if (clamped != _value)
                {
                    _value = clamped;
                    Invalidate();
                    if (ValueChanged != null)
                    {
                        ValueChanged(this, EventArgs.Empty);
                    }
                }
            }
        }

        public DarkStepper()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            Font = new Font("Segoe UI Semibold", 8.75f);
            ForeColor = Theme.TextPrimary;
            BackColor = Color.Transparent;
            Size = new Size(88, 28);
        }

        public void SetValueSilent(decimal value)
        {
            decimal clamped = Clamp(value);
            if (clamped != _value)
            {
                _value = clamped;
                Invalidate();
            }
        }

        private decimal Clamp(decimal v)
        {
            if (v < _min) return _min;
            if (v > _max) return _max;
            return v;
        }

        private int HitZone(int x)
        {
            int btnW = Math.Min(26, Width / 3);
            if (x < btnW) return -1;
            if (x > Width - btnW) return 1;
            return 0;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int z = HitZone(e.X);
            if (z != _hoverZone)
            {
                _hoverZone = z;
                Cursor = z != 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverZone = 0;
            _pressZone = 0;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                int z = HitZone(e.X);
                _pressZone = z;
                if (z == -1) Value = _value - _increment;
                else if (z == 1) Value = _value + _increment;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_pressZone != 0)
            {
                _pressZone = 0;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Enabled)
            {
                Value = _value + (e.Delta > 0 ? _increment : -_increment);
            }
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.HighQuality(g);

            int btnW = Math.Min(26, Width / 3);
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float rad = Math.Min(9f, rect.Height * 0.48f);

            using (GraphicsPath pill = Theme.RoundedRect(rect, rad))
            {
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(12, 27, 46)))
                {
                    g.FillPath(bg, pill);
                }

                // Subtle zone highlight when hovering/pressing - or +
                if (_hoverZone != 0 && Enabled)
                {
                    bool canStep = _hoverZone < 0 ? _value > _min : _value < _max;
                    if (canStep)
                    {
                        GraphicsState st = g.Save();
                        g.SetClip(pill, CombineMode.Intersect);
                        RectangleF zr = _hoverZone < 0
                            ? new RectangleF(0f, 0f, btnW, Height)
                            : new RectangleF(Width - btnW, 0f, btnW, Height);
                        using (SolidBrush hb = new SolidBrush(Color.FromArgb(_pressZone == _hoverZone ? 26 : 14, 255, 255, 255)))
                        {
                            g.FillRectangle(hb, zr);
                        }
                        g.Restore(st);
                    }
                }

                using (Pen rim = new Pen(Color.FromArgb(_hoverZone != 0 ? 38 : 24, 255, 255, 255), 1f))
                {
                    g.DrawPath(rim, pill);
                }
            }

            PaintGlyph(g, new RectangleF(2f, 0f, btnW - 2f, Height), -1);
            PaintGlyph(g, new RectangleF(Width - btnW, 0f, btnW - 2f, Height), 1);

            string fmt = _decimalPlaces == 0 ? "0" : "0.##";
            string text = _value.ToString(fmt, CultureInfo.InvariantCulture);
            TextRenderer.DrawText(g, text, Font, new Rectangle(btnW - 2, 0, Width - btnW * 2 + 4, Height),
                Enabled ? Theme.TextPrimary : Theme.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void PaintGlyph(Graphics g, RectangleF r, int zone)
        {
            bool canStep = zone < 0 ? _value > _min : _value < _max;
            bool hot = _hoverZone == zone && canStep && Enabled;
            Color gc = !canStep || !Enabled ? Theme.TextDim : (hot ? Theme.TextPrimary : Theme.TextMuted);
            using (Pen p = new Pen(gc, 1.3f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                float cx = r.X + r.Width * 0.5f;
                float cy = r.Y + r.Height * 0.5f;
                float half = 3.8f;
                g.DrawLine(p, cx - half, cy, cx + half, cy);
                if (zone > 0)
                {
                    g.DrawLine(p, cx, cy - half, cx, cy + half);
                }
            }
        }
    }

    internal sealed class DarkComboBox : Control
    {
        public readonly List<object> Items = new List<object>();

        private int _selectedIndex = -1;
        private bool _hovered;
        private bool _dropped;
        private ToolStripDropDown _dropDown;
        private ListBox _listBox;

        public event EventHandler SelectedIndexChanged;

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int clamped = (value >= 0 && value < Items.Count) ? value : -1;
                if (clamped != _selectedIndex)
                {
                    _selectedIndex = clamped;
                    Invalidate();
                    if (SelectedIndexChanged != null)
                    {
                        SelectedIndexChanged(this, EventArgs.Empty);
                    }
                }
            }
        }

        public object SelectedItem
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < Items.Count) ? Items[_selectedIndex] : null; }
        }

        public DarkComboBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            BackColor = Color.Transparent;
            ForeColor = Theme.TextPrimary;
            Font = new Font("Segoe UI", 8.75f);
            Size = new Size(160, 28);
        }

        public void AddItems(object[] items)
        {
            if (items != null)
            {
                Items.AddRange(items);
                Invalidate();
            }
        }

        private void EnsureDropDown()
        {
            if (_dropDown != null)
            {
                return;
            }

            _listBox = new ListBox();
            _listBox.BorderStyle = BorderStyle.None;
            _listBox.DrawMode = DrawMode.OwnerDrawFixed;
            _listBox.ItemHeight = 24;
            _listBox.BackColor = Color.FromArgb(12, 28, 46);
            _listBox.ForeColor = Theme.TextPrimary;
            _listBox.Font = Font;
            _listBox.IntegralHeight = false;
            _listBox.HandleCreated += delegate { Theme.ApplyDarkScrollbars(_listBox); };
            _listBox.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= _listBox.Items.Count)
                {
                    return;
                }
                bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
                using (SolidBrush br = new SolidBrush(selected ? Color.FromArgb(29, 68, 105) : _listBox.BackColor))
                {
                    e.Graphics.FillRectangle(br, e.Bounds);
                }
                if (selected)
                {
                    using (SolidBrush bar = new SolidBrush(Theme.Teal))
                    {
                        e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 4, 2, e.Bounds.Height - 8);
                    }
                }
                Rectangle tr = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 14), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, _listBox.Items[e.Index].ToString(), _listBox.Font, tr,
                    selected ? Theme.TextPrimary : Color.FromArgb(214, 214, 220),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            };
            _listBox.MouseMove += delegate(object s, MouseEventArgs e)
            {
                int idx = _listBox.IndexFromPoint(e.Location);
                if (idx >= 0 && idx < _listBox.Items.Count && _listBox.SelectedIndex != idx)
                {
                    _listBox.SelectedIndex = idx;
                }
            };
            _listBox.MouseClick += delegate(object s, MouseEventArgs e)
            {
                int idx = _listBox.IndexFromPoint(e.Location);
                if (idx >= 0)
                {
                    SelectedIndex = idx;
                    _dropDown.Close();
                }
            };
            _listBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && _listBox.SelectedIndex >= 0)
                {
                    SelectedIndex = _listBox.SelectedIndex;
                    _dropDown.Close();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    _dropDown.Close();
                    e.Handled = true;
                }
            };

            ToolStripControlHost host = new ToolStripControlHost(_listBox);
            host.AutoSize = false;
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;

            _dropDown = new ToolStripDropDown();
            _dropDown.AutoSize = true;
            _dropDown.Padding = new Padding(1);
            _dropDown.Margin = Padding.Empty;
            _dropDown.BackColor = Color.FromArgb(56, 56, 62);
            _dropDown.Items.Add(host);
            _dropDown.Closed += delegate
            {
                _dropped = false;
                Invalidate();
            };
        }

        private void ToggleDropDown()
        {
            if (Items.Count == 0 || !Enabled)
            {
                return;
            }

            EnsureDropDown();
            if (_dropDown.Visible)
            {
                _dropDown.Close();
                return;
            }

            _listBox.BeginUpdate();
            _listBox.Items.Clear();
            for (int i = 0; i < Items.Count; i++)
            {
                _listBox.Items.Add(Items[i]);
            }
            if (_selectedIndex >= 0 && _selectedIndex < _listBox.Items.Count)
            {
                _listBox.SelectedIndex = _selectedIndex;
            }
            _listBox.EndUpdate();

            int visibleRows = Math.Min(10, Math.Max(1, Items.Count));
            int listH = visibleRows * _listBox.ItemHeight + 4;
            _listBox.Size = new Size(Math.Max(100, Width - 2), listH);
            ToolStripControlHost host = (ToolStripControlHost)_dropDown.Items[0];
            host.Size = _listBox.Size;

            _dropped = true;
            Invalidate();
            _dropDown.Show(this, new Point(0, Height + 2));
            _listBox.Focus();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                Focus();
                ToggleDropDown();
            }
            base.OnMouseDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down && _selectedIndex < Items.Count - 1)
            {
                SelectedIndex = _selectedIndex + 1;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Up && _selectedIndex > 0)
            {
                SelectedIndex = _selectedIndex - 1;
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                ToggleDropDown();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Enabled && Items.Count > 0)
            {
                int next = _selectedIndex + (e.Delta > 0 ? -1 : 1);
                if (next >= 0 && next < Items.Count)
                {
                    SelectedIndex = next;
                }
            }
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.HighQuality(g);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            InsetField.Paint(g, rect, _hovered, _dropped || (Focused && ShowFocusCues));

            string text = SelectedItem != null ? SelectedItem.ToString() : string.Empty;
            Rectangle textRect = new Rectangle(11, 0, Math.Max(10, Width - 34), Height);
            TextRenderer.DrawText(g, text, Font, textRect, Enabled ? Theme.TextPrimary : Theme.TextDim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Dropdown chevron
            float cx = Width - 14f;
            float cy = Height * 0.5f;
            using (Pen ap = new Pen(_hovered || _dropped ? Theme.TextPrimary : Theme.TextMuted, 1.35f))
            {
                ap.StartCap = LineCap.Round;
                ap.EndCap = LineCap.Round;
                if (_dropped)
                {
                    g.DrawLine(ap, cx - 3.6f, cy + 1.8f, cx, cy - 1.8f);
                    g.DrawLine(ap, cx, cy - 1.8f, cx + 3.6f, cy + 1.8f);
                }
                else
                {
                    g.DrawLine(ap, cx - 3.6f, cy - 1.8f, cx, cy + 2f);
                    g.DrawLine(ap, cx, cy + 2f, cx + 3.6f, cy - 1.8f);
                }
            }
        }
    }

    internal sealed class DarkProgressBar : Control
    {
        private int _value;
        private bool _active;

        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(0, Math.Min(100, value));
                if (v != _value)
                {
                    _value = v;
                    Invalidate();
                }
            }
        }

        public bool Active
        {
            get { return _active; }
            set
            {
                if (_active != value)
                {
                    _active = value;
                    Invalidate();
                }
            }
        }

        public DarkProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(200, 4);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!_active)
            {
                return;
            }
            Graphics g = e.Graphics;
            Skin.HighQuality(g);

            RectangleF track = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath tp = Theme.RoundedRect(track, Height * 0.5f))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(44, 44, 50)))
            {
                g.FillPath(tb, tp);
            }

            if (_value > 0)
            {
                float fillW = Math.Max(Height, (Width - 1f) * (_value / 100f));
                RectangleF fill = new RectangleF(0.5f, 0.5f, fillW, Math.Max(1f, Height - 1.5f));
                using (GraphicsPath fp = Theme.RoundedRect(fill, Height * 0.5f))
                using (LinearGradientBrush lgb = new LinearGradientBrush(
                    new PointF(0f, 0f), new PointF(Math.Max(2, Width), 0f), Color.FromArgb(21, 136, 245), Theme.GoldBright))
                {
                    g.FillPath(lgb, fp);
                }
            }
        }
    }

    internal sealed class DarkTextBoxHost : Panel
    {
        public readonly TextBox InnerBox = new TextBox();

        public DarkTextBoxHost()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Padding = new Padding(10, 7, 10, 5);

            InnerBox.BorderStyle = BorderStyle.None;
            InnerBox.BackColor = Theme.InputBg;
            InnerBox.ForeColor = Theme.TextPrimary;
            InnerBox.Dock = DockStyle.Fill;
            InnerBox.HandleCreated += delegate { Theme.ApplyDarkScrollbars(InnerBox); };
            InnerBox.GotFocus += delegate { Invalidate(); };
            InnerBox.LostFocus += delegate { Invalidate(); };
            Controls.Add(InnerBox);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.HighQuality(g);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            InsetField.Paint(g, rect, false, InnerBox.Focused && !InnerBox.ReadOnly);
            using (SolidBrush fill = new SolidBrush(Theme.InputBg))
            {
                g.FillRectangle(fill, Padding.Left - 2, Padding.Top - 1, Width - Padding.Horizontal + 3, Height - Padding.Vertical + 2);
            }
        }
    }

    internal sealed class StatusPill : Control
    {
        private Color _dotColor = Theme.TextMuted;
        private Color _fillColor = Color.FromArgb(12, 27, 46);
        private Color _borderColor = Color.FromArgb(26, 255, 255, 255);
        private bool _showDot = true;
        private PillLook _look = PillLook.Pill;
        private bool _lit = true;
        private bool _hovered;

        public Color DotColor
        {
            get { return _dotColor; }
            set { _dotColor = value; Invalidate(); }
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set { _fillColor = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        public bool ShowDot
        {
            get { return _showDot; }
            set { _showDot = value; Invalidate(); }
        }

        public PillLook Look
        {
            get { return _look; }
            set
            {
                if (_look != value)
                {
                    _look = value;
                    Invalidate();
                }
            }
        }

        public bool Lit
        {
            get { return _lit; }
            set
            {
                if (_lit != value)
                {
                    _lit = value;
                    Invalidate();
                }
            }
        }

        public StatusPill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI Semibold", 8.5f);
            ForeColor = Theme.TextPrimary;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            if (Cursor == Cursors.Hand)
            {
                _hovered = true;
                Invalidate();
            }
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hovered)
            {
                _hovered = false;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnTextChanged(EventArgs e)
        {
            Invalidate();
            base.OnTextChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.HighQuality(g);
            string text = Text ?? string.Empty;
            const TextFormatFlags center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

            if (_look == PillLook.PlainStatus)
            {
                float dotD = 7f;
                float dotY = (Height - dotD) * 0.5f;
                using (SolidBrush db = new SolidBrush(_dotColor))
                {
                    g.FillEllipse(db, 2f, dotY, dotD, dotD);
                }
                Rectangle tr = new Rectangle(15, 0, Math.Max(10, Width - 16), Height);
                TextRenderer.DrawText(g, text, Font, tr, ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                return;
            }

            if (_look == PillLook.Medallion)
            {
                // Inset multiplier readout
                RectangleF mr = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                float rad = Math.Min(10f, mr.Height * 0.45f);
                Color bg = _hovered ? Theme.HeaderBg : Theme.InputBg;
                Color rim = _hovered
                    ? Color.FromArgb(140, 216, 177, 104)
                    : (_lit ? Theme.GoldBorder : Theme.InputBorder);
                using (GraphicsPath p = Theme.RoundedRect(mr, rad))
                using (SolidBrush fb = new SolidBrush(bg))
                using (Pen rp = new Pen(rim, 1f))
                {
                    g.FillPath(fb, p);
                    g.DrawPath(rp, p);
                }
                Font f = Skin.FitText(g, text, Font.Size, Math.Max(16, Width - 14), 8.5f);
                Skin.DrawText(g, text, f, ClientRectangle, _lit ? Theme.GoldBright : Theme.TextMuted, center);
                return;
            }

            // Header AUTO / speed badge or general status pill
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float pillRad = rect.Height * 0.5f;
            Color fillCol = _fillColor;
            Color rimCol = _borderColor;

            if (_look == PillLook.TealPlate)
            {
                fillCol = _hovered ? Color.FromArgb(21, 89, 140) : Color.FromArgb(12, 55, 94);
                rimCol = _hovered ? Color.FromArgb(170, 106, 210, 255) : Color.FromArgb(190, 64, 176, 254);
            }
            else if (_look == PillLook.GoldPlate)
            {
                fillCol = _hovered ? Color.FromArgb(52, 45, 32) : Color.FromArgb(40, 35, 26);
                rimCol = _hovered ? Color.FromArgb(175, 216, 177, 104) : Color.FromArgb(120, 216, 177, 104);
            }
            else if (_look == PillLook.BronzePlate)
            {
                fillCol = _hovered ? Color.FromArgb(44, 44, 50) : Color.FromArgb(24, 46, 70);
                rimCol = _hovered ? Color.FromArgb(48, 255, 255, 255) : Color.FromArgb(28, 255, 255, 255);
            }

            using (GraphicsPath outer = Theme.RoundedRect(rect, pillRad))
            using (SolidBrush fb = new SolidBrush(fillCol))
            using (Pen rp = new Pen(rimCol, 1f))
            {
                g.FillPath(fb, outer);
                g.DrawPath(rp, outer);
            }

            if (_showDot)
            {
                float dotD = 7f;
                Font f = Skin.FitText(g, text, Font.Size, Math.Max(14, Width - 26), 7.5f);
                Size ts = Skin.Measure(g, text, f);
                float totalW = dotD + 6f + ts.Width;
                float startX = Math.Max(9f, (Width - totalW) * 0.5f);
                float dotY = (Height - dotD) * 0.5f;
                using (SolidBrush db = new SolidBrush(_dotColor))
                {
                    g.FillEllipse(db, startX, dotY, dotD, dotD);
                }
                Rectangle textRect = new Rectangle((int)Math.Round(startX + dotD + 6f), 0, Math.Max(10, Width - (int)Math.Round(startX + dotD + 8f)), Height);
                Skin.DrawText(g, text, f, textRect, ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            else
            {
                Font f = Skin.FitText(g, text, Font.Size, Math.Max(14, Width - 14), 7.5f);
                Skin.DrawText(g, text, f, ClientRectangle, ForeColor, center);
            }
        }
    }
}
