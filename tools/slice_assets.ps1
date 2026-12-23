# Legacy skin only. For the current tavern theme use tools/tavern_skin.py.
# SpeedMod v2.5 Apple-inspired quiet/soft/thin UI art pipeline.
#
# Slices & refines Codex ImageGen raw sheets (git-ignored .\art_src) into the
# final Apple dark frosted glass / Dynamic Island PNG/JPG assets +
# src/Assets/ui/manifest.json.
#
# Raw sheets in .\art_src (generated via codex-imagegen using the approved
# Apple concepts as input_images style references):
#   logo_raw.png              - macOS dark-glass squircle hourglass app icon
#   bg_content_raw.png        - matte dark obsidian content backdrop
#   bg_wood_raw.png           - deep matte obsidian sidebar backdrop
#   sheet_glass_launcher.png  - 6 frosted glass pills (Play, Nav Active, Neutral, Champagne, Teal, Rose)
#   sheet_glass_capsule.png   - 7 Liquid Glass elements (Bar, Ping, Speed, MAX, AUTO, Orb Neutral, Orb Blue)
#
# Pipeline:
#   1. Alpha connected components on Codex sheets -> clean trim -> uniform 3-slice
#      middle extraction -> analytical SDF anti-aliased pill/orb masking ->
#      razor-sharp 1px translucent Apple hairline rim + soft top specular sheen +
#      diffused outer glow (zero haloing, zero seams on 3-slice stretch).
#   2. 4x-supersampled SF-Symbols-style thin-stroke icons & glyphs, subtle 6-dot
#      silver grip, 4-bar Apple signal icons, 1px fading hairlines, matte-white
#      slider thumb, and minimal 16x16 transparent stubs for omitted fantasy parts.
#   3. Writes 8-bit RGBA non-interlaced straight-alpha PNGs + matte obsidian JPGs
#      + accurate src/Assets/ui/manifest.json.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File .\tools\slice_assets.ps1
#   powershell -ExecutionPolicy Bypass -File .\tools\slice_assets.ps1 -DebugBoxes -ContactSheet C:\path\contact.png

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
// Apple v2.5 image slicing, SDF glass compositing & 4x-supersampled icon engine.
// C# 5 / .NET Framework 4.x, System.Drawing only.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace SpeedModAppleArt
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
            using (var g = Graphics.FromImage(bmp))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(src, 0, 0, src.Width, src.Height);
            }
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

        public Px Fit(int w, int h)
        {
            double s = Math.Min((double)w / W, (double)h / H);
            int nw = Math.Max(1, (int)Math.Round(W * s)), nh = Math.Max(1, (int)Math.Round(H * s));
            var r = Resize(nw, nh);
            var o = new Px(w, h);
            o.Blit(r, (w - nw) / 2, (h - nh) / 2);
            return o;
        }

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

        public Px Pad(int l, int t, int r, int b)
        {
            var o = new Px(W + l + r, H + t + b);
            o.Blit(this, l, t);
            return o;
        }

        public void CleanAlpha(int thr)
        {
            for (int i = 0; i < D.Length; i += 4)
                if (D[i + 3] < thr) { D[i] = D[i + 1] = D[i + 2] = D[i + 3] = 0; }
        }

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

        // Sample average vertical color profile from the interior of a Codex glass swatch
        // (avoiding its outer border/AA pixels) so 3-slice plates are 100% horizontally uniform
        // while preserving Codex's authentic vertical frosted-glass gradient and hue.
        public double[,] SampleVerticalProfile(int outH, double xStartFrac, double xEndFrac, double yInsetFrac)
        {
            var prof = new double[outH, 3]; // R, G, B
            int x0 = Math.Max(0, (int)Math.Floor(W * xStartFrac));
            int x1 = Math.Min(W - 1, (int)Math.Ceiling(W * xEndFrac));
            if (x1 < x0) x1 = x0;
            int yMin = Math.Max(0, (int)Math.Floor(H * yInsetFrac));
            int yMax = Math.Min(H - 1, (int)Math.Ceiling(H * (1.0 - yInsetFrac)));
            if (yMax <= yMin) { yMin = 0; yMax = H - 1; }
            for (int oy = 0; oy < outH; oy++)
            {
                double t = outH > 1 ? (double)oy / (outH - 1) : 0.5;
                int sy = yMin + (int)Math.Round(t * (yMax - yMin));
                double rs = 0, gs = 0, bs = 0, ws = 0;
                for (int sx = x0; sx <= x1; sx++)
                {
                    int idx = (sy * W + sx) * 4;
                    double w = D[idx + 3] / 255.0;
                    if (w < 0.05) continue;
                    bs += D[idx] * w; gs += D[idx + 1] * w; rs += D[idx + 2] * w; ws += w;
                }
                if (ws < 1e-4) ws = 1.0;
                prof[oy, 0] = rs / ws;
                prof[oy, 1] = gs / ws;
                prof[oy, 2] = bs / ws;
            }
            return prof;
        }

        // Calibrate opaque matte obsidian backdrop using Codex raw texture micro-tonality
        // blended onto an exact Apple obsidian base + subtle ambient top-center glow.
        public static Px CalibrateObsidian(Px raw, int w, int h,
            Color baseCol, Color glowCol, double glowCx, double glowCy, double glowRx, double glowRy,
            double textureInfluence)
        {
            var cov = raw.Cover(w, h);
            double avgR = 0, avgG = 0, avgB = 0;
            for (int i = 0; i < cov.D.Length; i += 4)
            {
                avgB += cov.D[i]; avgG += cov.D[i + 1]; avgR += cov.D[i + 2];
            }
            double n = w * h;
            avgR /= n; avgG /= n; avgB /= n;

            var o = new Px(w, h);
            for (int y = 0; y < h; y++)
            {
                double ny = (double)y / h;
                for (int x = 0; x < w; x++)
                {
                    double nx = (double)x / w;
                    double dx = (nx - glowCx) / glowRx;
                    double dy = (ny - glowCy) / glowRy;
                    double g = Math.Exp(-(dx * dx + dy * dy));
                    // Subtle vertical depth (slightly calmer/darker toward bottom)
                    double vfade = 1.0 - 0.14 * ny;
                    int idx = (y * w + x) * 4;
                    double dr = (cov.D[idx + 2] - avgR) * textureInfluence;
                    double dg = (cov.D[idx + 1] - avgG) * textureInfluence;
                    double db = (cov.D[idx] - avgB) * textureInfluence;

                    double r = (baseCol.R + (glowCol.R - baseCol.R) * g) * vfade + dr;
                    double gr = (baseCol.G + (glowCol.G - baseCol.G) * g) * vfade + dg;
                    double b = (baseCol.B + (glowCol.B - baseCol.B) * g) * vfade + db;
                    o.D[idx] = Clamp(b);
                    o.D[idx + 1] = Clamp(gr);
                    o.D[idx + 2] = Clamp(r);
                    o.D[idx + 3] = 255;
                }
            }
            return o;
        }

        // Exact SDF for a rounded rectangle centered at (cx, cy) with half-extents (hx, hy) and corner radius rad.
        static double SdfRoundRect(double x, double y, double cx, double cy, double hx, double hy, double rad)
        {
            double qx = Math.Abs(x - cx) - (hx - rad);
            double qy = Math.Abs(y - cy) - (hy - rad);
            double ox = Math.Max(qx, 0.0), oy = Math.Max(qy, 0.0);
            return Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0.0) - rad;
        }

        static double SmoothStep(double e0, double e1, double x)
        {
            double t = (x - e0) / (e1 - e0);
            if (t < 0) t = 0; if (t > 1) t = 1;
            return t * t * (3.0 - 2.0 * t);
        }

        // Composite a razor-crisp Apple frosted glass pill/rounded-rect over a Codex-generated
        // vertical frosted glass profile (100% horizontally uniform in the middle -> seamless 3-slice!).
        public static Px MakeGlassPill(
            Px codexSwatch, int w, int h,
            double padX, double padY, double radius,
            double interiorAlpha, double brightMul, double satMul,
            Color tintOverride, double tintAmt,
            Color rimTop, double rimTopAlpha,
            Color rimBot, double rimBotAlpha,
            double rimWidth,
            Color topSheen, double topSheenAmt, double topSheenFalloffPx,
            Color outerGlow, double outerGlowAlpha, double outerGlowSigma,
            double innerBottomGlowAmt, Color innerBottomGlowCol,
            bool hasLeftWarmGlow, Color leftGlowCol, double leftGlowAmt, double leftGlowReachPx)
        {
            var o = new Px(w, h);
            double cx = (w - 1) * 0.5;
            double cy = (h - 1) * 0.5;
            double hx = w * 0.5 - padX;
            double hy = h * 0.5 - padY;
            double rad = Math.Min(radius, Math.Min(hx, hy));
            int bodyH = Math.Max(4, (int)Math.Round(hy * 2.0));

            // Extract authentic vertical glass gradient from the Codex swatch interior
            double[,] prof = codexSwatch != null
                ? codexSwatch.SampleVerticalProfile(bodyH, 0.30, 0.70, 0.14)
                : null;

            double topY = cy - hy;
            double leftX = cx - hx;

            for (int y = 0; y < h; y++)
            {
                double v = (y - topY) / (2.0 * hy);
                if (v < 0) v = 0; if (v > 1) v = 1;
                int py = Math.Min(bodyH - 1, Math.Max(0, (int)Math.Round(v * (bodyH - 1))));

                double baseR = prof != null ? prof[py, 0] : tintOverride.R;
                double baseG = prof != null ? prof[py, 1] : tintOverride.G;
                double baseB = prof != null ? prof[py, 2] : tintOverride.B;

                // Apply brightness/saturation/tint tuning to Codex swatch
                double lum = 0.299 * baseR + 0.587 * baseG + 0.114 * baseB;
                baseR = (lum + (baseR - lum) * satMul) * brightMul;
                baseG = (lum + (baseG - lum) * satMul) * brightMul;
                baseB = (lum + (baseB - lum) * satMul) * brightMul;
                if (tintAmt > 0)
                {
                    baseR = baseR * (1.0 - tintAmt) + tintOverride.R * tintAmt;
                    baseG = baseG * (1.0 - tintAmt) + tintOverride.G * tintAmt;
                    baseB = baseB * (1.0 - tintAmt) + tintOverride.B * tintAmt;
                }

                // Vertical rim interpolation (top slightly brighter light-catch, bottom quieter)
                double rimMix = SmoothStep(0.0, 1.0, v);
                double rr = rimTop.R * (1.0 - rimMix) + rimBot.R * rimMix;
                double rg = rimTop.G * (1.0 - rimMix) + rimBot.G * rimMix;
                double rb = rimTop.B * (1.0 - rimMix) + rimBot.B * rimMix;
                double ra = rimTopAlpha * (1.0 - rimMix) + rimBotAlpha * rimMix;

                // Soft top specular sheen inside the glass
                double distFromTop = Math.Max(0.0, y - topY);
                double sheen = topSheenAmt * Math.Exp(-distFromTop / Math.Max(1.0, topSheenFalloffPx));
                double distFromBot = Math.Max(0.0, (topY + 2.0 * hy) - y);
                double botGlow = innerBottomGlowAmt * Math.Exp(-distFromBot / Math.Max(2.0, hy * 0.42));

                for (int x = 0; x < w; x++)
                {
                    double d = SdfRoundRect(x, y, cx, cy, hx, hy, rad);

                    // Premultiplied accumulator (pR, pG, pB, A)
                    double pR = 0, pG = 0, pB = 0, outA = 0;

                    // 1. Soft diffused outer glow (fades smoothly to 0 before canvas edge!)
                    if (outerGlowAlpha > 0.001 && d > -1.0)
                    {
                        double gd = Math.Max(0.0, d);
                        double edgeFadeX = Math.Min(x, w - 1 - x) / Math.Max(1.0, padX * 0.65);
                        double edgeFadeY = Math.Min(y, h - 1 - y) / Math.Max(1.0, padY * 0.65);
                        double edgeFade = Math.Min(1.0, Math.Min(edgeFadeX, edgeFadeY));
                        if (edgeFade < 0) edgeFade = 0;
                        double ga = outerGlowAlpha * Math.Exp(-(gd * gd) / (2.0 * outerGlowSigma * outerGlowSigma)) * edgeFade;
                        if (ga > 0.001)
                        {
                            pR = outerGlow.R * ga; pG = outerGlow.G * ga; pB = outerGlow.B * ga; outA = ga;
                        }
                    }

                    // 2. Frosted glass interior fill (anti-aliased SDF)
                    double fillMask = SmoothStep(0.60, -0.60, d);
                    if (fillMask > 0.001)
                    {
                        double fr = baseR + topSheen.R * sheen + innerBottomGlowCol.R * botGlow;
                        double fg = baseG + topSheen.G * sheen + innerBottomGlowCol.G * botGlow;
                        double fb = baseB + topSheen.B * sheen + innerBottomGlowCol.B * botGlow;
                        double fa = interiorAlpha;

                        // Optional left warm champagne glow (for nav_active left cap!)
                        if (hasLeftWarmGlow && leftGlowAmt > 0)
                        {
                            double lx = Math.Max(0.0, x - leftX);
                            double lg = Math.Exp(-lx / Math.Max(1.0, leftGlowReachPx));
                            // Slightly stronger around vertical middle of left edge
                            double lv = 1.0 - 0.35 * Math.Pow((v - 0.5) * 2.0, 2.0);
                            double lamt = leftGlowAmt * lg * lv;
                            fr = fr * (1.0 - lamt * 0.5) + leftGlowCol.R * lamt;
                            fg = fg * (1.0 - lamt * 0.5) + leftGlowCol.G * lamt;
                            fb = fb * (1.0 - lamt * 0.5) + leftGlowCol.B * lamt;
                            fa = Math.Min(1.0, fa + lamt * 0.25);
                        }

                        // Subtle inner shadow near border for tactile Apple glass depth
                        double rimDist = Math.Max(0.0, -d);
                        double innerBevel = Math.Exp(-rimDist / 2.2) * (1.0 - v) * 14.0;
                        fr += innerBevel; fg += innerBevel; fb += innerBevel;

                        double sa = fillMask * fa;
                        pR = fr * sa + pR * (1.0 - sa);
                        pG = fg * sa + pG * (1.0 - sa);
                        pB = fb * sa + pB * (1.0 - sa);
                        outA = sa + outA * (1.0 - sa);
                    }

                    // 3. Razor-thin 1px translucent Apple hairline rim (centered at d = -rimWidth*0.5)
                    if (ra > 0.001 && rimWidth > 0)
                    {
                        double outerE = SmoothStep(0.55, -0.45, d);
                        double innerE = SmoothStep(-(rimWidth + 0.55), -(rimWidth - 0.45), d);
                        double rimMask = outerE * innerE;
                        if (rimMask > 0.001)
                        {
                            double rR = rr, rG = rg, rB = rb, rA = ra;
                            if (hasLeftWarmGlow && leftGlowAmt > 0)
                            {
                                double lx = Math.Max(0.0, x - leftX);
                                double lg = Math.Exp(-lx / Math.Max(1.0, leftGlowReachPx * 1.15));
                                rR = rR * (1.0 - lg) + leftGlowCol.R * lg;
                                rG = rG * (1.0 - lg) + leftGlowCol.G * lg;
                                rB = rB * (1.0 - lg) + leftGlowCol.B * lg;
                                rA = Math.Min(1.0, rA + lg * 0.26);
                            }
                            // Soft warm top-edge specular catch on the hairline itself
                            double topRimCatch = SmoothStep(0.32, 0.0, v) * 0.20;
                            double sa = rimMask * Math.Min(1.0, rA + topRimCatch * rA);
                            pR = rR * sa + pR * (1.0 - sa);
                            pG = rG * sa + pG * (1.0 - sa);
                            pB = rB * sa + pB * (1.0 - sa);
                            outA = sa + outA * (1.0 - sa);
                        }
                    }

                    int idx = (y * w + x) * 4;
                    if (outA > 0.0015)
                    {
                        o.D[idx] = Clamp(pB / outA);
                        o.D[idx + 1] = Clamp(pG / outA);
                        o.D[idx + 2] = Clamp(pR / outA);
                        o.D[idx + 3] = Clamp(outA * 255.0);
                    }
                }
            }
            return o;
        }

        // Composite a razor-crisp Apple circular frosted glass orb (matching capsule_concept_apple 4-state strip).
        public static Px MakeGlassOrb(
            Px codexSwatch, int size, double diameter,
            double interiorAlpha, double brightMul, double satMul,
            Color tintOverride, double tintAmt,
            Color rimTop, double rimTopAlpha,
            Color rimBot, double rimBotAlpha,
            double rimWidth,
            Color topSheen, double topSheenAmt,
            Color outerGlow, double outerGlowAlpha, double outerGlowSigma,
            bool insetPressed)
        {
            double rad = diameter * 0.5;
            double pad = (size - diameter) * 0.5;
            var p = MakeGlassPill(
                codexSwatch, size, size,
                pad, pad, rad,
                interiorAlpha, brightMul, satMul,
                tintOverride, tintAmt,
                rimTop, rimTopAlpha,
                rimBot, rimBotAlpha,
                rimWidth,
                topSheen, topSheenAmt, diameter * 0.24,
                outerGlow, outerGlowAlpha, outerGlowSigma,
                insetPressed ? 0.14 : 0.0, insetPressed ? Color.FromArgb(255, 190, 190, 200) : Color.Black,
                false, Color.Black, 0, 1);
            return p;
        }

        // Whisper-thin fading horizontal or vertical 1px hairline divider.
        public static Px MakeDivider(int w, int h, bool vertical, Color col, double maxAlpha)
        {
            var o = new Px(w, h);
            double mid = vertical ? (w - 1) * 0.5 : (h - 1) * 0.5;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    double cross = vertical ? Math.Abs(x - mid) : Math.Abs(y - mid);
                    double along = vertical ? (double)y / Math.Max(1, h - 1) : (double)x / Math.Max(1, w - 1);
                    double lineMask = SmoothStep(1.15, 0.15, cross);
                    // Smooth fade at both ends
                    double endFade = SmoothStep(0.0, 0.16, along) * SmoothStep(1.0, 0.84, along);
                    double a = maxAlpha * lineMask * endFade;
                    if (a > 0.002)
                    {
                        int idx = (y * w + x) * 4;
                        o.D[idx] = col.B; o.D[idx + 1] = col.G; o.D[idx + 2] = col.R;
                        o.D[idx + 3] = Clamp(a * 255.0);
                    }
                }
            }
            return o;
        }

        // Clean Apple matte-white circular slider thumb with subtle soft drop shadow.
        public static Px MakeSliderKnob(int size)
        {
            var o = new Px(size, size);
            double cx = (size - 1) * 0.5;
            double cy = (size - 1) * 0.5;
            double rad = size * 0.34;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    double dx = x - cx, dy = y - cy;
                    double d = Math.Sqrt(dx * dx + dy * dy) - rad;

                    // Soft drop shadow slightly below center
                    double sdx = x - cx, sdy = y - (cy + size * 0.055);
                    double sd = Math.Max(0.0, Math.Sqrt(sdx * sdx + sdy * sdy) - rad * 0.94);
                    double shadowA = 0.42 * Math.Exp(-(sd * sd) / (2.0 * (size * 0.095) * (size * 0.095)));

                    double pR = 0, pG = 0, pB = 0, outA = shadowA;

                    double fillMask = SmoothStep(0.65, -0.65, d);
                    if (fillMask > 0.001)
                    {
                        double v = (y - (cy - rad)) / (2.0 * rad);
                        if (v < 0) v = 0; if (v > 1) v = 1;
                        // Subtle Apple matte white (#FAFAFC top -> #E4E4EA bottom)
                        double r = 251.0 - 19.0 * v;
                        double g = 251.0 - 19.0 * v;
                        double b = 253.0 - 16.0 * v;
                        pR = r * fillMask + pR * (1.0 - fillMask);
                        pG = g * fillMask + pG * (1.0 - fillMask);
                        pB = b * fillMask + pB * (1.0 - fillMask);
                        outA = fillMask + outA * (1.0 - fillMask);
                    }

                    int idx = (y * size + x) * 4;
                    if (outA > 0.002)
                    {
                        o.D[idx] = Clamp(pB / outA);
                        o.D[idx + 1] = Clamp(pG / outA);
                        o.D[idx + 2] = Clamp(pR / outA);
                        o.D[idx + 3] = Clamp(outA * 255.0);
                    }
                }
            }
            return o;
        }

        // Subtle 6-dot (2x3) translucent silver drag grip (matching capsule_concept_apple).
        public static Px MakeGrip(int w, int h)
        {
            var o = new Px(w, h);
            double[] xs = new double[] { w * 0.31, w * 0.69 };
            double[] ys = new double[] { h * 0.29, h * 0.50, h * 0.71 };
            double rad = w * 0.115;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    double a = 0;
                    for (int ix = 0; ix < xs.Length; ix++)
                        for (int iy = 0; iy < ys.Length; iy++)
                        {
                            double d = Math.Sqrt((x - xs[ix]) * (x - xs[ix]) + (y - ys[iy]) * (y - ys[iy])) - rad;
                            double m = SmoothStep(0.65, -0.65, d);
                            if (m > a) a = m;
                        }
                    if (a > 0.002)
                    {
                        int idx = (y * w + x) * 4;
                        o.D[idx] = 242; o.D[idx + 1] = 236; o.D[idx + 2] = 236;
                        o.D[idx + 3] = Clamp(a * 0.56 * 255.0);
                    }
                }
            }
            return o;
        }

        // 4x-supersampled SF-Symbols-style crisp thin-stroke icon renderer.
        public static Px RenderIcon(string kind, int size)
        {
            int ss = 4;
            int s = size * ss;
            using (var bmp = new Bitmap(s, s, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;

                    Color offWhite = Color.FromArgb(245, 232, 232, 238);
                    Color brightWhite = Color.FromArgb(250, 242, 242, 247);
                    Color skyBlue = Color.FromArgb(250, 128, 186, 255);

                    float u = s / 64f; // normalized 0..64 coordinate space

                    if (kind == "nav_overview")
                    {
                        using (var pen = MakePen(offWhite, 3.0f * u))
                        {
                            // Top and bottom horizontal bars
                            g.DrawLine(pen, 18f * u, 13f * u, 46f * u, 13f * u);
                            g.DrawLine(pen, 18f * u, 51f * u, 46f * u, 51f * u);
                            // Left curved hourglass wall
                            using (var lp = new GraphicsPath())
                            {
                                lp.AddBezier(21f * u, 13f * u, 21f * u, 25f * u, 29f * u, 28f * u, 29f * u, 32f * u);
                                lp.AddBezier(29f * u, 32f * u, 29f * u, 36f * u, 21f * u, 39f * u, 21f * u, 51f * u);
                                g.DrawPath(pen, lp);
                            }
                            // Right curved hourglass wall
                            using (var rp = new GraphicsPath())
                            {
                                rp.AddBezier(43f * u, 13f * u, 43f * u, 25f * u, 35f * u, 28f * u, 35f * u, 32f * u);
                                rp.AddBezier(35f * u, 32f * u, 35f * u, 36f * u, 43f * u, 39f * u, 43f * u, 51f * u);
                                g.DrawPath(pen, rp);
                            }
                        }
                    }
                    else if (kind == "nav_overlay")
                    {
                        // Sliders (top) + eye (bottom-right), matching launcher_concept_apple
                        using (var pen = MakePen(offWhite, 2.8f * u))
                        {
                            // Slider 1 (knob on left-mid)
                            g.DrawLine(pen, 12f * u, 18f * u, 21f * u, 18f * u);
                            g.DrawEllipse(pen, 21f * u, 14f * u, 8f * u, 8f * u);
                            g.DrawLine(pen, 29f * u, 18f * u, 50f * u, 18f * u);
                            // Slider 2 (knob on right-mid)
                            g.DrawLine(pen, 12f * u, 30f * u, 32f * u, 30f * u);
                            g.DrawEllipse(pen, 32f * u, 26f * u, 8f * u, 8f * u);
                            g.DrawLine(pen, 40f * u, 30f * u, 50f * u, 30f * u);
                            // Minimalist eye below
                            using (var eye = new GraphicsPath())
                            {
                                eye.AddBezier(18f * u, 45f * u, 26f * u, 36f * u, 42f * u, 36f * u, 50f * u, 45f * u);
                                eye.AddBezier(50f * u, 45f * u, 42f * u, 54f * u, 26f * u, 54f * u, 18f * u, 45f * u);
                                g.DrawPath(pen, eye);
                            }
                            g.DrawEllipse(pen, 30.5f * u, 41.5f * u, 7f * u, 7f * u);
                        }
                    }
                    else if (kind == "nav_bgref" || kind == "glyph_bg")
                    {
                        Color col = kind == "glyph_bg" ? brightWhite : offWhite;
                        float sw = kind == "glyph_bg" ? 3.2f : 2.9f;
                        using (var pen = MakePen(col, sw * u))
                        {
                            // Open book matching both launcher_concept_apple and capsule_concept_apple
                            using (var p = new GraphicsPath())
                            {
                                // Left page outer & top curve
                                p.AddLine(12f * u, 18f * u, 12f * u, 45f * u);
                                p.AddBezier(12f * u, 45f * u, 20f * u, 44f * u, 27f * u, 45.5f * u, 32f * u, 49f * u);
                                // Right page bottom & outer
                                p.AddBezier(32f * u, 49f * u, 37f * u, 45.5f * u, 44f * u, 44f * u, 52f * u, 45f * u);
                                p.AddLine(52f * u, 45f * u, 52f * u, 18f * u);
                                // Right page top curve back to spine
                                p.AddBezier(52f * u, 18f * u, 44f * u, 17f * u, 37f * u, 18.5f * u, 32f * u, 22f * u);
                                // Left page top curve back to start
                                p.AddBezier(32f * u, 22f * u, 27f * u, 18.5f * u, 20f * u, 17f * u, 12f * u, 18f * u);
                                g.DrawPath(pen, p);
                            }
                            // Center spine
                            g.DrawLine(pen, 32f * u, 22f * u, 32f * u, 49f * u);
                        }
                    }
                    else if (kind == "nav_diag")
                    {
                        using (var pen = MakePen(offWhite, 3.0f * u))
                        {
                            PointF[] pts = new PointF[] {
                                new PointF(10f * u, 34f * u),
                                new PointF(20f * u, 34f * u),
                                new PointF(25f * u, 16f * u),
                                new PointF(35f * u, 48f * u),
                                new PointF(41f * u, 29f * u),
                                new PointF(45f * u, 34f * u),
                                new PointF(54f * u, 34f * u)
                            };
                            g.DrawLines(pen, pts);
                        }
                    }
                    else if (kind == "ico_folder")
                    {
                        using (var pen = MakePen(offWhite, 3.2f * u))
                        {
                            using (var p = new GraphicsPath())
                            {
                                p.AddArc(11f * u, 16f * u, 8f * u, 8f * u, 180, 90);
                                p.AddLine(15f * u, 16f * u, 25f * u, 16f * u);
                                p.AddLine(25f * u, 16f * u, 30f * u, 22f * u);
                                p.AddLine(30f * u, 22f * u, 49f * u, 22f * u);
                                p.AddArc(45f * u, 22f * u, 8f * u, 8f * u, 270, 90);
                                p.AddLine(53f * u, 26f * u, 53f * u, 44f * u);
                                p.AddArc(45f * u, 40f * u, 8f * u, 8f * u, 0, 90);
                                p.AddLine(49f * u, 48f * u, 15f * u, 48f * u);
                                p.AddArc(11f * u, 40f * u, 8f * u, 8f * u, 90, 90);
                                p.CloseFigure();
                                g.DrawPath(pen, p);
                            }
                        }
                    }
                    else if (kind == "ico_refresh")
                    {
                        using (var pen = MakePen(offWhite, 3.2f * u))
                        {
                            // Two clean symmetric opposing arcs + crisp small arrowheads
                            g.DrawArc(pen, 14f * u, 14f * u, 36f * u, 36f * u, 202f, 130f);
                            g.DrawLine(pen, 41.5f * u, 14.5f * u, 47.5f * u, 21.5f * u);
                            g.DrawLine(pen, 47.5f * u, 21.5f * u, 39.5f * u, 23.0f * u);

                            g.DrawArc(pen, 14f * u, 14f * u, 36f * u, 36f * u, 22f, 130f);
                            g.DrawLine(pen, 22.5f * u, 49.5f * u, 16.5f * u, 42.5f * u);
                            g.DrawLine(pen, 16.5f * u, 42.5f * u, 24.5f * u, 41.0f * u);
                        }
                    }
                    else if (kind == "ico_reconnect" || kind == "glyph_reconnect")
                    {
                        Color col = kind == "glyph_reconnect" ? skyBlue : offWhite;
                        float sw = kind == "glyph_reconnect" ? 4.0f : 3.4f;
                        using (var pen = MakePen(col, sw * u))
                        {
                            // Open 290-degree circular arrow (matching capsule_concept_apple reconnect!)
                            g.DrawArc(pen, 14f * u, 14f * u, 36f * u, 36f * u, 25f, 292f);
                            // Arrowhead at top-right end (~317 deg -> x=32+18*cos(-43)=45.2, y=32+18*sin(-43)=19.7)
                            float ax = 45.2f * u, ay = 19.7f * u;
                            g.DrawLine(pen, ax - 8.5f * u, ay + 0.8f * u, ax + 1.0f * u, ay + 1.2f * u);
                            g.DrawLine(pen, ax + 1.0f * u, ay + 1.2f * u, ax - 0.5f * u, ay - 8.2f * u);
                        }
                    }
                    else if (kind == "ico_info")
                    {
                        using (var pen = MakePen(offWhite, 3.2f * u))
                        {
                            g.DrawEllipse(pen, 12f * u, 12f * u, 40f * u, 40f * u);
                            g.DrawLine(pen, 32f * u, 29f * u, 32f * u, 43f * u);
                        }
                        using (var br = new SolidBrush(offWhite))
                        {
                            g.FillEllipse(br, 29.8f * u, 19.5f * u, 4.4f * u, 4.4f * u);
                        }
                    }
                    else if (kind == "ico_wrench")
                    {
                        using (var pen = MakePen(offWhite, 3.1f * u))
                        {
                            // Clean SF-Symbols open-jaw diagonal wrench: C-arc open at 315 deg (-45 deg)
                            // Center (41, 23), R=10; solid arc from -7 deg clockwise 284 deg to 277 deg (-83 deg)
                            g.DrawArc(pen, 31f * u, 13f * u, 20f * u, 20f * u, 353f, 284f);
                            // Inward open hex-jaw walls (from endpoints at -83 deg & -7 deg inward by (-5.6, +5.6))
                            g.DrawLine(pen, 42.2f * u, 13.1f * u, 36.6f * u, 18.7f * u);
                            g.DrawLine(pen, 50.9f * u, 21.8f * u, 45.3f * u, 27.4f * u);
                            g.DrawLine(pen, 36.6f * u, 18.7f * u, 45.3f * u, 27.4f * u);
                            // Smooth diagonal handle from bottom-left of head (135 deg) to (14.5, 49.5)
                            g.DrawLine(pen, 33.9f * u, 30.1f * u, 14.5f * u, 49.5f * u);
                        }
                    }
                    else if (kind == "ico_close")
                    {
                        using (var pen = MakePen(offWhite, 3.2f * u))
                        {
                            g.DrawLine(pen, 19f * u, 19f * u, 45f * u, 45f * u);
                            g.DrawLine(pen, 45f * u, 19f * u, 19f * u, 45f * u);
                        }
                    }
                    else if (kind == "ico_minimize")
                    {
                        using (var pen = MakePen(offWhite, 3.2f * u))
                        {
                            g.DrawLine(pen, 17f * u, 32f * u, 47f * u, 32f * u);
                        }
                    }
                    else if (kind == "glyph_minus")
                    {
                        using (var pen = MakePen(brightWhite, 4.2f * u))
                        {
                            g.DrawLine(pen, 16f * u, 32f * u, 48f * u, 32f * u);
                        }
                    }
                    else if (kind == "glyph_plus")
                    {
                        using (var pen = MakePen(brightWhite, 4.2f * u))
                        {
                            g.DrawLine(pen, 16f * u, 32f * u, 48f * u, 32f * u);
                            g.DrawLine(pen, 32f * u, 16f * u, 32f * u, 48f * u);
                        }
                    }
                    else if (kind == "signal_good" || kind == "signal_mid" || kind == "signal_bad")
                    {
                        int lit = kind == "signal_good" ? 4 : (kind == "signal_mid" ? 3 : 1);
                        Color activeCol = kind == "signal_good"
                            ? Color.FromArgb(255, 48, 209, 88)    // Apple emerald green
                            : (kind == "signal_mid"
                                ? Color.FromArgb(255, 245, 183, 59)  // Apple warm amber
                                : Color.FromArgb(255, 255, 69, 58)); // Apple coral red
                        Color dimCol = Color.FromArgb(62, 235, 235, 245);
                        float[] heights = new float[] { 12f, 20f, 29f, 38f };
                        float barW = 6.6f;
                        float gap = 4.6f;
                        float startX = 11.5f;
                        float baseY = 51f;
                        for (int b = 0; b < 4; b++)
                        {
                            float bx = (startX + b * (barW + gap)) * u;
                            float bh = heights[b] * u;
                            float by = baseY * u - bh;
                            float bw = barW * u;
                            using (var br = new SolidBrush(b < lit ? activeCol : dimCol))
                            using (var rp = RoundedRectPath(bx, by, bw, bh, bw * 0.45f))
                            {
                                g.FillPath(br, rp);
                            }
                        }
                    }
                }
                return FromBitmap(bmp).Resize(size, size);
            }
        }

        static Pen MakePen(Color col, float width)
        {
            var p = new Pen(col, width);
            p.StartCap = LineCap.Round;
            p.EndCap = LineCap.Round;
            p.LineJoin = LineJoin.Round;
            return p;
        }

        static GraphicsPath RoundedRectPath(float x, float y, float w, float h, float r)
        {
            float d = Math.Min(r * 2f, Math.Min(w, h));
            var p = new GraphicsPath();
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void DebugBoxes(Px p, List<Rectangle> boxes, string path)
        {
            using (var bmp = new Bitmap(p.W, p.H, PixelFormat.Format32bppArgb))
            using (var src = p.ToBitmap())
            using (var g = Graphics.FromImage(bmp))
            using (var f = new Font("Segoe UI", 22, FontStyle.Bold))
            {
                for (int y = 0; y < p.H; y += 32)
                    for (int x = 0; x < p.W; x += 32)
                        g.FillRectangle(((x + y) / 32) % 2 == 0 ? Brushes.DimGray : Brushes.Gray, x, y, 32, 32);
                g.DrawImage(src, 0, 0);
                for (int i = 0; i < boxes.Count; i++)
                {
                    g.DrawRectangle(Pens.Cyan, boxes[i]);
                    g.DrawString(i.ToString() + " " + boxes[i].Width + "x" + boxes[i].Height, f, Brushes.Lime, boxes[i].X, boxes[i].Y);
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        // Apple-dark contact sheet showing every launcher & capsule asset on obsidian checkerboard.
        public static void Contact(string[] dirs, string outPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
            var files = new List<string>();
            foreach (var d in dirs)
            {
                var arr = Directory.GetFiles(d);
                Array.Sort(arr, StringComparer.OrdinalIgnoreCase);
                foreach (var f in arr) if (f.EndsWith(".png") || f.EndsWith(".jpg")) files.Add(f);
            }
            int cellW = 260, cellH = 150, cols = 6, rowsN = (files.Count + cols - 1) / cols, lab = 24;
            using (var bmp = new Bitmap(cols * cellW, rowsN * (cellH + lab), PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            using (var font = new Font("Segoe UI", 8.5f))
            using (var labelBr = new SolidBrush(Color.FromArgb(220, 220, 226)))
            using (var borderPen = new Pen(Color.FromArgb(36, 255, 255, 255), 1f))
            {
                g.Clear(Color.FromArgb(16, 16, 18));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int i = 0; i < files.Count; i++)
                {
                    int cx = (i % cols) * cellW, cy = (i / cols) * (cellH + lab);
                    for (int y = 0; y < cellH; y += 16)
                        for (int x = 0; x < cellW; x += 16)
                            using (var br = new SolidBrush(((x + y) / 16) % 2 == 0 ? Color.FromArgb(26, 26, 30) : Color.FromArgb(20, 20, 23)))
                                g.FillRectangle(br, cx + x, cy + y, Math.Min(16, cellW - x), Math.Min(16, cellH - y));
                    g.DrawRectangle(borderPen, cx, cy, cellW - 1, cellH - 1);
                    using (var im = Image.FromFile(files[i]))
                    {
                        double s = Math.Min(1.0, Math.Min((cellW - 16.0) / im.Width, (cellH - 16.0) / im.Height));
                        int w = Math.Max(1, (int)Math.Round(im.Width * s));
                        int h = Math.Max(1, (int)Math.Round(im.Height * s));
                        g.DrawImage(im, cx + (cellW - w) / 2, cy + (cellH - h) / 2, w, h);
                        string folder = Path.GetFileName(Path.GetDirectoryName(files[i]));
                        string tag = (folder == "capsule" ? "cap/" : "lnc/") + Path.GetFileName(files[i]) + " " + im.Width + "x" + im.Height;
                        g.DrawString(tag, font, labelBr, cx + 6, cy + cellH + 4);
                    }
                }
                bmp.Save(outPath, ImageFormat.Png);
            }
        }

        static byte Clamp(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : Math.Round(v)); }
    }
}
'@

if (-not ('SpeedModAppleArt.Px' -as [type])) {
    Add-Type -TypeDefinition $sliceLib -ReferencedAssemblies System.Drawing
}

$launcherDir = Join-Path $root 'src\Assets\ui\launcher'
$capsuleDir = Join-Path $root 'src\Assets\ui\capsule'
if ($DebugBoxes) { New-Item -ItemType Directory -Force (Join-Path $Src 'dbg') | Out-Null }
foreach ($d in @($launcherDir, $capsuleDir)) {
    New-Item -ItemType Directory -Force $d | Out-Null
    Get-ChildItem $d -File | Remove-Item -Force
}

$manifest = [ordered]@{ launcher = [ordered]@{}; capsule = [ordered]@{} }

function Save-Asset {
    param($Px, [string]$Group, [string]$Name, [int]$L = 0, [int]$R = 0, [int]$T = 0, [int]$B = 0)
    $dir = if ($Group -eq 'launcher') { $launcherDir } else { $capsuleDir }
    $path = Join-Path $dir $Name
    if ($Name.EndsWith('.jpg')) { $Px.SaveJpg($path, 90) } else { $Px.SavePng($path) }
    $manifest[$Group][$Name] = [ordered]@{ w = $Px.W; h = $Px.H; slice = [ordered]@{ l = $L; r = $R; t = $T; b = $B } }
}

function Open-Sheet {
    param([string]$Name, [int]$Clean = 12)
    $px = [SpeedModAppleArt.Px]::Load((Join-Path $Src "$Name.png"))
    $px.CleanAlpha($Clean)
    $boxes = $px.Components(20, 400, 12)
    if ($DebugBoxes) { [SpeedModAppleArt.Px]::DebugBoxes($px, $boxes, (Join-Path $Src "dbg\$Name.png")) }
    Write-Host ("{0}: {1} components" -f $Name, $boxes.Count)
    return @{ Px = $px; Boxes = $boxes }
}

function Get-Item {
    param($Sheet, [int]$Idx)
    return $Sheet.Px.Crop($Sheet.Boxes[$Idx]).Trim(12)
}

function RGB { param([int]$r, [int]$g, [int]$b) return [System.Drawing.Color]::FromArgb(255, $r, $g, $b) }

# Palette anchors (Apple Sequoia dark frosted glass + champagne + chrono-teal)
$cWhite     = RGB 255 255 255
$cOffWhite  = RGB 232 232 238
$cObsidian  = RGB 20 20 22
$cObsGlow   = RGB 31 31 36
$cSidebar   = RGB 15 15 17
$cSideGlow  = RGB 20 20 24
$cChampagne = RGB 216 177 104
$cChampLit  = RGB 238 206 142
$cTeal      = RGB 44 181 172
$cTealLit   = RGB 88 232 222
$cRose      = RGB 188 112 122
$cBlue      = RGB 126 178 240
$cDarkGlass = RGB 28 28 32
$cDeepGlass = RGB 18 18 22
$cNone      = RGB 0 0 0

# ==========================================================================
# Load Codex ImageGen raw sheets
# ==========================================================================
$sLauncher = Open-Sheet 'sheet_glass_launcher' 12
$sCapsule  = Open-Sheet 'sheet_glass_capsule' 12

# sheet_glass_launcher components (reading order):
#   0 = Play teal-cyan pill, 1 = Nav active warm-left pill,
#   2 = Neutral dark glass,  3 = Champagne glass,
#   4 = Chrono-teal glass,   5 = Muted rose glass
$swPlay    = Get-Item $sLauncher 0
$swNavAct  = Get-Item $sLauncher 1
$swNeutral = Get-Item $sLauncher 2
$swChamp   = Get-Item $sLauncher 3
$swTeal    = Get-Item $sLauncher 4
$swRose    = Get-Item $sLauncher 5

# sheet_glass_capsule components (reading order):
#   0 = Capsule bar, 1 = Ping mini pill, 2 = Speed recessed pill, 3 = MAX champagne pill,
#   4 = AUTO glowing teal pill, 5 = Circular dark glass orb, 6 = Circular cool blue orb
$swBar     = Get-Item $sCapsule 0
$swPing    = Get-Item $sCapsule 1
$swSpeed   = Get-Item $sCapsule 2
$swMax     = Get-Item $sCapsule 3
$swAuto    = Get-Item $sCapsule 4
$swOrb     = Get-Item $sCapsule 5
$swOrbBlue = Get-Item $sCapsule 6

# ==========================================================================
# LAUNCHER ASSETS (40 files)
# ==========================================================================

# 1. Matte dark obsidian backgrounds (calibrated from Codex raw backdrops)
$bgContentRaw = [SpeedModAppleArt.Px]::Load((Join-Path $Src 'bg_content_raw.png'))
$bgContent = [SpeedModAppleArt.Px]::CalibrateObsidian($bgContentRaw, 1024, 1024, $cObsidian, $cObsGlow, 0.50, 0.14, 0.58, 0.42, 0.25)
Save-Asset $bgContent 'launcher' 'bg_content.jpg'

$bgWoodRaw = [SpeedModAppleArt.Px]::Load((Join-Path $Src 'bg_wood_raw.png'))
$bgWood = [SpeedModAppleArt.Px]::CalibrateObsidian($bgWoodRaw, 512, 1024, $cSidebar, $cSideGlow, 0.50, 0.10, 0.85, 0.45, 0.20)
Save-Asset $bgWood 'launcher' 'bg_wood.jpg'

# 2. Apple dark-glass hourglass squircle app logo (directly from Codex logo_raw)
$logoRaw = [SpeedModAppleArt.Px]::Load((Join-Path $Src 'logo_raw.png'))
$logoRaw.CleanAlpha(10)
$logo = $logoRaw.Trim(10).Fit(124, 124).Pad(2, 2, 2, 2)
Save-Asset $logo 'launcher' 'logo.png'

# 3. SF-Symbols thin-stroke nav icons (64x64) & utility icons (48x48)
foreach ($n in @('nav_overview', 'nav_overlay', 'nav_bgref', 'nav_diag')) {
    Save-Asset ([SpeedModAppleArt.Px]::RenderIcon($n, 64)) 'launcher' "$n.png"
}
foreach ($ic in @('ico_folder', 'ico_refresh', 'ico_reconnect', 'ico_info', 'ico_wrench', 'ico_close', 'ico_minimize')) {
    Save-Asset ([SpeedModAppleArt.Px]::RenderIcon($ic, 48)) 'launcher' "$ic.png"
}

# 4. Sidebar nav pills (360x72, rounded Apple pill, NO pointed tip)
$navAct = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swNavAct, 360, 72, 4, 4, 20,
    0.84, 0.86, 0.75, $cDarkGlass, 0.35,
    $cWhite, 0.15, $cWhite, 0.08, 1.25,
    $cWhite, 0.05, 16,
    $cChampagne, 0.0, 4,
    0.0, $cNone,
    $true, $cChampagne, 0.34, 96)
Save-Asset $navAct 'launcher' 'nav_active.png' 36 36

$navHov = [SpeedModAppleArt.Px]::MakeGlassPill(
    $null, 360, 72, 4, 4, 20,
    0.065, 1.0, 1.0, $cWhite, 1.0,
    $cWhite, 0.11, $cWhite, 0.06, 1.2,
    $cWhite, 0.03, 14,
    $cNone, 0.0, 1,
    0.0, $cNone,
    $false, $cNone, 0, 1)
Save-Asset $navHov 'launcher' 'nav_hover.png' 36 36

# 5. Hero Play pill (420x120, serene luminous frosted teal-cyan, 3-slice 42/42)
$playN = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swPlay, 420, 120, 12, 12, 26,
    0.92, 0.94, 0.96, $cTeal, 0.10,
    $cTealLit, 0.62, $cTeal, 0.36, 1.4,
    $cWhite, 0.18, 22,
    $cTeal, 0.24, 5.5,
    0.10, $cTealLit,
    $false, $cNone, 0, 1)
$playH = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swPlay, 420, 120, 12, 12, 26,
    0.96, 1.08, 1.04, $cTealLit, 0.12,
    $cTealLit, 0.80, $cTeal, 0.46, 1.5,
    $cWhite, 0.24, 24,
    $cTealLit, 0.34, 6.2,
    0.14, $cTealLit,
    $false, $cNone, 0, 1)
$playP = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swPlay, 420, 120, 12, 12, 26,
    0.94, 0.78, 0.92, $cTeal, 0.10,
    $cTeal, 0.40, $cTeal, 0.24, 1.3,
    $cWhite, 0.07, 16,
    $cTeal, 0.12, 4.0,
    0.05, $cTeal,
    $false, $cNone, 0, 1)
Save-Asset $playN 'launcher' 'btn_play_normal.png'  42 42
Save-Asset $playH 'launcher' 'btn_play_hover.png'   42 42
Save-Asset $playP 'launcher' 'btn_play_pressed.png' 42 42

# 6. Quiet flat-glass Apple pills (256x72, 3-slice 34/34)
# Neutral dark glass (btn_bronze)
$bN = [SpeedModAppleArt.Px]::MakeGlassPill($swNeutral, 256, 72, 4, 4, 18, 0.88, 0.86, 0.60, $cDarkGlass, 0.35, $cWhite, 0.16, $cWhite, 0.09, 1.25, $cWhite, 0.055, 16, $cNone, 0.0, 1, 0.0, $cNone, $false, $cNone, 0, 1)
$bH = [SpeedModAppleArt.Px]::MakeGlassPill($swNeutral, 256, 72, 4, 4, 18, 0.94, 1.04, 0.65, $cDarkGlass, 0.25, $cWhite, 0.28, $cWhite, 0.14, 1.30, $cWhite, 0.095, 18, $cWhite, 0.06, 2.2, 0.0, $cNone, $false, $cNone, 0, 1)
$bP = [SpeedModAppleArt.Px]::MakeGlassPill($swNeutral, 256, 72, 4, 4, 18, 0.92, 0.70, 0.60, $cDeepGlass, 0.45, $cWhite, 0.11, $cWhite, 0.07, 1.20, $cWhite, 0.02, 12, $cNone, 0.0, 1, 0.0, $cNone, $false, $cNone, 0, 1)
Save-Asset $bN 'launcher' 'btn_bronze_normal.png'  34 34
Save-Asset $bH 'launcher' 'btn_bronze_hover.png'   34 34
Save-Asset $bP 'launcher' 'btn_bronze_pressed.png' 34 34

# Subtle warm champagne tint (btn_gold - active preset pill, etc.)
$gN = [SpeedModAppleArt.Px]::MakeGlassPill($swChamp, 256, 72, 4, 4, 18, 0.88, 0.62, 0.88, $cChampagne, 0.08, $cChampLit, 0.62, $cChampagne, 0.36, 1.35, $cChampLit, 0.06, 16, $cChampagne, 0.12, 2.2, 0.04, $cChampagne, $false, $cNone, 0, 1)
$gH = [SpeedModAppleArt.Px]::MakeGlassPill($swChamp, 256, 72, 4, 4, 18, 0.94, 0.76, 0.94, $cChampagne, 0.12, $cChampLit, 0.82, $cChampagne, 0.50, 1.45, $cChampLit, 0.10, 18, $cChampLit, 0.18, 2.4, 0.06, $cChampLit, $false, $cNone, 0, 1)
$gP = [SpeedModAppleArt.Px]::MakeGlassPill($swChamp, 256, 72, 4, 4, 18, 0.92, 0.52, 0.82, $cChampagne, 0.06, $cChampagne, 0.38, $cChampagne, 0.22, 1.25, $cChampagne, 0.02, 12, $cNone, 0.0, 1, 0.0, $cNone, $false, $cNone, 0, 1)
Save-Asset $gN 'launcher' 'btn_gold_normal.png'  34 34
Save-Asset $gH 'launcher' 'btn_gold_hover.png'   34 34
Save-Asset $gP 'launcher' 'btn_gold_pressed.png' 34 34

# Serene chrono-teal tint (btn_teal)
$tN = [SpeedModAppleArt.Px]::MakeGlassPill($swTeal, 256, 72, 4, 4, 18, 0.88, 0.84, 0.88, $cTeal, 0.10, $cTealLit, 0.48, $cTeal, 0.28, 1.30, $cTealLit, 0.07, 16, $cTeal, 0.10, 2.2, 0.04, $cTeal, $false, $cNone, 0, 1)
$tH = [SpeedModAppleArt.Px]::MakeGlassPill($swTeal, 256, 72, 4, 4, 18, 0.94, 0.98, 0.95, $cTeal, 0.14, $cTealLit, 0.70, $cTeal, 0.42, 1.40, $cTealLit, 0.11, 18, $cTealLit, 0.16, 2.4, 0.06, $cTealLit, $false, $cNone, 0, 1)
$tP = [SpeedModAppleArt.Px]::MakeGlassPill($swTeal, 256, 72, 4, 4, 18, 0.92, 0.70, 0.84, $cTeal, 0.08, $cTeal, 0.32, $cTeal, 0.20, 1.25, $cTeal, 0.03, 12, $cNone, 0.0, 1, 0.0, $cNone, $false, $cNone, 0, 1)
Save-Asset $tN 'launcher' 'btn_teal_normal.png'  34 34
Save-Asset $tH 'launcher' 'btn_teal_hover.png'   34 34
Save-Asset $tP 'launcher' 'btn_teal_pressed.png' 34 34

# Soft muted rose tint (btn_red - Restore button)
$rN = [SpeedModAppleArt.Px]::MakeGlassPill($swRose, 256, 72, 4, 4, 18, 0.88, 0.78, 0.85, $cRose, 0.08, $cRose, 0.42, $cRose, 0.24, 1.30, $cRose, 0.06, 16, $cRose, 0.06, 2.0, 0.03, $cRose, $false, $cNone, 0, 1)
$rH = [SpeedModAppleArt.Px]::MakeGlassPill($swRose, 256, 72, 4, 4, 18, 0.94, 0.92, 0.92, $cRose, 0.12, $cRose, 0.62, $cRose, 0.36, 1.40, $cRose, 0.10, 18, $cRose, 0.12, 2.4, 0.05, $cRose, $false, $cNone, 0, 1)
$rP = [SpeedModAppleArt.Px]::MakeGlassPill($swRose, 256, 72, 4, 4, 18, 0.92, 0.66, 0.82, $cRose, 0.06, $cRose, 0.28, $cRose, 0.18, 1.25, $cRose, 0.02, 12, $cNone, 0.0, 1, 0.0, $cNone, $false, $cNone, 0, 1)
Save-Asset $rN 'launcher' 'btn_red_normal.png'  34 34
Save-Asset $rH 'launcher' 'btn_red_hover.png'   34 34
Save-Asset $rP 'launcher' 'btn_red_pressed.png' 34 34

# 7. Quiet circular dark-glass orbs (64x64)
$grN = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrb, 64, 52, 0.82, 0.72, 0.55, $cDarkGlass, 0.35, $cWhite, 0.20, $cWhite, 0.10, 1.25, $cWhite, 0.06, $cNone, 0.0, 1, $false)
$grH = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrb, 64, 52, 0.88, 0.86, 0.70, $cDarkGlass, 0.25, $cChampLit, 0.65, $cChampagne, 0.38, 1.35, $cChampLit, 0.10, $cChampagne, 0.22, 3.0, $false)
$grP = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrb, 64, 52, 0.90, 0.58, 0.50, $cDeepGlass, 0.45, $cWhite, 0.10, $cWhite, 0.18, 1.20, $cWhite, 0.02, $cNone, 0.0, 1, $true)
Save-Asset $grN 'launcher' 'gem_round_normal.png'
Save-Asset $grH 'launcher' 'gem_round_hover.png'
Save-Asset $grP 'launcher' 'gem_round_pressed.png'

# 8. Slider thumb (48x48), horizontal hairline divider (512x8), and minimal 16x16 stubs
Save-Asset ([SpeedModAppleArt.Px]::MakeSliderKnob(48)) 'launcher' 'slider_knob.png'
Save-Asset ([SpeedModAppleArt.Px]::MakeDivider(512, 8, $false, $cWhite, 0.12)) 'launcher' 'divider.png'

$empty16 = New-Object SpeedModAppleArt.Px 16, 16
Save-Asset $empty16 'launcher' 'frame_corner.png'
Save-Asset $empty16 'launcher' 'title_crest.png'
Save-Asset $empty16 'launcher' 'header_plaque.png'

# ==========================================================================
# CAPSULE ASSETS (27 files, 8-bit RGBA non-interlaced straight alpha)
# ==========================================================================

# 1. Dynamic Island / Liquid Glass bar (768x96, 3-slice 86/86)
#    Translucent frosted dark glass + 1px hairline border + subtle warm champagne top specular sheen
$capBar = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swBar, 768, 96, 8, 6, 42,
    0.84, 0.88, 0.80, $cDeepGlass, 0.22,
    $cChampLit, 0.42, $cWhite, 0.16, 1.4,
    $cChampLit, 0.14, 14,
    $cChampLit, 0.16, 3.2,
    0.04, $cWhite,
    $false, $cNone, 0, 1)
Save-Asset $capBar 'capsule' 'bar.png' 86 86

# 2. Slender frosted ping pill (384x64, 3-slice 40/40)
$capPing = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swPing, 384, 64, 6, 5, 27,
    0.82, 0.80, 0.65, $cDeepGlass, 0.28,
    $cWhite, 0.24, $cWhite, 0.12, 1.3,
    $cWhite, 0.08, 12,
    $cNone, 0.0, 1,
    0.0, $cNone,
    $false, $cNone, 0, 1)
Save-Asset $capPing 'capsule' 'ping_bar.png' 40 40

# 3. Recessed frosted speed readout pill (176x88, NO laurel wreath)
$medN = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swSpeed, 176, 88, 7, 7, 37,
    0.62, 0.62, 0.60, $cDeepGlass, 0.45,
    $cWhite, 0.13, $cWhite, 0.08, 1.25,
    $cWhite, 0.03, 14,
    $cNone, 0.0, 1,
    0.0, $cNone,
    $false, $cNone, 0, 1)
$medH = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swSpeed, 176, 88, 7, 7, 37,
    0.70, 0.74, 0.72, $cDeepGlass, 0.35,
    $cChampLit, 0.42, $cChampagne, 0.22, 1.35,
    $cChampLit, 0.08, 16,
    $cChampagne, 0.14, 3.0,
    0.0, $cNone,
    $false, $cNone, 0, 1)
Save-Asset $medN 'capsule' 'medallion_normal.png'
Save-Asset $medH 'capsule' 'medallion_hover.png'

# 4. Slender MAX champagne frosted pill (160x72, 3-slice 36/36)
$pgN = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swMax, 160, 72, 7, 7, 29,
    0.66, 0.68, 0.78, $cDeepGlass, 0.30,
    $cChampLit, 0.72, $cChampagne, 0.46, 1.5,
    $cChampLit, 0.07, 14,
    $cChampagne, 0.14, 3.0,
    0.03, $cChampagne,
    $false, $cNone, 0, 1)
$pgH = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swMax, 160, 72, 7, 7, 29,
    0.76, 0.84, 0.90, $cChampagne, 0.10,
    $cChampLit, 0.88, $cChampagne, 0.58, 1.6,
    $cChampLit, 0.12, 16,
    $cChampLit, 0.24, 3.5,
    0.06, $cChampLit,
    $false, $cNone, 0, 1)
$pgA = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swMax, 160, 72, 7, 7, 29,
    0.84, 0.96, 1.02, $cChampagne, 0.22,
    $cChampLit, 0.96, $cChampagne, 0.68, 1.7,
    $cChampLit, 0.18, 18,
    $cChampLit, 0.32, 4.0,
    0.10, $cChampLit,
    $false, $cNone, 0, 1)
Save-Asset $pgN 'capsule' 'plaque_gold_normal.png' 36 36
Save-Asset $pgH 'capsule' 'plaque_gold_hover.png'  36 36
Save-Asset $pgA 'capsule' 'plaque_gold_active.png' 36 36

# 5. Slender AUTO chrono-teal frosted pill (176x72, 3-slice 36/36)
$ptOff = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swSpeed, 176, 72, 7, 7, 29,
    0.58, 0.64, 0.40, $cDeepGlass, 0.40,
    $cWhite, 0.20, $cWhite, 0.10, 1.35,
    $cWhite, 0.04, 12,
    $cNone, 0.0, 1,
    0.0, $cNone,
    $false, $cNone, 0, 1)
$ptOn = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swAuto, 176, 72, 7, 7, 29,
    0.88, 0.96, 1.02, $cTeal, 0.12,
    $cTealLit, 0.88, $cTeal, 0.60, 1.6,
    $cTealLit, 0.16, 16,
    $cTealLit, 0.34, 4.0,
    0.14, $cTealLit,
    $false, $cNone, 0, 1)
$ptHov = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swAuto, 176, 72, 7, 7, 29,
    0.92, 1.12, 1.08, $cTealLit, 0.16,
    $cTealLit, 0.98, $cTealLit, 0.72, 1.7,
    $cWhite, 0.20, 18,
    $cTealLit, 0.44, 4.5,
    0.18, $cTealLit,
    $false, $cNone, 0, 1)
Save-Asset $ptOff 'capsule' 'plaque_teal_off.png'   36 36
Save-Asset $ptOn  'capsule' 'plaque_teal_on.png'    36 36
Save-Asset $ptHov 'capsule' 'plaque_teal_hover.png' 36 36

# 6. Soft circular dark-glass orbs matching the 4-state strip in capsule_concept_apple (96x96)
$gaN = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrb, 96, 76, 0.64, 0.80, 0.65, $cDarkGlass, 0.22, $cWhite, 0.32, $cWhite, 0.16, 1.5, $cWhite, 0.08, $cNone, 0.0, 1, $false)
$gaH = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrb, 96, 76, 0.76, 0.96, 0.85, $cChampagne, 0.12, $cChampLit, 0.92, $cChampagne, 0.62, 1.8, $cChampLit, 0.16, $cChampLit, 0.36, 4.8, $false)
$gaP = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrb, 96, 76, 0.78, 0.62, 0.60, $cDeepGlass, 0.42, $cWhite, 0.14, $cWhite, 0.26, 1.4, $cWhite, 0.02, $cNone, 0.0, 1, $true)
$gaD = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrb, 96, 76, 0.32, 0.68, 0.30, $cDarkGlass, 0.50, $cWhite, 0.16, $cWhite, 0.10, 1.2, $cWhite, 0.02, $cNone, 0.0, 1, $false)
Save-Asset $gaN 'capsule' 'gem_amber_normal.png'
Save-Asset $gaH 'capsule' 'gem_amber_hover.png'
Save-Asset $gaP 'capsule' 'gem_amber_pressed.png'
Save-Asset $gaD 'capsule' 'gem_amber_disabled.png'

# 7. Soft circular cool-blue frosted glass orbs for Reconnect (96x96)
$gbN = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrbBlue, 96, 76, 0.68, 0.88, 0.92, $cBlue, 0.08, $cBlue, 0.56, $cBlue, 0.28, 1.55, $cBlue, 0.10, $cBlue, 0.14, 3.2, $false)
$gbH = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrbBlue, 96, 76, 0.78, 1.05, 1.02, $cBlue, 0.14, $cBlue, 0.88, $cBlue, 0.48, 1.75, $cWhite, 0.16, $cBlue, 0.32, 4.6, $false)
$gbP = [SpeedModAppleArt.Px]::MakeGlassOrb($swOrbBlue, 96, 76, 0.80, 0.68, 0.85, $cDeepGlass, 0.30, $cBlue, 0.28, $cBlue, 0.22, 1.40, $cBlue, 0.03, $cNone, 0.0, 1, $true)
Save-Asset $gbN 'capsule' 'gem_blue_normal.png'
Save-Asset $gbH 'capsule' 'gem_blue_hover.png'
Save-Asset $gbP 'capsule' 'gem_blue_pressed.png'

# 8. SF-Symbols capsule glyphs (64x64), signal icons (48x48), grip (24x64), divider (8x64), tooltip (128x64, 9-slice 14)
foreach ($gl in @('glyph_minus', 'glyph_plus', 'glyph_reconnect', 'glyph_bg')) {
    Save-Asset ([SpeedModAppleArt.Px]::RenderIcon($gl, 64)) 'capsule' "$gl.png"
}
foreach ($sg in @('signal_good', 'signal_mid', 'signal_bad')) {
    Save-Asset ([SpeedModAppleArt.Px]::RenderIcon($sg, 48)) 'capsule' "$sg.png"
}
Save-Asset ([SpeedModAppleArt.Px]::MakeGrip(24, 64)) 'capsule' 'grip.png'
Save-Asset ([SpeedModAppleArt.Px]::MakeDivider(8, 64, $true, $cWhite, 0.20)) 'capsule' 'divider_v.png'

$tip = [SpeedModAppleArt.Px]::MakeGlassPill(
    $swPing, 128, 64, 2, 2, 11,
    0.90, 0.72, 0.55, $cDeepGlass, 0.42,
    $cWhite, 0.20, $cWhite, 0.10, 1.25,
    $cWhite, 0.05, 10,
    $cNone, 0.0, 1,
    0.0, $cNone,
    $false, $cNone, 0, 1)
Save-Asset $tip 'capsule' 'tooltip.png' 14 14 14 14

# ==========================================================================
# Manifest + summary + contact sheet
# ==========================================================================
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
[System.IO.File]::WriteAllText((Join-Path $root 'src\Assets\ui\manifest.json'), $sb.ToString(), (New-Object System.Text.UTF8Encoding $false))

foreach ($d in @($launcherDir, $capsuleDir)) {
    $files = Get-ChildItem $d -File
    $sum = ($files | Measure-Object Length -Sum).Sum
    Write-Host ("{0}: {1} files, {2:N0} bytes ({3:N1} KB)" -f (Split-Path $d -Leaf), $files.Count, $sum, ($sum / 1024.0))
}
if ($ContactSheet) {
    [SpeedModAppleArt.Px]::Contact(@($launcherDir, $capsuleDir), $ContactSheet)
    Write-Host "Contact sheet: $ContactSheet"
}
