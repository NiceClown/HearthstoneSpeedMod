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

        /// <summary>Dark walnut caption for windows that keep the standard frame (Win10 1809+ / Win11).</summary>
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
                int caption = (24 << 16) | (36 << 8) | 54;  // COLORREF 0x00BBGGRR: rgb(54,36,24)
                DwmSetWindowAttribute(f.Handle, 35, ref caption, 4);
                int text = (128 << 16) | (210 << 8) | 246;  // rgb(246,210,128)
                DwmSetWindowAttribute(f.Handle, 36, ref text, 4);
                int border = (52 << 16) | (134 << 8) | 184; // rgb(184,134,52)
                DwmSetWindowAttribute(f.Handle, 34, ref border, 4);
            }
            catch
            {
            }
        }

        public static readonly Color Bg = Color.FromArgb(44, 30, 20);
        public static readonly Color HeaderBg = Color.FromArgb(36, 23, 14);
        public static readonly Color SidebarBg = Color.FromArgb(38, 25, 16);
        public static readonly Color CardBg = Color.FromArgb(48, 33, 22);
        public static readonly Color CardBorder = Color.FromArgb(128, 92, 46);
        public static readonly Color InputBg = Color.FromArgb(22, 14, 9);
        public static readonly Color InputBorder = Color.FromArgb(120, 86, 46);

        public static readonly Color TextPrimary = Color.FromArgb(246, 234, 210);
        public static readonly Color TextMuted = Color.FromArgb(202, 182, 150);
        public static readonly Color TextDim = Color.FromArgb(138, 118, 94);

        public static readonly Color Gold = Color.FromArgb(229, 169, 59);
        public static readonly Color GoldBright = Color.FromArgb(250, 212, 128);
        public static readonly Color GoldBg = Color.FromArgb(62, 44, 18);
        public static readonly Color GoldBorder = Color.FromArgb(184, 134, 52);

        public static readonly Color Teal = Color.FromArgb(28, 163, 156);
        public static readonly Color TealHover = Color.FromArgb(60, 206, 196);
        public static readonly Color TealDown = Color.FromArgb(20, 128, 122);

        public static readonly Color Blue = Teal;
        public static readonly Color BlueHover = TealHover;
        public static readonly Color BlueDown = TealDown;

        public static readonly Color Green = Color.FromArgb(104, 214, 124);
        public static readonly Color Amber = Color.FromArgb(244, 180, 82);
        public static readonly Color Red = Color.FromArgb(236, 108, 100);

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

        public static GraphicsPath Chamfer(RectangleF r, float chamfer)
        {
            GraphicsPath path = new GraphicsPath();
            if (r.Width <= 0f || r.Height <= 0f)
            {
                return path;
            }
            float c = Math.Max(0f, Math.Min(chamfer, Math.Min(r.Width, r.Height) * 0.5f));
            path.AddPolygon(new PointF[]
            {
                new PointF(r.Left + c, r.Top),
                new PointF(r.Right - c, r.Top),
                new PointF(r.Right, r.Top + c),
                new PointF(r.Right, r.Bottom - c),
                new PointF(r.Right - c, r.Bottom),
                new PointF(r.Left + c, r.Bottom),
                new PointF(r.Left, r.Bottom - c),
                new PointF(r.Left, r.Top + c)
            });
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
        Close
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
        Medallion,
        GoldPlate,
        TealPlate,
        BronzePlate
    }

    /// <summary>
    /// Hearthstone-style skin: loads the embedded art (manifest resources "ui.launcher.&lt;file&gt;"),
    /// builds and caches pre-scaled 3-slice bitmaps, and paints procedural fallbacks for every
    /// asset so the launcher never depends on the art being present.
    /// </summary>
    internal static class Skin
    {
        private static readonly Dictionary<string, Bitmap> RawCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Bitmap> Cache = new Dictionary<string, Bitmap>();
        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();
        private static readonly Dictionary<string, int[]> SliceCaps = BuildSliceCaps();
        private static string _serifFamily;

        public static readonly Color TextOnPlate = Color.FromArgb(255, 242, 214);
        public static readonly Color TextOnGold = Color.FromArgb(44, 22, 2);
        public static readonly Color TextShadow = Color.FromArgb(24, 12, 4);

        // Source cap widths {left, right} (source pixels) of the 3-slice plates, from src/Assets/ui/manifest.json.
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
            d["nav_active.png"] = new int[] { 20, 44 };
            d["nav_hover.png"] = new int[] { 20, 44 };
            d["header_plaque.png"] = new int[] { 66, 66 };
            return d;
        }

        // ------------------------------------------------------------ fonts

        public static string SerifFamily
        {
            get
            {
                if (_serifFamily == null)
                {
                    _serifFamily = "Segoe UI";
                    string[] prefs = new string[] { "Palatino Linotype", "Book Antiqua", "Georgia", "Cambria" };
                    try
                    {
                        using (InstalledFontCollection fc = new InstalledFontCollection())
                        {
                            FontFamily[] fams = fc.Families;
                            bool found = false;
                            for (int p = 0; p < prefs.Length && !found; p++)
                            {
                                for (int i = 0; i < fams.Length; i++)
                                {
                                    if (string.Equals(fams[i].Name, prefs[p], StringComparison.OrdinalIgnoreCase))
                                    {
                                        _serifFamily = fams[i].Name;
                                        found = true;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    catch
                    {
                    }
                }
                return _serifFamily;
            }
        }

        public static Font Serif(float size)
        {
            return GetFont(SerifFamily, size, FontStyle.Bold);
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
                    f = new Font(FontFamily.GenericSerif, size, style);
                }
                FontCache[key] = f;
            }
            return f;
        }

        /// <summary>Largest serif bold font (down to minSize) whose single-line text fits maxWidth.</summary>
        public static Font FitSerif(IDeviceContext dc, string text, float size, int maxWidth, float minSize)
        {
            if (string.IsNullOrEmpty(text))
            {
                return Serif(size);
            }
            float s = size;
            while (s > minSize)
            {
                Font f = Serif(s);
                if (Measure(dc, text, f).Width <= maxWidth)
                {
                    return f;
                }
                s -= 0.25f;
            }
            return Serif(minSize);
        }

        public static Size Measure(IDeviceContext dc, string text, Font f)
        {
            return TextRenderer.MeasureText(dc, text ?? string.Empty, f, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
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
                s.Offset(1, 1);
                TextRenderer.DrawText(g, text, f, s, shadow, flags);
            }
            TextRenderer.DrawText(g, text, f, r, color, flags);
        }

        /// <summary>Outlined, gradient-filled serif text fitted into box (used for PLAY, brand, medallion).</summary>
        public static RectangleF TextPath(Graphics g, string text, float emPx, RectangleF box, Color top, Color bottom,
            Color outline, float outlineWidth, int align)
        {
            if (string.IsNullOrEmpty(text) || box.Width < 2f || box.Height < 2f)
            {
                return RectangleF.Empty;
            }
            FontFamily fam;
            try
            {
                fam = new FontFamily(SerifFamily);
            }
            catch
            {
                fam = FontFamily.GenericSerif;
            }
            using (fam)
            using (GraphicsPath path = new GraphicsPath())
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                FontStyle style = fam.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular;
                path.AddString(text, fam, (int)style, emPx, new PointF(0f, 0f), sf);
                RectangleF b = path.GetBounds();
                if (b.Width < 1f || b.Height < 1f)
                {
                    return RectangleF.Empty;
                }
                float scale = Math.Min(1f, Math.Min(box.Width / b.Width, box.Height / b.Height));
                float w = b.Width * scale;
                float h = b.Height * scale;
                float x = align < 0 ? box.X : (align > 0 ? box.Right - w : box.X + (box.Width - w) * 0.5f);
                float y = box.Y + (box.Height - h) * 0.5f;
                using (Matrix m = new Matrix())
                {
                    m.Translate(x, y);
                    m.Scale(scale, scale);
                    m.Translate(-b.X, -b.Y);
                    path.Transform(m);
                }

                SmoothingMode sm = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath shadow = (GraphicsPath)path.Clone())
                using (Matrix sh = new Matrix())
                {
                    sh.Translate(0f, Math.Max(1f, outlineWidth * 0.6f));
                    shadow.Transform(sh);
                    using (Pen sp = new Pen(Color.FromArgb(150, 0, 0, 0), outlineWidth + 1.2f))
                    {
                        sp.LineJoin = LineJoin.Round;
                        g.DrawPath(sp, shadow);
                    }
                }
                if (outlineWidth > 0f)
                {
                    using (Pen op = new Pen(outline, outlineWidth))
                    {
                        op.LineJoin = LineJoin.Round;
                        g.DrawPath(op, path);
                    }
                }
                RectangleF pb = path.GetBounds();
                pb.Inflate(0f, 1f);
                using (LinearGradientBrush fb = new LinearGradientBrush(pb, top, bottom, 90f))
                {
                    g.FillPath(fb, path);
                }
                g.SmoothingMode = sm;
                return new RectangleF(x, y, w, h);
            }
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
                            g.CompositingMode = CompositingMode.SourceCopy;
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
            Bitmap b = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppPArgb);
            b.SetResolution(96f, 96f);
            return b;
        }

        public static void HighQuality(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingQuality = CompositingQuality.HighQuality;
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
                // disabled: desaturate + fade
                float r = 0.30f, gg = 0.59f, bb = 0.11f;
                ColorMatrix cm = new ColorMatrix(new float[][]
                {
                    new float[] { r * 0.8f, r * 0.8f, r * 0.8f, 0f, 0f },
                    new float[] { gg * 0.8f, gg * 0.8f, gg * 0.8f, 0f, 0f },
                    new float[] { bb * 0.8f, bb * 0.8f, bb * 0.8f, 0f, 0f },
                    new float[] { 0f, 0f, 0f, 0.62f, 0f },
                    new float[] { 0.03f, 0.02f, 0.01f, 0f, 1f }
                });
                ia.SetColorMatrix(cm);
            }
            else if (fx == 2)
            {
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix00 = 0.82f;
                cm.Matrix11 = 0.82f;
                cm.Matrix22 = 0.82f;
                cm.Matrix33 = 0.62f;
                ia.SetColorMatrix(cm);
            }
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

        /// <summary>Asset scaled to exactly w x h (null if the asset is missing).</summary>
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
            return (int)Math.Min(src.Height * 0.62f, src.Width * 0.3f);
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

        /// <summary>Button/nav plate (asset 3-slice or procedural), cached per size/state.</summary>
        public static Bitmap Plate(PlateKind kind, int state, int w, int h, int fx)
        {
            string key = "p|" + (int)kind + "|" + state + "|" + w + "|" + h + "|" + fx;
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            string file = PlateFile(kind, state);
            Bitmap b = null;
            if (kind == PlateKind.Play)
            {
                Bitmap src = Raw(file);
                if (src != null)
                {
                    b = NewBitmap(w, h);
                    float scale = Math.Min(w / (float)src.Width, h / (float)src.Height);
                    int dw = (int)Math.Round(src.Width * scale);
                    int dh = (int)Math.Round(src.Height * scale);
                    using (Graphics g = Graphics.FromImage(b))
                    using (ImageAttributes ia = MakeAttributes(fx))
                    {
                        HighQuality(g);
                        g.DrawImage(src, new Rectangle((w - dw) / 2, (h - dh) / 2, dw, dh), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                    }
                }
            }
            else
            {
                b = Sliced(file, w, h, fx);
                if (b != null)
                {
                    return Store(key, b);
                }
            }
            if (b == null)
            {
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
                    PaintProcGem(g, state, new RectangleF(0.5f, 0.5f, d - 1f, d - 1f));
                }
                b = ApplyFx(proc, fx);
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
                    PaintProcKnob(g, new RectangleF(0.5f, 0.5f, d - 1f, d - 1f));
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

        public static Bitmap HeaderPlaque(int w, int h)
        {
            string key = "plaque|" + w + "|" + h;
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            Bitmap b = Sliced("header_plaque.png", w, h, 0);
            if (b == null)
            {
                b = NewBitmap(w, h);
                using (Graphics g = Graphics.FromImage(b))
                {
                    HighQuality(g);
                    PaintProcPlaque(g, new RectangleF(0.5f, 0.5f, w - 1f, h - 1f));
                }
            }
            return Store(key, b);
        }

        /// <summary>Gold divider; the asset keeps its aspect (center diamond) and is extended by fading lines.</summary>
        public static void DrawDivider(Graphics g, int x, int y, int w)
        {
            int cy = y;
            using (LinearGradientBrush lb = new LinearGradientBrush(new Rectangle(x, cy - 1, Math.Max(2, w), 2),
                Color.FromArgb(0, 214, 168, 92), Color.FromArgb(0, 214, 168, 92), 0f))
            {
                ColorBlend cb = new ColorBlend(3);
                cb.Colors = new Color[] { Color.FromArgb(0, 214, 168, 92), Color.FromArgb(170, 214, 168, 92), Color.FromArgb(0, 214, 168, 92) };
                cb.Positions = new float[] { 0f, 0.5f, 1f };
                lb.InterpolationColors = cb;
                using (Pen p = new Pen(lb, 1f))
                {
                    g.DrawLine(p, x, cy, x + w, cy);
                }
            }
            Bitmap src = Raw("divider.png");
            if (src != null)
            {
                int dh = 12;
                int dw = Math.Min(w, (int)Math.Round(src.Width * (dh / (float)src.Height)));
                Bitmap s = Scaled("divider.png", dw, dh);
                Blit(g, s, x + (w - dw) / 2, cy - dh / 2);
            }
            else
            {
                DrawDiamond(g, x + w * 0.5f, cy, 4.5f, Theme.GoldBright);
            }
        }

        public static Bitmap Corner(int size, int quadrant)
        {
            string key = "corner|" + size + "|" + quadrant;
            Bitmap c = FromCache(key);
            if (c != null)
            {
                return c;
            }
            Bitmap baseBmp = FromCache("corner|" + size + "|0");
            if (baseBmp == null)
            {
                Bitmap s = Scaled("frame_corner.png", size, size);
                if (s != null)
                {
                    baseBmp = (Bitmap)s.Clone();
                }
                else
                {
                    baseBmp = NewBitmap(size, size);
                    using (Graphics g = Graphics.FromImage(baseBmp))
                    {
                        HighQuality(g);
                        PaintProcCorner(g, size);
                    }
                }
                Store("corner|" + size + "|0", baseBmp);
            }
            if (quadrant == 0)
            {
                return baseBmp;
            }
            Bitmap b = (Bitmap)baseBmp.Clone();
            if (quadrant == 1)
            {
                b.RotateFlip(RotateFlipType.RotateNoneFlipX);
            }
            else if (quadrant == 2)
            {
                b.RotateFlip(RotateFlipType.RotateNoneFlipY);
            }
            else
            {
                b.RotateFlip(RotateFlipType.RotateNoneFlipXY);
            }
            return Store(key, b);
        }

        // ------------------------------------------------------------ procedural art

        public static void DrawDiamond(Graphics g, float cx, float cy, float r, Color color)
        {
            PointF[] pts = new PointF[]
            {
                new PointF(cx, cy - r), new PointF(cx + r * 0.75f, cy), new PointF(cx, cy + r), new PointF(cx - r * 0.75f, cy)
            };
            using (SolidBrush b = new SolidBrush(color))
            using (Pen p = new Pen(Color.FromArgb(200, 40, 22, 8), 1f))
            {
                g.FillPolygon(b, pts);
                g.DrawPolygon(p, pts);
            }
        }

        public static void DrawStar(Graphics g, float cx, float cy, float r, Color color)
        {
            float k = r * 0.28f;
            PointF[] pts = new PointF[]
            {
                new PointF(cx, cy - r), new PointF(cx + k, cy - k), new PointF(cx + r, cy), new PointF(cx + k, cy + k),
                new PointF(cx, cy + r), new PointF(cx - k, cy + k), new PointF(cx - r, cy), new PointF(cx - k, cy - k)
            };
            using (SolidBrush b = new SolidBrush(color))
            using (Pen p = new Pen(Color.FromArgb(160, 40, 22, 8), 0.8f))
            {
                g.FillPolygon(b, pts);
                g.DrawPolygon(p, pts);
            }
        }

        private static void PaintProcPlate(Graphics g, PlateKind kind, int state, Rectangle r)
        {
            Color top, bot, rimTop, rimBot;
            switch (kind)
            {
                case PlateKind.Gold:
                    top = Color.FromArgb(252, 210, 112); bot = Color.FromArgb(178, 114, 32);
                    rimTop = Color.FromArgb(255, 242, 186); rimBot = Color.FromArgb(118, 72, 18);
                    break;
                case PlateKind.Teal:
                    top = Color.FromArgb(48, 172, 166); bot = Color.FromArgb(10, 80, 84);
                    rimTop = Color.FromArgb(246, 214, 128); rimBot = Color.FromArgb(128, 84, 26);
                    break;
                case PlateKind.Red:
                    top = Color.FromArgb(168, 62, 52); bot = Color.FromArgb(90, 24, 22);
                    rimTop = Color.FromArgb(246, 214, 128); rimBot = Color.FromArgb(128, 84, 26);
                    break;
                case PlateKind.NavActive:
                    top = Color.FromArgb(160, 112, 44); bot = Color.FromArgb(86, 54, 18);
                    rimTop = Color.FromArgb(255, 232, 150); rimBot = Color.FromArgb(176, 116, 34);
                    break;
                case PlateKind.NavHover:
                    top = Color.FromArgb(96, 64, 40); bot = Color.FromArgb(52, 33, 20);
                    rimTop = Color.FromArgb(200, 150, 80); rimBot = Color.FromArgb(98, 64, 30);
                    break;
                case PlateKind.Play:
                    top = Color.FromArgb(84, 214, 226); bot = Color.FromArgb(12, 88, 118);
                    rimTop = Color.FromArgb(255, 236, 160); rimBot = Color.FromArgb(150, 96, 24);
                    break;
                default:
                    top = Color.FromArgb(106, 72, 44); bot = Color.FromArgb(58, 38, 22);
                    rimTop = Color.FromArgb(216, 166, 90); rimBot = Color.FromArgb(108, 70, 32);
                    break;
            }
            float k = state == 1 ? 0.14f : (state == 2 ? -0.18f : 0f);
            top = Theme.Shade(top, k);
            bot = Theme.Shade(bot, k);

            RectangleF o = new RectangleF(r.X + 0.5f, r.Y + 0.5f, Math.Max(2f, r.Width - 1f), Math.Max(2f, r.Height - 1f));
            float ch = kind == PlateKind.Play ? o.Height * 0.45f : Math.Min(o.Height * 0.3f, 8f);
            float rimW = kind == PlateKind.Play ? 4f : 2.2f;
            using (GraphicsPath op = Theme.Chamfer(o, ch))
            {
                using (LinearGradientBrush rb = new LinearGradientBrush(o, rimTop, rimBot, 90f))
                {
                    g.FillPath(rb, op);
                }
                RectangleF i = RectangleF.Inflate(o, -rimW, -rimW);
                if (i.Width > 2f && i.Height > 2f)
                {
                    using (GraphicsPath ip = Theme.Chamfer(i, Math.Max(1f, ch - rimW * 0.6f)))
                    {
                        using (LinearGradientBrush fb = new LinearGradientBrush(i, top, bot, 90f))
                        {
                            g.FillPath(fb, ip);
                        }
                        GraphicsState st = g.Save();
                        g.SetClip(ip, CombineMode.Intersect);
                        RectangleF gl = new RectangleF(i.X, i.Y, i.Width, Math.Max(2f, i.Height * 0.46f));
                        using (LinearGradientBrush gb = new LinearGradientBrush(gl, Color.FromArgb(64, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                        {
                            g.FillRectangle(gb, gl);
                        }
                        g.Restore(st);
                        using (Pen ipen = new Pen(Color.FromArgb(120, 0, 0, 0), 1f))
                        {
                            g.DrawPath(ipen, ip);
                        }
                    }
                }
                using (Pen dark = new Pen(Color.FromArgb(210, 22, 12, 6), 1f))
                {
                    g.DrawPath(dark, op);
                }
            }
            if (kind == PlateKind.NavActive || kind == PlateKind.Gold || kind == PlateKind.Play)
            {
                using (Pen glow = new Pen(Color.FromArgb(kind == PlateKind.NavActive ? 120 : 60, 255, 236, 170), 1f))
                using (GraphicsPath gp = Theme.Chamfer(RectangleF.Inflate(o, -1f, -1f), ch))
                {
                    g.DrawPath(glow, gp);
                }
            }
        }

        private static void PaintProcGem(Graphics g, int state, RectangleF o)
        {
            using (LinearGradientBrush rb = new LinearGradientBrush(o, Color.FromArgb(240, 200, 116), Color.FromArgb(104, 64, 24), 90f))
            {
                g.FillEllipse(rb, o);
            }
            using (Pen dp = new Pen(Color.FromArgb(220, 26, 14, 6), 1f))
            {
                g.DrawEllipse(dp, o);
            }
            RectangleF i = RectangleF.Inflate(o, -o.Width * 0.15f, -o.Height * 0.15f);
            using (GraphicsPath ep = new GraphicsPath())
            {
                ep.AddEllipse(i);
                using (PathGradientBrush pb = new PathGradientBrush(ep))
                {
                    Color center = state == 1 ? Color.FromArgb(120, 236, 226) : (state == 2 ? Color.FromArgb(40, 150, 146) : Color.FromArgb(78, 206, 198));
                    pb.CenterColor = center;
                    pb.SurroundColors = new Color[] { Color.FromArgb(8, 58, 64) };
                    pb.CenterPoint = new PointF(i.X + i.Width * 0.42f, i.Y + i.Height * 0.38f);
                    g.FillPath(pb, ep);
                }
            }
            using (Pen ip = new Pen(Color.FromArgb(200, 30, 18, 8), 1f))
            {
                g.DrawEllipse(ip, i);
            }
            RectangleF hl = new RectangleF(i.X + i.Width * 0.22f, i.Y + i.Height * 0.1f, i.Width * 0.5f, i.Height * 0.3f);
            using (LinearGradientBrush hb = new LinearGradientBrush(hl, Color.FromArgb(90, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
            {
                g.FillEllipse(hb, hl);
            }
        }

        private static void PaintProcKnob(Graphics g, RectangleF o)
        {
            float cx = o.X + o.Width * 0.5f;
            float cy = o.Y + o.Height * 0.5f;
            float r = o.Width * 0.5f;
            PointF[] outer = new PointF[6];
            PointF[] inner = new PointF[6];
            for (int i = 0; i < 6; i++)
            {
                double a = (i * 60.0 + 30.0) * Math.PI / 180.0;
                outer[i] = new PointF(cx + (float)Math.Cos(a) * r, cy + (float)Math.Sin(a) * r);
                inner[i] = new PointF(cx + (float)Math.Cos(a) * r * 0.66f, cy + (float)Math.Sin(a) * r * 0.66f);
            }
            using (LinearGradientBrush rb = new LinearGradientBrush(o, Color.FromArgb(255, 226, 140), Color.FromArgb(132, 82, 22), 90f))
            using (Pen dp = new Pen(Color.FromArgb(220, 30, 16, 6), 1f))
            {
                g.FillPolygon(rb, outer);
                g.DrawPolygon(dp, outer);
            }
            using (LinearGradientBrush tb = new LinearGradientBrush(o, Color.FromArgb(120, 236, 228), Color.FromArgb(10, 90, 96), 60f))
            using (Pen ip = new Pen(Color.FromArgb(180, 220, 255, 250), 0.8f))
            {
                g.FillPolygon(tb, inner);
                g.DrawPolygon(ip, inner);
            }
            using (Pen facet = new Pen(Color.FromArgb(90, 255, 255, 255), 0.8f))
            {
                g.DrawLine(facet, inner[3], new PointF(cx, cy));
                g.DrawLine(facet, inner[4], new PointF(cx, cy));
                g.DrawLine(facet, inner[5], new PointF(cx, cy));
            }
        }

        private static void PaintProcPlaque(Graphics g, RectangleF o)
        {
            float ch = o.Height * 0.5f;
            using (GraphicsPath op = Theme.Chamfer(o, ch))
            {
                using (LinearGradientBrush rb = new LinearGradientBrush(o, Color.FromArgb(246, 206, 120), Color.FromArgb(128, 82, 26), 90f))
                {
                    g.FillPath(rb, op);
                }
                RectangleF i = RectangleF.Inflate(o, -2f, -2f);
                using (GraphicsPath ip = Theme.Chamfer(i, ch - 1.5f))
                using (LinearGradientBrush fb = new LinearGradientBrush(i, Color.FromArgb(78, 50, 28), Color.FromArgb(36, 22, 12), 90f))
                using (Pen ipn = new Pen(Color.FromArgb(150, 0, 0, 0), 1f))
                {
                    g.FillPath(fb, ip);
                    g.DrawPath(ipn, ip);
                }
                using (Pen dp = new Pen(Color.FromArgb(220, 26, 14, 6), 1f))
                {
                    g.DrawPath(dp, op);
                }
            }
        }

        private static void PaintProcCorner(Graphics g, int s)
        {
            float t = Math.Max(3f, s * 0.09f);
            using (LinearGradientBrush gb = new LinearGradientBrush(new RectangleF(0, 0, s, s), Color.FromArgb(255, 232, 150), Color.FromArgb(150, 96, 26), 45f))
            using (Pen dark = new Pen(Color.FromArgb(220, 30, 16, 6), 1f))
            {
                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddPolygon(new PointF[]
                    {
                        new PointF(1, 1), new PointF(s * 0.92f, 1), new PointF(s * 0.78f, t), new PointF(t, t),
                        new PointF(t, s * 0.78f), new PointF(1, s * 0.92f)
                    });
                    g.FillPath(gb, p);
                    g.DrawPath(dark, p);
                }
                using (Pen curl = new Pen(gb, Math.Max(1.6f, s * 0.035f)))
                {
                    curl.StartCap = LineCap.Round;
                    curl.EndCap = LineCap.Round;
                    g.DrawBezier(curl, t + 2, s * 0.3f, s * 0.2f, s * 0.22f, s * 0.24f, s * 0.42f, s * 0.12f, s * 0.48f);
                    g.DrawBezier(curl, s * 0.3f, t + 2, s * 0.22f, s * 0.2f, s * 0.42f, s * 0.24f, s * 0.48f, s * 0.12f);
                }
            }
            DrawDiamond(g, s * 0.2f, s * 0.2f, s * 0.08f, Color.FromArgb(72, 214, 204));
        }

        public static void PaintProcContent(Graphics g, Rectangle r)
        {
            using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(70, 48, 31), Color.FromArgb(46, 31, 20), 90f))
            {
                g.FillRectangle(b, r);
            }
            Random rnd = new Random(7);
            int n = r.Width * r.Height / 40;
            using (SolidBrush dark = new SolidBrush(Color.FromArgb(14, 0, 0, 0)))
            using (SolidBrush light = new SolidBrush(Color.FromArgb(9, 255, 230, 190)))
            {
                for (int i = 0; i < n; i++)
                {
                    int x = r.X + rnd.Next(r.Width);
                    int y = r.Y + rnd.Next(r.Height);
                    g.FillRectangle((i & 1) == 0 ? dark : light, x, y, 1 + rnd.Next(2), 1);
                }
            }
            Vignette(g, r, 150);
        }

        public static void PaintProcWood(Graphics g, Rectangle r)
        {
            using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(58, 36, 21), Color.FromArgb(40, 25, 15), 0f))
            {
                g.FillRectangle(b, r);
            }
            Random rnd = new Random(11);
            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int lines = Math.Max(8, r.Height / 5);
            for (int i = 0; i < lines; i++)
            {
                float y0 = r.Y + rnd.Next(r.Height);
                float amp = 1.5f + (float)rnd.NextDouble() * 4f;
                float freq = 0.01f + (float)rnd.NextDouble() * 0.02f;
                float ph = (float)rnd.NextDouble() * 6f;
                PointF[] pts = new PointF[Math.Max(3, r.Width / 12 + 2)];
                for (int k = 0; k < pts.Length; k++)
                {
                    float x = r.X + k * 12f;
                    pts[k] = new PointF(x, y0 + (float)Math.Sin(x * freq + ph) * amp);
                }
                bool darkLine = rnd.Next(3) != 0;
                using (Pen p = new Pen(darkLine ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(16, 255, 214, 160), 1f))
                {
                    g.DrawCurve(p, pts, 0.5f);
                }
            }
            g.SmoothingMode = sm;
        }

        public static void Vignette(Graphics g, Rectangle r, int alpha)
        {
            using (GraphicsPath ep = new GraphicsPath())
            {
                RectangleF e = RectangleF.Inflate(r, r.Width * 0.22f, r.Height * 0.28f);
                ep.AddEllipse(e);
                using (PathGradientBrush pb = new PathGradientBrush(ep))
                {
                    pb.CenterColor = Color.FromArgb(0, 0, 0, 0);
                    pb.SurroundColors = new Color[] { Color.FromArgb(alpha, 8, 4, 2) };
                    ColorBlend cb = new ColorBlend(3);
                    cb.Colors = new Color[] { Color.FromArgb(alpha, 8, 4, 2), Color.FromArgb(alpha / 3, 8, 4, 2), Color.FromArgb(0, 0, 0, 0) };
                    cb.Positions = new float[] { 0f, 0.25f, 1f };
                    pb.InterpolationColors = cb;
                    GraphicsState st = g.Save();
                    g.SetClip(r);
                    g.FillRectangle(pb, r);
                    g.Restore(st);
                }
            }
        }

        /// <summary>Inner bevel shadow along the edges of a recessed area.</summary>
        public static void InnerShadow(Graphics g, Rectangle r, int depth, int alpha)
        {
            for (int i = 0; i < depth; i++)
            {
                int a = alpha * (depth - i) / depth / 2;
                using (Pen p = new Pen(Color.FromArgb(a, 0, 0, 0), 1f))
                {
                    g.DrawRectangle(p, r.X + i, r.Y + i, r.Width - 1 - i * 2, r.Height - 1 - i * 2);
                }
            }
        }

        /// <summary>Thin gold filigree panel border with recessed fill.</summary>
        public static void DrawPanelFrame(Graphics g, Rectangle r)
        {
            RectangleF o = new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1f, r.Height - 1f);
            if (o.Width < 8f || o.Height < 8f)
            {
                return;
            }
            using (GraphicsPath p = Theme.Chamfer(o, 8f))
            {
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(58, 8, 4, 2)))
                {
                    g.FillPath(fill, p);
                }
                using (Pen shadow = new Pen(Color.FromArgb(120, 10, 5, 2), 3f))
                {
                    g.DrawPath(shadow, p);
                }
                using (LinearGradientBrush gb = new LinearGradientBrush(o, Color.FromArgb(238, 194, 108), Color.FromArgb(150, 100, 40), 90f))
                using (Pen gp = new Pen(gb, 1.4f))
                {
                    g.DrawPath(gp, p);
                }
            }
            RectangleF i = RectangleF.Inflate(o, -4f, -4f);
            using (GraphicsPath ip = Theme.Chamfer(i, 6f))
            using (Pen ipn = new Pen(Color.FromArgb(62, 236, 192, 116), 1f))
            {
                g.DrawPath(ipn, ip);
            }
            Color dc = Color.FromArgb(232, 190, 104);
            DrawDiamond(g, o.Left + 3.5f, o.Top + 3.5f, 3.2f, dc);
            DrawDiamond(g, o.Right - 3.5f, o.Top + 3.5f, 3.2f, dc);
            DrawDiamond(g, o.Left + 3.5f, o.Bottom - 3.5f, 3.2f, dc);
            DrawDiamond(g, o.Right - 3.5f, o.Bottom - 3.5f, 3.2f, dc);
        }

        /// <summary>Faint carved Hearthstone swirl emblem (sidebar decoration).</summary>
        public static void DrawSwirlEmblem(Graphics g, float cx, float cy, float r)
        {
            SmoothingMode sm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int count = 40;
            PointF[] pts = new PointF[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / (count - 1);
                float rr = r * 0.06f + r * 0.5f * t;
                double a = 0.9 * Math.PI - 2.6 * Math.PI * t;
                pts[i] = new PointF(cx + (float)Math.Cos(a) * rr, cy + (float)Math.Sin(a) * rr);
            }
            PointF[] sh = new PointF[count];
            for (int i = 0; i < count; i++)
            {
                sh[i] = new PointF(pts[i].X + 1.2f, pts[i].Y + 1.4f);
            }
            using (Pen dark = new Pen(Color.FromArgb(110, 0, 0, 0), r * 0.09f))
            using (Pen light = new Pen(Color.FromArgb(40, 255, 214, 150), r * 0.07f))
            {
                dark.StartCap = LineCap.Round; dark.EndCap = LineCap.Round;
                light.StartCap = LineCap.Round; light.EndCap = LineCap.Round;
                g.DrawCurve(dark, sh, 0.5f);
                g.DrawCurve(light, pts, 0.5f);
                g.DrawEllipse(dark, cx - r * 0.72f + 1.2f, cy - r * 0.72f + 1.4f, r * 1.44f, r * 1.44f);
                g.DrawEllipse(light, cx - r * 0.72f, cy - r * 0.72f, r * 1.44f, r * 1.44f);
            }
            for (int i = 0; i < 8; i++)
            {
                double a = i * Math.PI / 4.0 - Math.PI / 2.0;
                float len = (i % 2 == 0) ? r * 1.0f : r * 0.86f;
                PointF tip = new PointF(cx + (float)Math.Cos(a) * len, cy + (float)Math.Sin(a) * len);
                PointF b1 = new PointF(cx + (float)Math.Cos(a - 0.16) * r * 0.76f, cy + (float)Math.Sin(a - 0.16) * r * 0.76f);
                PointF b2 = new PointF(cx + (float)Math.Cos(a + 0.16) * r * 0.76f, cy + (float)Math.Sin(a + 0.16) * r * 0.76f);
                using (SolidBrush db = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                using (SolidBrush lb = new SolidBrush(Color.FromArgb(30, 255, 214, 150)))
                {
                    g.FillPolygon(db, new PointF[] { new PointF(tip.X + 1.2f, tip.Y + 1.4f), new PointF(b1.X + 1.2f, b1.Y + 1.4f), new PointF(b2.X + 1.2f, b2.Y + 1.4f) });
                    g.FillPolygon(lb, new PointF[] { tip, b1, b2 });
                }
            }
            g.SmoothingMode = sm;
        }

        /// <summary>Procedural round logo: gold medallion with teal hourglass.</summary>
        public static void DrawLogoFallback(Graphics g, RectangleF r)
        {
            PaintProcGem(g, 0, r);
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            float s = r.Width * 0.2f;
            using (Pen p = new Pen(Color.FromArgb(255, 236, 170), Math.Max(1.5f, r.Width * 0.05f)))
            {
                p.LineJoin = LineJoin.Round;
                g.DrawPolygon(p, new PointF[]
                {
                    new PointF(cx - s, cy - s * 1.3f), new PointF(cx + s, cy - s * 1.3f), new PointF(cx - s, cy + s * 1.3f), new PointF(cx + s, cy + s * 1.3f)
                });
            }
        }

        /// <summary>Procedural gold mini icon for the sidebar (0 hourglass, 1 gear+eye, 2 tome, 3 magnifier).</summary>
        public static void DrawNavGlyph(Graphics g, int index, RectangleF r)
        {
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            float s = r.Width * 0.5f;
            Color gold = Color.FromArgb(246, 204, 112);
            Color teal = Color.FromArgb(70, 214, 204);
            using (Pen sh = new Pen(Color.FromArgb(170, 20, 10, 4), Math.Max(2.4f, s * 0.2f)))
            using (Pen p = new Pen(gold, Math.Max(1.6f, s * 0.13f)))
            using (SolidBrush tb = new SolidBrush(teal))
            {
                p.LineJoin = LineJoin.Round; p.StartCap = LineCap.Round; p.EndCap = LineCap.Round;
                sh.LineJoin = LineJoin.Round; sh.StartCap = LineCap.Round; sh.EndCap = LineCap.Round;
                if (index == 0)
                {
                    PointF[] hg = new PointF[]
                    {
                        new PointF(cx - s * 0.62f, cy - s * 0.8f), new PointF(cx + s * 0.62f, cy - s * 0.8f),
                        new PointF(cx - s * 0.62f, cy + s * 0.8f), new PointF(cx + s * 0.62f, cy + s * 0.8f)
                    };
                    g.FillPolygon(tb, new PointF[] { new PointF(cx - s * 0.4f, cy + s * 0.7f), new PointF(cx + s * 0.4f, cy + s * 0.7f), new PointF(cx, cy + s * 0.15f) });
                    g.DrawPolygon(sh, hg);
                    g.DrawPolygon(p, hg);
                    g.DrawLine(p, cx - s * 0.8f, cy - s * 0.86f, cx + s * 0.8f, cy - s * 0.86f);
                    g.DrawLine(p, cx - s * 0.8f, cy + s * 0.86f, cx + s * 0.8f, cy + s * 0.86f);
                }
                else if (index == 1)
                {
                    float gr = s * 0.62f;
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4.0;
                        g.DrawLine(p, cx - s * 0.2f + (float)Math.Cos(a) * gr, cy - s * 0.15f + (float)Math.Sin(a) * gr,
                            cx - s * 0.2f + (float)Math.Cos(a) * (gr + s * 0.22f), cy - s * 0.15f + (float)Math.Sin(a) * (gr + s * 0.22f));
                    }
                    g.DrawEllipse(p, cx - s * 0.2f - gr, cy - s * 0.15f - gr, gr * 2f, gr * 2f);
                    RectangleF eye = new RectangleF(cx - s * 0.1f, cy + s * 0.1f, s * 0.95f, s * 0.6f);
                    using (SolidBrush eb = new SolidBrush(Color.FromArgb(40, 26, 14)))
                    {
                        g.FillEllipse(eb, eye);
                    }
                    g.DrawEllipse(p, eye);
                    g.FillEllipse(tb, eye.X + eye.Width * 0.32f, eye.Y + eye.Height * 0.18f, eye.Width * 0.36f, eye.Height * 0.64f);
                }
                else if (index == 2)
                {
                    PointF[] left = new PointF[] { new PointF(cx, cy - s * 0.55f), new PointF(cx - s * 0.9f, cy - s * 0.75f), new PointF(cx - s * 0.9f, cy + s * 0.6f), new PointF(cx, cy + s * 0.8f) };
                    PointF[] right = new PointF[] { new PointF(cx, cy - s * 0.55f), new PointF(cx + s * 0.9f, cy - s * 0.75f), new PointF(cx + s * 0.9f, cy + s * 0.6f), new PointF(cx, cy + s * 0.8f) };
                    using (SolidBrush pb = new SolidBrush(Color.FromArgb(232, 214, 176)))
                    {
                        g.FillPolygon(pb, left);
                        g.FillPolygon(pb, right);
                    }
                    g.DrawPolygon(p, left);
                    g.DrawPolygon(p, right);
                    using (Pen line = new Pen(Color.FromArgb(150, 90, 60, 30), 1f))
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            float yy = cy - s * 0.3f + i * s * 0.3f;
                            g.DrawLine(line, cx - s * 0.7f, yy, cx - s * 0.15f, yy + s * 0.06f);
                            g.DrawLine(line, cx + s * 0.15f, yy + s * 0.06f, cx + s * 0.7f, yy);
                        }
                    }
                }
                else
                {
                    float rr = s * 0.52f;
                    float mx = cx - s * 0.18f;
                    float my = cy - s * 0.18f;
                    g.DrawLine(sh, mx + rr * 0.7f, my + rr * 0.7f, cx + s * 0.85f, cy + s * 0.85f);
                    using (Pen hp = new Pen(gold, Math.Max(2.4f, s * 0.24f)))
                    {
                        hp.StartCap = LineCap.Round; hp.EndCap = LineCap.Round;
                        g.DrawLine(hp, mx + rr * 0.7f, my + rr * 0.7f, cx + s * 0.85f, cy + s * 0.85f);
                    }
                    using (SolidBrush lens = new SolidBrush(Color.FromArgb(150, 40, 150, 150)))
                    {
                        g.FillEllipse(lens, mx - rr, my - rr, rr * 2f, rr * 2f);
                    }
                    g.DrawEllipse(sh, mx - rr, my - rr, rr * 2f, rr * 2f);
                    g.DrawEllipse(p, mx - rr, my - rr, rr * 2f, rr * 2f);
                }
            }
        }

        public static void DrawVectorIcon(Graphics g, IconKind kind, RectangleF r, Color color)
        {
            float cx = r.X + r.Width * 0.5f;
            float cy = r.Y + r.Height * 0.5f;
            float stroke = Math.Max(1.6f, r.Width * 0.14f);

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
                    float half = r.Width * 0.28f;
                    g.DrawLine(pen, cx - half, cy - half, cx + half, cy + half);
                    g.DrawLine(pen, cx - half, cy + half, cx + half, cy - half);
                }
                else if (kind == IconKind.Reconnect || kind == IconKind.Refresh)
                {
                    float rad = r.Width * 0.35f;
                    RectangleF arcRect = new RectangleF(cx - rad, cy - rad, rad * 2f, rad * 2f);
                    g.DrawArc(pen, arcRect, 20f, 285f);

                    double ang = -52.0 * Math.PI / 180.0;
                    float ex = cx + (float)Math.Cos(ang) * rad;
                    float ey = cy + (float)Math.Sin(ang) * rad;
                    float sz = r.Width * 0.24f;
                    PointF[] tri = new PointF[]
                    {
                        new PointF(ex + sz * 0.6f, ey + sz * 0.5f),
                        new PointF(ex - sz * 0.9f, ey + sz * 0.1f),
                        new PointF(ex + sz * 0.1f, ey - sz * 0.9f)
                    };
                    g.FillPolygon(brush, tri);
                }
                else if (kind == IconKind.Folder)
                {
                    float x = r.X + r.Width * 0.1f;
                    float y = r.Y + r.Height * 0.2f;
                    float w = r.Width * 0.8f;
                    float h = r.Height * 0.62f;
                    using (GraphicsPath fp = new GraphicsPath())
                    {
                        fp.AddLine(x, y + h * 0.15f, x, y);
                        fp.AddLine(x, y, x + w * 0.38f, y);
                        fp.AddLine(x + w * 0.38f, y, x + w * 0.48f, y + h * 0.18f);
                        fp.AddLine(x + w * 0.48f, y + h * 0.18f, x + w, y + h * 0.18f);
                        fp.AddLine(x + w, y + h * 0.18f, x + w, y + h);
                        fp.AddLine(x + w, y + h, x, y + h);
                        fp.CloseFigure();
                        using (Pen fpen = new Pen(color, 1.4f))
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

        /// <summary>Gold glyph asset if present, else a vector icon (in the given color).</summary>
        public static void DrawIcon(Graphics g, IconKind kind, Rectangle r, Color vectorColor, bool preferVector)
        {
            string file = GlyphFile(kind);
            if (!preferVector && file != null)
            {
                Bitmap b = Glyph(file, r.Width);
                if (b != null)
                {
                    Blit(g, b, r.X, r.Y);
                    return;
                }
            }
            DrawVectorIcon(g, kind, r, vectorColor);
        }

        /// <summary>Dark tavern-style owner-drawn tooltips.</summary>
        public static void StyleToolTip(ToolTip tip)
        {
            if (tip == null)
            {
                return;
            }
            tip.OwnerDraw = true;
            tip.BackColor = Color.FromArgb(34, 22, 13);
            tip.ForeColor = Theme.TextPrimary;
            const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;
            tip.Popup += delegate(object s, PopupEventArgs e)
            {
                string text = tip.GetToolTip(e.AssociatedControl);
                Size sz = TextRenderer.MeasureText(text ?? string.Empty, Body(9f), new Size(340, 0), flags);
                e.ToolTipSize = new Size(Math.Min(364, sz.Width + 22), sz.Height + 14);
            };
            tip.Draw += delegate(object s, DrawToolTipEventArgs e)
            {
                Graphics g = e.Graphics;
                Rectangle r = e.Bounds;
                using (LinearGradientBrush b = new LinearGradientBrush(r, Color.FromArgb(58, 38, 22), Color.FromArgb(30, 19, 11), 90f))
                {
                    g.FillRectangle(b, r);
                }
                using (Pen outer = new Pen(Color.FromArgb(196, 146, 64), 1f))
                using (Pen inner = new Pen(Color.FromArgb(70, 236, 196, 120), 1f))
                {
                    g.DrawRectangle(outer, r.X, r.Y, r.Width - 1, r.Height - 1);
                    g.DrawRectangle(inner, r.X + 2, r.Y + 2, r.Width - 5, r.Height - 5);
                }
                TextRenderer.DrawText(g, e.ToolTipText, Body(9f), new Rectangle(r.X + 11, r.Y + 7, r.Width - 20, r.Height - 10),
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
        public const int PlaqueHeight = 30;

        public string Title = string.Empty;
        public int CornerRadius = 10;
        public bool GoldHeaderAccent;
        public bool TitleAlignLeft;
        public int DividerY = -1;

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

            bool hasTitle = !string.IsNullOrEmpty(Title);
            int top = hasTitle ? PlaqueHeight / 2 : 1;
            Skin.DrawPanelFrame(g, new Rectangle(1, top, Width - 2, Height - top - 1));

            if (DividerY > 0)
            {
                Skin.DrawDivider(g, 22, DividerY, Width - 44);
            }

            if (hasTitle)
            {
                string text = Title.ToUpper(CultureInfo.CurrentCulture);
                int capW = 30;
                int maxText = Math.Max(40, Width - 40 - capW * 2);
                Font f = Skin.FitSerif(g, text, 9.75f, maxText, 7.25f);
                int textW = Skin.Measure(g, text, f).Width;
                int plaqueW = Math.Min(Width - 16, textW + capW * 2 + 8);
                int x = TitleAlignLeft ? 14 : (Width - plaqueW) / 2;
                Skin.Blit(g, Skin.HeaderPlaque(plaqueW, PlaqueHeight), x, 0);
                if (!Skin.Has("header_plaque.png"))
                {
                    Skin.DrawStar(g, x + 17f, PlaqueHeight * 0.5f, 5f, Theme.GoldBright);
                    Skin.DrawStar(g, x + plaqueW - 17f, PlaqueHeight * 0.5f, 5f, Theme.GoldBright);
                }
                Skin.ShadowText(g, text, f, new Rectangle(x, 0, plaqueW, PlaqueHeight), Theme.GoldBright, Skin.TextShadow,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }
    }

    internal sealed class RoundButton : Control
    {
        private ButtonStyle _style = ButtonStyle.Secondary;
        private IconKind _icon = IconKind.None;
        private int _cornerRadius = 7;
        private bool _hovered;
        private bool _pressed;

        /// <summary>Sidebar icon (manifest file, e.g. "nav_overview.png") and its procedural fallback index.</summary>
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

            if (_style == ButtonStyle.IconCompact)
            {
                int d = Math.Min(Width, Height);
                Skin.Blit(g, Skin.Gem(state, d, fx), (Width - d) / 2, (Height - d) / 2);
                int gs = (int)Math.Round(d * 0.5f);
                Rectangle gr = new Rectangle((Width - gs) / 2, (Height - gs) / 2 + (state == 2 ? 1 : 0), gs, gs);
                Color gc = Enabled ? Color.FromArgb(255, 238, 186) : Theme.TextDim;
                if (_icon == IconKind.Minus || _icon == IconKind.Plus)
                {
                    using (Pen shadowPen = new Pen(Color.FromArgb(160, 10, 30, 30), Math.Max(2.4f, gs * 0.2f)))
                    {
                        RectangleF sr = new RectangleF(gr.X + 0.8f, gr.Y + 1.2f, gr.Width, gr.Height);
                        float cx = sr.X + sr.Width / 2f;
                        float cy = sr.Y + sr.Height / 2f;
                        float half = sr.Width * 0.36f;
                        shadowPen.StartCap = LineCap.Round;
                        shadowPen.EndCap = LineCap.Round;
                        g.DrawLine(shadowPen, cx - half, cy, cx + half, cy);
                        if (_icon == IconKind.Plus)
                        {
                            g.DrawLine(shadowPen, cx, cy - half, cx, cy + half);
                        }
                    }
                    Skin.DrawVectorIcon(g, _icon, gr, gc);
                }
                else if (_icon != IconKind.None)
                {
                    Skin.DrawIcon(g, _icon, gr, gc, false);
                }
                else if (hasText)
                {
                    Skin.ShadowText(g, Text, Skin.Serif(Font.Size), ClientRectangle, gc, Skin.TextShadow, centerFlags);
                }
                return;
            }

            PlateKind kind = PlateForStyle();
            Skin.Blit(g, Skin.Plate(kind, state, Width, Height, fx), 0, 0);
            int press = state == 2 ? 1 : 0;

            if (kind == PlateKind.Play)
            {
                if (hasText)
                {
                    RectangleF box = new RectangleF(Width * 0.24f, Height * 0.24f + press, Width * 0.52f, Height * 0.5f);
                    Color t1 = Enabled ? Color.FromArgb(255, 250, 226) : Color.FromArgb(200, 196, 186);
                    Color t2 = Enabled ? Color.FromArgb(246, 196, 96) : Color.FromArgb(150, 140, 124);
                    Skin.TextPath(g, Text, Height * 0.5f, box, t1, t2, Color.FromArgb(52, 26, 6), 3.2f, 0);
                }
                DrawFocus(g);
                return;
            }

            Color textColor;
            Color shadow;
            if (!Enabled)
            {
                textColor = Color.FromArgb(168, 152, 130);
                shadow = Color.FromArgb(30, 22, 16);
            }
            else if (kind == PlateKind.Gold)
            {
                textColor = Skin.TextOnGold;
                shadow = Color.Empty;
            }
            else if (_style == ButtonStyle.Subtle)
            {
                textColor = _hovered ? Skin.TextOnPlate : Color.FromArgb(234, 214, 178);
                shadow = Skin.TextShadow;
            }
            else
            {
                textColor = Skin.TextOnPlate;
                shadow = Skin.TextShadow;
            }

            int padX = PadX;
            int iconSize = IconSize;
            bool vectorIcon = kind == PlateKind.Gold || !Enabled;
            if (_icon != IconKind.None && hasText)
            {
                int gap = 5;
                int maxText = Math.Max(10, Width - padX * 2 - iconSize - gap);
                Font f = Skin.FitSerif(g, Text, Font.Size, maxText, 6.75f);
                Size ts = Skin.Measure(g, Text, f);
                int total = iconSize + gap + Math.Min(ts.Width, maxText);
                int sx = (Width - total) / 2;
                Rectangle ir = new Rectangle(sx, (Height - iconSize) / 2 + press, iconSize, iconSize);
                if (kind == PlateKind.Gold && Enabled)
                {
                    Rectangle sr = ir;
                    sr.Offset(1, 1);
                    Skin.DrawVectorIcon(g, _icon, sr, Color.FromArgb(78, 40, 6));
                    Skin.DrawVectorIcon(g, _icon, ir, Color.FromArgb(255, 248, 226));
                }
                else
                {
                    Skin.DrawIcon(g, _icon, ir, textColor, vectorIcon);
                }
                Rectangle tr = new Rectangle(sx + iconSize + gap, press, Math.Min(ts.Width, maxText) + 2, Height);
                DrawCaption(g, f, tr, textColor, shadow, kind == PlateKind.Gold && Enabled, -1);
            }
            else if (_icon != IconKind.None)
            {
                Rectangle ir = new Rectangle((Width - iconSize) / 2, (Height - iconSize) / 2 + press, iconSize, iconSize);
                Skin.DrawIcon(g, _icon, ir, textColor, vectorIcon);
            }
            else if (hasText)
            {
                Font f = Skin.FitSerif(g, Text, Font.Size, Math.Max(10, Width - padX * 2), 6.75f);
                Rectangle tr = new Rectangle(0, press, Width, Height);
                DrawCaption(g, f, tr, textColor, shadow, kind == PlateKind.Gold && Enabled, 0);
            }
            DrawFocus(g);
        }

        private void DrawCaption(Graphics g, Font f, Rectangle tr, Color textColor, Color shadow, bool embossed, int align)
        {
            if (embossed)
            {
                // Hearthstone gold plates: cream lettering with a dark outline
                Size ts = Skin.Measure(g, Text, f);
                float ex = align < 0 ? tr.X : tr.X + (tr.Width - ts.Width) * 0.5f;
                RectangleF box = new RectangleF(ex - 1f, tr.Y + (tr.Height - ts.Height) * 0.5f - 1f, ts.Width + 2f, ts.Height + 2f);
                Skin.TextPath(g, Text, f.SizeInPoints * 96f / 72f, box, Color.FromArgb(255, 252, 238), Color.FromArgb(255, 230, 170),
                    Color.FromArgb(78, 40, 6), 2.4f, align < 0 ? -1 : 0);
                return;
            }
            TextFormatFlags flags = (align < 0 ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter) |
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            Skin.ShadowText(g, Text, f, tr, textColor, shadow, flags);
        }

        private int PadX
        {
            get { return Math.Max(8, (int)(Height * 0.34f)); }
        }

        private int IconSize
        {
            get { return _icon != IconKind.None ? Math.Min(18, Math.Max(12, Height - 12)) : 0; }
        }

        private int NavIconSize
        {
            get { return Math.Max(16, Height - 14); }
        }

        /// <summary>Width available for the caption (used to give button groups one uniform font size).</summary>
        public int TextMaxWidth()
        {
            if (_style == ButtonStyle.NavItem || _style == ButtonStyle.NavActive)
            {
                return Math.Max(10, Width - (9 + NavIconSize + 7) - 12);
            }
            int w = Width - PadX * 2;
            if (_icon != IconKind.None)
            {
                w -= IconSize + 5;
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
                Size sz = TextRenderer.MeasureText(text, Skin.Serif(s), new Size(int.MaxValue, int.MaxValue),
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
                using (Pen fp = new Pen(Color.FromArgb(160, 255, 236, 170), 1f))
                {
                    fp.DashStyle = DashStyle.Dot;
                    using (GraphicsPath p = Theme.Chamfer(new RectangleF(4f, 4f, Width - 9f, Height - 9f), 4f))
                    {
                        g.DrawPath(fp, p);
                    }
                }
            }
        }

        private void PaintNav(Graphics g, bool hasText)
        {
            bool active = _style == ButtonStyle.NavActive;
            Bitmap plate = active
                ? Skin.Plate(PlateKind.NavActive, 0, Width, Height, 0)
                : Skin.Plate(PlateKind.NavHover, 0, Width, Height, _hovered ? 0 : 2);
            Skin.Blit(g, plate, 0, 0);

            int sz = NavIconSize;
            int ix = 9;
            int iy = (Height - sz) / 2;
            Bitmap icon = string.IsNullOrEmpty(NavIconFile) ? null : Skin.Glyph(NavIconFile, sz);
            if (icon != null)
            {
                Skin.Blit(g, icon, ix, iy);
            }
            else if (NavIconIndex >= 0)
            {
                Skin.DrawNavGlyph(g, NavIconIndex, new RectangleF(ix + 2, iy + 2, sz - 4, sz - 4));
            }

            if (hasText)
            {
                int tx = ix + sz + 7;
                int maxW = TextMaxWidth();
                Font f = Skin.FitSerif(g, Text, Font.Size, maxW, 7.5f);
                Color c = active ? Color.FromArgb(255, 244, 210) : (_hovered ? Color.FromArgb(252, 236, 200) : Color.FromArgb(222, 200, 162));
                Skin.ShadowText(g, Text, f, new Rectangle(tx, 0, maxW + 4, Height), c, Skin.TextShadow,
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
        private const int Pad = 14;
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
            set { _step = Math.Max(0.1f, value); }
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
            float trackH = Height >= 34 ? 10f : 8f;
            float trackY = (Height - trackH) * 0.5f - 2f;
            float ratio = (_max > _min) ? (_value - _min) / (_max - _min) : 0f;
            float fillW = Math.Max(0f, trackW * ratio);

            // Engraved groove with bronze rim
            RectangleF trackRect = new RectangleF(Pad, trackY, trackW, trackH);
            using (GraphicsPath tp = Theme.RoundedRect(RectangleF.Inflate(trackRect, 1.5f, 1.5f), trackH * 0.5f + 1.5f))
            using (LinearGradientBrush rim = new LinearGradientBrush(RectangleF.Inflate(trackRect, 2f, 2f), Color.FromArgb(70, 44, 20), Color.FromArgb(196, 146, 70), 90f))
            {
                g.FillPath(rim, tp);
            }
            using (GraphicsPath tp = Theme.RoundedRect(trackRect, trackH * 0.5f))
            using (LinearGradientBrush tb = new LinearGradientBrush(RectangleF.Inflate(trackRect, 0f, 1f), Color.FromArgb(8, 5, 3), Color.FromArgb(36, 24, 15), 90f))
            {
                g.FillPath(tb, tp);
            }

            // Molten gold fill
            if (fillW > 2f)
            {
                RectangleF activeRect = new RectangleF(Pad, trackY + 1f, fillW, trackH - 2f);
                using (GraphicsPath ap = Theme.RoundedRect(activeRect, (trackH - 2f) * 0.5f))
                using (LinearGradientBrush lgb = new LinearGradientBrush(RectangleF.Inflate(activeRect, 0f, 1f),
                    Enabled ? Color.FromArgb(255, 232, 150) : Color.FromArgb(150, 138, 120),
                    Enabled ? Color.FromArgb(198, 128, 30) : Color.FromArgb(90, 82, 72), 90f))
                {
                    g.FillPath(lgb, ap);
                }
                using (Pen gl = new Pen(Color.FromArgb(120, 255, 250, 220), 1f))
                {
                    g.DrawLine(gl, Pad + 3f, trackY + 2.2f, Pad + Math.Max(3f, fillW - 3f), trackY + 2.2f);
                }
            }

            // Integer tick marks below the groove
            int minTick = (int)Math.Ceiling(_min);
            int maxTick = (int)Math.Floor(_max);
            if (maxTick - minTick <= 20)
            {
                using (Pen tickPen = new Pen(Color.FromArgb(150, 168, 124, 64), 1f))
                {
                    for (int t = minTick; t <= maxTick; t++)
                    {
                        float r = (_max > _min) ? (t - _min) / (_max - _min) : 0f;
                        float tx = Pad + trackW * r;
                        g.DrawLine(tickPen, tx, trackY + trackH + 4, tx, trackY + trackH + 7);
                    }
                }
            }

            // Gem knob
            int kd = Math.Min(28, Math.Max(18, Height - 6));
            float thumbX = Pad + fillW;
            float thumbY = trackY + trackH * 0.5f;
            if (_dragging || _hovered)
            {
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(60, 120, 240, 230)))
                {
                    g.FillEllipse(glow, thumbX - kd * 0.5f - 3f, thumbY - kd * 0.5f - 3f, kd + 6f, kd + 6f);
                }
            }
            Skin.Blit(g, Skin.Knob(kd, Enabled), (int)Math.Round(thumbX - kd * 0.5f), (int)Math.Round(thumbY - kd * 0.5f));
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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float swX = 1f;
            float swW = 40f;
            float swH = 18f;
            float swY = (Height - swH) * 0.5f;
            float cy = Height * 0.5f;
            RectangleF swRect = new RectangleF(swX, swY, swW, swH);

            bool isOn = _checked && Enabled;
            bool isHot = _hovered && Enabled;

            // 1. Carved stone tablet track inside a bronze rim
            using (GraphicsPath rimPath = CreateChamferedRect(RectangleF.Inflate(swRect, 1.4f, 1.4f), 5f))
            using (LinearGradientBrush rb = new LinearGradientBrush(RectangleF.Inflate(swRect, 2f, 2f),
                isOn ? Color.FromArgb(250, 214, 128) : Color.FromArgb(150, 108, 56),
                isOn ? Color.FromArgb(132, 86, 24) : Color.FromArgb(62, 40, 20), 90f))
            {
                g.FillPath(rb, rimPath);
            }
            using (GraphicsPath trackPath = CreateChamferedRect(swRect, 4.2f))
            {
                if (isOn)
                {
                    using (LinearGradientBrush tb = new LinearGradientBrush(
                        new PointF(swX, swY), new PointF(swX + swW, swY),
                        Color.FromArgb(10, 52, 52), Color.FromArgb(26, 150, 144)))
                    using (Pen tp = new Pen(isHot ? Theme.GoldBright : Color.FromArgb(90, 56, 16), 1f))
                    {
                        g.FillPath(tb, trackPath);
                        g.DrawPath(tp, trackPath);
                    }
                    using (Pen glint = new Pen(Color.FromArgb(60, 160, 250, 240), 1f))
                    {
                        g.DrawLine(glint, swX + 5f, swY + 1.6f, swX + swW - 5f, swY + 1.6f);
                    }
                    DrawTrackRune(g, swX + 11.5f, cy, true, Enabled);
                }
                else
                {
                    using (LinearGradientBrush tb = new LinearGradientBrush(
                        new PointF(swX, swY), new PointF(swX, swY + swH),
                        Color.FromArgb(10, 6, 4), Color.FromArgb(34, 22, 14)))
                    using (Pen tp = new Pen(isHot ? Theme.GoldBorder : Color.FromArgb(40, 24, 12), 1f))
                    {
                        g.FillPath(tb, trackPath);
                        g.DrawPath(tp, trackPath);
                    }
                    DrawTrackRune(g, swX + swW - 11.5f, cy, false, Enabled);
                }
            }

            // 2. Octagonal rune-stone medallion knob
            float knobR = 9.6f;
            float cx = _checked ? (swX + swW - knobR + 0.5f) : (swX + knobR - 0.5f);

            using (GraphicsPath shadowPath = CreateOctagon(cx + 0.6f, cy + 1.2f, knobR))
            using (SolidBrush sb = new SolidBrush(Color.FromArgb(150, 6, 3, 2)))
            {
                g.FillPath(sb, shadowPath);
            }

            if (isOn || isHot)
            {
                Color auraColor = Color.FromArgb(isHot ? 70 : 44, _checked ? Theme.TealHover : Theme.Gold);
                using (GraphicsPath auraPath = CreateOctagon(cx, cy, knobR + 2.2f))
                using (SolidBrush ab = new SolidBrush(auraColor))
                {
                    g.FillPath(ab, auraPath);
                }
            }

            using (GraphicsPath bezelPath = CreateOctagon(cx, cy, knobR))
            {
                Color b1 = isOn ? Color.FromArgb(255, 226, 146) : Color.FromArgb(196, 150, 84);
                Color b2 = isOn ? Color.FromArgb(140, 92, 22) : Color.FromArgb(84, 56, 28);
                Color bStroke = isHot ? Theme.GoldBright : Color.FromArgb(40, 22, 8);
                using (LinearGradientBrush bb = new LinearGradientBrush(
                    new PointF(cx - knobR, cy - knobR), new PointF(cx + knobR, cy + knobR), b1, b2))
                using (Pen bp = new Pen(bStroke, 1f))
                {
                    g.FillPath(bb, bezelPath);
                    g.DrawPath(bp, bezelPath);
                }
            }

            float innerR = knobR - 2.6f;
            using (GraphicsPath wellPath = CreateOctagon(cx, cy, innerR))
            {
                Color w1 = isOn ? Color.FromArgb(12, 70, 68) : Color.FromArgb(46, 30, 18);
                Color w2 = isOn ? Color.FromArgb(40, 186, 176) : Color.FromArgb(20, 12, 8);
                Color wRim = isOn ? Color.FromArgb(110, 175, 255, 248) : Color.FromArgb(110, 8, 5, 3);
                using (LinearGradientBrush wb = new LinearGradientBrush(
                    new PointF(cx - innerR, cy - innerR), new PointF(cx + innerR, cy + innerR), w1, w2))
                using (Pen wp = new Pen(wRim, 0.9f))
                {
                    g.FillPath(wb, wellPath);
                    g.DrawPath(wp, wellPath);
                }
            }

            DrawHearthstoneSwirlRune(g, cx, cy, 4.9f, _checked, Enabled);

            // 3. Label text
            if (!string.IsNullOrEmpty(Text))
            {
                int textX = (int)(swX + swW) + 9;
                Rectangle textRect = new Rectangle(textX, 0, Math.Max(10, Width - textX), Height);
                Color tc = !Enabled ? Theme.TextDim : (isOn ? ForeColor : Theme.Shade(ForeColor, -0.12f));
                Skin.ShadowText(g, Text, Font, textRect, tc, Skin.TextShadow,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }

        private static GraphicsPath CreateChamferedRect(RectangleF r, float chamfer)
        {
            return Theme.Chamfer(r, Math.Min(chamfer, Math.Min(r.Width, r.Height) * 0.4f));
        }

        private static GraphicsPath CreateOctagon(float cx, float cy, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            PointF[] pts = new PointF[8];
            for (int i = 0; i < 8; i++)
            {
                double ang = (i * 45.0 + 22.5) * Math.PI / 180.0;
                pts[i] = new PointF(cx + (float)Math.Cos(ang) * radius, cy + (float)Math.Sin(ang) * radius);
            }
            path.AddPolygon(pts);
            return path;
        }

        private static void DrawTrackRune(Graphics g, float cx, float cy, bool lit, bool enabled)
        {
            float dx = 2.5f;
            float dy = 3.5f;
            PointF[] diamond = new PointF[]
            {
                new PointF(cx, cy - dy),
                new PointF(cx + dx, cy),
                new PointF(cx, cy + dy),
                new PointF(cx - dx, cy)
            };

            if (lit && enabled)
            {
                using (Pen glowPen = new Pen(Color.FromArgb(85, 48, 232, 222), 2.2f))
                using (Pen corePen = new Pen(Color.FromArgb(225, 198, 255, 250), 1.1f))
                {
                    glowPen.LineJoin = LineJoin.Round;
                    corePen.LineJoin = LineJoin.Round;
                    g.DrawPolygon(glowPen, diamond);
                    g.DrawLine(glowPen, cx - 5.6f, cy, cx - 3.6f, cy);
                    g.DrawLine(glowPen, cx + 3.6f, cy, cx + 5.6f, cy);
                    g.DrawPolygon(corePen, diamond);
                    g.DrawLine(corePen, cx - 5.6f, cy, cx - 3.6f, cy);
                    g.DrawLine(corePen, cx + 3.6f, cy, cx + 5.6f, cy);
                }
            }
            else
            {
                using (Pen dimPen = new Pen(Color.FromArgb(104, 80, 54), 1.0f))
                {
                    dimPen.LineJoin = LineJoin.Round;
                    g.DrawPolygon(dimPen, diamond);
                    g.DrawLine(dimPen, cx - 5.6f, cy, cx - 3.6f, cy);
                    g.DrawLine(dimPen, cx + 3.6f, cy, cx + 5.6f, cy);
                }
            }
        }

        private static void DrawHearthstoneSwirlRune(Graphics g, float cx, float cy, float maxRadius, bool lit, bool enabled)
        {
            const int count = 26;
            PointF[] pts = new PointF[count];
            double startAngle = 0.90 * Math.PI;
            double sweepAngle = -2.35 * Math.PI;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / (count - 1);
                float r = 0.35f + (maxRadius - 0.35f) * t;
                double ang = startAngle + sweepAngle * t;
                pts[i] = new PointF(cx + (float)Math.Cos(ang) * r, cy + (float)Math.Sin(ang) * r);
            }

            if (lit && enabled)
            {
                using (Pen glowPen = new Pen(Color.FromArgb(95, 42, 232, 222), 2.6f))
                using (Pen corePen = new Pen(Color.FromArgb(245, 236, 255, 252), 1.35f))
                {
                    glowPen.StartCap = LineCap.Round;
                    glowPen.EndCap = LineCap.Round;
                    corePen.StartCap = LineCap.Round;
                    corePen.EndCap = LineCap.Round;
                    g.DrawCurve(glowPen, pts, 0.45f);
                    g.DrawCurve(corePen, pts, 0.45f);
                }
                using (SolidBrush spark = new SolidBrush(Color.FromArgb(255, 255, 246, 206)))
                {
                    g.FillEllipse(spark, cx - 0.9f, cy - 0.9f, 1.8f, 1.8f);
                }
            }
            else
            {
                PointF[] shadowPts = new PointF[count];
                for (int i = 0; i < count; i++)
                {
                    shadowPts[i] = new PointF(pts[i].X + 0.4f, pts[i].Y + 0.4f);
                }
                using (Pen shadowPen = new Pen(Color.FromArgb(145, 8, 5, 3), 1.25f))
                using (Pen offPen = new Pen(enabled ? Color.FromArgb(176, 140, 92) : Color.FromArgb(96, 80, 62), 1.15f))
                {
                    shadowPen.StartCap = LineCap.Round;
                    shadowPen.EndCap = LineCap.Round;
                    offPen.StartCap = LineCap.Round;
                    offPen.EndCap = LineCap.Round;
                    g.DrawCurve(shadowPen, shadowPts, 0.45f);
                    g.DrawCurve(offPen, pts, 0.45f);
                }
            }
        }
    }

    /// <summary>Shared painting of dark inset fields with bronze rims (steppers, combos, text boxes).</summary>
    internal static class InsetField
    {
        public static void Paint(Graphics g, RectangleF r, bool hot, bool focused)
        {
            using (GraphicsPath outer = Theme.RoundedRect(r, 5f))
            using (LinearGradientBrush rim = new LinearGradientBrush(RectangleF.Inflate(r, 0f, 1f),
                focused ? Color.FromArgb(150, 100, 34) : Color.FromArgb(60, 38, 18),
                focused ? Color.FromArgb(250, 210, 120) : (hot ? Color.FromArgb(220, 168, 86) : Color.FromArgb(160, 116, 58)), 90f))
            {
                g.FillPath(rim, outer);
            }
            RectangleF i = RectangleF.Inflate(r, -1.3f, -1.3f);
            using (GraphicsPath inner = Theme.RoundedRect(i, 4f))
            using (LinearGradientBrush fill = new LinearGradientBrush(RectangleF.Inflate(i, 0f, 1f), Color.FromArgb(10, 6, 4), Theme.InputBg, 90f))
            {
                g.FillPath(fill, inner);
            }
            using (Pen sh = new Pen(Color.FromArgb(150, 0, 0, 0), 1f))
            {
                g.DrawLine(sh, i.X + 3f, i.Y + 1f, i.Right - 3f, i.Y + 1f);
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
            Font = new Font("Segoe UI Semibold", 9f);
            ForeColor = Theme.TextPrimary;
            BackColor = Color.Transparent;
            Size = new Size(104, 28);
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
            int btnW = 26;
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

            int btnW = 26;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            InsetField.Paint(g, rect, _hoverZone != 0, false);

            PaintSideButton(g, new RectangleF(3f, 3f, btnW - 4f, Height - 6.5f), -1);
            PaintSideButton(g, new RectangleF(Width - btnW + 0.5f, 3f, btnW - 4f, Height - 6.5f), 1);

            string fmt = _decimalPlaces == 0 ? "0" : "0.##";
            string text = _value.ToString(fmt, CultureInfo.InvariantCulture);
            TextRenderer.DrawText(g, text, Font, new Rectangle(btnW, 0, Width - btnW * 2, Height),
                Enabled ? Theme.TextPrimary : Theme.TextDim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        private void PaintSideButton(Graphics g, RectangleF r, int zone)
        {
            bool canStep = zone < 0 ? _value > _min : _value < _max;
            bool hot = _hoverZone == zone && canStep && Enabled;
            bool down = _pressZone == zone && canStep && Enabled;
            Color top = down ? Color.FromArgb(60, 40, 22) : (hot ? Color.FromArgb(128, 88, 48) : Color.FromArgb(96, 64, 38));
            Color bot = down ? Color.FromArgb(40, 26, 14) : (hot ? Color.FromArgb(74, 48, 26) : Color.FromArgb(52, 34, 20));
            using (GraphicsPath p = Theme.RoundedRect(r, 3.5f))
            using (LinearGradientBrush b = new LinearGradientBrush(RectangleF.Inflate(r, 0f, 1f), top, bot, 90f))
            using (Pen rim = new Pen(hot ? Color.FromArgb(236, 192, 108) : Color.FromArgb(150, 108, 56), 1f))
            {
                g.FillPath(b, p);
                g.DrawPath(rim, p);
            }
            float s = Math.Min(r.Width, r.Height) * 0.62f;
            RectangleF gr = new RectangleF(r.X + (r.Width - s) * 0.5f, r.Y + (r.Height - s) * 0.5f + (down ? 0.6f : 0f), s, s);
            Color gc = !canStep || !Enabled ? Color.FromArgb(120, 100, 76) : (hot ? Color.FromArgb(255, 236, 170) : Theme.GoldBright);
            using (Pen p = new Pen(gc, 1.8f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                float cx = gr.X + gr.Width * 0.5f;
                float cy = gr.Y + gr.Height * 0.5f;
                float half = gr.Width * 0.36f;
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
            _listBox.BackColor = Color.FromArgb(30, 20, 12);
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
                if (selected)
                {
                    using (LinearGradientBrush br = new LinearGradientBrush(e.Bounds, Color.FromArgb(132, 92, 36), Color.FromArgb(84, 56, 20), 90f))
                    {
                        e.Graphics.FillRectangle(br, e.Bounds);
                    }
                    using (SolidBrush bar = new SolidBrush(Theme.GoldBright))
                    {
                        e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y + 3, 3, e.Bounds.Height - 6);
                    }
                }
                else
                {
                    using (SolidBrush br = new SolidBrush(_listBox.BackColor))
                    {
                        e.Graphics.FillRectangle(br, e.Bounds);
                    }
                }
                Rectangle tr = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 14), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, _listBox.Items[e.Index].ToString(), _listBox.Font, tr,
                    selected ? Color.FromArgb(255, 244, 214) : Theme.TextPrimary,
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
            _dropDown.BackColor = Theme.GoldBorder;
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
            Rectangle textRect = new Rectangle(10, 0, Math.Max(10, Width - 36), Height);
            TextRenderer.DrawText(g, text, Font, textRect, Enabled ? Theme.TextPrimary : Theme.TextDim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // gold chevron on a small bronze stud
            float cx = Width - 15f;
            float cy = Height * 0.5f;
            using (Pen sep = new Pen(Color.FromArgb(110, 150, 108, 56), 1f))
            {
                g.DrawLine(sep, Width - 28, 6, Width - 28, Height - 7);
            }
            using (Pen ap = new Pen(_hovered || _dropped ? Color.FromArgb(255, 236, 170) : Theme.Gold, 1.8f))
            {
                ap.StartCap = LineCap.Round;
                ap.EndCap = LineCap.Round;
                if (_dropped)
                {
                    g.DrawLine(ap, cx - 4f, cy + 2f, cx, cy - 2f);
                    g.DrawLine(ap, cx, cy - 2f, cx + 4f, cy + 2f);
                }
                else
                {
                    g.DrawLine(ap, cx - 4f, cy - 2f, cx, cy + 2.2f);
                    g.DrawLine(ap, cx, cy + 2.2f, cx + 4f, cy - 2f);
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
            Size = new Size(200, 6);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Skin.HighQuality(g);

            RectangleF track = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (!_active)
            {
                return;
            }
            using (GraphicsPath tp = Theme.RoundedRect(track, Height * 0.5f))
            using (SolidBrush tb = new SolidBrush(Color.FromArgb(200, 10, 6, 3)))
            using (Pen rim = new Pen(Color.FromArgb(160, 170, 124, 60), 1f))
            {
                g.FillPath(tb, tp);
                g.DrawPath(rim, tp);
            }

            if (_active && _value > 0)
            {
                float fillW = Math.Max(Height, (Width - 2f) * (_value / 100f));
                RectangleF fill = new RectangleF(1f, 1f, fillW, Math.Max(1f, Height - 2f));
                using (GraphicsPath fp = Theme.RoundedRect(fill, Height * 0.5f))
                using (LinearGradientBrush lgb = new LinearGradientBrush(
                    new PointF(0f, 0f), new PointF(Math.Max(2, Width), 0f), Theme.Teal, Theme.GoldBright))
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
            Padding = new Padding(9, 6, 8, 5);

            InnerBox.BorderStyle = BorderStyle.None;
            InnerBox.BackColor = Theme.InputBg;
            InnerBox.ForeColor = Theme.TextPrimary;
            InnerBox.Dock = DockStyle.Fill;
            InnerBox.HandleCreated += delegate { Theme.ApplyDarkScrollbars(InnerBox); };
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
                // flat area behind the native box so its solid background blends with the inset
                g.FillRectangle(fill, Padding.Left - 2, Padding.Top - 1, Width - Padding.Horizontal + 3, Height - Padding.Vertical + 2);
            }
        }
    }

    internal sealed class StatusPill : Control
    {
        private Color _dotColor = Theme.TextMuted;
        private Color _fillColor = Color.FromArgb(29, 25, 21);
        private Color _borderColor = Theme.CardBorder;
        private bool _showDot = true;
        private PillLook _look = PillLook.Pill;
        private bool _lit = true;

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

        /// <summary>Medallion only: glowing teal gem (boosted) vs dim walnut (x1).</summary>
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

            if (_look == PillLook.Medallion)
            {
                PaintMedallion(g, text);
                return;
            }
            if (_look == PillLook.GoldPlate || _look == PillLook.TealPlate || _look == PillLook.BronzePlate)
            {
                PlateKind kind = _look == PillLook.GoldPlate ? PlateKind.Gold : (_look == PillLook.TealPlate ? PlateKind.Teal : PlateKind.Bronze);
                Skin.Blit(g, Skin.Plate(kind, 0, Width, Height, 0), 0, 0);
                Font f = Skin.FitSerif(g, text, Font.Size + 0.5f, Width - 16, 7f);
                Color tc = kind == PlateKind.Gold ? Skin.TextOnGold : (kind == PlateKind.Teal ? Skin.TextOnPlate : Color.FromArgb(226, 206, 170));
                Color sc = kind == PlateKind.Gold ? Color.Empty : Skin.TextShadow;
                if (kind == PlateKind.Gold)
                {
                    Size ts = Skin.Measure(g, text, f);
                    RectangleF box = new RectangleF((Width - ts.Width) * 0.5f - 1f, (Height - ts.Height) * 0.5f - 1f, ts.Width + 2f, ts.Height + 2f);
                    Skin.TextPath(g, text, f.SizeInPoints * 96f / 72f, box, Color.FromArgb(255, 252, 238), Color.FromArgb(255, 230, 170),
                        Color.FromArgb(78, 40, 6), 2.4f, 0);
                    return;
                }
                Skin.ShadowText(g, text, f, ClientRectangle, tc, sc, center);
                return;
            }

            // Pill: dark inset capsule with bronze rim and a glowing gem dot
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath outer = Theme.RoundedRect(rect, rect.Height * 0.5f))
            using (LinearGradientBrush rim = new LinearGradientBrush(RectangleF.Inflate(rect, 0f, 1f), Color.FromArgb(70, 44, 20), Color.FromArgb(190, 142, 70), 90f))
            {
                g.FillPath(rim, outer);
            }
            RectangleF inner = RectangleF.Inflate(rect, -1.5f, -1.5f);
            using (GraphicsPath ip = Theme.RoundedRect(inner, inner.Height * 0.5f))
            using (LinearGradientBrush fill = new LinearGradientBrush(RectangleF.Inflate(inner, 0f, 1f), Color.FromArgb(12, 7, 4), Color.FromArgb(38, 25, 15), 90f))
            {
                g.FillPath(fill, ip);
            }

            if (_showDot)
            {
                float dotD = Math.Min(12f, Height - 12f);
                float left = 8f;
                float dotY = (Height - dotD) * 0.5f;
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(60, _dotColor)))
                {
                    g.FillEllipse(glow, left - 2.5f, dotY - 2.5f, dotD + 5f, dotD + 5f);
                }
                using (GraphicsPath dp = new GraphicsPath())
                {
                    RectangleF dr = new RectangleF(left, dotY, dotD, dotD);
                    dp.AddEllipse(dr);
                    using (PathGradientBrush pb = new PathGradientBrush(dp))
                    {
                        pb.CenterColor = Theme.Shade(_dotColor, 0.45f);
                        pb.SurroundColors = new Color[] { Theme.Shade(_dotColor, -0.45f) };
                        pb.CenterPoint = new PointF(dr.X + dr.Width * 0.4f, dr.Y + dr.Height * 0.35f);
                        g.FillPath(pb, dp);
                    }
                    using (Pen rp = new Pen(Color.FromArgb(200, 196, 150, 80), 1f))
                    {
                        g.DrawPath(rp, dp);
                    }
                }
                int tl = (int)(left + dotD + 7f);
                Rectangle textRect = new Rectangle(tl, 0, Math.Max(10, Width - tl - 8), Height);
                TextRenderer.DrawText(g, text, Font, textRect, ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            else
            {
                TextRenderer.DrawText(g, text, Font, ClientRectangle, ForeColor, center);
            }
        }

        private void PaintMedallion(Graphics g, string text)
        {
            float d = Math.Min(Width, Height) - 2f;
            float cx = Width * 0.5f;
            float cy = Height * 0.5f;
            float R = d * 0.5f;
            float ringR = R * 0.84f;

            // four gold rays (N, E, S, W) like the concept's sun medallion
            using (LinearGradientBrush rb = new LinearGradientBrush(new RectangleF(cx - R, cy - R, d, d), Color.FromArgb(255, 230, 150), Color.FromArgb(150, 94, 24), 90f))
            using (Pen dp = new Pen(Color.FromArgb(200, 36, 18, 6), 1f))
            {
                for (int i = 0; i < 4; i++)
                {
                    double a = i * Math.PI / 2.0 - Math.PI / 2.0;
                    PointF tip = new PointF(cx + (float)Math.Cos(a) * R, cy + (float)Math.Sin(a) * R);
                    PointF b1 = new PointF(cx + (float)Math.Cos(a - 0.3) * ringR, cy + (float)Math.Sin(a - 0.3) * ringR);
                    PointF b2 = new PointF(cx + (float)Math.Cos(a + 0.3) * ringR, cy + (float)Math.Sin(a + 0.3) * ringR);
                    PointF[] tri = new PointF[] { tip, b1, b2 };
                    g.FillPolygon(rb, tri);
                    g.DrawPolygon(dp, tri);
                }
                RectangleF ring = new RectangleF(cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
                g.FillEllipse(rb, ring);
                g.DrawEllipse(dp, ring);
            }
            float gemR = ringR * 0.8f;
            RectangleF gem = new RectangleF(cx - gemR, cy - gemR, gemR * 2f, gemR * 2f);
            using (GraphicsPath ep = new GraphicsPath())
            {
                ep.AddEllipse(gem);
                using (PathGradientBrush pb = new PathGradientBrush(ep))
                {
                    pb.CenterColor = _lit ? Color.FromArgb(104, 232, 220) : Color.FromArgb(56, 152, 146);
                    pb.SurroundColors = new Color[] { _lit ? Color.FromArgb(6, 62, 68) : Color.FromArgb(8, 46, 50) };
                    pb.CenterPoint = new PointF(cx - gemR * 0.15f, cy - gemR * 0.25f);
                    g.FillPath(pb, ep);
                }
            }
            using (Pen ip = new Pen(Color.FromArgb(220, 40, 22, 8), 1.2f))
            {
                g.DrawEllipse(ip, gem);
            }
            RectangleF hl = new RectangleF(cx - gemR * 0.55f, cy - gemR * 0.88f, gemR * 1.1f, gemR * 0.6f);
            using (LinearGradientBrush hb = new LinearGradientBrush(hl, Color.FromArgb(_lit ? 80 : 26, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
            {
                g.FillEllipse(hb, hl);
            }
            RectangleF box = new RectangleF(cx - gemR * 0.78f, cy - gemR * 0.5f, gemR * 1.56f, gemR * 1.0f);
            Skin.TextPath(g, text, gemR * 1.05f, box,
                _lit ? Color.FromArgb(255, 250, 230) : Color.FromArgb(232, 214, 180),
                _lit ? Color.FromArgb(246, 204, 110) : Color.FromArgb(182, 150, 104),
                Color.FromArgb(40, 20, 6), 2.6f, 0);
        }
    }
}
