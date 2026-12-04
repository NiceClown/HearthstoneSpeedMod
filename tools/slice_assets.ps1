# SpeedMod v2.4 UI art pipeline: slices AI-generated asset sheets into the
# final Hearthstone-style UI PNG/JPG assets + src/Assets/ui/manifest.json.
#
# Raw sheets (not in git) live in .\art_src (generated with the codex-imagegen
# MCP tool using the approved concepts as style references):
#   sheet_plates, sheet_ornaments, sheet_icons, sheet_capsule, sheet_gems (.png,
#   transparent) and bg_content / bg_wood (.png, opaque).
#
# Steps per item: alpha connected components -> trim -> high-quality bicubic
# resize (premultiplied) -> for 3-slice plates a uniform middle rebuilt from a
# centre strip -> derived hover/pressed/disabled states -> PNG (8-bit RGBA,
# non-interlaced) / JPG.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File .\tools\slice_assets.ps1
#   powershell -ExecutionPolicy Bypass -File .\tools\slice_assets.ps1 -DebugBoxes -ContactSheet C:\tmp\contact.png

[CmdletBinding()]
param(
    [string]$Src = '',
    [switch]$DebugBoxes,
    [string]$ContactSheet = ''
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
if (-not $Src) { $Src = Join-Path $root 'art_src' }
Add-Type -AssemblyName System.Drawing

$sliceLib = @'
// Image helpers for tools/slice_assets.ps1 (compiled in-process via Add-Type).
// C# 5 / .NET Framework 4.x, System.Drawing only.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace SpeedModArt
{
    public sealed class Px
    {
        public int W, H;
        public byte[] D; // BGRA, straight alpha

        public Px(int w, int h) { W = w; H = h; D = new byte[w * h * 4]; }

        public static Px Load(string path)
        {
            using (var src = new Bitmap(path)) { return FromBitmap(src); }
        }

        public static Px FromBitmap(Bitmap src)
        {
            var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp)) { g.DrawImage(src, 0, 0, src.Width, src.Height); }
            var p = new Px(bmp.Width, bmp.Height);
            var bd = bmp.LockBits(new Rectangle(0, 0, p.W, p.H), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < p.H; y++)
                Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), p.D, y * p.W * 4, p.W * 4);
            bmp.UnlockBits(bd);
            bmp.Dispose();
            return p;
        }

        public Bitmap ToBitmap()
        {
            var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            var bd = bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < H; y++)
                Marshal.Copy(D, y * W * 4, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), W * 4);
            bmp.UnlockBits(bd);
            return bmp;
        }

        public byte A(int x, int y) { return D[(y * W + x) * 4 + 3]; }

        public bool HasAlpha()
        {
            for (int i = 3; i < D.Length; i += 4) if (D[i] < 250) return true;
            return false;
        }

        public void SavePng(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            using (var b = ToBitmap()) b.Save(path, ImageFormat.Png);
        }

        public void SaveJpg(string path, long quality)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            ImageCodecInfo codec = null;
            foreach (var c in ImageCodecInfo.GetImageEncoders()) if (c.MimeType == "image/jpeg") codec = c;
            var ep = new EncoderParameters(1);
            ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
            using (var b = ToBitmap())
            using (var rgb = new Bitmap(W, H, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(rgb)) { g.Clear(Color.Black); g.DrawImage(b, 0, 0, W, H); }
                rgb.Save(path, codec, ep);
            }
        }

        public Px Crop(Rectangle r)
        {
            var o = new Px(r.Width, r.Height);
            for (int y = 0; y < r.Height; y++)
            {
                int sy = r.Y + y;
                if (sy < 0 || sy >= H) continue;
                for (int x = 0; x < r.Width; x++)
                {
                    int sx = r.X + x;
                    if (sx < 0 || sx >= W) continue;
                    Buffer.BlockCopy(D, (sy * W + sx) * 4, o.D, (y * r.Width + x) * 4, 4);
                }
            }
            return o;
        }

        // Bounding box of pixels with alpha > thr.
        public Rectangle Bounds(int thr)
        {
            int x0 = W, y0 = H, x1 = -1, y1 = -1;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (D[(y * W + x) * 4 + 3] > thr)
                    {
                        if (x < x0) x0 = x; if (x > x1) x1 = x;
                        if (y < y0) y0 = y; if (y > y1) y1 = y;
                    }
            if (x1 < 0) return new Rectangle(0, 0, W, H);
            return new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        public Px Trim(int thr) { return Crop(Bounds(thr)); }

        // High-quality resize to exactly w x h (premultiplied to avoid dark fringes).
        public Px Resize(int w, int h)
        {
            using (var src = ToBitmap())
            using (var pre = new Bitmap(W, H, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(pre)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(src, 0, 0, W, H); }
                using (var dst = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (var g = Graphics.FromImage(dst))
                    using (var ia = new ImageAttributes())
                    {
                        g.Clear(Color.Transparent);
                        g.CompositingMode = CompositingMode.SourceCopy;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        g.DrawImage(pre, new Rectangle(0, 0, w, h), 0, 0, W, H, GraphicsUnit.Pixel, ia);
                    }
                    return FromBitmap(dst);
                }
            }
        }

        // Fit inside w x h keeping aspect, centered on a transparent canvas.
        public Px Fit(int w, int h)
        {
            double s = Math.Min((double)w / W, (double)h / H);
            int nw = Math.Max(1, (int)Math.Round(W * s)), nh = Math.Max(1, (int)Math.Round(H * s));
            var r = Resize(nw, nh);
            var o = new Px(w, h);
            o.Blit(r, (w - nw) / 2, (h - nh) / 2);
            return o;
        }

        // Cover w x h keeping aspect, center crop (for opaque backgrounds).
        public Px Cover(int w, int h)
        {
            double s = Math.Max((double)w / W, (double)h / H);
            int nw = Math.Max(w, (int)Math.Ceiling(W * s)), nh = Math.Max(h, (int)Math.Ceiling(H * s));
            var r = Resize(nw, nh);
            return r.Crop(new Rectangle((nw - w) / 2, (nh - h) / 2, w, h));
        }

        public void Blit(Px s, int ox, int oy)
        {
            for (int y = 0; y < s.H; y++)
            {
                int dy = oy + y; if (dy < 0 || dy >= H) continue;
                for (int x = 0; x < s.W; x++)
                {
                    int dx = ox + x; if (dx < 0 || dx >= W) continue;
                    Buffer.BlockCopy(s.D, (y * s.W + x) * 4, D, (dy * W + dx) * 4, 4);
                }
            }
        }

        // Alpha-over composite.
        public void Over(Px s, int ox, int oy)
        {
            for (int y = 0; y < s.H; y++)
            {
                int dy = oy + y; if (dy < 0 || dy >= H) continue;
                for (int x = 0; x < s.W; x++)
                {
                    int dx = ox + x; if (dx < 0 || dx >= W) continue;
                    int si = (y * s.W + x) * 4, di = (dy * W + dx) * 4;
                    double sa = s.D[si + 3] / 255.0, da = D[di + 3] / 255.0;
                    double oa = sa + da * (1 - sa);
                    if (oa <= 0) { D[di] = D[di + 1] = D[di + 2] = D[di + 3] = 0; continue; }
                    for (int c = 0; c < 3; c++)
                        D[di + c] = (byte)Math.Round((s.D[si + c] * sa + D[di + c] * da * (1 - sa)) / oa);
                    D[di + 3] = (byte)Math.Round(oa * 255);
                }
            }
        }

        // Rebuild a horizontally stretchable plate: keep caps l/r (px), replace the middle with
        // the alpha-weighted average column of a strip centred at cfrac*W, feathered into the caps.
        public Px UniformMiddleH(int l, int r, int strip, double cfrac)
        {
            var o = new Px(W, H);
            o.Blit(this, 0, 0);
            int cx = (int)(W * cfrac) - strip / 2;
            var col = new byte[H * 4];
            for (int y = 0; y < H; y++)
            {
                double asum = 0, bs = 0, gs = 0, rs = 0, wsum = 0;
                for (int k = 0; k < strip; k++)
                {
                    int si = (y * W + cx + k) * 4;
                    double w = D[si + 3] + 0.5;
                    asum += D[si + 3]; bs += D[si] * w; gs += D[si + 1] * w; rs += D[si + 2] * w; wsum += w;
                }
                col[y * 4] = Clamp(bs / wsum); col[y * 4 + 1] = Clamp(gs / wsum); col[y * 4 + 2] = Clamp(rs / wsum);
                col[y * 4 + 3] = Clamp(asum / strip);
            }
            int f = Math.Max(3, Math.Min(8, Math.Min(l, r) / 3));
            for (int x = l - f; x < W - r + f; x++)
            {
                double t = 1.0;
                if (x < l) t = (x - (l - f) + 1.0) / (f + 1.0);
                else if (x >= W - r) t = ((W - r + f) - x) / (f + 1.0);
                for (int y = 0; y < H; y++)
                {
                    int di = (y * W + x) * 4;
                    for (int c = 0; c < 4; c++) o.D[di + c] = Clamp(D[di + c] * (1 - t) + col[y * 4 + c] * t);
                }
            }
            return o;
        }

        // Change width keeping caps l/r and repeating the (uniform) middle column.
        public Px RestretchH(int newW, int l, int r)
        {
            var o = new Px(newW, H);
            int mc = l + (W - l - r) / 2;
            for (int y = 0; y < H; y++)
            {
                Buffer.BlockCopy(D, y * W * 4, o.D, y * newW * 4, l * 4);
                Buffer.BlockCopy(D, (y * W + W - r) * 4, o.D, (y * newW + newW - r) * 4, r * 4);
                for (int x = l; x < newW - r; x++) Buffer.BlockCopy(D, (y * W + mc) * 4, o.D, (y * newW + x) * 4, 4);
            }
            return o;
        }

        // Fit inside w x h keeping aspect, anchored top-left.
        public Px FitTopLeft(int w, int h)
        {
            double s = Math.Min((double)w / W, (double)h / H);
            int nw = Math.Max(1, (int)Math.Round(W * s)), nh = Math.Max(1, (int)Math.Round(H * s));
            var o = new Px(w, h);
            o.Blit(Resize(nw, nh), 0, 0);
            return o;
        }

        public static Rectangle Union(List<Rectangle> boxes, int[] idx)
        {
            var r = boxes[idx[0]];
            for (int i = 1; i < idx.Length; i++) r = Rectangle.Union(r, boxes[idx[i]]);
            return r;
        }
        // Color adjust: brightness multiplier, saturation multiplier, optional tint blend.
        public Px Adjust(double bright, double sat, Color tint, double tintAmt, double alphaMul)
        {
            var o = new Px(W, H);
            for (int i = 0; i < D.Length; i += 4)
            {
                double b = D[i], g = D[i + 1], r = D[i + 2];
                double l = 0.299 * r + 0.587 * g + 0.114 * b;
                r = l + (r - l) * sat; g = l + (g - l) * sat; b = l + (b - l) * sat;
                r *= bright; g *= bright; b *= bright;
                if (tintAmt > 0)
                {
                    double tl = l * bright / 255.0;
                    r = r * (1 - tintAmt) + tint.R * tl * tintAmt * 1.6;
                    g = g * (1 - tintAmt) + tint.G * tl * tintAmt * 1.6;
                    b = b * (1 - tintAmt) + tint.B * tl * tintAmt * 1.6;
                }
                o.D[i] = Clamp(b); o.D[i + 1] = Clamp(g); o.D[i + 2] = Clamp(r);
                o.D[i + 3] = Clamp(D[i + 3] * alphaMul);
            }
            return o;
        }

        // Add a soft additive highlight near the top (hover sheen) restricted to opaque pixels.
        public Px Sheen(double amount)
        {
            var o = new Px(W, H);
            Buffer.BlockCopy(D, 0, o.D, 0, D.Length);
            for (int y = 0; y < H; y++)
            {
                double t = 1.0 - (double)y / H; t = t * t * amount;
                for (int x = 0; x < W; x++)
                {
                    int i = (y * W + x) * 4;
                    for (int c = 0; c < 3; c++) o.D[i + c] = Clamp(o.D[i + c] + 255 * t * 0.35);
                }
            }
            return o;
        }

        // Outer glow (for hover/active states). Needs transparent padding around the art.
        public Px Glow(Color col, int radius, double strength)
        {
            var a = new double[W * H];
            for (int i = 0; i < W * H; i++) a[i] = D[i * 4 + 3] / 255.0;
            var blur = BoxBlur(BoxBlur(BoxBlur(a, W, H, radius / 2 + 1), W, H, radius / 2 + 1), W, H, radius / 2 + 1);
            var o = new Px(W, H);
            for (int i = 0; i < W * H; i++)
            {
                double ga = Math.Min(1.0, blur[i] * strength);
                o.D[i * 4] = col.B; o.D[i * 4 + 1] = col.G; o.D[i * 4 + 2] = col.R; o.D[i * 4 + 3] = Clamp(ga * 255);
            }
            o.Over(this, 0, 0);
            return o;
        }

        static double[] BoxBlur(double[] a, int w, int h, int r)
        {
            var t = new double[w * h]; var o = new double[w * h];
            for (int y = 0; y < h; y++)
            {
                double s = 0; int n = 0;
                for (int x = -r; x < w + r; x++)
                {
                    int xa = x + r; if (xa < w && xa >= 0) { s += a[y * w + xa]; n++; }
                    int xr = x - r - 1; if (xr >= 0 && xr < w) { s -= a[y * w + xr]; n--; }
                    if (x >= 0 && x < w) t[y * w + x] = s / (2 * r + 1);
                }
            }
            for (int x = 0; x < w; x++)
            {
                double s = 0;
                for (int y = -r; y < h + r; y++)
                {
                    int ya = y + r; if (ya < h && ya >= 0) s += t[ya * w + x];
                    int yr = y - r - 1; if (yr >= 0 && yr < h) s -= t[yr * w + x];
                    if (y >= 0 && y < h) o[y * w + x] = s / (2 * r + 1);
                }
            }
            return o;
        }

        public Px Pad(int l, int t, int r, int b)
        {
            var o = new Px(W + l + r, H + t + b);
            o.Blit(this, l, t);
            return o;
        }

        // Remove faint stray alpha (< thr) and fully clear color under alpha 0.
        public void CleanAlpha(int thr)
        {
            for (int i = 0; i < D.Length; i += 4)
                if (D[i + 3] < thr) { D[i] = D[i + 1] = D[i + 2] = D[i + 3] = 0; }
        }

        // Chroma-key a flat background color (fallback if the generator returned an opaque sheet).
        public void KeyColor(Color bg, double tol0, double tol1)
        {
            for (int i = 0; i < D.Length; i += 4)
            {
                double db = D[i] - bg.B, dg = D[i + 1] - bg.G, dr = D[i + 2] - bg.R;
                double dist = Math.Sqrt(db * db + dg * dg + dr * dr);
                double a = dist <= tol0 ? 0 : dist >= tol1 ? 1 : (dist - tol0) / (tol1 - tol0);
                if (a < 1)
                {
                    // un-mix background from the color
                    for (int c = 0; c < 3; c++)
                    {
                        double bgc = c == 0 ? bg.B : c == 1 ? bg.G : bg.R;
                        double v = a > 0.01 ? (D[i + c] - bgc * (1 - a)) / a : 0;
                        D[i + c] = Clamp(v);
                    }
                }
                D[i + 3] = Clamp(D[i + 3] * a);
            }
        }

        static byte Clamp(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : Math.Round(v)); }

        // Connected components on alpha > thr; boxes closer than gap are merged.
        // Returns rectangles sorted in reading order (row bands then x).
        public List<Rectangle> Components(int thr, int minArea, int gap)
        {
            var lab = new int[W * H];
            var boxes = new List<Rectangle>(); var areas = new List<int>();
            var stack = new Stack<int>();
            int next = 0;
            for (int i = 0; i < W * H; i++)
            {
                if (lab[i] != 0 || D[i * 4 + 3] <= thr) continue;
                next++;
                int x0 = W, y0 = H, x1 = 0, y1 = 0, area = 0;
                stack.Push(i); lab[i] = next;
                while (stack.Count > 0)
                {
                    int p = stack.Pop(); int px = p % W, py = p / W; area++;
                    if (px < x0) x0 = px; if (px > x1) x1 = px; if (py < y0) y0 = py; if (py > y1) y1 = py;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = px + dx, ny = py + dy;
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                            int q = ny * W + nx;
                            if (lab[q] == 0 && D[q * 4 + 3] > thr) { lab[q] = next; stack.Push(q); }
                        }
                }
                boxes.Add(new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1)); areas.Add(area);
            }
            // merge nearby
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int a = 0; a < boxes.Count && !merged; a++)
                    for (int b = a + 1; b < boxes.Count && !merged; b++)
                    {
                        var ra = boxes[a]; ra.Inflate(gap, gap);
                        if (ra.IntersectsWith(boxes[b]))
                        {
                            boxes[a] = Rectangle.Union(boxes[a], boxes[b]); areas[a] += areas[b];
                            boxes.RemoveAt(b); areas.RemoveAt(b); merged = true;
                        }
                    }
            }
            var res = new List<Rectangle>();
            for (int k = 0; k < boxes.Count; k++) if (areas[k] >= minArea) res.Add(boxes[k]);
            // reading order: bands by vertical overlap
            res.Sort(delegate (Rectangle p, Rectangle q) { return p.Y.CompareTo(q.Y); });
            var rows = new List<List<Rectangle>>();
            foreach (var r in res)
            {
                List<Rectangle> row = null;
                foreach (var rw in rows)
                {
                    var f = rw[0];
                    int cy = r.Y + r.Height / 2;
                    if (cy >= f.Y && cy <= f.Bottom) { row = rw; break; }
                }
                if (row == null) { row = new List<Rectangle>(); rows.Add(row); }
                row.Add(r);
            }
            var outl = new List<Rectangle>();
            foreach (var rw in rows) { rw.Sort(delegate (Rectangle p, Rectangle q) { return p.X.CompareTo(q.X); }); outl.AddRange(rw); }
            return outl;
        }

        // Crop rect but keep only pixels whose alpha-connected region lies mostly inside rect
        // (cheap: zero pixels outside rect is implicit; neighbours inside rect are rare thanks to spacing).
        public Px Extract(Rectangle r, int pad)
        {
            var c = Crop(r);
            return c.Pad(pad, pad, pad, pad);
        }

        // Debug: draw numbered boxes over a checkerboard.
        public static void DebugBoxes(Px p, List<Rectangle> boxes, string path)
        {
            using (var bmp = new Bitmap(p.W, p.H, PixelFormat.Format32bppArgb))
            using (var src = p.ToBitmap())
            using (var g = Graphics.FromImage(bmp))
            using (var f = new Font("Arial", 22, FontStyle.Bold))
            {
                for (int y = 0; y < p.H; y += 32)
                    for (int x = 0; x < p.W; x += 32)
                        g.FillRectangle(((x + y) / 32) % 2 == 0 ? Brushes.DimGray : Brushes.Gray, x, y, 32, 32);
                g.DrawImage(src, 0, 0);
                for (int i = 0; i < boxes.Count; i++)
                {
                    g.DrawRectangle(Pens.Magenta, boxes[i]);
                    g.DrawString(i.ToString() + " " + boxes[i].Width + "x" + boxes[i].Height, f, Brushes.Lime, boxes[i].X, boxes[i].Y);
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        // Contact sheet of all PNG/JPG files under the given folders, over a checkerboard.
        public static void Contact(string[] dirs, string outPath)
        {
            var files = new List<string>();
            foreach (var d in dirs) foreach (var f in Directory.GetFiles(d)) if (f.EndsWith(".png") || f.EndsWith(".jpg")) files.Add(f);
            int cell = 300, cols = 6, rowsN = (files.Count + cols - 1) / cols, lab = 22;
            using (var bmp = new Bitmap(cols * cell, rowsN * (cell + lab), PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Segoe UI", 9))
            {
                g.Clear(Color.FromArgb(24, 18, 14));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int i = 0; i < files.Count; i++)
                {
                    int cx = (i % cols) * cell, cy = (i / cols) * (cell + lab);
                    for (int y = 0; y < cell; y += 16)
                        for (int x = 0; x < cell; x += 16)
                            using (var br = new SolidBrush(((x + y) / 16) % 2 == 0 ? Color.FromArgb(58, 44, 34) : Color.FromArgb(40, 30, 24)))
                                g.FillRectangle(br, cx + x, cy + y, 16, 16);
                    using (var im = Image.FromFile(files[i]))
                    {
                        double s = Math.Min(1.0, Math.Min((cell - 8.0) / im.Width, (cell - 8.0) / im.Height));
                        int w = (int)(im.Width * s), h = (int)(im.Height * s);
                        g.DrawImage(im, cx + (cell - w) / 2, cy + (cell - h) / 2, w, h);
                        g.DrawString(Path.GetFileName(files[i]) + "  " + im.Width + "x" + im.Height, font, Brushes.Wheat, cx + 4, cy + cell + 2);
                    }
                }
                bmp.Save(outPath, ImageFormat.Png);
            }
        }
    }
}

'@
if (-not ('SpeedModArt.Px' -as [type])) {
    Add-Type -TypeDefinition $sliceLib -ReferencedAssemblies System.Drawing
}
# ---------------------------------------------------------------------------
# Driver: sheet -> final assets. Component indices refer to the reading-order
# boxes found in each raw sheet (run with -DebugBoxes to see them).
# ---------------------------------------------------------------------------
$launcherDir = Join-Path $root 'src\Assets\ui\launcher'
$capsuleDir = Join-Path $root 'src\Assets\ui\capsule'
if ($DebugBoxes) { New-Item -ItemType Directory -Force (Join-Path $Src 'dbg') | Out-Null }
foreach ($d in @($launcherDir, $capsuleDir)) {
    New-Item -ItemType Directory -Force $d | Out-Null
    Get-ChildItem $d -File | Remove-Item -Force
}

$manifest = [ordered]@{ launcher = [ordered]@{}; capsule = [ordered]@{} }
$gold = [System.Drawing.Color]::FromArgb(255, 229, 169, 59)
$teal = [System.Drawing.Color]::FromArgb(255, 28, 163, 156)
$white = [System.Drawing.Color]::White

function Save-Asset {
    param($Px, [string]$Group, [string]$Name, [int]$L = 0, [int]$R = 0, [int]$T = 0, [int]$B = 0)
    $dir = if ($Group -eq 'launcher') { $launcherDir } else { $capsuleDir }
    $path = Join-Path $dir $Name
    if ($Name.EndsWith('.jpg')) { $Px.SaveJpg($path, 88) } else { $Px.SavePng($path) }
    $manifest[$Group][$Name] = [ordered]@{ w = $Px.W; h = $Px.H; slice = [ordered]@{ l = $L; r = $R; t = $T; b = $B } }
}

function Open-Sheet {
    param([string]$Name, [int]$Clean = 8)
    $px = [SpeedModArt.Px]::Load((Join-Path $Src "$Name.png"))
    $px.CleanAlpha($Clean)
    $boxes = $px.Components(16, 150, 10)
    if ($DebugBoxes) { [SpeedModArt.Px]::DebugBoxes($px, $boxes, (Join-Path $Src "dbg\$Name.png")) }
    Write-Host ("{0}: {1} components" -f $Name, $boxes.Count)
    return @{ Px = $px; Boxes = $boxes }
}

function Get-Item {
    param($Sheet, [int[]]$Idx)
    $rect = [SpeedModArt.Px]::Union($Sheet.Boxes, $Idx)
    return $Sheet.Px.Crop($rect).Trim(8)
}

# Fit into a WxH canvas with a margin (keeps aspect, centred).
function Fit-Pad {
    param($Px, [int]$W, [int]$H, [int]$Margin = 0)
    $f = $Px.Fit($W - 2 * $Margin, $H - 2 * $Margin)
    return $f.Pad($Margin, $Margin, $Margin, $Margin)
}

# 3-slice plate: scale to height H, rebuild a uniform middle, restretch to width W.
function New-Plate {
    param($Px, [int]$W, [int]$H, [int]$CapL, [int]$CapR, [double]$CFrac = 0.5, [int]$Strip = 16)
    $nw = [int][Math]::Round($Px.W * $H / $Px.H)
    $r = $Px.Resize($nw, $H)
    $u = $r.UniformMiddleH($CapL, $CapR, $Strip, $CFrac)
    if ($nw -ne $W) { $u = $u.RestretchH($W, $CapL, $CapR) }
    return $u
}

function Hover { param($Px, [double]$K = 1.12) return $Px.Adjust($K, 1.08, $white, 0, 1).Sheen(0.10) }
function Pressed { param($Px) return $Px.Adjust(0.80, 0.95, $white, 0, 1) }

# ----------------------------- launcher -----------------------------------
$s = Open-Sheet 'sheet_plates'
$names = @('gold', 'teal', 'red', 'bronze')
for ($i = 0; $i -lt 4; $i++) {
    $p = New-Plate (Get-Item $s @($i)) 256 72 34 34
    Save-Asset $p 'launcher' "btn_$($names[$i])_normal.png" 34 34
    Save-Asset (Hover $p) 'launcher' "btn_$($names[$i])_hover.png" 34 34
    Save-Asset (Pressed $p) 'launcher' "btn_$($names[$i])_pressed.png" 34 34
}
Save-Asset (New-Plate (Get-Item $s @(4)) 360 72 20 44) 'launcher' 'nav_active.png' 20 44
Save-Asset (New-Plate (Get-Item $s @(5)) 360 72 20 44) 'launcher' 'nav_hover.png' 20 44
Save-Asset (New-Plate (Get-Item $s @(6)) 512 56 66 66) 'launcher' 'header_plaque.png' 66 66
$div = Get-Item $s @(7)
Save-Asset ($div.Resize(512, [int][Math]::Round($div.H * 512.0 / $div.W))) 'launcher' 'divider.png'

$s = Open-Sheet 'sheet_ornaments'
Save-Asset ((Get-Item $s @(0)).FitTopLeft(112, 112)) 'launcher' 'frame_corner.png'
Save-Asset (Fit-Pad (Get-Item $s @(1)) 160 96) 'launcher' 'title_crest.png'
Save-Asset (Fit-Pad (Get-Item $s @(2)) 128 128 1) 'launcher' 'logo.png'
$g = Fit-Pad (Get-Item $s @(3)) 64 64 3
Save-Asset $g 'launcher' 'gem_round_normal.png'
Save-Asset ((Hover $g).Glow($gold, 4, 1.2)) 'launcher' 'gem_round_hover.png'
Save-Asset (Pressed $g) 'launcher' 'gem_round_pressed.png'
$play = Get-Item $s @(4)
$pw = 500; $ph = [int][Math]::Round($play.H * $pw / $play.W)
$play = $play.Resize($pw, $ph).Pad(10, 10, 10, 10)
Save-Asset $play 'launcher' 'btn_play_normal.png'
Save-Asset ((Hover $play 1.10).Glow($teal, 10, 1.1)) 'launcher' 'btn_play_hover.png'
Save-Asset (Pressed $play) 'launcher' 'btn_play_pressed.png'
Save-Asset (Fit-Pad (Get-Item $s @(5)) 48 48 1) 'launcher' 'slider_knob.png'

$s = Open-Sheet 'sheet_icons'
$nav = @('nav_overview', 'nav_overlay', 'nav_bgref', 'nav_diag')
for ($i = 0; $i -lt 4; $i++) { Save-Asset (Fit-Pad (Get-Item $s @($i)) 64 64 2) 'launcher' "$($nav[$i]).png" }
$ico = @('ico_folder', 'ico_refresh', 'ico_reconnect', 'ico_info', 'ico_wrench', 'ico_close', 'ico_minimize')
for ($i = 0; $i -lt 7; $i++) { Save-Asset (Fit-Pad (Get-Item $s @($i + 4)) 48 48 3) 'launcher' "$($ico[$i]).png" }

$bg = [SpeedModArt.Px]::Load((Join-Path $Src 'bg_content.png'))
Save-Asset ($bg.Cover(1024, 1024)) 'launcher' 'bg_content.jpg'
$bg = [SpeedModArt.Px]::Load((Join-Path $Src 'bg_wood.png'))
Save-Asset ($bg.Cover(512, 1024).Adjust(0.86, 0.95, $white, 0, 1)) 'launcher' 'bg_wood.jpg'

# ----------------------------- capsule ------------------------------------
$s = Open-Sheet 'sheet_capsule' 48
# bar: sample the middle between rivets (rivets sit at 1/4, 1/2, 3/4)
Save-Asset (New-Plate (Get-Item $s @(0)) 768 96 86 86 0.375 24) 'capsule' 'bar.png' 86 86
Save-Asset (New-Plate (Get-Item $s @(1)) 384 64 40 40) 'capsule' 'ping_bar.png' 40 40
$m = Fit-Pad (Get-Item $s @(2)) 160 120 6
Save-Asset $m 'capsule' 'medallion_normal.png'
Save-Asset ((Hover $m).Glow($gold, 6, 1.0)) 'capsule' 'medallion_hover.png'
$p = New-Plate (Get-Item $s @(3)) 160 72 26 26
Save-Asset $p 'capsule' 'plaque_gold_normal.png' 26 26
Save-Asset (Hover $p) 'capsule' 'plaque_gold_hover.png' 26 26
Save-Asset ($p.Adjust(1.22, 1.15, $white, 0, 1).Sheen(0.22)) 'capsule' 'plaque_gold_active.png' 26 26
$p = New-Plate (Get-Item $s @(4)) 176 72 30 30
Save-Asset ($p.Adjust(0.62, 0.25, $white, 0, 1)) 'capsule' 'plaque_teal_off.png' 30 30
Save-Asset $p 'capsule' 'plaque_teal_on.png' 30 30
Save-Asset (Hover $p 1.14) 'capsule' 'plaque_teal_hover.png' 30 30
Save-Asset (Fit-Pad (Get-Item $s @(5, 6, 7)) 24 64 1) 'capsule' 'grip.png'
Save-Asset (Fit-Pad (Get-Item $s @(8)) 12 64) 'capsule' 'divider_v.png'
Save-Asset ((Get-Item $s @(9)).Resize(128, 64)) 'capsule' 'tooltip.png' 14 14 14 14

$s = Open-Sheet 'sheet_gems'
$a = Fit-Pad (Get-Item $s @(0)) 96 96 5
Save-Asset $a 'capsule' 'gem_amber_normal.png'
Save-Asset ((Hover $a).Glow($gold, 5, 1.1)) 'capsule' 'gem_amber_hover.png'
Save-Asset (Pressed $a) 'capsule' 'gem_amber_pressed.png'
Save-Asset ($a.Adjust(0.72, 0.0, $white, 0, 0.85)) 'capsule' 'gem_amber_disabled.png'
$b = Fit-Pad (Get-Item $s @(1)) 96 96 5
Save-Asset $b 'capsule' 'gem_blue_normal.png'
Save-Asset ((Hover $b).Glow($gold, 5, 1.1)) 'capsule' 'gem_blue_hover.png'
Save-Asset (Pressed $b) 'capsule' 'gem_blue_pressed.png'
$sig = @('signal_good', 'signal_mid', 'signal_bad')
for ($i = 0; $i -lt 3; $i++) { Save-Asset (Fit-Pad (Get-Item $s @($i + 2)) 48 48 1) 'capsule' "$($sig[$i]).png" }
$gl = @('glyph_minus', 'glyph_plus', 'glyph_reconnect', 'glyph_bg')
for ($i = 0; $i -lt 4; $i++) { Save-Asset (Fit-Pad (Get-Item $s @($i + 5)) 64 64 4) 'capsule' "$($gl[$i]).png" }

# ----------------------------- manifest / report --------------------------
# Compact, stable JSON: one line per file.
$sb = New-Object System.Text.StringBuilder
[void]$sb.Append("{`n")
$groups = @('launcher', 'capsule')
for ($gi = 0; $gi -lt $groups.Count; $gi++) {
    $grp = $groups[$gi]
    [void]$sb.Append("  `"$grp`": {`n")
    $keys = @($manifest[$grp].Keys | Sort-Object)
    for ($ki = 0; $ki -lt $keys.Count; $ki++) {
        $e = $manifest[$grp][$keys[$ki]]
        $sl = $e.slice
        $comma = if ($ki -lt $keys.Count - 1) { ',' } else { '' }
        [void]$sb.Append(("    `"{0}`": {{ `"w`": {1}, `"h`": {2}, `"slice`": {{ `"l`": {3}, `"r`": {4}, `"t`": {5}, `"b`": {6} }} }}{7}`n" -f $keys[$ki], $e.w, $e.h, $sl.l, $sl.r, $sl.t, $sl.b, $comma))
    }
    $comma = if ($gi -lt $groups.Count - 1) { ',' } else { '' }
    [void]$sb.Append("  }$comma`n")
}
[void]$sb.Append("}`n")
$json = $sb.ToString()
[System.IO.File]::WriteAllText((Join-Path $root 'src\Assets\ui\manifest.json'), $json, (New-Object System.Text.UTF8Encoding $false))
foreach ($d in @($launcherDir, $capsuleDir)) {
    $sum = (Get-ChildItem $d -File | Measure-Object Length -Sum).Sum
    Write-Host ("{0}: {1} files, {2:N0} bytes" -f (Split-Path $d -Leaf), (Get-ChildItem $d -File).Count, $sum)
}
if ($ContactSheet) {
    [SpeedModArt.Px]::Contact(@($launcherDir, $capsuleDir), $ContactSheet)
    Write-Host "Contact sheet: $ContactSheet"
}
