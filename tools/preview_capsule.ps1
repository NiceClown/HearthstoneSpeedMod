# SpeedMod - in-game capsule preview
#
# Unity can't render outside the game, so this composes the capsule (speed bar,
# ping pill, tooltip) with System.Drawing from the SAME PNGs (src/Assets/ui/capsule)
# and the SAME layout math: the `// <capsule-layout>` block of src/SpeedMod/SpeedMod.cs
# is extracted and compiled verbatim.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File .\tools\preview_capsule.ps1 [-OutDir <dir>] [-Backdrop <image>] [-FontName "Segoe UI"] [-Lang ru|en|both]
#
# Output: capsule_states_s1.0.png, capsule_states_s1.5.png, capsule_hero.png

[CmdletBinding()]
param(
    [string]$OutDir = '',
    [string]$Backdrop = '',
    [string]$FontName = 'Segoe UI',
    [ValidateSet('ru', 'en', 'both')]
    [string]$Lang = 'ru'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
if (-not $OutDir) { $OutDir = Join-Path $root 'dist\capsule_preview' }
New-Item -ItemType Directory -Force $OutDir | Out-Null
$skinDir = Join-Path $root 'src\Assets\ui\capsule'
$src = [IO.File]::ReadAllText((Join-Path $root 'src\SpeedMod\SpeedMod.cs'))

$m = [regex]::Match($src, '(?s)// <capsule-layout>(.*?)// </capsule-layout>')
if (-not $m.Success) { throw 'capsule-layout block not found in SpeedMod.cs' }
$layoutCode = $m.Groups[1].Value

$code = @"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

namespace CapsulePreview
{
$layoutCode

    public sealed class State
    {
        public string Label = "";
        public float Speed = 3f;
        public float MinSpeed = 1f;
        public float MaxSpeed = 10f;
        public bool ShowBg = true;
        public bool BgOpen;
        public bool AutoOn;
        public bool AutoOverride;
        public bool AutoRamp;
        public float Cooldown;
        public bool Locked;
        public string Hover = "";      // minus, plus, speed, max, auto, rec, bg, grip
        public bool Pressed;
        public string Tip;
        public int PingMs = -2;        // -2 = no ping pill
        public int PingFail;
        public string PingRegion = "EU";
        public float Opacity = 0.95f;
    }

    public static class Renderer
    {
        public static readonly Dictionary<string, Bitmap> Skin = new Dictionary<string, Bitmap>(StringComparer.Ordinal);
        public static string FontName = "Segoe UI";
        public static int Missing;

        public static void LoadSkin(string dir)
        {
            Skin.Clear();
            foreach (string f in Directory.GetFiles(dir, "*.png"))
            {
                using (Bitmap tmp = new Bitmap(f))
                {
                    Skin[Path.GetFileNameWithoutExtension(f)] = new Bitmap(tmp);
                }
            }
        }

        static Bitmap S(string key)
        {
            Bitmap b;
            return key != null && Skin.TryGetValue(key, out b) ? b : null;
        }

        static void Img(Graphics g, Bitmap b, float x, float y, float w, float h, float sx, float sy, float sw, float sh, float r, float gg, float bb, float a)
        {
            if (b == null || w <= 0 || h <= 0) return;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ColorMatrix cm = new ColorMatrix();
                cm.Matrix00 = r; cm.Matrix11 = gg; cm.Matrix22 = bb; cm.Matrix33 = a;
                ia.SetColorMatrix(cm);
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(b, new PointF[] { new PointF(x, y), new PointF(x + w, y), new PointF(x, y + h) },
                    new RectangleF(sx, sy, sw, sh), GraphicsUnit.Pixel, ia);
            }
        }

        static void Full(Graphics g, Bitmap b, CapRect d, float r, float gg, float bb, float a)
        {
            if (b == null) { MissingBox(g, d); return; }
            Img(g, b, d.X, d.Y, d.W, d.H, 0, 0, b.Width, b.Height, r, gg, bb, a);
        }

        // ScaleMode.ScaleToFit
        static void Fit(Graphics g, Bitmap b, CapRect d, float r, float gg, float bb, float a)
        {
            if (b == null) { MissingBox(g, d); return; }
            float k = Math.Min(d.W / b.Width, d.H / b.Height);
            float w = b.Width * k, h = b.Height * k;
            Img(g, b, d.X + (d.W - w) * 0.5f, d.Y + (d.H - h) * 0.5f, w, h, 0, 0, b.Width, b.Height, r, gg, bb, a);
        }

        static void Sliced(Graphics g, Bitmap b, CapRect d, string key, float r, float gg, float bb, float a)
        {
            if (b == null) { MissingBox(g, d); return; }
            float capL, capR, dl, dr;
            CapsuleLayout.SliceCaps(key, b.Width, b.Height, out capL, out capR);
            CapsuleLayout.SliceDest(d.W, d.H, b.Width, b.Height, capL, capR, out dl, out dr);
            Img(g, b, d.X, d.Y, dl, d.H, 0, 0, capL, b.Height, r, gg, bb, a);
            Img(g, b, d.XMax - dr, d.Y, dr, d.H, b.Width - capR, 0, capR, b.Height, r, gg, bb, a);
            float mid = d.W - dl - dr;
            if (mid > 0) Img(g, b, d.X + dl, d.Y, mid, d.H, capL, 0, b.Width - capL - capR, b.Height, r, gg, bb, a);
        }

        static void MissingBox(Graphics g, CapRect d)
        {
            Missing++;
            using (Brush br = new SolidBrush(Color.FromArgb(200, 255, 0, 255))) g.FillRectangle(br, d.X, d.Y, d.W, d.H);
        }

        static Font MakeFont(float px, bool bold)
        {
            return new Font(FontName, Math.Max(6f, px), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        static float Measure(Graphics g, string text, float px, bool bold)
        {
            using (Font f = MakeFont(px, bold))
            {
                return g.MeasureString(text, f, 10000, StringFormat.GenericTypographic).Width;
            }
        }

        static Color C(float r, float gg, float b, float a)
        {
            return Color.FromArgb((int)(Math.Max(0, Math.Min(1, a)) * 255), (int)(r * 255), (int)(gg * 255), (int)(b * 255));
        }

        static void Text(Graphics g, CapRect r, string text, float px, Color col, Color shadow, float dx, float dy, bool left, bool bold)
        {
            using (Font f = MakeFont(px, bold))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.Alignment = left ? StringAlignment.Near : StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.FormatFlags |= StringFormatFlags.NoWrap | StringFormatFlags.NoClip;
                using (Brush sb = new SolidBrush(shadow)) g.DrawString(text, f, sb, new RectangleF(r.X + dx, r.Y + dy, r.W, r.H), sf);
                using (Brush tb = new SolidBrush(Color.FromArgb((int)Math.Min(255f, col.A + (255 - col.A) * 0.6f), col))) g.DrawString(text, f, tb, new RectangleF(r.X, r.Y, r.W, r.H), sf);
            }
        }

        static string Fmt(float v) { return v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture); }

        static void Gem(Graphics g, CapRect rect, bool blue, string glyph, bool enabled, bool hovered, bool pressed, bool active, bool dim, float scale, float al)
        {
            string[] amber = { "gem_amber_normal", "gem_amber_hover", "gem_amber_pressed", "gem_amber_disabled" };
            string[] blueK = { "gem_blue_normal", "gem_blue_hover", "gem_blue_pressed", "gem_blue_normal" };
            int st = !enabled ? 3 : (pressed ? 2 : ((hovered || active) ? 1 : 0));
            Bitmap bg = S(blue ? blueK[st] : amber[st]);
            bool grey = dim || (st == 3 && (blue || S(amber[3]) == null));
            if (grey) Full(g, bg, rect, 0.60f, 0.62f, 0.66f, al * 0.70f); else Full(g, bg, rect, 1, 1, 1, al);
            float off = pressed ? Math.Max(1f, (float)Math.Round(scale * 0.75f)) : 0f;
            float gs = (float)Math.Round(rect.H * (glyph == "glyph_bg" ? CapsuleLayout.BookGlyphFrac : CapsuleLayout.GlyphFrac));
            CapRect gr = new CapRect((float)Math.Round(rect.X + (rect.W - gs) * 0.5f), (float)Math.Round(rect.Y + (rect.H - gs) * 0.5f) + off, gs, gs);
            if (!enabled) Fit(g, S(glyph), gr, 0.66f, 0.68f, 0.72f, al * 0.42f);
            else if (dim) Fit(g, S(glyph), gr, 0.72f, 0.74f, 0.78f, al * 0.55f);
            else Fit(g, S(glyph), gr, 1, 1, 1, al);
        }

        // Mirrors SpeedModOverlay.DrawSpeedPill / DrawPingPill / DrawTooltip (Apple Liquid Glass art path).
        public static void DrawCapsule(Graphics g, float x, float y, float scale, State st, float screenW, float screenH)
        {
            CapsuleLayout lay = CapsuleLayout.Build(x, y, scale, st.ShowBg);
            bool hoverBar = st.Hover.Length > 0;
            float baseA = Math.Max(0.35f, Math.Min(1f, st.Opacity));
            float al = hoverBar ? baseA : Math.Max(0.30f, Math.Min(1f, baseA * 0.85f));
            float shadowY = Math.Max(1f, (float)Math.Round(scale * 0.75f));
            Color softShadow = C(0f, 0f, 0f, 0.45f * al);

            Sliced(g, S("bar"), lay.Bar, "bar", 1, 1, 1, al);
            if (st.Locked) Fit(g, S("grip"), lay.Grip, 0.65f, 0.66f, 0.70f, al * 0.42f);
            else Fit(g, S("grip"), lay.Grip, 1, 1, 1, al * 0.85f);

            bool canDec = st.Speed > st.MinSpeed + 0.001f;
            bool canInc = st.Speed < st.MaxSpeed - 0.001f;
            bool mh = canDec && st.Hover == "minus";
            Gem(g, lay.Minus, false, "glyph_minus", canDec, mh, mh && st.Pressed, false, false, scale, al);

            bool hs = st.Hover == "speed";
            Bitmap med = S(hs ? "medallion_hover" : "medallion_normal") ?? S("medallion_normal");
            Full(g, med, lay.Speed, 1, 1, 1, al);
            string sp = "x" + Fmt(st.Speed);
            float size = (float)Math.Round(CapsuleLayout.SpeedFont * scale);
            float maxW = lay.Speed.W * CapsuleLayout.SpeedTextFrac;
            while (size > 8 && Measure(g, sp, size, true) > maxW) size--;
            Color spCol = canDec
                ? (hs ? C(1f, 0.90f, 0.64f, al) : C(0.95f, 0.80f, 0.50f, al))
                : (hs ? C(0.96f, 0.97f, 0.99f, al) : C(0.84f, 0.85f, 0.88f, al));
            Text(g, lay.Speed, sp, size, spCol, softShadow, 0f, shadowY, false, true);

            bool ph = canInc && st.Hover == "plus";
            Gem(g, lay.Plus, false, "glyph_plus", canInc, ph, ph && st.Pressed, false, false, scale, al);

            bool atMax = !canInc;
            bool maxH = st.Hover == "max";
            float plaque = (float)Math.Round(CapsuleLayout.PlaqueFont * scale);
            Bitmap maxArt = S(atMax ? "plaque_gold_active" : (maxH ? "plaque_gold_hover" : "plaque_gold_normal")) ?? S("plaque_gold_normal");
            float k = maxH && st.Pressed ? 0.86f : 1f;
            Sliced(g, maxArt, lay.Max, "plaque_gold", k, k, k, al);
            Color maxCol = atMax
                ? C(1f, 0.93f, 0.72f, al)
                : (maxH ? C(0.98f, 0.88f, 0.64f, al) : C(0.88f, 0.76f, 0.52f, al));
            Text(g, lay.Max, "MAX", plaque, maxCol, softShadow, 0f, shadowY, false, true);

            bool autoActive = st.AutoOn && !st.AutoOverride;
            bool ramp = autoActive && st.AutoRamp;
            bool ah = st.Hover == "auto";
            Bitmap rampArt = ramp ? S(ah ? "plaque_gold_hover" : "plaque_gold_active") : null;
            Bitmap autoArt = S(autoActive ? (ah ? "plaque_teal_hover" : "plaque_teal_on") : "plaque_teal_off") ?? S("plaque_teal_on");
            k = ah && st.Pressed ? 0.86f : 1f;
            if (rampArt != null) Sliced(g, rampArt, lay.Auto, "plaque_gold", k, k, k, al);
            else Sliced(g, autoArt, lay.Auto, "plaque_teal", k, k, k, al);
            if (!autoActive && ah)
            {
                string glowKey = st.AutoOn && st.AutoOverride ? "plaque_gold_hover" : "plaque_teal_hover";
                string sliceKey = st.AutoOn && st.AutoOverride ? "plaque_gold" : "plaque_teal";
                Sliced(g, S(glowKey), lay.Auto, sliceKey, 1, 1, 1, al * 0.22f);
            }
            Color autoCol = ramp
                ? C(1f, 0.94f, 0.74f, al)
                : (autoActive
                    ? C(0.99f, 1f, 1f, al)
                    : (st.AutoOn && st.AutoOverride
                        ? C(0.96f, 0.78f, 0.44f, al)
                        : (ah ? C(0.92f, 0.94f, 0.97f, al) : C(0.76f, 0.78f, 0.82f, al))));
            string autoLabel = st.AutoOverride ? "AUTO*" : "AUTO";
            Color autoShadow = autoActive && !ramp ? C(0f, 0.08f, 0.08f, 0.42f * al) : softShadow;
            Text(g, lay.Auto, autoLabel, plaque, autoCol, autoShadow, 0f, shadowY, false, true);

            Fit(g, S("divider_v"), lay.Div, 1, 1, 1, al * 0.85f);

            bool rh = st.Hover == "rec";
            Gem(g, lay.Rec, true, "glyph_reconnect", true, rh && st.Cooldown <= 0, rh && st.Pressed && st.Cooldown <= 0, false, st.Cooldown > 0, scale, al);
            if (st.ShowBg)
            {
                bool bh = st.Hover == "bg";
                Gem(g, lay.Bg, false, "glyph_bg", true, bh, bh && st.Pressed, st.BgOpen, false, scale, al);
            }

            if (st.PingMs > -2)
            {
                float pa = Math.Max(0.35f, Math.Min(1f, st.Opacity * 0.92f));
                string text = (st.PingMs > 0 ? st.PingMs.ToString() + " ms" : "-- ms") + " \u00B7 " + st.PingRegion;
                if (st.PingFail > 0) text += " \u00B7 " + st.PingFail.ToString() + "%!";
                int level = CapsuleLayout.SignalLevel(st.PingMs, st.PingFail);
                float psize = (float)Math.Round(CapsuleLayout.PingFont * scale);
                float tw = Measure(g, text, psize, false);
                CapRect pr = CapsuleLayout.PingRect(lay.Bar, true, tw, scale, screenW, screenH, 0, 0);
                Sliced(g, S("ping_bar"), pr, "ping_bar", 1, 1, 1, pa);
                float icon = (float)Math.Round(CapsuleLayout.PingIcon * scale);
                Fit(g, S(level == 0 ? "signal_good" : (level == 1 ? "signal_mid" : "signal_bad")),
                    new CapRect(pr.X + (float)Math.Round(CapsuleLayout.PingPadL * scale), (float)Math.Round(pr.Y + (pr.H - icon) * 0.5f), icon, icon), 1, 1, 1, pa);
                float tx = pr.X + CapsuleLayout.PingTextX(scale);
                Color tc = level == 0 ? C(0.92f, 0.93f, 0.95f, pa) : (level == 1 ? C(0.98f, 0.80f, 0.46f, pa) : C(1f, 0.54f, 0.52f, pa));
                Text(g, new CapRect(tx, pr.Y, pr.XMax - tx, pr.H), text, psize, tc, C(0f, 0f, 0f, 0.45f * pa), 0f, shadowY, true, false);
            }

            if (!string.IsNullOrEmpty(st.Tip))
            {
                float tsize = (float)Math.Round(CapsuleLayout.TipFont * scale);
                float tw = Measure(g, st.Tip, tsize, false);
                CapRect tr = CapsuleLayout.TipRect(lay.Bar, tw, scale, screenW, screenH);
                Sliced(g, S("tooltip"), tr, "tooltip", 1, 1, 1, 0.95f);
                Text(g, tr, st.Tip, tsize, C(0.93f, 0.94f, 0.96f, 1f), C(0f, 0f, 0f, 0.50f), 0f, shadowY, false, false);
            }
        }

        public static Bitmap MakeBackdrop(int w, int h, string path)
        {
            Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    using (Bitmap src = new Bitmap(path))
                    {
                        // Sample the pure upper tavern bokeh band (top 28%) so no central concept controls ghost behind
                        // our rendered capsule, preserving aspect ratio and mirror-tiling smoothly on tall state sheets.
                        int bandH = Math.Max(1, (int)(src.Height * 0.28f));
                        int sw = Math.Max(16, w / 18);
                        int sh = Math.Max(8, (int)Math.Round(sw * (float)bandH / Math.Max(1, src.Width)));
                        using (Bitmap small = new Bitmap(sw, sh))
                        {
                            using (Graphics gs = Graphics.FromImage(small))
                            {
                                gs.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                gs.DrawImage(src, new Rectangle(0, 0, sw, sh), new Rectangle(0, 0, src.Width, bandH), GraphicsUnit.Pixel);
                            }
                            using (TextureBrush tb = new TextureBrush(small, WrapMode.TileFlipXY))
                            {
                                float sx = (float)w / small.Width;
                                float sy = Math.Max(sx, (float)h / small.Height * (h <= w ? 1f : 0.35f));
                                tb.ScaleTransform(sx, sy);
                                g.FillRectangle(tb, 0, 0, w, h);
                            }
                        }
                    }
                    using (Brush dark = new SolidBrush(Color.FromArgb(105, 10, 8, 16))) g.FillRectangle(dark, 0, 0, w, h);
                }
                else
                {
                    using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(42, 27, 46), Color.FromArgb(20, 14, 24), 90f))
                        g.FillRectangle(lg, 0, 0, w, h);
                    Random rnd = new Random(11);
                    for (int i = 0; i < 28; i++)
                    {
                        float cx = (float)rnd.NextDouble() * w, cy = (float)rnd.NextDouble() * h;
                        float rad = 40 + (float)rnd.NextDouble() * 170;
                        using (GraphicsPath gp = new GraphicsPath())
                        {
                            gp.AddEllipse(cx - rad, cy - rad, rad * 2, rad * 2);
                            using (PathGradientBrush pb = new PathGradientBrush(gp))
                            {
                                int kind = i % 3;
                                pb.CenterColor = kind == 0
                                    ? Color.FromArgb(92, 232, 152, 74)
                                    : (kind == 1 ? Color.FromArgb(62, 114, 64, 128) : Color.FromArgb(48, 126, 78, 52));
                                pb.SurroundColors = new Color[] { Color.FromArgb(0, 0, 0, 0) };
                                g.FillEllipse(pb, cx - rad, cy - rad, rad * 2, rad * 2);
                            }
                        }
                    }
                }
            }
            return bmp;
        }

        public static void Setup(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        public static void Sheet(string outPath, float scale, List<State> states, string backdrop)
        {
            float barW = CapsuleLayout.Width(scale, true);
            float rowH = (float)Math.Round(CapsuleLayout.BarH * scale + CapsuleLayout.PingH * scale + 24 * scale);
            int labelW = 165;
            int w = (int)(labelW + barW + 44);
            int h = (int)(rowH * states.Count + 28);
            using (Bitmap bmp = MakeBackdrop(w, h, backdrop))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                Setup(g);
                for (int i = 0; i < states.Count; i++)
                {
                    float y = 14 + i * rowH;
                    using (Font f = new Font(FontName, 12f, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (Brush b = new SolidBrush(Color.FromArgb(220, 230, 232, 238)))
                        g.DrawString(states[i].Label, f, b, 14, y + CapsuleLayout.BarH * scale * 0.5f - 8);
                    DrawCapsule(g, labelW, y, scale, states[i], w, h + 400);
                }
                bmp.Save(outPath, ImageFormat.Png);
            }
        }

        public static void Hero(string outPath, string backdrop, string autoTip)
        {
            float barW = CapsuleLayout.Width(1.0f, true);
            int w = 520, h = 230;
            float cx = (float)Math.Round((w - barW) * 0.5f);
            using (Bitmap bmp = MakeBackdrop(w, h, backdrop))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                Setup(g);
                State a = new State();
                a.Speed = 3f; a.AutoOn = true; a.Hover = "plus"; a.PingMs = 42;
                DrawCapsule(g, cx, 36, 1.0f, a, w, h);
                State b = new State();
                b.Speed = 3f; b.Hover = "auto"; b.Tip = autoTip;
                DrawCapsule(g, cx, 134, 1.0f, b, w, h);
                bmp.Save(outPath, ImageFormat.Png);
            }
        }
    }
}
"@

Add-Type -TypeDefinition $code -ReferencedAssemblies System.Drawing -Language CSharp
[CapsulePreview.Renderer]::FontName = $FontName
[CapsulePreview.Renderer]::LoadSkin($skinDir)

function New-State([hashtable]$p) {
    $s = New-Object CapsulePreview.State
    foreach ($k in $p.Keys) { $s.$k = $p[$k] }
    return $s
}

function Build-States([string]$locale) {
    $isEn = ($locale -eq 'en')
    $list = New-Object 'System.Collections.Generic.List[CapsulePreview.State]'
    $list.Add((New-State @{ Label = 'Normal'; Speed = 3 }))
    $list.Add((New-State @{
        Label = 'Hover +'; Speed = 3; Hover = 'plus';
        Tip = $(if ($isEn) { 'Faster (+step, wheel +0.25)' } else { 'Быстрее (+шаг, колёсико +0.25)' })
    }))
    $list.Add((New-State @{ Label = 'Pressed - / x1'; Speed = 1; Hover = 'minus'; Pressed = $true }))
    $list.Add((New-State @{ Label = 'AUTO on'; Speed = 2; AutoOn = $true }))
    $list.Add((New-State @{ Label = 'AUTO ramp'; Speed = 4.5; AutoOn = $true; AutoRamp = $true }))
    $list.Add((New-State @{ Label = 'AUTO* override'; Speed = 5; AutoOn = $true; AutoOverride = $true }))
    $list.Add((New-State @{ Label = 'At MAX x10'; Speed = 10; Hover = 'max' }))
    $list.Add((New-State @{
        Label = 'Reconnect cooldown'; Speed = 3; Cooldown = 3.2; Hover = 'rec';
        Tip = $(if ($isEn) { 'Wait 3.2s' } else { 'Подождите 3.2 с' })
    }))
    $list.Add((New-State @{ Label = 'BG open, x2.25'; Speed = 2.25; BgOpen = $true }))
    $list.Add((New-State @{ Label = 'Ping good'; Speed = 3; PingMs = 42 }))
    $list.Add((New-State @{ Label = 'Ping mid'; Speed = 3; PingMs = 96; PingRegion = 'US' }))
    $list.Add((New-State @{ Label = 'Ping bad'; Speed = 3; PingMs = 180; PingFail = 12 }))
    $list.Add((New-State @{ Label = 'No BG, locked'; Speed = 6; ShowBg = $false; Locked = $true; Opacity = 0.6 }))
    return ,$list
}

function Render-Locale([string]$locale, [string]$suffix) {
    $states = Build-States $locale
    foreach ($sc in @(1.0, 1.5)) {
        $name = 'capsule_states_s' + $sc.ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) + $suffix + '.png'
        [CapsulePreview.Renderer]::Sheet((Join-Path $OutDir $name), [single]$sc, $states, $Backdrop)
        Write-Host ('Wrote ' + (Join-Path $OutDir $name))
    }
    $heroTip = if ($locale -eq 'en') {
        'Auto-Speed: OFF · Menu x1 · Shop x2 · Combat x6'
    } else {
        'Авто-скорость: ВЫКЛ · Меню x1 · Таверна x2 · Бой x6'
    }
    $heroName = 'capsule_hero' + $suffix + '.png'
    [CapsulePreview.Renderer]::Hero((Join-Path $OutDir $heroName), $Backdrop, $heroTip)
    Write-Host ('Wrote ' + (Join-Path $OutDir $heroName))
}

if ($Lang -eq 'both') {
    Render-Locale 'ru' ''
    Render-Locale 'en' '_en'
} else {
    Render-Locale $Lang ''
}

if ([CapsulePreview.Renderer]::Missing -gt 0) {
    Write-Warning ('Missing capsule art drawn as magenta boxes: ' + [CapsulePreview.Renderer]::Missing)
}
