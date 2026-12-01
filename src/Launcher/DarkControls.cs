using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SpeedModLauncher
{
    internal static class Theme
    {
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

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
        public static readonly Color Bg = Color.FromArgb(15, 20, 32);
        public static readonly Color HeaderBg = Color.FromArgb(19, 27, 46);
        public static readonly Color CardBg = Color.FromArgb(23, 31, 48);
        public static readonly Color CardBorder = Color.FromArgb(39, 52, 79);
        public static readonly Color InputBg = Color.FromArgb(14, 20, 34);
        public static readonly Color InputBorder = Color.FromArgb(46, 62, 94);

        public static readonly Color TextPrimary = Color.FromArgb(238, 242, 250);
        public static readonly Color TextMuted = Color.FromArgb(142, 157, 184);
        public static readonly Color TextDim = Color.FromArgb(95, 110, 138);

        public static readonly Color Gold = Color.FromArgb(230, 184, 92);
        public static readonly Color GoldBright = Color.FromArgb(246, 214, 129);
        public static readonly Color GoldBg = Color.FromArgb(54, 42, 20);
        public static readonly Color GoldBorder = Color.FromArgb(176, 136, 56);

        public static readonly Color Blue = Color.FromArgb(45, 116, 218);
        public static readonly Color BlueHover = Color.FromArgb(62, 138, 244);
        public static readonly Color BlueDown = Color.FromArgb(34, 91, 176);

        public static readonly Color Green = Color.FromArgb(52, 199, 123);
        public static readonly Color Amber = Color.FromArgb(240, 180, 76);
        public static readonly Color Red = Color.FromArgb(232, 93, 104);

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
    }

    internal enum ButtonStyle
    {
        PrimaryBlue,
        GoldAccent,
        Secondary,
        Subtle,
        Danger,
        IconCompact
    }

    internal enum IconKind
    {
        None,
        Minus,
        Plus,
        Reconnect,
        Refresh,
        Folder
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

    internal sealed class DarkCard : Panel
    {
        public string Title = string.Empty;
        public int CornerRadius = 10;
        public bool GoldHeaderAccent;

        public DarkCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundedRect(rect, CornerRadius))
            using (SolidBrush bgBrush = new SolidBrush(Theme.CardBg))
            using (Pen borderPen = new Pen(Theme.CardBorder, 1f))
            {
                g.FillPath(bgBrush, path);
                g.DrawPath(borderPen, path);
            }

            if (!string.IsNullOrEmpty(Title))
            {
                using (Font f = new Font("Segoe UI Semibold", 8.5f))
                {
                    Color titleColor = GoldHeaderAccent ? Theme.GoldBright : Theme.TextMuted;
                    TextRenderer.DrawText(g, Title.ToUpperInvariant(), f,
                        new Rectangle(16, 10, Math.Max(10, Width - 32), 20), titleColor,
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                }

                using (Pen sep = new Pen(Color.FromArgb(34, 46, 70), 1f))
                {
                    g.DrawLine(sep, 16, 33, Width - 16, 33);
                }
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

        public ButtonStyle Style
        {
            get { return _style; }
            set { _style = value; Invalidate(); }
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill;
            Color border;
            Color textColor;
            ResolveColors(out fill, out border, out textColor);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundedRect(rect, _cornerRadius))
            using (SolidBrush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            if (Focused && Enabled)
            {
                RectangleF focusRect = new RectangleF(2f, 2f, Width - 4.5f, Height - 4.5f);
                using (GraphicsPath fp = Theme.RoundedRect(focusRect, Math.Max(2, _cornerRadius - 2)))
                using (Pen fpen = new Pen(Color.FromArgb(110, Theme.GoldBright), 1f))
                {
                    g.DrawPath(fpen, fp);
                }
            }

            bool hasText = !string.IsNullOrEmpty(Text);
            int iconSize = Math.Min(15, Math.Max(11, Height - 14));

            if (_icon != IconKind.None && hasText)
            {
                Size textSz = TextRenderer.MeasureText(g, Text, Font, new Size(Width, Height), TextFormatFlags.NoPadding);
                int gap = 6;
                int totalW = iconSize + gap + textSz.Width;
                float startX = (Width - totalW) * 0.5f;
                float iconY = (Height - iconSize) * 0.5f;

                DrawVectorIcon(g, _icon, new RectangleF(startX, iconY, iconSize, iconSize), textColor);
                Rectangle textRect = new Rectangle((int)Math.Round(startX + iconSize + gap), 0, textSz.Width + 6, Height);
                TextRenderer.DrawText(g, Text, Font, textRect, textColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            }
            else if (_icon != IconKind.None)
            {
                float ix = (Width - iconSize) * 0.5f;
                float iy = (Height - iconSize) * 0.5f;
                DrawVectorIcon(g, _icon, new RectangleF(ix, iy, iconSize, iconSize), textColor);
            }
            else if (hasText)
            {
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        private void ResolveColors(out Color fill, out Color border, out Color textColor)
        {
            if (!Enabled)
            {
                fill = Color.FromArgb(28, 36, 54);
                border = Color.FromArgb(40, 50, 74);
                textColor = Theme.TextDim;
                return;
            }

            switch (_style)
            {
                case ButtonStyle.PrimaryBlue:
                    fill = _pressed ? Theme.BlueDown : (_hovered ? Theme.BlueHover : Theme.Blue);
                    border = _hovered ? Color.FromArgb(110, 174, 255) : Color.FromArgb(66, 134, 228);
                    textColor = Color.White;
                    break;

                case ButtonStyle.GoldAccent:
                    fill = _pressed ? Color.FromArgb(148, 108, 34)
                        : (_hovered ? Color.FromArgb(208, 158, 62) : Color.FromArgb(182, 136, 48));
                    border = _hovered ? Theme.GoldBright : Theme.Gold;
                    textColor = Color.FromArgb(18, 22, 32);
                    break;

                case ButtonStyle.Danger:
                    fill = _pressed ? Color.FromArgb(88, 32, 42)
                        : (_hovered ? Color.FromArgb(72, 30, 40) : Color.FromArgb(42, 26, 36));
                    border = _hovered ? Theme.Red : Color.FromArgb(156, 62, 74);
                    textColor = _hovered ? Color.FromArgb(255, 200, 205) : Color.FromArgb(240, 148, 156);
                    break;

                case ButtonStyle.Subtle:
                    fill = _pressed ? Color.FromArgb(20, 27, 42)
                        : (_hovered ? Color.FromArgb(34, 45, 70) : Color.FromArgb(26, 35, 54));
                    border = _hovered ? Theme.GoldBorder : Theme.InputBorder;
                    textColor = _hovered ? Theme.TextPrimary : Theme.TextMuted;
                    break;

                case ButtonStyle.IconCompact:
                    fill = _pressed ? Color.FromArgb(18, 25, 40)
                        : (_hovered ? Color.FromArgb(39, 53, 82) : Color.FromArgb(28, 38, 60));
                    border = _hovered ? Theme.Gold : Theme.InputBorder;
                    textColor = Theme.TextPrimary;
                    break;

                default: // Secondary
                    fill = _pressed ? Color.FromArgb(24, 32, 50)
                        : (_hovered ? Color.FromArgb(42, 56, 86) : Color.FromArgb(32, 43, 66));
                    border = _hovered ? Theme.Gold : Color.FromArgb(58, 76, 112);
                    textColor = Theme.TextPrimary;
                    break;
            }
        }

        private static void DrawVectorIcon(Graphics g, IconKind kind, RectangleF r, Color color)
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

                if (kind == IconKind.Minus)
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
                else if (kind == IconKind.Reconnect || kind == IconKind.Refresh)
                {
                    float rad = r.Width * 0.35f;
                    RectangleF arcRect = new RectangleF(cx - rad, cy - rad, rad * 2f, rad * 2f);
                    // Clockwise sweep ending near -45 deg (top-right).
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
    }

    internal sealed class DarkSlider : Control
    {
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
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            BackColor = Theme.CardBg;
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
            int pad = 11;
            int trackW = Math.Max(10, Width - pad * 2);
            float t = (float)(x - pad) / trackW;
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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            int pad = 11;
            int trackW = Math.Max(10, Width - pad * 2);
            int trackH = 6;
            float trackY = (Height - trackH) * 0.5f - 3f;
            float ratio = (_max > _min) ? (_value - _min) / (_max - _min) : 0f;
            float fillW = Math.Max(0f, trackW * ratio);

            // Track groove
            RectangleF trackRect = new RectangleF(pad, trackY, trackW, trackH);
            using (GraphicsPath tp = Theme.RoundedRect(trackRect, 3f))
            using (SolidBrush tb = new SolidBrush(Theme.InputBg))
            using (Pen tpen = new Pen(Theme.InputBorder, 1f))
            {
                g.FillPath(tb, tp);
                g.DrawPath(tpen, tp);
            }

            // Active fill gradient
            if (fillW > 2f)
            {
                RectangleF activeRect = new RectangleF(pad, trackY, fillW, trackH);
                using (GraphicsPath ap = Theme.RoundedRect(activeRect, 3f))
                using (LinearGradientBrush lgb = new LinearGradientBrush(
                    new PointF(pad, trackY), new PointF(pad + trackW, trackY),
                    Theme.Blue, Theme.Gold))
                {
                    g.FillPath(lgb, ap);
                }
            }

            // Integer speed tick marks below track
            int minTick = (int)Math.Ceiling(_min);
            int maxTick = (int)Math.Floor(_max);
            using (Pen tickPen = new Pen(Color.FromArgb(60, 76, 108), 1f))
            {
                for (int t = minTick; t <= maxTick; t++)
                {
                    float r = (_max > _min) ? (t - _min) / (_max - _min) : 0f;
                    float tx = pad + trackW * r;
                    g.DrawLine(tickPen, tx, trackY + trackH + 4, tx, trackY + trackH + 8);
                }
            }

            // Thumb
            float thumbX = pad + fillW;
            float thumbY = trackY + trackH * 0.5f;
            float thumbR = (_dragging || _hovered) ? 8.5f : 7.5f;

            if (_dragging || _hovered)
            {
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(45, Theme.GoldBright)))
                {
                    g.FillEllipse(glow, thumbX - thumbR - 3.5f, thumbY - thumbR - 3.5f, (thumbR + 3.5f) * 2f, (thumbR + 3.5f) * 2f);
                }
            }

            using (SolidBrush thumbFill = new SolidBrush(Color.FromArgb(24, 34, 54)))
            using (Pen thumbRing = new Pen(Enabled ? Theme.GoldBright : Theme.TextDim, 2.2f))
            {
                g.FillEllipse(thumbFill, thumbX - thumbR, thumbY - thumbR, thumbR * 2f, thumbR * 2f);
                g.DrawEllipse(thumbRing, thumbX - thumbR, thumbY - thumbR, thumbR * 2f, thumbR * 2f);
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
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9f);
            ForeColor = Theme.TextPrimary;
            BackColor = Theme.CardBg;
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
            g.Clear(BackColor);

            int swW = 36;
            int swH = 18;
            float swY = (Height - swH) * 0.5f;
            RectangleF swRect = new RectangleF(0.5f, swY, swW, swH);

            Color trackFill = _checked ? Theme.Blue : Theme.InputBg;
            Color trackBorder = _checked
                ? (_hovered ? Theme.GoldBright : Color.FromArgb(74, 148, 248))
                : (_hovered ? Theme.GoldBorder : Theme.InputBorder);

            using (GraphicsPath path = Theme.RoundedRect(swRect, swH * 0.5f))
            using (SolidBrush tb = new SolidBrush(trackFill))
            using (Pen tp = new Pen(trackBorder, 1f))
            {
                g.FillPath(tb, path);
                g.DrawPath(tp, path);
            }

            float knobD = swH - 4f;
            float knobX = _checked ? (swW - knobD - 2f) : 2.5f;
            float knobY = swY + 2f;
            using (SolidBrush kb = new SolidBrush(_checked ? Color.White : Theme.TextMuted))
            {
                g.FillEllipse(kb, knobX, knobY, knobD, knobD);
            }

            if (!string.IsNullOrEmpty(Text))
            {
                Rectangle textRect = new Rectangle(swW + 8, 0, Math.Max(10, Width - swW - 8), Height);
                TextRenderer.DrawText(g, Text, Font, textRect, Enabled ? ForeColor : Theme.TextDim,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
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
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = new Font("Segoe UI Semibold", 9f);
            ForeColor = Theme.TextPrimary;
            BackColor = Theme.CardBg;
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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            int btnW = 26;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundedRect(rect, 6f))
            using (SolidBrush bg = new SolidBrush(Theme.InputBg))
            using (Pen border = new Pen(_hoverZone != 0 ? Theme.GoldBorder : Theme.InputBorder, 1f))
            {
                g.FillPath(bg, path);

                if (_hoverZone == -1 || _pressZone == -1)
                {
                    using (SolidBrush hb = new SolidBrush(_pressZone == -1 ? Color.FromArgb(44, 58, 88) : Color.FromArgb(30, 42, 66)))
                    {
                        g.SetClip(path);
                        g.FillRectangle(hb, 0, 0, btnW, Height);
                        g.ResetClip();
                    }
                }
                else if (_hoverZone == 1 || _pressZone == 1)
                {
                    using (SolidBrush hb = new SolidBrush(_pressZone == 1 ? Color.FromArgb(44, 58, 88) : Color.FromArgb(30, 42, 66)))
                    {
                        g.SetClip(path);
                        g.FillRectangle(hb, Width - btnW, 0, btnW, Height);
                        g.ResetClip();
                    }
                }

                g.DrawPath(border, path);
            }

            using (Pen div = new Pen(Theme.InputBorder, 1f))
            {
                g.DrawLine(div, btnW, 5, btnW, Height - 6);
                g.DrawLine(div, Width - btnW, 5, Width - btnW, Height - 6);
            }

            Color minusColor = _value > _min ? (_hoverZone == -1 ? Theme.GoldBright : Theme.TextPrimary) : Theme.TextDim;
            Color plusColor = _value < _max ? (_hoverZone == 1 ? Theme.GoldBright : Theme.TextPrimary) : Theme.TextDim;

            TextRenderer.DrawText(g, "−", Font, new Rectangle(0, 0, btnW, Height), minusColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, "+", Font, new Rectangle(Width - btnW, 0, btnW, Height), plusColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

            string fmt = _decimalPlaces == 0 ? "0" : "0.##";
            string text = _value.ToString(fmt, CultureInfo.InvariantCulture);
            TextRenderer.DrawText(g, text, Font, new Rectangle(btnW, 0, Width - btnW * 2, Height), Theme.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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
                     ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            BackColor = Theme.CardBg;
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
            _listBox.BackColor = Theme.InputBg;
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
                Color bg = selected ? Theme.Blue : Theme.InputBg;
                Color fg = selected ? Color.White : Theme.TextPrimary;
                using (SolidBrush br = new SolidBrush(bg))
                {
                    e.Graphics.FillRectangle(br, e.Bounds);
                }
                Rectangle tr = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 12), e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, _listBox.Items[e.Index].ToString(), _listBox.Font, tr, fg,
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
            _dropDown.BackColor = Theme.InputBorder;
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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color borderCol = (_dropped || Focused) ? Theme.Gold : (_hovered ? Theme.GoldBorder : Theme.InputBorder);
            using (GraphicsPath path = Theme.RoundedRect(rect, 6f))
            using (SolidBrush bg = new SolidBrush(Theme.InputBg))
            using (Pen border = new Pen(borderCol, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            string text = SelectedItem != null ? SelectedItem.ToString() : string.Empty;
            Rectangle textRect = new Rectangle(8, 0, Math.Max(10, Width - 28), Height);
            TextRenderer.DrawText(g, text, Font, textRect, Enabled ? Theme.TextPrimary : Theme.TextDim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            float cx = Width - 13f;
            float cy = Height * 0.5f;
            using (Pen ap = new Pen(_hovered || _dropped ? Theme.GoldBright : Theme.TextMuted, 1.5f))
            {
                ap.StartCap = LineCap.Round;
                ap.EndCap = LineCap.Round;
                if (_dropped)
                {
                    g.DrawLine(ap, cx - 3.5f, cy + 1.5f, cx, cy - 2f);
                    g.DrawLine(ap, cx, cy - 2f, cx + 3.5f, cy + 1.5f);
                }
                else
                {
                    g.DrawLine(ap, cx - 3.5f, cy - 1.5f, cx, cy + 2f);
                    g.DrawLine(ap, cx, cy + 2f, cx + 3.5f, cy - 1.5f);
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
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            Size = new Size(200, 6);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            RectangleF track = new RectangleF(0f, 0f, Width - 1f, Height - 1f);
            using (GraphicsPath tp = Theme.RoundedRect(track, Height * 0.5f))
            using (SolidBrush tb = new SolidBrush(Theme.InputBg))
            {
                g.FillPath(tb, tp);
            }

            if (_active && _value > 0)
            {
                float fillW = Math.Max(Height, (Width - 1f) * (_value / 100f));
                RectangleF fill = new RectangleF(0f, 0f, fillW, Height - 1f);
                using (GraphicsPath fp = Theme.RoundedRect(fill, Height * 0.5f))
                using (LinearGradientBrush lgb = new LinearGradientBrush(
                    new PointF(0f, 0f), new PointF(Width, 0f), Theme.Blue, Theme.GoldBright))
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
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.InputBg;
            Padding = new Padding(8, 6, 8, 6);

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
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.CardBg);

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundedRect(rect, 6f))
            using (SolidBrush bg = new SolidBrush(Theme.InputBg))
            using (Pen border = new Pen(Theme.InputBorder, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }
        }
    }

    internal sealed class StatusPill : Control
    {
        private Color _dotColor = Theme.TextMuted;
        private Color _fillColor = Color.FromArgb(26, 35, 54);
        private Color _borderColor = Theme.CardBorder;
        private bool _showDot = true;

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

        public StatusPill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = new Font("Segoe UI Semibold", 8.5f);
            ForeColor = Theme.TextPrimary;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (GraphicsPath path = Theme.RoundedRect(rect, Height * 0.5f))
            using (SolidBrush bg = new SolidBrush(_fillColor))
            using (Pen pen = new Pen(_borderColor, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            if (_showDot)
            {
                int left = 10;
                float dotD = 7f;
                float dotY = (Height - dotD) * 0.5f;
                using (SolidBrush db = new SolidBrush(_dotColor))
                {
                    g.FillEllipse(db, left, dotY, dotD, dotD);
                }
                left += 13;
                Rectangle textRect = new Rectangle(left, 0, Math.Max(10, Width - left - 8), Height);
                TextRenderer.DrawText(g, Text ?? string.Empty, Font, textRect, ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(g, Text ?? string.Empty, Font, ClientRectangle, ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }
}
