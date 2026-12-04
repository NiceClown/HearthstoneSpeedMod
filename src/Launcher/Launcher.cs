using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using SpeedModCore;

namespace SpeedModLauncher
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // Must run before anything that touches Mono.Cecil: the launcher ships
            // without Mono.Cecil.dll and loads it from its own embedded resources.
            EmbeddedAssets.RegisterAssemblyResolver();
            InstallerCore.RuntimeSourceProvider = delegate
            {
                return EmbeddedAssets.ExtractToCache(EmbeddedAssets.RuntimeResource, "SpeedMod.dll");
            };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        // Window frame geometry (borderless Hearthstone frame painted by the form itself)
        private const int FrameW = 8;
        private const int TitleH = 56;
        private const int SideW = 214;
        private static readonly Rectangle SideRect = new Rectangle(FrameW, TitleH, SideW, 620 - TitleH - FrameW);
        private static readonly Rectangle ContentRect = new Rectangle(FrameW + SideW + 2, TitleH, 940 - FrameW * 2 - SideW - 2, 620 - TitleH - FrameW);

        private const int WM_NCHITTEST = 0x84;
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private Bitmap _backdrop;
        private readonly string _baseTitle = "SpeedMod Launcher — Hearthstone";

        // Sidebar & title bar
        private readonly SkinPanel _sidebarPanel = new SkinPanel();
        private readonly Label _subtitleLabel = new Label();
        private readonly RoundButton[] _navButtons = new RoundButton[4];
        private readonly StatusPill _gameRunningPill = new StatusPill();
        private readonly RoundButton _appUpdateButton = new RoundButton();
        private readonly RoundButton _langButton = new RoundButton();
        private readonly RoundButton _refreshButton = new RoundButton();
        private readonly RoundButton _minimizeButton = new RoundButton();
        private readonly RoundButton _closeButton = new RoundButton();

        private readonly Label _pageTitleLabel = new Label();
        private readonly StatusPill _headerSpeedBadge = new StatusPill();
        private readonly RoundButton _headerReconnectButton = new RoundButton();

        private readonly SkinPanel[] _pages = new SkinPanel[4];
        private int _activePage;

        // Page 0: Overview
        private readonly DarkCard _statusCard = new DarkCard();
        private readonly DarkTextBoxHost _gamePathHost = new DarkTextBoxHost();
        private readonly RoundButton _browseButton = new RoundButton();
        private readonly RoundButton _openFolderButton = new RoundButton();
        private readonly Panel _statusDot = new Panel();
        private readonly Label _statusTitle = new Label();
        private readonly Label _statusDetail = new Label();
        private readonly Label _cascOverviewLabel = new Label();
        private readonly Label _bgOverviewLabel = new Label();

        private readonly RoundButton _launchButton = new RoundButton();
        private readonly RoundButton _installButton = new RoundButton();
        private readonly RoundButton _restoreButton = new RoundButton();
        private readonly DarkToggle _closeOnLaunchToggle = new DarkToggle();

        private readonly DarkCard _speedCard = new DarkCard();
        private readonly RoundButton _minusButton = new RoundButton();
        private readonly DarkSlider _speedSlider = new DarkSlider();
        private readonly RoundButton _plusButton = new RoundButton();
        private readonly StatusPill _speedReadout = new StatusPill();
        private readonly RoundButton _reconnectButton = new RoundButton();
        private readonly Label _presetLabel = new Label();
        private readonly RoundButton[] _presetButtons = new RoundButton[5];
        private static readonly float[] PresetValues = new float[] { 1f, 2f, 3f, 5f, -1f };
        private readonly DarkToggle _autoSpeedToggle = new DarkToggle();
        private readonly Label _autoPhaseHint = new Label();
        private readonly Label _autoMenuLabel = new Label();
        private readonly DarkStepper _autoMenuStepper = new DarkStepper();
        private readonly Label _autoShopLabel = new Label();
        private readonly DarkStepper _autoShopStepper = new DarkStepper();
        private readonly Label _autoCombatLabel = new Label();
        private readonly DarkStepper _autoCombatStepper = new DarkStepper();
        private readonly Label _autoRampLabel = new Label();
        private readonly DarkStepper _autoRampStepper = new DarkStepper();
        private readonly Label _quickSpeedHint = new Label();
        private readonly DarkProgressBar _overviewProgress = new DarkProgressBar();

        // Page 1: Overlay & Hotkeys
        private readonly DarkCard _overlayCard = new DarkCard();
        private readonly DarkToggle _showOverlayToggle = new DarkToggle();
        private readonly DarkToggle _showBgHelperToggle = new DarkToggle();
        private readonly DarkToggle _showStatusToggle = new DarkToggle();
        private readonly DarkToggle _showOpponentMemoryToggle = new DarkToggle();
        private readonly DarkToggle _showPingOverlayToggle = new DarkToggle();
        private readonly DarkToggle _lockOverlayToggle = new DarkToggle();
        private readonly Label _scaleLabel = new Label();
        private readonly DarkSlider _scaleSlider = new DarkSlider();
        private readonly Label _scaleValueLabel = new Label();
        private readonly Label _opacityLabel = new Label();
        private readonly DarkSlider _opacitySlider = new DarkSlider();
        private readonly Label _opacityValueLabel = new Label();
        private readonly Label _stepLabel = new Label();
        private readonly DarkStepper _stepStepper = new DarkStepper();
        private readonly Label _maxLabel = new Label();
        private readonly DarkStepper _maxStepper = new DarkStepper();
        private readonly RoundButton _resetOverlayPosButton = new RoundButton();
        private readonly DarkToggle _minimizeToTrayToggle = new DarkToggle();

        private readonly DarkCard _hotkeysCard = new DarkCard();
        private readonly Label[] _keyLabels = new Label[6];
        private readonly DarkComboBox _keyDown = new DarkComboBox();
        private readonly DarkComboBox _keyUp = new DarkComboBox();
        private readonly DarkComboBox _keyReset = new DarkComboBox();
        private readonly DarkComboBox _keyMax = new DarkComboBox();
        private readonly DarkComboBox _keyReconnect = new DarkComboBox();
        private readonly DarkComboBox _keyBgPanel = new DarkComboBox();
        private readonly Label _settingsHint = new Label();
        private readonly RoundButton _defaultsButton = new RoundButton();
        private readonly RoundButton _saveSettingsButton = new RoundButton();

        // Page 2: Embedded BG Reference
        private readonly DarkCard _bgTopCard = new DarkCard();
        private readonly Label _bgSummaryLabel = new Label();
        private readonly RoundButton _openBgBrowserButton = new RoundButton();
        private readonly RoundButton _updateBgButton = new RoundButton();
        private readonly DarkProgressBar _bgProgressBar = new DarkProgressBar();
        private readonly RoundButton[] _bgTabButtons = new RoundButton[5];
        private readonly DarkTextBoxHost _bgSearchHost = new DarkTextBoxHost();
        private readonly DarkCard _bgListCard = new DarkCard();
        private readonly ListBox _bgListBox = new ListBox();
        private readonly DarkCard _bgDetailCard = new DarkCard();
        private readonly Label _bgDetailTitle = new Label();
        private readonly Label _bgDetailSub = new Label();
        private readonly DarkTextBoxHost _bgDetailBodyHost = new DarkTextBoxHost();
        private int _bgActiveTab;
        private readonly List<object> _bgFilteredItems = new List<object>();
        private readonly Dictionary<int, string> _bgCardNameByDbf = new Dictionary<int, string>();

        // Page 3: Diagnostics
        private readonly DarkCard _cascCard = new DarkCard();
        private readonly Label _cascSummaryLabel = new Label();
        private readonly RoundButton _checkCascButton = new RoundButton();
        private readonly RoundButton _recoverCascButton = new RoundButton();
        private readonly DarkCard _logCard = new DarkCard();
        private readonly RoundButton _playerLogButton = new RoundButton();
        private readonly RoundButton _copyLogButton = new RoundButton();
        private readonly RoundButton _clearLogButton = new RoundButton();
        private readonly DarkProgressBar _progressBar = new DarkProgressBar();
        private readonly DarkTextBoxHost _logHost = new DarkTextBoxHost();

        // Tray & state
        private NotifyIcon _trayIcon;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayOpenItem;
        private ToolStripMenuItem _trayResetSpeedItem;
        private ToolStripMenuItem _trayMaxSpeedItem;
        private ToolStripMenuItem _trayReconnectItem;
        private ToolStripMenuItem _trayExitItem;

        private readonly ToolTip _toolTip = new ToolTip();
        private readonly System.Windows.Forms.Timer _pollTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _saveFlashTimer = new System.Windows.Forms.Timer();

        private string _resolvedGame;
        private InstallStatus _lastStatus;
        private CascDumpReport _cascReport;
        private OnlineBuildInfo _onlineInfo;
        private BgDatabase _bgDb;
        private BgHistoryData _bgHistory;
        private SpeedConfig _config;
        private Color _statusDotColor = Theme.TextMuted;

        private bool _loadingUi;
        private bool _busy;
        private bool _dirty;
        private bool _bgUpdating;
        private bool _checkingAppUpdate;
        private bool _selfUpdating;
        private bool _lastGameRunning;
        private DateTime _lastConfigStamp = DateTime.MinValue;
        private float _rememberedSpeed = 3f;
        private DateTime _reconnectCooldownUntil = DateTime.UtcNow.AddSeconds(-10);
        private int _cascCheckSeq;
        private UpdateCheckResult _pendingAppUpdate;
        private string _lastSyncedConfigLang;

        private static readonly KeyChoiceItem[] KeyChoices = BuildKeyChoices();

        public MainForm()
        {
            Loc.SetLanguage(InstallerCore.LoadLauncherPref("Language", "auto"));

            Text = _baseTitle;
            Font = new Font("Segoe UI", 9f);
            BackColor = Theme.Bg;
            ForeColor = Theme.TextPrimary;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            ShowInTaskbar = true;

            Icon icon = LoadAppIcon();
            if (icon != null)
            {
                Icon = icon;
            }

            ClientSize = new Size(940, 620);
            MinimumSize = Size;
            MaximumSize = Size;
            StartPosition = FormStartPosition.CenterScreen;

            BuildUi(icon);
            SetupTray(icon);
            SelectPage(0);
            ApplyLocalization();
            ApplyDefaults();
            SetupTimers();
            DetectGame();
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                using (Stream stream = EmbeddedAssets.Open(EmbeddedAssets.IconResource))
                {
                    return stream == null ? null : new Icon(stream);
                }
            }
            catch
            {
                return null;
            }
        }

        private static KeyChoiceItem[] BuildKeyChoices()
        {
            return new KeyChoiceItem[]
            {
                new KeyChoiceItem("None", "None"),
                new KeyChoiceItem("F1", "F1"),
                new KeyChoiceItem("F2", "F2"),
                new KeyChoiceItem("F3", "F3"),
                new KeyChoiceItem("F4", "F4"),
                new KeyChoiceItem("F5", "F5"),
                new KeyChoiceItem("F6", "F6"),
                new KeyChoiceItem("F7", "F7"),
                new KeyChoiceItem("F8", "F8"),
                new KeyChoiceItem("F9", "F9"),
                new KeyChoiceItem("F10", "F10"),
                new KeyChoiceItem("F11", "F11"),
                new KeyChoiceItem("F12", "F12"),
                new KeyChoiceItem("Insert", "Insert"),
                new KeyChoiceItem("Delete", "Delete"),
                new KeyChoiceItem("Home", "Home"),
                new KeyChoiceItem("End", "End"),
                new KeyChoiceItem("PageUp", "PageUp"),
                new KeyChoiceItem("PageDown", "PageDown"),
                new KeyChoiceItem("BackQuote", "BackQuote (~)"),
                new KeyChoiceItem("Tab", "Tab"),
                new KeyChoiceItem("CapsLock", "CapsLock"),
                new KeyChoiceItem("Minus", "Minus (-)"),
                new KeyChoiceItem("Equals", "Equals (=)"),
                new KeyChoiceItem("LeftBracket", "LeftBracket ([)"),
                new KeyChoiceItem("RightBracket", "RightBracket (])"),
                new KeyChoiceItem("Semicolon", "Semicolon (;)"),
                new KeyChoiceItem("KeypadPlus", "KeypadPlus (Num +)"),
                new KeyChoiceItem("KeypadMinus", "KeypadMinus (Num -)"),
                new KeyChoiceItem("Keypad0", "Keypad0 (Num 0)"),
                new KeyChoiceItem("Keypad1", "Keypad1 (Num 1)"),
                new KeyChoiceItem("Keypad2", "Keypad2 (Num 2)"),
                new KeyChoiceItem("Keypad3", "Keypad3 (Num 3)"),
                new KeyChoiceItem("Keypad4", "Keypad4 (Num 4)"),
                new KeyChoiceItem("Keypad5", "Keypad5 (Num 5)"),
                new KeyChoiceItem("Keypad6", "Keypad6 (Num 6)"),
                new KeyChoiceItem("Keypad7", "Keypad7 (Num 7)"),
                new KeyChoiceItem("Keypad8", "Keypad8 (Num 8)"),
                new KeyChoiceItem("Keypad9", "Keypad9 (Num 9)")
            };
        }

        // ------------------------------------------------------------------ UI construction

        private void BuildUi(Icon appIcon)
        {
            _toolTip.AutoPopDelay = 9000;
            _toolTip.InitialDelay = 400;
            _toolTip.ReshowDelay = 200;
            Skin.StyleToolTip(_toolTip);

            BuildTitleBar();
            BuildSidebar();

            for (int i = 0; i < 4; i++)
            {
                SkinPanel page = new SkinPanel();
                page.Location = ContentRect.Location;
                page.Size = ContentRect.Size;
                page.Visible = (i == 0);
                Controls.Add(page);
                _pages[i] = page;
            }

            BuildOverviewPage(_pages[0]);
            BuildOverlayKeysPage(_pages[1]);
            BuildBgReferencePage(_pages[2]);
            BuildDiagnosticsPage(_pages[3]);

            AcceptButton = null;
        }

        // ------------------------------------------------------------------ borderless frame

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;     // CS_DROPSHADOW
                cp.Style |= 0x20000;          // WS_MINIMIZEBOX: taskbar click minimizes/restores the borderless window
                cp.Style &= ~0x10000;         // no WS_MAXIMIZEBOX: double-click on the title bar must not maximize
                cp.ExStyle |= 0x02000000;     // WS_EX_COMPOSITED: flicker-free tab switches over transparent children
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST && m.Result == (IntPtr)HTCLIENT)
            {
                long lp = m.LParam.ToInt64();
                Point p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
                if (p.Y >= 0 && p.Y < TitleH - 4)
                {
                    m.Result = (IntPtr)HTCAPTION;
                }
            }
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left)
            {
                return;
            }
            try
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
            }
            catch
            {
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (_backdrop == null)
            {
                _backdrop = BuildBackdrop();
            }
            Rectangle r = Rectangle.Intersect(e.ClipRectangle, new Rectangle(0, 0, _backdrop.Width, _backdrop.Height));
            if (r.Width <= 0 || r.Height <= 0)
            {
                return;
            }
            Graphics g = e.Graphics;
            InterpolationMode im = g.InterpolationMode;
            PixelOffsetMode pm = g.PixelOffsetMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(_backdrop, r, r, GraphicsUnit.Pixel);
            g.InterpolationMode = im;
            g.PixelOffsetMode = pm;
        }

        private static void DrawGoldRect(Graphics g, RectangleF r, float width)
        {
            using (Pen dark = new Pen(Color.FromArgb(230, 20, 11, 5), width + 2f))
            {
                g.DrawRectangle(dark, r.X, r.Y, r.Width, r.Height);
            }
            using (LinearGradientBrush gb = new LinearGradientBrush(RectangleF.Inflate(r, 2f, 2f),
                Color.FromArgb(255, 226, 140), Color.FromArgb(150, 96, 30), 90f))
            using (Pen gp = new Pen(gb, width))
            {
                g.DrawRectangle(gp, r.X, r.Y, r.Width, r.Height);
            }
        }

        /// <summary>Static window art: walnut frame and title bar, sidebar, uniform content background, gold trim, corners, crest and brand.</summary>
        private Bitmap BuildBackdrop()
        {
            int w = 940;
            int h = 620;
            Bitmap bmp = Skin.NewBitmap(w, h);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                Skin.HighQuality(g);
                Rectangle full = new Rectangle(0, 0, w, h);

                // 1. carved walnut everywhere (frame, title bar, sidebar)
                Bitmap wood = Skin.Raw("bg_wood.jpg");
                if (wood != null)
                {
                    using (TextureBrush tb = new TextureBrush(wood, WrapMode.TileFlipXY))
                    {
                        tb.ScaleTransform(0.6f, 0.6f);
                        g.FillRectangle(tb, full);
                    }
                }
                else
                {
                    Skin.PaintProcWood(g, full);
                }

                // 2. title bar: lit top edge, darker toward the trim
                Rectangle title = new Rectangle(0, 0, w, TitleH);
                using (LinearGradientBrush tb = new LinearGradientBrush(title, Color.FromArgb(10, 255, 220, 160), Color.FromArgb(90, 0, 0, 0), 90f))
                {
                    g.FillRectangle(tb, title);
                }

                // 3. sidebar: recessed, slightly darker walnut
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(70, 0, 0, 0)))
                {
                    g.FillRectangle(sb, SideRect);
                }
                Skin.InnerShadow(g, SideRect, 8, 170);
                Skin.DrawSwirlEmblem(g, SideRect.X + SideRect.Width * 0.5f, SideRect.Y + 322f, 46f);

                // 4. ONE uniform content background
                Bitmap content = Skin.Cover("bg_content.jpg", ContentRect.Width, ContentRect.Height);
                if (content != null)
                {
                    Skin.Blit(g, content, ContentRect.X, ContentRect.Y);
                }
                else
                {
                    Skin.PaintProcContent(g, ContentRect);
                }
                Skin.InnerShadow(g, ContentRect, 12, 190);

                // 5. gold trim
                DrawGoldRect(g, new RectangleF(1.5f, 1.5f, w - 4f, h - 4f), 2f);
                DrawGoldRect(g, new RectangleF(SideRect.X - 1f, SideRect.Y - 1f, SideRect.Width + 1f, SideRect.Height + 1f), 1.4f);
                DrawGoldRect(g, new RectangleF(ContentRect.X - 1f, ContentRect.Y - 1f, ContentRect.Width + 1f, ContentRect.Height + 1f), 1.6f);

                // 6. ornate corners (asset is the top-left corner; mirrored for the others)
                int cs = 64;
                Skin.Blit(g, Skin.Corner(cs, 0), 0, 0);
                Skin.Blit(g, Skin.Corner(cs, 1), w - cs, 0);
                Skin.Blit(g, Skin.Corner(cs, 2), 0, h - cs);
                Skin.Blit(g, Skin.Corner(cs, 3), w - cs, h - cs);

                // 7. centered crest
                Bitmap crest = Skin.Scaled("title_crest.png", 100, 60);
                if (crest != null)
                {
                    Skin.Blit(g, crest, (w - 100) / 2, -2);
                }
                else
                {
                    float cx = w * 0.5f;
                    Skin.DrawStar(g, cx, 26f, 24f, Theme.Gold);
                    using (SolidBrush gem = new SolidBrush(Color.FromArgb(40, 150, 200)))
                    {
                        g.FillEllipse(gem, cx - 11f, 15f, 22f, 22f);
                    }
                }

                // 8. logo + brand + version plaque
                Bitmap logo = Skin.Scaled("logo.png", 52, 52);
                if (logo != null)
                {
                    Skin.Blit(g, logo, 9, 2);
                }
                else
                {
                    Skin.DrawLogoFallback(g, new RectangleF(10f, 3f, 50f, 50f));
                }
                RectangleF brand = Skin.TextPath(g, "SpeedMod", 30f, new RectangleF(68f, 7f, 170f, 27f),
                    Color.FromArgb(255, 242, 196), Color.FromArgb(222, 156, 56), Color.FromArgb(44, 22, 6), 3f, -1);
                int vx = (int)Math.Ceiling(brand.Right) + 10;
                if (brand.Width <= 0f)
                {
                    vx = 200;
                }
                string ver = "v" + InstallerCore.AppVersion;
                Font vf = Skin.Serif(8.75f);
                int vw = Skin.Measure(g, ver, vf).Width + 22;
                Skin.Blit(g, Skin.Plate(PlateKind.Bronze, 0, vw, 22, 0), vx, 11);
                Skin.ShadowText(g, ver, vf, new Rectangle(vx, 11, vw, 22), Theme.GoldBright, Skin.TextShadow,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            return bmp;
        }

        private void BuildTitleBar()
        {
            _subtitleLabel.Text = "Хроно-мод Hearthstone";
            _subtitleLabel.Font = new Font("Segoe UI", 8f);
            _subtitleLabel.ForeColor = Color.FromArgb(214, 190, 150);
            _subtitleLabel.BackColor = Color.Transparent;
            _subtitleLabel.UseMnemonic = false;
            _subtitleLabel.AutoEllipsis = true;
            _subtitleLabel.Location = new Point(70, 35);
            _subtitleLabel.Size = new Size(200, 16);
            _subtitleLabel.MouseDown += DragWindow;
            Controls.Add(_subtitleLabel);

            // Page title is shown as the window caption (taskbar / Alt+Tab) and as nav tooltips.
            _pageTitleLabel.Visible = false;

            int right = ClientSize.Width - FrameW - 6;

            _closeButton.Style = ButtonStyle.IconCompact;
            _closeButton.IconKind = IconKind.Close;
            _closeButton.Size = new Size(34, 34);
            _closeButton.Location = new Point(right - 34, 10);
            _closeButton.TabStop = false;
            _closeButton.Click += delegate { Close(); };
            Controls.Add(_closeButton);

            _minimizeButton.Style = ButtonStyle.IconCompact;
            _minimizeButton.IconKind = IconKind.Minimize;
            _minimizeButton.Size = new Size(34, 34);
            _minimizeButton.Location = new Point(right - 34 - 6 - 34, 10);
            _minimizeButton.TabStop = false;
            _minimizeButton.Click += delegate { WindowState = FormWindowState.Minimized; };
            Controls.Add(_minimizeButton);

            _headerReconnectButton.Text = "Реконнект";
            _headerReconnectButton.IconKind = IconKind.Reconnect;
            _headerReconnectButton.Style = ButtonStyle.PrimaryBlue;
            _headerReconnectButton.Font = new Font("Segoe UI Semibold", 9.25f);
            _headerReconnectButton.Size = new Size(128, 30);
            _headerReconnectButton.Location = new Point(_minimizeButton.Left - 12 - 128, 12);
            _headerReconnectButton.Click += delegate { DoLauncherReconnect(); };
            Controls.Add(_headerReconnectButton);

            _headerSpeedBadge.Text = "x3";
            _headerSpeedBadge.ShowDot = false;
            _headerSpeedBadge.Look = PillLook.GoldPlate;
            _headerSpeedBadge.FillColor = Theme.GoldBg;
            _headerSpeedBadge.BorderColor = Theme.GoldBorder;
            _headerSpeedBadge.ForeColor = Theme.GoldBright;
            _headerSpeedBadge.Font = new Font("Segoe UI Semibold", 10f);
            _headerSpeedBadge.Size = new Size(64, 30);
            _headerSpeedBadge.Location = new Point(_headerReconnectButton.Left - 8 - 64, 12);
            _headerSpeedBadge.Cursor = Cursors.Hand;
            _headerSpeedBadge.Click += delegate { ToggleSpeedFromLauncher(); };
            Controls.Add(_headerSpeedBadge);
        }

        private void BuildSidebar()
        {
            _sidebarPanel.Location = SideRect.Location;
            _sidebarPanel.Size = SideRect.Size;
            Controls.Add(_sidebarPanel);

            string[] navIcons = new string[] { "nav_overview.png", "nav_overlay.png", "nav_bgref.png", "nav_diag.png" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                RoundButton nav = new RoundButton();
                nav.Style = i == 0 ? ButtonStyle.NavActive : ButtonStyle.NavItem;
                nav.NavIconFile = navIcons[i];
                nav.NavIconIndex = i;
                nav.Font = new Font("Segoe UI Semibold", 10.75f);
                nav.Size = new Size(SideW - 14, 48);
                nav.Location = new Point(7, 14 + i * 56);
                nav.Click += delegate { SelectPage(idx); };
                _sidebarPanel.Controls.Add(nav);
                _navButtons[i] = nav;
            }

            int sh = _sidebarPanel.Height;
            int fw = SideW - 24;

            _appUpdateButton.Text = "Update";
            _appUpdateButton.Style = ButtonStyle.GoldAccent;
            _appUpdateButton.Font = new Font("Segoe UI Semibold", 9.5f);
            _appUpdateButton.Size = new Size(fw, 32);
            _appUpdateButton.Location = new Point(12, sh - 132);
            _appUpdateButton.Visible = false;
            _appUpdateButton.Click += delegate { DoSelfUpdateFromGitHub(); };
            _sidebarPanel.Controls.Add(_appUpdateButton);

            _gameRunningPill.Size = new Size(fw, 30);
            _gameRunningPill.Location = new Point(12, sh - 92);
            _gameRunningPill.Text = "Игра не запущена";
            _sidebarPanel.Controls.Add(_gameRunningPill);

            _langButton.Text = FormatLanguageButtonText();
            _langButton.Style = ButtonStyle.Subtle;
            _langButton.Font = new Font("Segoe UI Semibold", 9.5f);
            _langButton.Size = new Size(fw - 34 - 8, 32);
            _langButton.Location = new Point(12, sh - 51);
            _langButton.Click += delegate { CycleLanguage(); };
            _sidebarPanel.Controls.Add(_langButton);

            // Refresh is a round gem (glyph + tooltip), like the concept's footer gems.
            _refreshButton.Text = "Обновить";
            _refreshButton.IconKind = IconKind.Refresh;
            _refreshButton.Style = ButtonStyle.IconCompact;
            _refreshButton.Size = new Size(34, 34);
            _refreshButton.Location = new Point(12 + fw - 34, sh - 52);
            _refreshButton.Click += delegate { RefreshAllWithCasc(); };
            _sidebarPanel.Controls.Add(_refreshButton);
        }

        private static Label MakeLabel(Control parent, int x, int y, int w, int h, float size, Color color, bool ellipsis)
        {
            Label l = new Label();
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.Font = new Font("Segoe UI", size);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.UseMnemonic = false;
            l.AutoEllipsis = ellipsis;
            parent.Controls.Add(l);
            return l;
        }

        private static void StyleLabel(Label l, Control parent, int x, int y, int w, int h, float size, Color color)
        {
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.Font = new Font("Segoe UI", size);
            l.ForeColor = color;
            l.BackColor = Color.Transparent;
            l.UseMnemonic = false;
            l.AutoEllipsis = true;
            parent.Controls.Add(l);
        }

        private void BuildOverviewPage(Panel page)
        {
            int margin = 12;
            int cardW = page.Width - margin * 2;

            // Card 1: Game folder & status
            _statusCard.Location = new Point(margin, 4);
            _statusCard.Size = new Size(cardW, 172);
            page.Controls.Add(_statusCard);

            int folderW = 104;
            int browseW = 112;
            int browseX = cardW - 16 - folderW - 8 - browseW;
            _gamePathHost.Location = new Point(16, 40);
            _gamePathHost.Size = new Size(browseX - 8 - 16, 30);
            _gamePathHost.InnerBox.ReadOnly = true;
            _gamePathHost.InnerBox.TabStop = false;
            _gamePathHost.InnerBox.Font = new Font("Segoe UI", 9.5f);
            _statusCard.Controls.Add(_gamePathHost);

            _browseButton.Style = ButtonStyle.Secondary;
            _browseButton.Font = new Font("Segoe UI Semibold", 9.5f);
            _browseButton.Size = new Size(browseW, 30);
            _browseButton.Location = new Point(browseX, 40);
            _browseButton.Click += delegate { BrowseGame(); };
            _statusCard.Controls.Add(_browseButton);

            _openFolderButton.IconKind = IconKind.Folder;
            _openFolderButton.Style = ButtonStyle.Subtle;
            _openFolderButton.Font = new Font("Segoe UI Semibold", 9.5f);
            _openFolderButton.Size = new Size(folderW, 30);
            _openFolderButton.Location = new Point(cardW - 16 - folderW, 40);
            _openFolderButton.Click += delegate { OpenManagedFolder(); };
            _statusCard.Controls.Add(_openFolderButton);

            _statusDot.Location = new Point(17, 82);
            _statusDot.Size = new Size(18, 18);
            _statusDot.BackColor = Color.Transparent;
            _statusDot.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(80, _statusDotColor)))
                {
                    g.FillEllipse(glow, 0, 0, 17, 17);
                }
                using (GraphicsPath p = new GraphicsPath())
                {
                    RectangleF r = new RectangleF(3f, 3f, 11f, 11f);
                    p.AddEllipse(r);
                    using (PathGradientBrush pb = new PathGradientBrush(p))
                    {
                        pb.CenterColor = Theme.Shade(_statusDotColor, 0.6f);
                        pb.SurroundColors = new Color[] { Theme.Shade(_statusDotColor, -0.15f) };
                        pb.CenterPoint = new PointF(7.5f, 7f);
                        g.FillPath(pb, p);
                    }
                    using (Pen rim = new Pen(Color.FromArgb(220, 214, 168, 92), 1f))
                    {
                        g.DrawPath(rim, p);
                    }
                }
            };
            _statusCard.Controls.Add(_statusDot);

            _statusTitle.Location = new Point(40, 79);
            _statusTitle.AutoSize = true;
            _statusTitle.UseMnemonic = false;
            _statusTitle.Font = new Font("Segoe UI Semibold", 10.5f);
            _statusTitle.BackColor = Color.Transparent;
            _statusTitle.ForeColor = Theme.TextPrimary;
            _statusCard.Controls.Add(_statusTitle);

            StyleLabel(_statusDetail, _statusCard, 40, 101, cardW - 56, 18, 8.75f, Theme.TextMuted);
            StyleLabel(_cascOverviewLabel, _statusCard, 18, 123, cardW - 36, 18, 8.5f, Theme.TextMuted);
            StyleLabel(_bgOverviewLabel, _statusCard, 18, 143, cardW - 36, 18, 8.5f, Theme.TextMuted);

            // Card 2: Speed control + quick preset chips + smart phase auto-speed
            _speedCard.GoldHeaderAccent = true;
            _speedCard.Location = new Point(margin, 184);
            _speedCard.Size = new Size(cardW, 238);
            _speedCard.DividerY = 135;
            page.Controls.Add(_speedCard);

            int medD = 88;
            int medX = cardW - 14 - medD;
            int plusX = medX - 12 - 34;

            _minusButton.IconKind = IconKind.Minus;
            _minusButton.Style = ButtonStyle.IconCompact;
            _minusButton.Location = new Point(16, 46);
            _minusButton.Size = new Size(34, 34);
            _minusButton.Click += delegate { AdjustSpeedBy(-(float)_stepStepper.Value); };
            _speedCard.Controls.Add(_minusButton);

            _speedSlider.MinValue = 1f;
            _speedSlider.MaxValue = 10f;
            _speedSlider.StepSize = 0.25f;
            _speedSlider.Location = new Point(56, 45);
            _speedSlider.Size = new Size(plusX - 6 - 56, 36);
            _speedSlider.ValueChanged += delegate { SliderChanged(); };
            _speedSlider.DragCompleted += delegate { ApplyQuickControlChange(); };
            _speedCard.Controls.Add(_speedSlider);

            _plusButton.IconKind = IconKind.Plus;
            _plusButton.Style = ButtonStyle.IconCompact;
            _plusButton.Location = new Point(plusX, 46);
            _plusButton.Size = new Size(34, 34);
            _plusButton.Click += delegate { AdjustSpeedBy((float)_stepStepper.Value); };
            _speedCard.Controls.Add(_plusButton);

            _speedReadout.Text = "x3";
            _speedReadout.ShowDot = false;
            _speedReadout.Look = PillLook.Medallion;
            _speedReadout.FillColor = Theme.InputBg;
            _speedReadout.BorderColor = Theme.GoldBorder;
            _speedReadout.Font = new Font("Segoe UI Semibold", 11.5f);
            _speedReadout.ForeColor = Theme.GoldBright;
            _speedReadout.Cursor = Cursors.Hand;
            _speedReadout.Location = new Point(medX, 34);
            _speedReadout.Size = new Size(medD, medD);
            _speedReadout.Click += delegate { ToggleSpeedFromLauncher(); };
            _speedCard.Controls.Add(_speedReadout);

            StyleLabel(_presetLabel, _speedCard, 16, 97, 78, 20, 9f, Theme.TextMuted);
            _presetLabel.AutoEllipsis = false;

            string[] pLabels = new string[] { "x1", "x2", "x3", "x5", "MAX" };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                RoundButton pb = new RoundButton();
                pb.Text = pLabels[i];
                pb.Style = ButtonStyle.Subtle;
                pb.Font = new Font("Segoe UI Semibold", 11f);
                pb.Size = new Size(64, 32);
                pb.Location = new Point(96 + i * 72, 91);
                pb.Click += delegate
                {
                    float target = PresetValues[idx] < 0f ? (float)_maxStepper.Value : Math.Min((float)_maxStepper.Value, PresetValues[idx]);
                    SetSpeedDirect(target);
                };
                _speedCard.Controls.Add(pb);
                _presetButtons[i] = pb;
            }

            _reconnectButton.IconKind = IconKind.Reconnect;
            _reconnectButton.Style = ButtonStyle.PrimaryBlue;
            _reconnectButton.Font = new Font("Segoe UI Semibold", 9.25f);
            _reconnectButton.Location = new Point(96 + 5 * 72 + 4, 91);
            _reconnectButton.Size = new Size(medX - 8 - (96 + 5 * 72 + 4), 32);
            _reconnectButton.Click += delegate { DoLauncherReconnect(); };
            _speedCard.Controls.Add(_reconnectButton);

            _autoSpeedToggle.Location = new Point(16, 146);
            _autoSpeedToggle.Size = new Size(258, 24);
            _autoSpeedToggle.CheckedChanged += delegate
            {
                UpdateAutoSpeedControlsState();
                ApplyQuickControlChange();
            };
            _speedCard.Controls.Add(_autoSpeedToggle);

            StyleLabel(_autoPhaseHint, _speedCard, 280, 149, cardW - 296, 18, 8.25f, Theme.TextMuted);

            AddAutoSpeedControl(_autoMenuLabel, _autoMenuStepper, 16, 46, 64, 78, 178, 1m, 10m, 0.5m, 1);
            AddAutoSpeedControl(_autoShopLabel, _autoShopStepper, 152, 58, 212, 78, 178, 1m, 10m, 0.5m, 1);
            AddAutoSpeedControl(_autoCombatLabel, _autoCombatStepper, 302, 54, 358, 78, 178, 1m, 10m, 0.5m, 1);
            AddAutoSpeedControl(_autoRampLabel, _autoRampStepper, 450, 118, 570, 86, 178, 0m, 60m, 5m, 0);

            StyleLabel(_quickSpeedHint, _speedCard, 16, 210, cardW - 32, 20, 8.5f, Theme.TextMuted);

            // Primary actions row: hero PLAY + mod actions
            int actY = 430;
            _launchButton.Style = ButtonStyle.Play;
            _launchButton.Location = new Point(margin - 4, actY);
            _launchButton.Size = new Size(254, 110);
            _launchButton.Click += delegate { DoLaunch(); };
            page.Controls.Add(_launchButton);

            int sideX = margin + 262;
            int sideW = page.Width - margin - sideX;
            int btnW = (sideW - 12) / 2;
            _installButton.Style = ButtonStyle.PrimaryBlue;
            _installButton.Font = new Font("Segoe UI Semibold", 11.5f);
            _installButton.Location = new Point(sideX, actY + 14);
            _installButton.Size = new Size(btnW, 42);
            _installButton.Click += delegate { DoInstall(); };
            page.Controls.Add(_installButton);

            _restoreButton.Style = ButtonStyle.Danger;
            _restoreButton.Font = new Font("Segoe UI Semibold", 11.5f);
            _restoreButton.Location = new Point(sideX + btnW + 12, actY + 14);
            _restoreButton.Size = new Size(sideW - btnW - 12, 42);
            _restoreButton.Click += delegate { DoRestore(); };
            page.Controls.Add(_restoreButton);

            _closeOnLaunchToggle.Size = new Size(sideW, 24);
            _closeOnLaunchToggle.Location = new Point(sideX + 2, actY + 70);
            bool closePref = !string.Equals(InstallerCore.LoadLauncherPref("CloseOnLaunch", "true"), "false", StringComparison.OrdinalIgnoreCase);
            _closeOnLaunchToggle.SetCheckedSilent(closePref);
            _closeOnLaunchToggle.CheckedChanged += delegate
            {
                InstallerCore.SaveLauncherPref("CloseOnLaunch", _closeOnLaunchToggle.Checked ? "true" : "false");
            };
            page.Controls.Add(_closeOnLaunchToggle);

            _overviewProgress.Location = new Point(sideX, actY + 104);
            _overviewProgress.Size = new Size(sideW, 6);
            page.Controls.Add(_overviewProgress);
        }

        private void AddAutoSpeedControl(Label lbl, DarkStepper st, int lx, int lw, int sx, int sw, int y, decimal min, decimal max, decimal inc, int dec)
        {
            StyleLabel(lbl, _speedCard, lx, y + 5, lw, 18, 8.75f, Theme.TextMuted);

            st.MinValue = min;
            st.MaxValue = max;
            st.Increment = inc;
            st.DecimalPlaces = dec;
            st.Location = new Point(sx, y);
            st.Size = new Size(sw, 28);
            st.ValueChanged += delegate { ApplyQuickControlChange(); };
            _speedCard.Controls.Add(st);
        }

        private void UpdateAutoSpeedControlsState()
        {
            bool on = _autoSpeedToggle.Checked;
            _autoPhaseHint.ForeColor = on ? Theme.TealHover : Theme.TextMuted;
            Color lblColor = on ? Theme.TextPrimary : Theme.TextMuted;
            _autoMenuLabel.ForeColor = lblColor;
            _autoShopLabel.ForeColor = lblColor;
            _autoCombatLabel.ForeColor = lblColor;
            _autoRampLabel.ForeColor = lblColor;
            UpdateSpeedReadoutStyle();
        }

        private void BuildOverlayKeysPage(Panel page)
        {
            int margin = 12;
            int cardW = page.Width - margin * 2;

            // Card 1: Overlay toggles, scale, opacity, steppers, tray & reset pos
            _overlayCard.GoldHeaderAccent = true;
            _overlayCard.Location = new Point(margin, 4);
            _overlayCard.Size = new Size(cardW, 264);
            _overlayCard.DividerY = 144;
            page.Controls.Add(_overlayCard);

            int col1X = 18;
            int col2X = 346;
            int colW = 320;

            DarkToggle[] grid = new DarkToggle[]
            {
                _showOverlayToggle, _showOpponentMemoryToggle,
                _showBgHelperToggle, _showPingOverlayToggle,
                _showStatusToggle, _lockOverlayToggle
            };
            for (int i = 0; i < grid.Length; i++)
            {
                grid[i].Location = new Point(i % 2 == 0 ? col1X : col2X, 44 + (i / 2) * 32);
                grid[i].Size = new Size(colW, 24);
                grid[i].CheckedChanged += delegate { ApplyQuickControlChange(); };
                _overlayCard.Controls.Add(grid[i]);
            }

            // Row 4: Overlay Scale & Opacity sliders
            StyleLabel(_scaleLabel, _overlayCard, 18, 164, 118, 20, 9f, Theme.TextMuted);

            _scaleSlider.MinValue = 0.75f;
            _scaleSlider.MaxValue = 1.40f;
            _scaleSlider.StepSize = 0.05f;
            _scaleSlider.Location = new Point(136, 157);
            _scaleSlider.Size = new Size(144, 32);
            _scaleSlider.ValueChanged += delegate
            {
                _scaleValueLabel.Text = Math.Round(_scaleSlider.Value * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
                if (!_loadingUi) MarkDirty();
            };
            _scaleSlider.DragCompleted += delegate { ApplyQuickControlChange(); };
            _overlayCard.Controls.Add(_scaleSlider);

            StyleLabel(_scaleValueLabel, _overlayCard, 282, 164, 50, 20, 9f, Theme.GoldBright);
            _scaleValueLabel.Font = new Font("Segoe UI Semibold", 9f);
            _scaleValueLabel.Text = "100%";

            StyleLabel(_opacityLabel, _overlayCard, 346, 164, 112, 20, 9f, Theme.TextMuted);

            _opacitySlider.MinValue = 0.35f;
            _opacitySlider.MaxValue = 1.00f;
            _opacitySlider.StepSize = 0.05f;
            _opacitySlider.Location = new Point(458, 157);
            _opacitySlider.Size = new Size(146, 32);
            _opacitySlider.ValueChanged += delegate
            {
                _opacityValueLabel.Text = Math.Round(_opacitySlider.Value * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
                if (!_loadingUi) MarkDirty();
            };
            _opacitySlider.DragCompleted += delegate { ApplyQuickControlChange(); };
            _overlayCard.Controls.Add(_opacitySlider);

            StyleLabel(_opacityValueLabel, _overlayCard, 606, 164, 50, 20, 9f, Theme.GoldBright);
            _opacityValueLabel.Font = new Font("Segoe UI Semibold", 9f);
            _opacityValueLabel.Text = "95%";

            // Row 5: Steppers, Reset Pos, Minimize to Tray
            int r5 = 212;
            StyleLabel(_stepLabel, _overlayCard, 18, r5 + 6, 44, 18, 9f, Theme.TextMuted);

            _stepStepper.MinValue = 0.25m;
            _stepStepper.MaxValue = 2.0m;
            _stepStepper.Increment = 0.25m;
            _stepStepper.DecimalPlaces = 2;
            _stepStepper.Location = new Point(62, r5);
            _stepStepper.Size = new Size(88, 28);
            _stepStepper.ValueChanged += delegate { MarkDirty(); };
            _overlayCard.Controls.Add(_stepStepper);

            StyleLabel(_maxLabel, _overlayCard, 158, r5 + 6, 70, 18, 9f, Theme.TextMuted);

            _maxStepper.MinValue = 2m;
            _maxStepper.MaxValue = 10m;
            _maxStepper.Increment = 1m;
            _maxStepper.DecimalPlaces = 0;
            _maxStepper.Location = new Point(228, r5);
            _maxStepper.Size = new Size(84, 28);
            _maxStepper.ValueChanged += delegate
            {
                _speedSlider.MaxValue = (float)_maxStepper.Value;
                bool prevLoading = _loadingUi;
                _loadingUi = true;
                try
                {
                    _autoMenuStepper.MaxValue = _maxStepper.Value;
                    _autoShopStepper.MaxValue = _maxStepper.Value;
                    _autoCombatStepper.MaxValue = _maxStepper.Value;
                }
                finally
                {
                    _loadingUi = prevLoading;
                }
                UpdateSpeedReadoutStyle();
                MarkDirty();
            };
            _overlayCard.Controls.Add(_maxStepper);

            _resetOverlayPosButton.Style = ButtonStyle.Subtle;
            _resetOverlayPosButton.Font = new Font("Segoe UI Semibold", 9.25f);
            _resetOverlayPosButton.Size = new Size(152, 30);
            _resetOverlayPosButton.Location = new Point(324, r5 - 1);
            _resetOverlayPosButton.Click += delegate { DoResetOverlayPositions(); };
            _overlayCard.Controls.Add(_resetOverlayPosButton);

            _minimizeToTrayToggle.Size = new Size(cardW - 12 - 488, 24);
            _minimizeToTrayToggle.Location = new Point(488, r5 + 2);
            bool trayPref = string.Equals(InstallerCore.LoadLauncherPref("MinimizeToTray", "false"), "true", StringComparison.OrdinalIgnoreCase);
            _minimizeToTrayToggle.SetCheckedSilent(trayPref);
            _minimizeToTrayToggle.CheckedChanged += delegate
            {
                InstallerCore.SaveLauncherPref("MinimizeToTray", _minimizeToTrayToggle.Checked ? "true" : "false");
                if (_trayIcon != null) _trayIcon.Visible = _minimizeToTrayToggle.Checked;
            };
            _overlayCard.Controls.Add(_minimizeToTrayToggle);

            // Card 2: Hotkeys (2 rows x 3 cols)
            _hotkeysCard.Location = new Point(margin, 278);
            _hotkeysCard.Size = new Size(cardW, 188);
            page.Controls.Add(_hotkeysCard);

            int keyW = 206;
            int keyGap = (cardW - 36 - keyW * 3) / 2;
            AddKeyColumn(_hotkeysCard, 0, _keyDown, 18, 44, keyW);
            AddKeyColumn(_hotkeysCard, 1, _keyUp, 18 + keyW + keyGap, 44, keyW);
            AddKeyColumn(_hotkeysCard, 2, _keyReset, 18 + (keyW + keyGap) * 2, 44, keyW);
            AddKeyColumn(_hotkeysCard, 3, _keyMax, 18, 112, keyW);
            AddKeyColumn(_hotkeysCard, 4, _keyReconnect, 18 + keyW + keyGap, 112, keyW);
            AddKeyColumn(_hotkeysCard, 5, _keyBgPanel, 18 + (keyW + keyGap) * 2, 112, keyW);

            // Footer: Hint + Defaults + Save
            int saveW = 190;
            int defW = 150;
            StyleLabel(_settingsHint, page, margin + 4, 478, cardW - saveW - defW - 28, 36, 8.75f, Theme.TextMuted);

            _defaultsButton.Style = ButtonStyle.Subtle;
            _defaultsButton.Font = new Font("Segoe UI Semibold", 10f);
            _defaultsButton.Location = new Point(page.Width - margin - saveW - 10 - defW, 478);
            _defaultsButton.Size = new Size(defW, 36);
            _defaultsButton.Click += delegate { ResetToDefaults(); };
            page.Controls.Add(_defaultsButton);

            _saveSettingsButton.Style = ButtonStyle.Secondary;
            _saveSettingsButton.Font = new Font("Segoe UI Semibold", 10f);
            _saveSettingsButton.Location = new Point(page.Width - margin - saveW, 478);
            _saveSettingsButton.Size = new Size(saveW, 36);
            _saveSettingsButton.Click += delegate { SaveSettings(false); };
            page.Controls.Add(_saveSettingsButton);
        }

        private void BuildBgReferencePage(Panel page)
        {
            int margin = 12;
            int cardW = page.Width - margin * 2;

            _bgTopCard.Location = new Point(margin, 4);
            _bgTopCard.Size = new Size(cardW, 92);
            page.Controls.Add(_bgTopCard);

            int btnW = 146;
            int updW = 178;
            StyleLabel(_bgSummaryLabel, _bgTopCard, 18, 37, cardW - 16 - updW - 8 - btnW - 26, 36, 8.75f, Theme.TextMuted);

            _openBgBrowserButton.Style = ButtonStyle.Subtle;
            _openBgBrowserButton.Font = new Font("Segoe UI Semibold", 9.25f);
            _openBgBrowserButton.Size = new Size(btnW, 30);
            _openBgBrowserButton.Location = new Point(cardW - 16 - updW - 8 - btnW, 38);
            _openBgBrowserButton.Click += delegate { OpenBgBrowser(); };
            _bgTopCard.Controls.Add(_openBgBrowserButton);

            _updateBgButton.IconKind = IconKind.Refresh;
            _updateBgButton.Style = ButtonStyle.GoldAccent;
            _updateBgButton.Font = new Font("Segoe UI Semibold", 9.25f);
            _updateBgButton.Size = new Size(updW, 30);
            _updateBgButton.Location = new Point(cardW - 16 - updW, 38);
            _updateBgButton.Click += delegate { DoUpdateBgDatabase(false); };
            _bgTopCard.Controls.Add(_updateBgButton);

            _bgProgressBar.Location = new Point(18, 75);
            _bgProgressBar.Size = new Size(cardW - 36, 6);
            _bgTopCard.Controls.Add(_bgProgressBar);

            // Category filter tabs + search
            int tabW = 100;
            int tabGap = 6;
            int tabY = 104;
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                RoundButton tb = new RoundButton();
                tb.Size = new Size(tabW, 32);
                tb.Location = new Point(margin + i * (tabW + tabGap), tabY);
                tb.Font = new Font("Segoe UI Semibold", 9.5f);
                tb.Style = (i == 0) ? ButtonStyle.PrimaryBlue : ButtonStyle.Subtle;
                tb.Click += delegate { SelectEmbeddedBgTab(idx); };
                page.Controls.Add(tb);
                _bgTabButtons[i] = tb;
            }

            int searchX = margin + 5 * (tabW + tabGap) + 2;
            _bgSearchHost.Location = new Point(searchX, tabY + 1);
            _bgSearchHost.Size = new Size(page.Width - margin - searchX, 30);
            _bgSearchHost.InnerBox.Font = new Font("Segoe UI", 9.5f);
            _bgSearchHost.InnerBox.TextChanged += delegate { PopulateEmbeddedBgList(); };
            page.Controls.Add(_bgSearchHost);

            int bodyTop = 146;
            int bodyH = page.Height - bodyTop - 8;
            int listW = 278;

            _bgListCard.Location = new Point(margin, bodyTop);
            _bgListCard.Size = new Size(listW, bodyH);
            page.Controls.Add(_bgListCard);

            _bgListBox.Location = new Point(10, 40);
            _bgListBox.Size = new Size(listW - 20, bodyH - 50);
            _bgListBox.BorderStyle = BorderStyle.None;
            _bgListBox.DrawMode = DrawMode.OwnerDrawFixed;
            _bgListBox.ItemHeight = 26;
            _bgListBox.BackColor = Theme.InputBg;
            _bgListBox.ForeColor = Theme.TextPrimary;
            _bgListBox.IntegralHeight = false;
            _bgListBox.HandleCreated += delegate { Theme.ApplyDarkScrollbars(_bgListBox); };
            _bgListBox.DrawItem += DrawEmbeddedBgListItem;
            _bgListBox.SelectedIndexChanged += delegate { RenderEmbeddedBgDetail(); };
            _bgListCard.Controls.Add(_bgListBox);

            _bgDetailCard.GoldHeaderAccent = true;
            _bgDetailCard.Location = new Point(margin + listW + 10, bodyTop);
            _bgDetailCard.Size = new Size(cardW - listW - 10, bodyH);
            page.Controls.Add(_bgDetailCard);

            int dw = _bgDetailCard.Width;
            StyleLabel(_bgDetailTitle, _bgDetailCard, 18, 40, dw - 36, 26, 11.5f, Theme.GoldBright);
            _bgDetailTitle.Font = Skin.Serif(12f);

            StyleLabel(_bgDetailSub, _bgDetailCard, 18, 68, dw - 36, 18, 8.75f, Theme.TextMuted);

            _bgDetailBodyHost.Location = new Point(16, 92);
            _bgDetailBodyHost.Size = new Size(dw - 32, bodyH - 106);
            _bgDetailBodyHost.InnerBox.Multiline = true;
            _bgDetailBodyHost.InnerBox.ReadOnly = true;
            _bgDetailBodyHost.InnerBox.ScrollBars = ScrollBars.Vertical;
            _bgDetailBodyHost.InnerBox.Font = new Font("Segoe UI", 9.25f);
            _bgDetailBodyHost.InnerBox.ForeColor = Theme.TextPrimary;
            _bgDetailCard.Controls.Add(_bgDetailBodyHost);
        }

        private void BuildDiagnosticsPage(Panel page)
        {
            int margin = 12;
            int cardW = page.Width - margin * 2;

            _cascCard.Location = new Point(margin, 4);
            _cascCard.Size = new Size(cardW, 104);
            page.Controls.Add(_cascCard);

            int recoverW = 186;
            int checkW = 150;
            StyleLabel(_cascSummaryLabel, _cascCard, 18, 42, cardW - 16 - recoverW - 8 - checkW - 26, 50, 8.75f, Theme.TextMuted);

            _checkCascButton.Style = ButtonStyle.Subtle;
            _checkCascButton.Font = new Font("Segoe UI Semibold", 9.25f);
            _checkCascButton.Size = new Size(checkW, 32);
            _checkCascButton.Location = new Point(cardW - 16 - recoverW - 8 - checkW, 48);
            _checkCascButton.Click += delegate { RunCascCheckManually(); };
            _cascCard.Controls.Add(_checkCascButton);

            _recoverCascButton.Style = ButtonStyle.Subtle;
            _recoverCascButton.Font = new Font("Segoe UI Semibold", 9.25f);
            _recoverCascButton.Size = new Size(recoverW, 32);
            _recoverCascButton.Location = new Point(cardW - 16 - recoverW, 48);
            _recoverCascButton.Click += delegate { DoRecoverFromCasc(); };
            _cascCard.Controls.Add(_recoverCascButton);

            _logCard.TitleAlignLeft = true;
            _logCard.Location = new Point(margin, 116);
            _logCard.Size = new Size(cardW, page.Height - 116 - 8);
            page.Controls.Add(_logCard);

            int clearW = 96;
            int copyW = 110;
            int gameLogW = 110;
            _clearLogButton.Style = ButtonStyle.Subtle;
            _clearLogButton.Font = new Font("Segoe UI Semibold", 9f);
            _clearLogButton.Size = new Size(clearW, 28);
            _clearLogButton.Location = new Point(cardW - 16 - clearW, 1);
            _clearLogButton.Click += delegate { _logHost.InnerBox.Clear(); };
            _logCard.Controls.Add(_clearLogButton);

            _copyLogButton.Style = ButtonStyle.Subtle;
            _copyLogButton.Font = new Font("Segoe UI Semibold", 9f);
            _copyLogButton.Size = new Size(copyW, 28);
            _copyLogButton.Location = new Point(_clearLogButton.Left - 6 - copyW, 1);
            _copyLogButton.Click += delegate { CopyLog(); };
            _logCard.Controls.Add(_copyLogButton);

            _playerLogButton.Style = ButtonStyle.Subtle;
            _playerLogButton.Font = new Font("Segoe UI Semibold", 9f);
            _playerLogButton.Size = new Size(gameLogW, 28);
            _playerLogButton.Location = new Point(_copyLogButton.Left - 6 - gameLogW, 1);
            _playerLogButton.Click += delegate { LoadPlayerLog(); };
            _logCard.Controls.Add(_playerLogButton);

            _progressBar.Location = new Point(18, 40);
            _progressBar.Size = new Size(cardW - 36, 6);
            _logCard.Controls.Add(_progressBar);

            _logHost.Location = new Point(16, 52);
            _logHost.Size = new Size(cardW - 32, _logCard.Height - 66);
            _logHost.InnerBox.Multiline = true;
            _logHost.InnerBox.ReadOnly = true;
            _logHost.InnerBox.ScrollBars = ScrollBars.Vertical;
            _logHost.InnerBox.Font = new Font("Consolas", 8.75f);
            _logHost.InnerBox.ForeColor = Color.FromArgb(232, 220, 196);
            _logCard.Controls.Add(_logHost);
        }

        private void AddKeyColumn(Control parent, int index, DarkComboBox box, int left, int top, int width)
        {
            Label label = MakeLabel(parent, left, top, width, 18, 8.75f, Theme.TextMuted, true);
            _keyLabels[index] = label;

            box.AddItems(KeyChoices);
            box.Location = new Point(left, top + 21);
            box.Size = new Size(width, 30);
            box.SelectedIndex = 1;
            box.SelectedIndexChanged += delegate { MarkDirty(); };
            parent.Controls.Add(box);
        }

        // ------------------------------------------------------------------ navigation & tray

        private void SelectPage(int index)
        {
            _activePage = index;
            for (int i = 0; i < 4; i++)
            {
                _pages[i].Visible = (i == index);
                _navButtons[i].Style = (i == index) ? ButtonStyle.NavActive : ButtonStyle.NavItem;
            }
            UpdatePageTitle();
            if (index == 2)
            {
                RebuildEmbeddedCardIndex();
                PopulateEmbeddedBgList();
            }
        }

        private void UpdatePageTitle()
        {
            for (int i = 0; i < 4; i++)
            {
                _toolTip.SetToolTip(_navButtons[i], PageTitleFor(i));
            }
            _pageTitleLabel.Text = PageTitleFor(_activePage);
            Text = "SpeedMod — " + _pageTitleLabel.Text;
        }

        private static string PageTitleFor(int page)
        {
            if (page == 0) return Loc.T("Главная — Управление и запуск", "Overview — Launch & Speed Control");
            if (page == 1) return Loc.T("Оверлей, память боёв и горячие клавиши", "Overlay, Opponent Memory & Hotkeys");
            if (page == 2) return Loc.T("База Battlegrounds (S15: Искажённая Империя)", "Battlegrounds Reference (S15: Warped Empire)");
            return Loc.T("Диагностика CASC и журнал мода", "CASC Verification & Diagnostics Log");
        }

        private void SetupTray(Icon appIcon)
        {
            try
            {
                _trayMenu = new ContextMenuStrip();
                _trayOpenItem = new ToolStripMenuItem("Open SpeedMod");
                _trayOpenItem.Click += delegate { RestoreFromTray(); };
                _trayResetSpeedItem = new ToolStripMenuItem("Speed x1");
                _trayResetSpeedItem.Click += delegate { SetSpeedDirect(1f); };
                _trayMaxSpeedItem = new ToolStripMenuItem("Speed MAX");
                _trayMaxSpeedItem.Click += delegate { SetSpeedDirect((float)_maxStepper.Value); };
                _trayReconnectItem = new ToolStripMenuItem("Reconnect");
                _trayReconnectItem.Click += delegate { DoLauncherReconnect(); };
                _trayExitItem = new ToolStripMenuItem("Exit");
                _trayExitItem.Click += delegate
                {
                    if (_trayIcon != null) _trayIcon.Visible = false;
                    Close();
                };
                _trayMenu.Items.AddRange(new ToolStripItem[]
                {
                    _trayOpenItem,
                    new ToolStripSeparator(),
                    _trayResetSpeedItem,
                    _trayMaxSpeedItem,
                    _trayReconnectItem,
                    new ToolStripSeparator(),
                    _trayExitItem
                });

                _trayIcon = new NotifyIcon();
                _trayIcon.Text = "SpeedMod Launcher v" + InstallerCore.AppVersion;
                if (appIcon != null) _trayIcon.Icon = appIcon;
                _trayIcon.ContextMenuStrip = _trayMenu;
                _trayIcon.Visible = _minimizeToTrayToggle.Checked;
                _trayIcon.DoubleClick += delegate { RestoreFromTray(); };

                Resize += delegate
                {
                    if (_minimizeToTrayToggle.Checked && WindowState == FormWindowState.Minimized)
                    {
                        if (_trayIcon != null) _trayIcon.Visible = true;
                        Hide();
                    }
                };
            }
            catch
            {
            }
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        // ------------------------------------------------------------------ localization

        private string FormatLanguageButtonText()
        {
            if (Loc.Setting == "auto")
            {
                return "Auto (" + (Loc.IsRu ? "RU" : "EN") + ")";
            }
            return Loc.Setting == "ru" ? "RU" : "EN";
        }

        private void ApplyLocalization()
        {
            _subtitleLabel.Text = Loc.T("Хроно-мод Hearthstone", "Hearthstone Chrono Mod");
            _navButtons[0].Text = Loc.T("Главная", "Overview");
            _navButtons[1].Text = Loc.T("Оверлей и клавиши", "Overlay & Keys");
            _navButtons[2].Text = Loc.T("База БГ", "BG Reference");
            _navButtons[3].Text = Loc.T("Диагностика", "Diagnostics");
            UpdatePageTitle();

            _refreshButton.Text = Loc.T("Обновить", "Refresh");
            _toolTip.SetToolTip(_minimizeButton, Loc.T("Свернуть", "Minimize"));
            _toolTip.SetToolTip(_closeButton, Loc.T("Закрыть", "Close"));
            _toolTip.SetToolTip(_refreshButton, Loc.T(
                "Перепроверить файлы игры, состояние мода, дампы CASC и обновления на GitHub",
                "Re-check game files, mod status, CASC dumps and GitHub updates"));
            _langButton.Text = FormatLanguageButtonText();
            _toolTip.SetToolTip(_langButton, Loc.T(
                "Переключить язык интерфейса и базы БГ: Auto (ОС) -> EN -> RU",
                "Switch UI and BG database language: Auto (OS) -> EN -> RU"));

            if (_pendingAppUpdate != null && _pendingAppUpdate.UpdateAvailable)
            {
                _appUpdateButton.Text = Loc.T("Обновить ", "Update ") + _pendingAppUpdate.TagName;
                _toolTip.SetToolTip(_appUpdateButton, Loc.T(
                    "Нажмите, чтобы скачать SpeedMod " + _pendingAppUpdate.TagName + " с GitHub и перезапустить лаунчер",
                    "Click to download SpeedMod " + _pendingAppUpdate.TagName + " from GitHub and restart launcher"));
            }

            // Page 0
            _statusCard.Title = Loc.T("Папка Hearthstone и состояние мода", "Hearthstone Folder & Mod Status");
            _browseButton.Text = Loc.T("Обзор…", "Browse…");
            _openFolderButton.Text = Loc.T("Папка", "Folder");
            _toolTip.SetToolTip(_openFolderButton, Loc.T("Открыть папку с файлами мода и SpeedMod.json", "Open folder with SpeedMod.dll and SpeedMod.json"));

            _launchButton.Text = Loc.T("ИГРАТЬ", "PLAY");
            _toolTip.SetToolTip(_launchButton, Loc.T(
                "Автоматически установит/обновит мод при необходимости, сохранит настройки и запустит Hearthstone",
                "Automatically installs/updates mod if needed, saves settings and launches Hearthstone"));
            _restoreButton.Text = Loc.T("Вернуть оригинал", "Restore Original");
            _closeOnLaunchToggle.Text = Loc.T("Закрывать после запуска", "Close after launch");
            _toolTip.SetToolTip(_closeOnLaunchToggle, Loc.T(
                "Выключите, если держите лаунчер на втором мониторе или в трее",
                "Turn off if keeping launcher open on second monitor or tray"));

            _speedCard.Title = Loc.T("Управление скоростью и реконнект", "Speed Control & Fast Reconnect");
            _toolTip.SetToolTip(_minusButton, Loc.T("Уменьшить скорость на шаг", "Decrease speed by step"));
            _toolTip.SetToolTip(_plusButton, Loc.T("Увеличить скорость на шаг", "Increase speed by step"));
            _toolTip.SetToolTip(_speedReadout, Loc.T("Нажмите для переключения x1 <-> предыдущая скорость", "Click to toggle x1 <-> remembered speed"));
            _toolTip.SetToolTip(_headerSpeedBadge, Loc.T("Быстрое переключение x1 <-> запомненная скорость", "Quick toggle x1 <-> remembered speed"));
            _toolTip.SetToolTip(_reconnectButton, Loc.T("Быстрое переподключение к матчу с сохранением столов БГ", "Fast match reconnect preserving BG boards"));
            _toolTip.SetToolTip(_headerReconnectButton, Loc.T("Быстрое переподключение к текущему матчу", "Fast reconnect to active match"));
            _presetLabel.Text = Loc.T("Пресеты:", "Presets:");
            _autoSpeedToggle.Text = Loc.T("Умная авто-скорость (фазы БГ)", "Smart Phase Auto-Speed (BG)");
            _toolTip.SetToolTip(_autoSpeedToggle, Loc.T(
                "Автоматически меняет скорость между Меню, Таверной и Боем; ручное изменение держится до следующей фазы",
                "Automatically switches speed across Menu, Shop, and Combat; manual overrides stay active until the next phase"));
            _autoPhaseHint.Text = Loc.T(
                "Ручная скорость держится до следующей фазы",
                "Manual speed holds until next phase");
            _autoMenuLabel.Text = Loc.T("Меню", "Menu");
            _autoShopLabel.Text = Loc.T("Таверна", "Shop");
            _autoCombatLabel.Text = Loc.T("Бой", "Combat");
            _autoRampLabel.Text = Loc.T("Разгон через (с)", "Long combat (s)");
            _toolTip.SetToolTip(_autoMenuStepper, Loc.T("Скорость в главном меню и на выборе героя", "Speed in main menu and hero selection"));
            _toolTip.SetToolTip(_autoShopStepper, Loc.T("Скорость в фазе покупок (Таверна БГ)", "Speed during Battlegrounds Shop phase"));
            _toolTip.SetToolTip(_autoCombatStepper, Loc.T("Базовая скорость в фазе боя БГ", "Initial speed during Battlegrounds Combat phase"));
            _toolTip.SetToolTip(_autoRampStepper, Loc.T(
                "Через сколько секунд затяжного боя разгоняться до MAX (0 = отключить разгон)",
                "Ramp combat speed up to MAX after this many seconds (0 = disable ramp)"));
            _quickSpeedHint.Text = Loc.T(
                "В игре: колесо над плашкой ±0.25, кнопка AUTO включает фазы БГ, MAX — максимум.",
                "In-game: wheel over pill steps ±0.25, AUTO toggles BG phases, MAX jumps to max speed.");

            // Page 1
            _overlayCard.Title = Loc.T("Настройки внутриигрового оверлея", "In-Game Overlay Preferences");
            _showOverlayToggle.Text = Loc.T("Мини-панель (− / xN / MAX / +)", "Speed Pill (− / xN / MAX / +)");
            _toolTip.SetToolTip(_showOverlayToggle, Loc.T(
                "Показывать перетаскиваемую мини-панель управления скоростью поверх Hearthstone",
                "Show draggable speed control mini-pill overlay inside Hearthstone"));
            _showBgHelperToggle.Text = Loc.T("Помощник БГ (оверлей + столы)", "BG Assistant (overlay & boards)");
            _toolTip.SetToolTip(_showBgHelperToggle, Loc.T(
                "Включить Помощник Battlegrounds: выбор героя, компы, Хрономалия, столы соперников (F6)",
                "Enable Battlegrounds Assistant: hero picker, meta comps, Timewarped, opponent boards (F6)"));
            _showStatusToggle.Text = Loc.T("Уведомления скорости в игре", "In-game Status Toasts");
            _showOpponentMemoryToggle.Text = Loc.T("Память боя на лидерборде (+урон)", "Opponent Memory Badge (+/-dmg)");
            _toolTip.SetToolTip(_showOpponentMemoryToggle, Loc.T(
                "Показывать исход и урон прошлого боя рядом с портретом соперника на лидерборде",
                "Show last combat outcome & damage badge beside previous opponent on leaderboard"));
            _showPingOverlayToggle.Text = Loc.T("Пинг сервера и регион (ms · EU)", "Server Ping & Region Overlay");
            _toolTip.SetToolTip(_showPingOverlayToggle, Loc.T(
                "Показывать задержку до игрового сервера и регион (EU/US/ASIA) под плашкой скорости",
                "Show match-server latency & region (EU/US/ASIA) beneath the speed pill"));
            _lockOverlayToggle.Text = Loc.T("Закрепить позицию (без перетаск.)", "Lock Overlay Position");
            _toolTip.SetToolTip(_lockOverlayToggle, Loc.T(
                "Запретить случайное перетаскивание плашки скорости и окна Помощника БГ мышью",
                "Prevent accidental mouse dragging of Speed Pill and BG Assistant panel"));

            _scaleLabel.Text = Loc.T("Масштаб плашки", "Pill Scale");
            _opacityLabel.Text = Loc.T("Прозрачность", "Opacity");
            _stepLabel.Text = Loc.T("Шаг", "Step");
            _maxLabel.Text = Loc.T("Макс. (F4)", "Max (F4)");
            _resetOverlayPosButton.Text = Loc.T("Сбросить позиции", "Reset Overlay Pos");
            _toolTip.SetToolTip(_resetOverlayPosButton, Loc.T(
                "Вернуть плашку скорости и окно БГ на стандартные места экрана",
                "Reset Speed Pill and BG panel coordinates to default positions"));
            _minimizeToTrayToggle.Text = Loc.T("Сворачивать в трей", "Minimize to tray");

            _hotkeysCard.Title = Loc.T("Горячие клавиши в игре", "In-Game Hotkeys");
            if (_keyLabels[0] != null) _keyLabels[0].Text = Loc.T("Медленнее", "Slower");
            if (_keyLabels[1] != null) _keyLabels[1].Text = Loc.T("Быстрее", "Faster");
            if (_keyLabels[2] != null) _keyLabels[2].Text = Loc.T("Сброс / Возврат", "Reset / Toggle");
            if (_keyLabels[3] != null) _keyLabels[3].Text = Loc.T("Максимум", "Max Speed");
            if (_keyLabels[4] != null) _keyLabels[4].Text = Loc.T("Реконнект", "Reconnect");
            if (_keyLabels[5] != null) _keyLabels[5].Text = Loc.T("Панель БГ", "BG Panel");

            _defaultsButton.Text = Loc.T("По умолчанию", "Defaults");
            if (!_dirty)
            {
                _saveSettingsButton.Text = Loc.T("Сохранить настройки", "Save Settings");
                _settingsHint.Text = Loc.T("Изменения применяются в запущенной игре автоматически.", "Changes apply automatically in a running game.");
            }
            else
            {
                _saveSettingsButton.Text = Loc.T("Сохранить настройки *", "Save Settings *");
                _settingsHint.Text = Loc.T("Есть несохранённые изменения (применятся после сохранения или запуска).", "Unsaved changes (will apply on Save or Launch).");
            }

            // Page 2: Embedded BG Reference
            _bgTopCard.Title = Loc.T("Локальная база Battlegrounds (HearthstoneJSON + Firestone + HSReplay)", "Local Battlegrounds Database (HearthstoneJSON + Firestone + HSReplay)");
            _openBgBrowserButton.Text = Loc.T("Отдельное окно", "Pop-out Window");
            _updateBgButton.Text = Loc.T("Обновить базу БГ", "Update BG DB");
            string[] bgTabs = new string[] {
                Loc.T("Компы", "Comps"),
                Loc.T("Хрономалия", "Timewarp"),
                Loc.T("Уник / S15", "Unique/S15"),
                Loc.T("Герои", "Heroes"),
                Loc.T("История", "History")
            };
            for (int i = 0; i < 5; i++)
            {
                _bgTabButtons[i].Text = bgTabs[i];
            }
            _bgDetailCard.Title = Loc.T("Подробности", "Details");

            // Page 3: Diagnostics
            _cascCard.Title = Loc.T("Проверка локального CASC и актуального билда Blizzard", "Local CASC Integrity & Blizzard Live Build Check");
            _checkCascButton.Text = Loc.T("Проверить CASC", "Check CASC");
            _recoverCascButton.Text = Loc.T("Восстановить из CASC", "Recover from CASC");
            _logCard.Title = Loc.T("Журнал и диагностика", "Diagnostics & Log");
            _playerLogButton.Text = Loc.T("Лог игры", "Game Log");
            _copyLogButton.Text = Loc.T("Копировать", "Copy");
            _clearLogButton.Text = Loc.T("Очистить", "Clear");

            // Tray items
            if (_trayOpenItem != null) _trayOpenItem.Text = Loc.T("Открыть SpeedMod", "Open SpeedMod");
            if (_trayResetSpeedItem != null) _trayResetSpeedItem.Text = Loc.T("Скорость x1", "Speed x1");
            if (_trayMaxSpeedItem != null) _trayMaxSpeedItem.Text = Loc.T("Скорость MAX", "Speed MAX");
            if (_trayReconnectItem != null) _trayReconnectItem.Text = Loc.T("Реконнект", "Reconnect");
            if (_trayExitItem != null) _trayExitItem.Text = Loc.T("Выход", "Exit");

            PopulateEmbeddedBgList();
            UpdateSpeedReadoutStyle();
            ApplyUniformButtonFonts();

            _statusCard.Invalidate();
            _speedCard.Invalidate();
            _overlayCard.Invalidate();
            _hotkeysCard.Invalidate();
            _bgTopCard.Invalidate();
            _bgListCard.Invalidate();
            _bgDetailCard.Invalidate();
            _cascCard.Invalidate();
            _logCard.Invalidate();
        }

        /// <summary>Gives each button group one font size that fits its longest RU/EN caption.</summary>
        private void ApplyUniformButtonFonts()
        {
            UniformFonts(_navButtons, 10.75f);
            UniformFonts(_bgTabButtons, 9.5f);
            UniformFonts(new RoundButton[] { _playerLogButton, _copyLogButton, _clearLogButton }, 9f);
            UniformFonts(new RoundButton[] { _checkCascButton, _recoverCascButton }, 9.25f);
            UniformFonts(new RoundButton[] { _openBgBrowserButton, _updateBgButton }, 9.25f);
            UniformFonts(new RoundButton[] { _installButton, _restoreButton }, 11.5f);
            UniformFonts(new RoundButton[] { _defaultsButton, _saveSettingsButton }, 10f);
            UniformFonts(new RoundButton[] { _browseButton, _openFolderButton }, 9.5f);
        }

        private static void UniformFonts(RoundButton[] group, float baseSize)
        {
            float s = baseSize;
            for (int i = 0; i < group.Length; i++)
            {
                if (group[i] != null)
                {
                    s = Math.Min(s, group[i].FitFontSize(baseSize, 7f));
                }
            }
            for (int i = 0; i < group.Length; i++)
            {
                if (group[i] != null && Math.Abs(group[i].Font.Size - s) > 0.01f)
                {
                    group[i].Font = new Font("Segoe UI Semibold", s);
                }
            }
        }

        private void CycleLanguage()
        {            string cur = Loc.Setting;
            string next = cur == "auto" ? "en" : (cur == "en" ? "ru" : "auto");
            Loc.SetLanguage(next);
            _lastSyncedConfigLang = Loc.Setting;
            InstallerCore.SaveLauncherPref("Language", Loc.Setting);

            if (!string.IsNullOrEmpty(_resolvedGame) && File.Exists(InstallerCore.ConfigPathFor(_resolvedGame)))
            {
                try
                {
                    SpeedConfig cfg = InstallerCore.LoadConfig(_resolvedGame);
                    cfg.Language = Loc.Setting;
                    InstallerCore.SaveConfig(_resolvedGame, cfg);
                    _config = cfg;
                    _lastConfigStamp = File.GetLastWriteTimeUtc(InstallerCore.ConfigPathFor(_resolvedGame));
                }
                catch
                {
                }
            }

            ApplyLocalization();
            RefreshFastState();
            RefreshBgDbBanner();

            if (!string.IsNullOrEmpty(_resolvedGame) && InstallerCore.LooksLikeHearthstone(_resolvedGame) &&
                (_bgDb == null || !string.Equals(_bgDb.Locale, Loc.HearthstoneJsonLocale, StringComparison.OrdinalIgnoreCase)))
            {
                DoUpdateBgDatabase(true);
            }
        }

        // ------------------------------------------------------------------ timers & lifecycle

        private void SetupTimers()
        {
            _pollTimer.Interval = 1000;
            _pollTimer.Tick += delegate { PollLiveState(); };
            _pollTimer.Start();

            _saveFlashTimer.Interval = 1800;
            _saveFlashTimer.Tick += delegate
            {
                _saveFlashTimer.Stop();
                if (!_dirty)
                {
                    _saveSettingsButton.Text = Loc.T("Сохранить настройки", "Save Settings");
                    _saveSettingsButton.Style = ButtonStyle.Secondary;
                }
            };
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _pollTimer.Stop();
            _pollTimer.Dispose();
            _saveFlashTimer.Stop();
            _saveFlashTimer.Dispose();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }
            base.OnFormClosed(e);
        }

        // ------------------------------------------------------------------ detection & state

        private void DetectGame()
        {
            try
            {
                _resolvedGame = InstallerCore.ResolveGamePath(null);
                _gamePathHost.InnerBox.Text = _resolvedGame;
                Log(Loc.T("Игра найдена: ", "Game found: ") + _resolvedGame);
            }
            catch (Exception ex)
            {
                _resolvedGame = null;
                _gamePathHost.InnerBox.Text = string.Empty;
                Log(Loc.T("Игра не найдена автоматически. Укажите папку кнопкой «Обзор…».",
                          "Hearthstone folder not detected automatically. Use \"Browse…\"."));
                Log(ex.Message);
            }

            RefreshFastState();
            RefreshBgDbBanner();
            StartBackgroundCascCheck(false);
            StartBackgroundUpdateCheck(false);
            if (BgDataCore.IsDatabaseStale(_resolvedGame, 6) ||
                (_bgDb != null && !string.Equals(_bgDb.Locale, Loc.HearthstoneJsonLocale, StringComparison.OrdinalIgnoreCase)))
            {
                DoUpdateBgDatabase(true);
            }
        }

        private void RefreshAllWithCasc()
        {
            if (_busy) return;
            RefreshFastState();
            RefreshBgDbBanner();
            StartBackgroundCascCheck(false);
            StartBackgroundUpdateCheck(true);
            if (BgDataCore.IsDatabaseStale(_resolvedGame, 6) ||
                (_bgDb != null && !string.Equals(_bgDb.Locale, Loc.HearthstoneJsonLocale, StringComparison.OrdinalIgnoreCase)))
            {
                DoUpdateBgDatabase(true);
            }
        }

        private void RunCascCheckManually()
        {
            if (!EnsureGameSelected() || _busy) return;
            RefreshFastState();
            StartBackgroundCascCheck(true);
        }

        private void BrowseGame()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = Loc.T(
                    "Выберите папку Hearthstone (та, где лежит Hearthstone_Data)",
                    "Select Hearthstone folder (containing Hearthstone_Data)");
                if (!string.IsNullOrEmpty(_resolvedGame) && Directory.Exists(_resolvedGame))
                {
                    dialog.SelectedPath = _resolvedGame;
                }
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                if (!InstallerCore.LooksLikeHearthstone(dialog.SelectedPath))
                {
                    MessageBox.Show(this,
                        Loc.T("В этой папке нет Hearthstone_Data\\Managed\\Assembly-CSharp.dll.\nВыберите корневую папку игры.",
                              "Hearthstone_Data\\Managed\\Assembly-CSharp.dll was not found here.\nSelect the root Hearthstone folder."),
                        "SpeedMod", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                _resolvedGame = dialog.SelectedPath;
                _gamePathHost.InnerBox.Text = _resolvedGame;
                InstallerCore.SaveLauncherPref("GamePath", _resolvedGame);
                _cascReport = null;
                _onlineInfo = null;
                Log(Loc.T("Папка игры: ", "Game folder: ") + _resolvedGame);
                RefreshFastState();
                RefreshBgDbBanner();
                StartBackgroundCascCheck(false);
            }
        }

        private void OpenManagedFolder()
        {
            if (!EnsureGameSelected()) return;
            string cfgPath = InstallerCore.ConfigPathFor(_resolvedGame);
            string managed = InstallerCore.ManagedDirFor(_resolvedGame);
            try
            {
                if (File.Exists(cfgPath)) Process.Start("explorer.exe", "/select,\"" + cfgPath + "\"");
                else if (Directory.Exists(managed)) Process.Start("explorer.exe", "\"" + managed + "\"");
            }
            catch (Exception ex)
            {
                Log(Loc.T("Не удалось открыть папку: ", "Failed to open folder: ") + ex.Message);
            }
        }

        private void PollLiveState()
        {
            if (_busy || string.IsNullOrEmpty(_resolvedGame) || !InstallerCore.LooksLikeHearthstone(_resolvedGame))
            {
                return;
            }

            bool running = InstallerCore.IsGameRunning();
            if (running != _lastGameRunning)
            {
                RefreshFastState();
                return;
            }

            if (_reconnectCooldownUntil > DateTime.UtcNow)
            {
                UpdateActionStates(_lastStatus);
            }
            else if (_reconnectButton.Text != Loc.T("Реконнект", "Reconnect"))
            {
                UpdateActionStates(_lastStatus);
            }

            string cfgPath = InstallerCore.ConfigPathFor(_resolvedGame);
            if (!_dirty && File.Exists(cfgPath))
            {
                try
                {
                    DateTime stamp = File.GetLastWriteTimeUtc(cfgPath);
                    if (stamp != _lastConfigStamp)
                    {
                        LoadSettings();
                    }
                }
                catch
                {
                }
            }
        }

        private void RefreshFastState()
        {
            if (string.IsNullOrEmpty(_resolvedGame) || !InstallerCore.LooksLikeHearthstone(_resolvedGame))
            {
                _lastStatus = null;
                _lastGameRunning = false;
                SetStatusDisplay(Theme.Red,
                    Loc.T("Игра не найдена", "Game not found"),
                    Loc.T("Укажите корневую папку Hearthstone кнопкой «Обзор…».", "Select your Hearthstone root folder using \"Browse…\"."),
                    Theme.Red);
                _gameRunningPill.Text = Loc.T("Игра не найдена", "Game not found");
                _gameRunningPill.DotColor = Theme.Red;
                _gameRunningPill.BorderColor = Theme.CardBorder;
                UpdateActionStates(null);
                UpdateCascBanner();
                return;
            }

            InstallStatus status = InstallerCore.GetStatus(_resolvedGame, false);
            if (_cascReport != null) status.Casc = _cascReport;
            _lastStatus = status;
            _lastGameRunning = status.GameRunning;

            if (status.GameRunning)
            {
                _gameRunningPill.Text = Loc.T("Hearthstone запущен", "Hearthstone running");
                _gameRunningPill.DotColor = Theme.Green;
                _gameRunningPill.BorderColor = Color.FromArgb(44, 124, 84);
            }
            else
            {
                _gameRunningPill.Text = Loc.T("Игра не запущена", "Game not running");
                _gameRunningPill.DotColor = Theme.TextMuted;
                _gameRunningPill.BorderColor = Theme.CardBorder;
            }

            if (status.GameRunning)
            {
                string detail = status.Patched && status.RuntimeExists
                    ? (status.RuntimeOutdated
                        ? Loc.T("Мод активен. После закрытия игры обновится до v" + InstallerCore.AppVersion + ".",
                                "Mod is active. Will update to v" + InstallerCore.AppVersion + " after closing Hearthstone.")
                        : Loc.T("Мод активен. Кнопки скорости, пресеты и реконнект работают в реальном времени.",
                                "Mod is active. Speed controls, presets and reconnect apply live."))
                    : Loc.T("Игра запущена без мода. Закройте игру для установки.",
                            "Game is running without the mod. Close Hearthstone to install.");
                SetStatusDisplay(Theme.TealHover, Loc.T("Игра запущена", "Game running"), detail, Theme.TealHover);
            }
            else if (status.BrokenInstall)
            {
                SetStatusDisplay(Theme.Red, Loc.T("Установка повреждена", "Incomplete install"),
                    Loc.T("Assembly-CSharp.dll пропатчен, но SpeedMod.dll отсутствует. Нажмите «Установить».",
                          "Assembly-CSharp.dll is patched, but SpeedMod.dll is missing. Click \"Install\"."), Theme.Red);
            }
            else if (status.OriginalModPresent)
            {
                SetStatusDisplay(Theme.Amber, Loc.T("Найден оригинальный UNDER mod", "Original UNDER mod detected"),
                    Loc.T("Восстановите чистый файл на вкладке «Диагностика», затем нажмите «Установить».",
                          "Recover vanilla assembly in Diagnostics tab (or Battle.net Scan & Repair), then click Install."), Theme.Amber);
            }
            else if (status.NeedsRuntimeUpdate)
            {
                SetStatusDisplay(Theme.GoldBright, Loc.T("Доступно обновление мода", "Mod update available"),
                    Loc.T("В игре установлена старая версия SpeedMod.dll. Нажмите «Обновить мод» или «Запустить игру».",
                          "An older SpeedMod.dll is installed. Click \"Update Mod\" or \"Launch Game\"."), Theme.GoldBright);
            }
            else if (status.Ready)
            {
                SetStatusDisplay(Theme.Green, Loc.T("Мод установлен и готов", "Mod installed & ready"),
                    Loc.T("Скорость, Помощник БГ и переподключение готовы к работе.",
                          "Speed control, BG Assistant and fast reconnect are ready."), Theme.Green);
            }
            else if (status.StaleBackup)
            {
                SetStatusDisplay(Theme.Amber, Loc.T("Игра обновилась — мод слетел", "Game updated — re-install needed"),
                    Loc.T("Нажмите «Установить» или «Запустить игру», чтобы поставить мод поверх нового патча.",
                          "Click \"Install\" or \"Launch Game\" to patch the new Hearthstone build."), Theme.Amber);
            }
            else
            {
                SetStatusDisplay(Theme.TextMuted, Loc.T("Мод не установлен", "Mod not installed"),
                    Loc.T("Нажмите «Установить» — чистый бэкап создастся автоматически.",
                          "Click \"Install\" — a clean backup will be created automatically."), Theme.TextPrimary);
            }

            UpdateActionStates(status);
            UpdateCascBanner();

            if (status.ConfigExists && !_dirty)
            {
                LoadSettings();
            }
        }

        private void SetStatusDisplay(Color dotColor, string title, string detail, Color titleColor)
        {
            _statusDotColor = dotColor;
            _statusDot.Invalidate();
            _statusTitle.Text = title;
            _statusTitle.ForeColor = titleColor;
            _statusDetail.Text = detail;
        }

        private void UpdateActionStates(InstallStatus status)
        {
            bool hasGame = status != null;
            bool running = hasGame && status.GameRunning;
            bool blocked = _busy || !hasGame;

            _browseButton.Enabled = !_busy;
            _refreshButton.Enabled = !_busy;
            _langButton.Enabled = !_busy;
            _appUpdateButton.Enabled = !_busy && !_selfUpdating;
            _openFolderButton.Enabled = hasGame;
            _checkCascButton.Enabled = !blocked;
            _recoverCascButton.Enabled = !blocked && !running && (_cascReport == null || _cascReport.Available);
            _openBgBrowserButton.Enabled = !_busy;
            _updateBgButton.Enabled = !_busy && !_bgUpdating;

            _launchButton.Enabled = !blocked && !running;
            _installButton.Enabled = !blocked && !running;
            _restoreButton.Enabled = !blocked && !running && (status.Patched || status.BackupExists);

            if (hasGame && (status.NeedsRuntimeUpdate || status.StaleBackup))
            {
                _installButton.Text = Loc.T("Обновить мод", "Update Mod");
                _installButton.Style = ButtonStyle.PrimaryBlue;
            }
            else
            {
                _installButton.Text = Loc.T("Установить", "Install");
                _installButton.Style = (hasGame && status.Ready) ? ButtonStyle.Secondary : ButtonStyle.PrimaryBlue;
            }

            bool onCooldown = _reconnectCooldownUntil > DateTime.UtcNow;
            string recTxt;
            if (onCooldown)
            {
                double sec = (_reconnectCooldownUntil - DateTime.UtcNow).TotalSeconds;
                recTxt = Loc.T("Повтор ", "Wait ") + Math.Ceiling(sec).ToString("0", CultureInfo.InvariantCulture) + Loc.T("с", "s");
            }
            else
            {
                recTxt = Loc.T("Реконнект", "Reconnect");
            }
            _reconnectButton.Text = recTxt;
            _headerReconnectButton.Text = recTxt;
            bool recEnabled = !_busy && running && status.Patched && status.RuntimeExists && !onCooldown;
            _reconnectButton.Enabled = recEnabled;
            _headerReconnectButton.Enabled = recEnabled;
            if (_trayReconnectItem != null) _trayReconnectItem.Enabled = recEnabled;
        }

        private void UpdateCascBanner()
        {
            string txt;
            Color col;
            if (string.IsNullOrEmpty(_resolvedGame))
            {
                txt = Loc.T("CASC: папка игры не выбрана.", "CASC: game folder not selected.");
                col = Theme.TextMuted;
            }
            else if (_cascReport == null)
            {
                txt = Loc.T("CASC: автоматическая проверка хранилища и хуков...", "CASC: checking local storage & hooks...");
                col = Theme.TextMuted;
            }
            else if (!_cascReport.Available)
            {
                txt = "CASC: " + (_cascReport.Error ?? Loc.T("недоступно", "unavailable"));
                col = Theme.Amber;
            }
            else
            {
                int totalHooks = _cascReport.HookChecks.Count;
                int okHooks = 0;
                for (int i = 0; i < totalHooks; i++)
                {
                    if (_cascReport.HookChecks[i].Ok) okHooks++;
                }

                string buildPart = string.IsNullOrEmpty(_cascReport.BuildName) ? Loc.T("неизвестен", "unknown") : _cascReport.BuildName;
                string originPart = _cascReport.CurrentMatchesVanilla
                    ? Loc.T("Оригинал подтверждён", "Vanilla verified")
                    : (_cascReport.BackupMatchesVanilla
                        ? Loc.T("Чистый бэкап подтверждён", "Clean backup verified")
                        : (_cascReport.CanRecoverFromCdn
                            ? Loc.T("Нет чистого бэкапа (можно восстановить)", "No clean backup (recoverable)")
                            : Loc.T("Нет чистого бэкапа", "No clean backup")));

                string onlinePart = string.Empty;
                if (_onlineInfo != null)
                {
                    onlinePart = _onlineInfo.Success
                        ? (_onlineInfo.MatchesLocalBuild
                            ? Loc.T(" · Онлайн: актуален", " · Live: up to date")
                            : (Loc.T(" · Онлайн: доступно обновление ", " · Live update: ") + _onlineInfo.LiveVersionName))
                        : Loc.T(" · Онлайн: нет связи", " · Live: offline");
                }

                bool allGood = (okHooks == totalHooks && totalHooks > 0) &&
                               (_cascReport.CurrentMatchesVanilla || _cascReport.BackupMatchesVanilla);
                txt = string.Format(CultureInfo.InvariantCulture,
                    Loc.T("CASC {0} Билд {1} · {2} · Хуки {3}/{4}{5}",
                          "CASC {0} Build {1} · {2} · Hooks {3}/{4}{5}"),
                    allGood ? "✓" : "!", buildPart, originPart, okHooks, totalHooks, onlinePart);

                if (totalHooks > 0 && okHooks < totalHooks) col = Theme.Red;
                else if (allGood && (_onlineInfo == null || !_onlineInfo.Success || _onlineInfo.MatchesLocalBuild)) col = Theme.Green;
                else col = Theme.Amber;
            }

            _cascSummaryLabel.Text = txt;
            _cascSummaryLabel.ForeColor = col;
            _cascOverviewLabel.Text = txt;
            _cascOverviewLabel.ForeColor = col;
        }

        private void StartBackgroundCascCheck(bool verboseLog)
        {
            if (string.IsNullOrEmpty(_resolvedGame) || !InstallerCore.LooksLikeHearthstone(_resolvedGame)) return;

            string gamePath = _resolvedGame;
            int seq = Interlocked.Increment(ref _cascCheckSeq);

            if (verboseLog)
            {
                Log("");
                Log(Loc.T("--- Проверка дампа CASC ---", "--- CASC Verification Dump ---"));
                string msg = Loc.T("CASC: выполняется полная проверка...", "CASC: running full verification...");
                _cascSummaryLabel.Text = msg;
                _cascSummaryLabel.ForeColor = Theme.TextMuted;
                _cascOverviewLabel.Text = msg;
                _cascOverviewLabel.ForeColor = Theme.TextMuted;
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                InstallStatus fullStatus = null;
                OnlineBuildInfo online = null;
                try
                {
                    fullStatus = InstallerCore.GetStatus(gamePath, true);
                    string buildCfg = fullStatus.Casc != null ? fullStatus.Casc.BuildConfigKey : null;
                    online = CascTools.CheckOnlineVersion(buildCfg, 4500);
                }
                catch
                {
                }

                if (IsDisposed) return;

                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (seq != _cascCheckSeq || !string.Equals(_resolvedGame, gamePath, StringComparison.OrdinalIgnoreCase))
                        {
                            return;
                        }
                        if (fullStatus != null)
                        {
                            _lastStatus = fullStatus;
                            _cascReport = fullStatus.Casc;
                        }
                        _onlineInfo = online;
                        if (verboseLog && _cascReport != null) WriteCascDumpToLog(_cascReport, _onlineInfo);

                        UpdateCascBanner();
                        if (_lastStatus != null)
                        {
                            if (!_lastStatus.GameRunning && _lastStatus.StaleBackup && !_lastStatus.Patched)
                            {
                                SetStatusDisplay(Theme.Amber, Loc.T("Игра обновилась — мод слетел", "Game updated — re-install needed"),
                                    Loc.T("Нажмите «Установить» или «Запустить игру», чтобы поставить мод поверх нового патча.",
                                          "Click \"Install\" or \"Launch Game\" to patch the new Hearthstone build."), Theme.Amber);
                            }
                            UpdateActionStates(_lastStatus);
                        }
                    }));
                }
                catch
                {
                }
            });
        }

        private void WriteCascDumpToLog(CascDumpReport casc, OnlineBuildInfo online)
        {
            if (!casc.Available)
            {
                Log(Loc.T("CASC недоступен: ", "CASC unavailable: ") + (casc.Error ?? Loc.T("ошибка", "error")));
                return;
            }

            Log(Loc.T("Локальный билд: ", "Local build: ") + (casc.BuildName ?? "?") + " (" + (casc.BuildConfigKey ?? "-") + ")");
            Log(Loc.T("Ожидаемый MD5 Assembly-CSharp.dll: ", "Expected vanilla MD5: ") + casc.ExpectedAssemblyMd5 + " (" + casc.ExpectedAssemblySize + Loc.T(" байт)", " bytes)"));
            Log(Loc.T("Текущий MD5 Assembly-CSharp.dll:   ", "Current file MD5:     ") + (casc.CurrentAssemblyMd5 ?? "-") +
                (casc.CurrentMatchesVanilla ? Loc.T(" [СОВПАДАЕТ с ванилой]", " [MATCHES VANILLA]") : Loc.T(" [изменён / пропатчен]", " [modified / patched]")));
            if (!string.IsNullOrEmpty(casc.BackupMd5))
            {
                Log(Loc.T("Бэкап MD5 (.speedmod.bak):         ", "Backup MD5 (.bak):    ") + casc.BackupMd5 +
                    (casc.BackupMatchesVanilla ? Loc.T(" [ЧИСТЫЙ]", " [CLEAN]") : Loc.T(" [УСТАРЕЛ]", " [STALE]")));
            }
            if (!string.IsNullOrEmpty(casc.AssemblyEKey))
            {
                Log("CASC EKey: " + casc.AssemblyEKey + Loc.T(" (локально: ", " (local: ") + (casc.AvailableInLocalData ? Loc.T("да", "yes") : Loc.T("нет, доступен на CDN", "no, available on CDN")) + ")");
            }
            for (int i = 0; i < casc.HookChecks.Count; i++)
            {
                HookCheckItem h = casc.HookChecks[i];
                Log(Loc.T("  Хук ", "  Hook ") + h.Name + ": " + (h.Ok ? "OK" : (Loc.T("ОШИБКА - ", "FAIL - ") + h.Detail)));
            }
            if (online != null)
            {
                if (online.Success)
                {
                    Log("Blizzard TACT (" + online.Region + "): " + online.LiveVersionName +
                        (online.MatchesLocalBuild ? Loc.T(" [совпадает с локальным]", " [matches local build]") : Loc.T(" [ДОСТУПНО ОБНОВЛЕНИЕ В BATTLE.NET]", " [BATTLE.NET UPDATE AVAILABLE]")));
                }
                else
                {
                    Log("Blizzard TACT: " + online.Error);
                }
            }
        }

        // ------------------------------------------------------------------ install / restore / recover / launch

        private void DoInstall()
        {
            if (!EnsureGameSelected() || _busy) return;
            string gamePath = _resolvedGame;
            bool applyUiAfter = _dirty && !File.Exists(InstallerCore.ConfigPathFor(gamePath));
            SetBusy(true);
            SetGlobalProgress(true, 25);
            Log("");
            Log(Loc.T("--- Установка ---", "--- Install ---"));

            ThreadPool.QueueUserWorkItem(delegate
            {
                OpResult result = null;
                Exception error = null;
                try { result = InstallerCore.Install(gamePath, false, LogAsync); }
                catch (Exception ex) { error = ex; }

                CompleteAsyncOp(delegate
                {
                    SetGlobalProgress(false, 0);
                    if (error != null)
                    {
                        HandleOperationException(Loc.T("Установка не выполнена", "Install Failed"), error);
                    }
                    else if (!result.Success)
                    {
                        Log(Loc.T("ОШИБКА: ", "ERROR: ") + result.Message);
                        InstallStatus st = InstallerCore.GetStatus(gamePath, false);
                        if ((st.OriginalModPresent || (st.Patched && !st.BackupExists)) &&
                            (_cascReport == null || _cascReport.CanRecoverFromCdn))
                        {
                            DialogResult ask = MessageBox.Show(this,
                                result.Message + Loc.T(
                                    "\n\nВосстановить чистый оригинальный Assembly-CSharp.dll автоматически через CASC сейчас?",
                                    "\n\nRecover clean vanilla Assembly-CSharp.dll automatically via CASC now?"),
                                Loc.T("Требуется чистый файл игры", "Clean Game File Required"),
                                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                            RefreshFastState();
                            if (ask == DialogResult.Yes) DoRecoverFromCasc();
                            return;
                        }
                        MessageBox.Show(this, result.Message, Loc.T("Установка не выполнена", "Install Failed"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    else
                    {
                        Log(Loc.T("Готово. Мод установлен.", "Done. Mod installed."));
                        if (applyUiAfter) SaveSettings(true);
                    }
                    RefreshAllWithCasc();
                });
            });
        }

        private void DoRestore()
        {
            if (!EnsureGameSelected() || _busy) return;
            DialogResult confirm = MessageBox.Show(this,
                Loc.T("Вернуть оригинальный Assembly-CSharp.dll и убрать SpeedMod?",
                      "Restore original Assembly-CSharp.dll and remove SpeedMod?"),
                "SpeedMod", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            string gamePath = _resolvedGame;
            SetBusy(true);
            SetGlobalProgress(true, 40);
            Log("");
            Log(Loc.T("--- Откат ---", "--- Restore Original ---"));

            ThreadPool.QueueUserWorkItem(delegate
            {
                OpResult result = null;
                Exception error = null;
                try { result = InstallerCore.Restore(gamePath, LogAsync); }
                catch (Exception ex) { error = ex; }

                CompleteAsyncOp(delegate
                {
                    SetGlobalProgress(false, 0);
                    if (error != null) HandleOperationException(Loc.T("Откат не выполнен", "Restore Failed"), error);
                    else if (!result.Success)
                    {
                        Log(Loc.T("ОШИБКА: ", "ERROR: ") + result.Message);
                        MessageBox.Show(this, result.Message, Loc.T("Откат не выполнен", "Restore Failed"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    else Log(result.Message);
                    RefreshAllWithCasc();
                });
            });
        }

        private void DoRecoverFromCasc()
        {
            if (!EnsureGameSelected() || _busy) return;
            if (InstallerCore.IsGameRunning())
            {
                MessageBox.Show(this, Loc.T("Сначала закройте Hearthstone.", "Close Hearthstone first."), "SpeedMod",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            DialogResult confirm = MessageBox.Show(this,
                Loc.T("Проверить и восстановить оригинальный Assembly-CSharp.dll из CASC (при необходимости скачать с серверов Blizzard CDN)?\n\nПосле восстановления вы сможете сразу нажать «Установить».",
                      "Verify and recover vanilla Assembly-CSharp.dll from CASC (downloading from Blizzard CDN if needed)?\n\nAfter recovery you can click \"Install\" right away."),
                Loc.T("Восстановление из CASC", "CASC Recovery"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            string gamePath = _resolvedGame;
            SetBusy(true);
            SetGlobalProgress(true, 2);
            Log("");
            Log(Loc.T("--- Восстановление из CASC ---", "--- CASC Recovery ---"));

            ThreadPool.QueueUserWorkItem(delegate
            {
                OpResult result = null;
                Exception error = null;
                try
                {
                    result = CascTools.RecoverVanillaAssembly(gamePath, LogAsync, delegate(int pct)
                    {
                        try { if (!IsDisposed) BeginInvoke(new Action(delegate { SetGlobalProgressValue(pct); })); }
                        catch { }
                    });
                }
                catch (Exception ex) { error = ex; }

                CompleteAsyncOp(delegate
                {
                    SetGlobalProgress(false, 0);
                    if (error != null) HandleOperationException(Loc.T("Ошибка восстановления из CASC", "CASC Recovery Error"), error);
                    else if (!result.Success)
                    {
                        Log(Loc.T("ОШИБКА: ", "ERROR: ") + result.Message);
                        MessageBox.Show(this, result.Message, Loc.T("Восстановление из CASC", "CASC Recovery"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    else
                    {
                        Log(result.Message);
                        MessageBox.Show(this, result.Message, Loc.T("Восстановление из CASC", "CASC Recovery"),
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    RefreshAllWithCasc();
                });
            });
        }

        private void DoLaunch()
        {
            if (!EnsureGameSelected() || _busy) return;
            string cfgPath = InstallerCore.ConfigPathFor(_resolvedGame);
            bool hadConfig = File.Exists(cfgPath);
            bool hadDirty = _dirty;
            if (hadDirty && hadConfig && !SaveSettings(true)) return;

            InstallStatus status = InstallerCore.GetStatus(_resolvedGame, false);
            if (status.GameRunning)
            {
                MessageBox.Show(this, Loc.T("Hearthstone уже запущен.", "Hearthstone is already running."), "SpeedMod",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (!status.Ready || status.StaleBackup || status.NeedsRuntimeUpdate)
            {
                string gamePath = _resolvedGame;
                SetBusy(true);
                SetGlobalProgress(true, 30);
                Log("");
                Log(Loc.T("--- Подготовка к запуску ---", "--- Preparing Launch ---"));

                ThreadPool.QueueUserWorkItem(delegate
                {
                    OpResult result = null;
                    Exception error = null;
                    try { result = InstallerCore.Install(gamePath, false, LogAsync); }
                    catch (Exception ex) { error = ex; }

                    CompleteAsyncOp(delegate
                    {
                        SetGlobalProgress(false, 0);
                        if (error != null)
                        {
                            HandleOperationException(Loc.T("Не удалось подготовить мод", "Failed to Prepare Mod"), error);
                            RefreshFastState();
                            return;
                        }
                        if (!result.Success)
                        {
                            Log(Loc.T("НЕ УДАЛОСЬ ПОДГОТОВИТЬ МОД: ", "FAILED TO PREPARE MOD: ") + result.Message);
                            DialogResult choice = MessageBox.Show(this,
                                result.Message + Loc.T("\n\nЗапустить Hearthstone без мода?", "\n\nLaunch Hearthstone without the mod?"),
                                "SpeedMod", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                            RefreshFastState();
                            if (choice != DialogResult.Yes) return;
                        }
                        else if (hadDirty && !hadConfig)
                        {
                            SaveSettings(true);
                        }
                        LaunchProcessAndMaybeClose();
                    });
                });
                return;
            }

            LaunchProcessAndMaybeClose();
        }

        private void LaunchProcessAndMaybeClose()
        {
            try
            {
                Log(Loc.T("Запуск Hearthstone…", "Launching Hearthstone…"));
                InstallerCore.LaunchGame(_resolvedGame);
                Log(Loc.T("Игра запущена.", "Game launched."));

                if (_closeOnLaunchToggle.Checked) BeginInvoke(new Action(delegate { Close(); }));
                else RefreshFastState();
            }
            catch (Exception ex)
            {
                Log(Loc.T("ОШИБКА запуска: ", "Launch ERROR: ") + ex.Message);
                MessageBox.Show(this, ex.Message, Loc.T("Не удалось запустить игру", "Failed to Launch Game"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void HandleOperationException(string title, Exception ex)
        {
            Log(Loc.T("ОШИБКА: ", "ERROR: ") + ex.Message);
            if (ex is UnauthorizedAccessException)
            {
                DialogResult res = MessageBox.Show(this,
                    Loc.T("Нет прав на запись в папку игры (обычно из-за Program Files).\n\nПерезапустить SpeedModLauncher от имени администратора?",
                          "Write access to the game folder was denied (usually Program Files).\n\nRestart SpeedModLauncher as Administrator?"),
                    title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (res == DialogResult.Yes) TryRestartElevated();
                return;
            }
            MessageBox.Show(this, ex.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        private void TryRestartElevated()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                Close();
            }
            catch (Exception ex)
            {
                Log(Loc.T("Не удалось перезапустить с правами администратора: ", "Failed to restart elevated: ") + ex.Message);
            }
        }

        private bool EnsureGameSelected()
        {
            if (!string.IsNullOrEmpty(_resolvedGame) && InstallerCore.LooksLikeHearthstone(_resolvedGame))
            {
                return true;
            }
            MessageBox.Show(this,
                Loc.T("Сначала укажите папку игры кнопкой «Обзор…».",
                      "First select the game folder using \"Browse…\"."),
                "SpeedMod", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        // ------------------------------------------------------------------ live controls & settings

        private void ApplyDefaults()
        {
            _loadingUi = true;
            try
            {
                ApplyConfigToUi(new SpeedConfig());
                ClearDirty();
            }
            finally
            {
                _loadingUi = false;
            }
        }

        private void ApplyConfigToUi(SpeedConfig cfg)
        {
            decimal maxDec = (decimal)Math.Round(cfg.MaxSpeed);
            if (maxDec < _maxStepper.MinValue) maxDec = _maxStepper.MinValue;
            if (maxDec > _maxStepper.MaxValue) maxDec = _maxStepper.MaxValue;
            _maxStepper.SetValueSilent(maxDec);

            _speedSlider.MaxValue = (float)maxDec;
            _speedSlider.SetValueSilent(cfg.Speed);
            UpdateSpeedReadoutStyle();
            if (_speedSlider.Value > 1.01f) _rememberedSpeed = _speedSlider.Value;

            _autoMenuStepper.MaxValue = maxDec;
            _autoShopStepper.MaxValue = maxDec;
            _autoCombatStepper.MaxValue = maxDec;
            _autoSpeedToggle.SetCheckedSilent(cfg.AutoSpeed);
            _autoMenuStepper.SetValueSilent((decimal)cfg.AutoMenuSpeed);
            _autoShopStepper.SetValueSilent((decimal)cfg.AutoShopSpeed);
            _autoCombatStepper.SetValueSilent((decimal)cfg.AutoCombatSpeed);
            _autoRampStepper.SetValueSilent((decimal)Math.Round(cfg.CombatRampSeconds));
            UpdateAutoSpeedControlsState();

            decimal step = (decimal)cfg.Step;
            if (step < _stepStepper.MinValue) step = _stepStepper.MinValue;
            if (step > _stepStepper.MaxValue) step = _stepStepper.MaxValue;
            _stepStepper.SetValueSilent(step);

            _showOverlayToggle.SetCheckedSilent(cfg.ShowOverlay);
            _showBgHelperToggle.SetCheckedSilent(cfg.ShowBgHelper);
            _showStatusToggle.SetCheckedSilent(cfg.ShowStatus);
            _showOpponentMemoryToggle.SetCheckedSilent(cfg.ShowOpponentMemory);
            _showPingOverlayToggle.SetCheckedSilent(cfg.ShowPingOverlay);
            _lockOverlayToggle.SetCheckedSilent(cfg.LockOverlayPosition);

            _scaleSlider.SetValueSilent(cfg.OverlayScale);
            _scaleValueLabel.Text = Math.Round(_scaleSlider.Value * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
            _opacitySlider.SetValueSilent(cfg.OverlayOpacity);
            _opacityValueLabel.Text = Math.Round(_opacitySlider.Value * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";

            SelectKey(_keyDown, cfg.KeySpeedDown);
            SelectKey(_keyUp, cfg.KeySpeedUp);
            SelectKey(_keyReset, cfg.KeyReset);
            SelectKey(_keyMax, cfg.KeyMax);
            SelectKey(_keyReconnect, cfg.KeyReconnect);
            SelectKey(_keyBgPanel, cfg.KeyBgPanel);
        }

        private void SliderChanged()
        {
            if (_loadingUi) return;
            UpdateSpeedReadoutStyle();
            if (_speedSlider.Value > 1.01f) _rememberedSpeed = _speedSlider.Value;
            MarkDirty();
        }

        private void UpdateSpeedReadoutStyle()
        {
            float v = _speedSlider.Value;
            string txt = "x" + FormatSpeed(v);
            bool boosted = v > 1.01f;

            _speedReadout.Text = txt;
            _speedReadout.Lit = boosted;
            _speedReadout.ForeColor = boosted ? Theme.GoldBright : Theme.TextMuted;
            _speedReadout.BorderColor = boosted ? Theme.GoldBorder : Theme.InputBorder;
            _speedReadout.FillColor = boosted ? Color.FromArgb(46, 36, 18) : Theme.InputBg;

            if (_autoSpeedToggle.Checked)
            {
                _headerSpeedBadge.Text = "AUTO";
                _headerSpeedBadge.Look = PillLook.TealPlate;
                _headerSpeedBadge.ForeColor = Theme.TealHover;
                _headerSpeedBadge.BorderColor = Theme.Teal;
                _headerSpeedBadge.FillColor = Color.FromArgb(16, 46, 45);
            }
            else
            {
                _headerSpeedBadge.Text = txt;
                _headerSpeedBadge.Look = boosted ? PillLook.GoldPlate : PillLook.BronzePlate;
                _headerSpeedBadge.ForeColor = boosted ? Theme.GoldBright : Theme.TextMuted;
                _headerSpeedBadge.BorderColor = boosted ? Theme.GoldBorder : Theme.InputBorder;
                _headerSpeedBadge.FillColor = boosted ? Theme.GoldBg : Theme.InputBg;
            }

            float maxVal = (float)_maxStepper.Value;
            for (int i = 0; i < _presetButtons.Length; i++)
            {
                float pv = PresetValues[i] < 0f ? maxVal : Math.Min(maxVal, PresetValues[i]);
                bool isMatch = Math.Abs(v - pv) < 0.05f && (PresetValues[i] >= 0f || v >= maxVal - 0.05f);
                _presetButtons[i].Style = isMatch ? ButtonStyle.GoldAccent : ButtonStyle.Subtle;
            }
        }

        private void AdjustSpeedBy(float delta)
        {
            float next = _speedSlider.Value + delta;
            if (next < _speedSlider.MinValue) next = _speedSlider.MinValue;
            if (next > _speedSlider.MaxValue) next = _speedSlider.MaxValue;
            _speedSlider.Value = next;
            ApplyQuickControlChange();
        }

        private void SetSpeedDirect(float value)
        {
            if (_speedSlider.Value > 1.01f) _rememberedSpeed = _speedSlider.Value;
            _speedSlider.Value = value;
            ApplyQuickControlChange();
        }

        private void ToggleSpeedFromLauncher()
        {
            if (_speedSlider.Value > 1.01f)
            {
                _rememberedSpeed = _speedSlider.Value;
                _speedSlider.Value = 1f;
            }
            else if (_rememberedSpeed > 1.01f)
            {
                _speedSlider.Value = Math.Min(_speedSlider.MaxValue, _rememberedSpeed);
            }
            ApplyQuickControlChange();
        }

        private void ApplyQuickControlChange()
        {
            if (_loadingUi) return;
            if (string.IsNullOrEmpty(_resolvedGame) || !InstallerCore.LooksLikeHearthstone(_resolvedGame)) return;
            string cfgPath = InstallerCore.ConfigPathFor(_resolvedGame);
            if (File.Exists(cfgPath)) SaveSettings(true);
            else MarkDirty();
        }

        private void DoResetOverlayPositions()
        {
            SpeedConfig defaults = new SpeedConfig();
            if (!string.IsNullOrEmpty(_resolvedGame) && File.Exists(InstallerCore.ConfigPathFor(_resolvedGame)))
            {
                try
                {
                    SpeedConfig cfg = InstallerCore.LoadConfig(_resolvedGame);
                    cfg.OverlayX = defaults.OverlayX;
                    cfg.OverlayY = defaults.OverlayY;
                    cfg.BgPanelX = defaults.BgPanelX;
                    cfg.BgPanelY = defaults.BgPanelY;
                    InstallerCore.SaveConfig(_resolvedGame, cfg);
                    _config = cfg;
                    _lastConfigStamp = File.GetLastWriteTimeUtc(InstallerCore.ConfigPathFor(_resolvedGame));
                }
                catch (Exception ex)
                {
                    HandleOperationException(Loc.T("Ошибка сброса позиций", "Failed to Reset Positions"), ex);
                    return;
                }
            }
            Log(Loc.T("Позиции плашки скорости и окна БГ сброшены на стандартные.", "Overlay & BG panel positions reset to defaults."));
            MessageBox.Show(this,
                Loc.T("Позиции оверлеев возвращены на стандартные места экрана.", "Overlay positions have been reset to defaults."),
                "SpeedMod", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void DoLauncherReconnect()
        {
            if (!EnsureGameSelected()) return;
            if (!InstallerCore.IsGameRunning())
            {
                MessageBox.Show(this, Loc.T("Hearthstone сейчас не запущен.", "Hearthstone is not running right now."), "SpeedMod",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshFastState();
                return;
            }

            try
            {
                InstallerCore.TriggerReconnect(_resolvedGame);
                _reconnectCooldownUntil = DateTime.UtcNow.AddSeconds(4.0);
                Log(Loc.T("Отправлен сигнал переподключения в запущенную игру.", "Sent reconnect signal to running game."));
                UpdateActionStates(_lastStatus);
            }
            catch (Exception ex)
            {
                HandleOperationException(Loc.T("Не удалось отправить сигнал переподключения", "Failed to Send Reconnect Signal"), ex);
            }
        }

        private void ResetToDefaults()
        {
            ApplyDefaults();
            if (!string.IsNullOrEmpty(_resolvedGame) && File.Exists(InstallerCore.ConfigPathFor(_resolvedGame)))
            {
                MarkDirty();
                Log(Loc.T("Значения сброшены на стандартные (нажмите «Сохранить настройки» для записи).",
                          "Reset to defaults (click \"Save Settings\" to write config)."));
            }
        }

        private void LoadSettings()
        {
            if (string.IsNullOrEmpty(_resolvedGame)) return;
            _loadingUi = true;
            try
            {
                string cfgPath = InstallerCore.ConfigPathFor(_resolvedGame);
                _config = InstallerCore.LoadConfig(_resolvedGame);
                _lastConfigStamp = File.Exists(cfgPath) ? File.GetLastWriteTimeUtc(cfgPath) : DateTime.MinValue;
                if (_config != null && !string.IsNullOrEmpty(_config.Language))
                {
                    string normalized = Loc.Normalize(_config.Language);
                    if (_lastSyncedConfigLang != normalized)
                    {
                        _lastSyncedConfigLang = normalized;
                        if (normalized != Loc.Setting)
                        {
                            Loc.SetLanguage(normalized);
                            InstallerCore.SaveLauncherPref("Language", Loc.Setting);
                            ApplyLocalization();
                        }
                    }
                }
                ApplyConfigToUi(_config);
                ClearDirty();
            }
            finally
            {
                _loadingUi = false;
            }
        }

        private bool SaveSettings(bool silent)
        {
            if (!EnsureGameSelected()) return false;
            InstallStatus status = InstallerCore.GetStatus(_resolvedGame, false);
            if (!status.ConfigExists)
            {
                if (!silent)
                {
                    MessageBox.Show(this,
                        Loc.T("Конфиг ещё не создан. Сначала установите мод.", "Config does not exist yet. Install the mod first."),
                        "SpeedMod", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return false;
            }

            string kDown = SelectedKey(_keyDown);
            string kUp = SelectedKey(_keyUp);
            string kReset = SelectedKey(_keyReset);
            string kMax = SelectedKey(_keyMax);
            string kRec = SelectedKey(_keyReconnect);
            string kBg = SelectedKey(_keyBgPanel);

            if (HasDuplicateHotkeys(kDown, kUp, kReset, kMax, kRec, kBg))
            {
                MessageBox.Show(this,
                    Loc.T("Нельзя назначить одну и ту же клавишу сразу на два действия.\nВыберите разные клавиши (или «None» для ненужных).",
                          "Cannot bind the same key to two actions.\nPick distinct keys (or \"None\" to disable)."),
                    Loc.T("Конфликт горячих клавиш", "Hotkey Conflict"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            try
            {
                SpeedConfig config = InstallerCore.LoadConfig(_resolvedGame);
                config.Speed = _speedSlider.Value;
                config.Step = (float)_stepStepper.Value;
                config.MaxSpeed = (float)_maxStepper.Value;
                config.AutoSpeed = _autoSpeedToggle.Checked;
                config.AutoMenuSpeed = (float)_autoMenuStepper.Value;
                config.AutoShopSpeed = (float)_autoShopStepper.Value;
                config.AutoCombatSpeed = (float)_autoCombatStepper.Value;
                config.CombatRampSeconds = (float)_autoRampStepper.Value;
                config.ShowStatus = _showStatusToggle.Checked;
                config.ShowOverlay = _showOverlayToggle.Checked;
                config.ShowBgHelper = _showBgHelperToggle.Checked;
                config.ShowOpponentMemory = _showOpponentMemoryToggle.Checked;
                config.ShowPingOverlay = _showPingOverlayToggle.Checked;
                config.LockOverlayPosition = _lockOverlayToggle.Checked;
                config.OverlayScale = _scaleSlider.Value;
                config.OverlayOpacity = _opacitySlider.Value;
                config.Language = Loc.Setting;
                config.KeySpeedDown = kDown;
                config.KeySpeedUp = kUp;
                config.KeyReset = kReset;
                config.KeyMax = kMax;
                config.KeyReconnect = kRec;
                config.KeyBgPanel = kBg;

                InstallerCore.SaveConfig(_resolvedGame, config);
                _config = config;
                _lastConfigStamp = File.GetLastWriteTimeUtc(InstallerCore.ConfigPathFor(_resolvedGame));
                ClearDirty();

                if (!silent)
                {
                    Log(Loc.T(
                        "Настройки сохранены: скорость x" + FormatSpeed(config.Speed) + ", оверлей " + (config.ShowOverlay ? "вкл" : "выкл") + ", реконнект " + config.KeyReconnect + ".",
                        "Settings saved: speed x" + FormatSpeed(config.Speed) + ", overlay " + (config.ShowOverlay ? "on" : "off") + ", reconnect " + config.KeyReconnect + "."));
                    if (InstallerCore.IsGameRunning())
                    {
                        Log(Loc.T("Игра запущена — новые настройки применятся автоматически.",
                                  "Game is running — new settings will apply automatically."));
                    }
                    _saveSettingsButton.Text = Loc.T("Сохранено ✓", "Saved ✓");
                    _saveSettingsButton.Style = ButtonStyle.Secondary;
                    _saveFlashTimer.Stop();
                    _saveFlashTimer.Start();
                }
                return true;
            }
            catch (Exception ex)
            {
                HandleOperationException(Loc.T("Ошибка сохранения настроек", "Failed to Save Settings"), ex);
                return false;
            }
        }

        private static bool HasDuplicateHotkeys(params string[] keys)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < keys.Length; i++)
            {
                string k = keys[i];
                if (string.IsNullOrEmpty(k) || string.Equals(k, "None", StringComparison.OrdinalIgnoreCase)) continue;
                if (!seen.Add(k)) return true;
            }
            return false;
        }

        private static void SelectKey(DarkComboBox box, string value)
        {
            for (int i = 0; i < box.Items.Count; i++)
            {
                KeyChoiceItem item = box.Items[i] as KeyChoiceItem;
                if (item != null && string.Equals(item.Code, value, StringComparison.OrdinalIgnoreCase))
                {
                    box.SelectedIndex = i;
                    return;
                }
            }
            box.SelectedIndex = box.Items.Count > 1 ? 1 : 0;
        }

        private static string SelectedKey(DarkComboBox box)
        {
            KeyChoiceItem item = box.SelectedItem as KeyChoiceItem;
            return item != null ? item.Code : "F1";
        }

        private void MarkDirty()
        {
            if (_loadingUi) return;
            _dirty = true;
            _saveFlashTimer.Stop();
            _saveSettingsButton.Text = Loc.T("Сохранить настройки *", "Save Settings *");
            _saveSettingsButton.Style = ButtonStyle.GoldAccent;
            _settingsHint.Text = Loc.T(
                "Есть несохранённые изменения (применятся после сохранения или запуска).",
                "Unsaved changes (will apply on Save or Launch).");
            _settingsHint.ForeColor = Theme.Amber;
        }

        private void ClearDirty()
        {
            _dirty = false;
            _saveSettingsButton.Text = Loc.T("Сохранить настройки", "Save Settings");
            _saveSettingsButton.Style = ButtonStyle.Secondary;
            _settingsHint.Text = Loc.T(
                "Изменения применяются в запущенной игре автоматически.",
                "Changes apply automatically in a running game.");
            _settingsHint.ForeColor = Theme.TextMuted;
        }

        private static string FormatSpeed(float speed)
        {
            return speed.ToString("0.##", CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ embedded BG browser (Page 2)

        private void SelectEmbeddedBgTab(int tab)
        {
            _bgActiveTab = tab;
            for (int i = 0; i < _bgTabButtons.Length; i++)
            {
                _bgTabButtons[i].Style = (i == _bgActiveTab) ? ButtonStyle.PrimaryBlue : ButtonStyle.Subtle;
            }
            PopulateEmbeddedBgList();
        }

        private void RebuildEmbeddedCardIndex()
        {
            _bgCardNameByDbf.Clear();
            if (_bgDb == null) return;
            for (int i = 0; i < _bgDb.CardRefs.Count; i++)
            {
                BgCardRef r = _bgDb.CardRefs[i];
                if (r.DbfId > 0 && !string.IsNullOrEmpty(r.NameRu)) _bgCardNameByDbf[r.DbfId] = r.NameRu;
            }
        }

        private static bool EmbeddedMatches(string query, params string[] fields)
        {
            if (string.IsNullOrEmpty(query)) return true;
            for (int i = 0; i < fields.Length; i++)
            {
                if (!string.IsNullOrEmpty(fields[i]) && fields[i].ToLowerInvariant().IndexOf(query, StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        private void PopulateEmbeddedBgList()
        {
            _bgFilteredItems.Clear();
            _bgListBox.BeginUpdate();
            _bgListBox.Items.Clear();

            string query = (_bgSearchHost.InnerBox.Text ?? string.Empty).Trim().ToLowerInvariant();
            if (_bgDb == null && _bgActiveTab != 4)
            {
                _bgListCard.Title = Loc.T("Список", "List");
                _bgListBox.EndUpdate();
                RenderEmbeddedBgDetail();
                return;
            }

            if (_bgActiveTab == 0)
            {
                _bgListCard.Title = Loc.T("Мета-компы", "Meta Comps");
                for (int i = 0; i < _bgDb.Comps.Count; i++)
                {
                    BgCompEntry c = _bgDb.Comps[i];
                    string tribe = c.PrimaryTribe > 0 ? BgDataCore.GetRaceNameRu(c.PrimaryTribe) : "";
                    if (EmbeddedMatches(query, c.Name, tribe, c.Summary))
                    {
                        _bgFilteredItems.Add(c);
                        _bgListBox.Items.Add("[T" + c.Tier + "] " + c.Name +
                            (c.AvgPlacement > 0f ? (" (" + c.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture) + ")") : ""));
                    }
                }
            }
            else if (_bgActiveTab == 1)
            {
                _bgListCard.Title = Loc.T("Хрономальная таверна", "Timewarped Tavern");
                for (int i = 0; i < _bgDb.Timewarped.Count; i++)
                {
                    BgTimewarpEntry tw = _bgDb.Timewarped[i];
                    if (EmbeddedMatches(query, tw.NameRu, tw.TextRu, BgDataCore.FormatWarpTier(tw)))
                    {
                        _bgFilteredItems.Add(tw);
                        string prefix = string.Equals(tw.WarpTier, "Minor", StringComparison.OrdinalIgnoreCase) ? Loc.T("Х6", "T6") : Loc.T("Х9", "T9");
                        _bgListBox.Items.Add("[" + prefix + "·" + tw.Cost + "] " + tw.NameRu);
                    }
                }
            }
            else if (_bgActiveTab == 2)
            {
                _bgListCard.Title = Loc.T("Уникальные и S15", "Unique & S15");
                for (int i = 0; i < _bgDb.UniqueCards.Count; i++)
                {
                    BgUniqueCardEntry u = _bgDb.UniqueCards[i];
                    string k = u.Kind == "S15" ? "S15" : (u.Kind == "T7" ? "T7" : (u.Kind == "Buddy" ? Loc.T("Комп.", "Buddy") : (u.Kind == "Prize" ? Loc.T("Приз", "Prize") : Loc.T("Квест", "Quest"))));
                    if (EmbeddedMatches(query, u.NameRu, k, u.OwnerHeroNameRu, u.TextRu))
                    {
                        _bgFilteredItems.Add(u);
                        _bgListBox.Items.Add("[" + k + "] " + u.NameRu);
                    }
                }
            }
            else if (_bgActiveTab == 3)
            {
                _bgListCard.Title = Loc.T("Герои", "Heroes");
                for (int i = 0; i < _bgDb.Heroes.Count; i++)
                {
                    BgHeroEntry h = _bgDb.Heroes[i];
                    if (EmbeddedMatches(query, h.NameRu, h.Tier, h.CurveName, h.Tip))
                    {
                        _bgFilteredItems.Add(h);
                        _bgListBox.Items.Add("[" + h.Tier + "] " + h.NameRu +
                            (h.AvgPlacement > 0f ? (" (" + h.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture) + ")") : ""));
                    }
                }
            }
            else
            {
                _bgListCard.Title = Loc.T("История матчей", "Match History");
                if (_bgHistory == null && !string.IsNullOrEmpty(_resolvedGame)) _bgHistory = BgDataCore.LoadHistory(_resolvedGame);
                List<BgMatchRecord> matches = _bgHistory != null ? _bgHistory.Matches : new List<BgMatchRecord>();
                for (int i = 0; i < matches.Count; i++)
                {
                    BgMatchRecord m = matches[i];
                    if (EmbeddedMatches(query, m.HeroName, m.DateUtc))
                    {
                        _bgFilteredItems.Add(m);
                        _bgListBox.Items.Add((m.Placement > 0 ? ("#" + m.Placement + " ") : "") + m.HeroName + " · " + m.Turns + Loc.T(" х.", "t"));
                    }
                }
            }

            if (_bgListBox.Items.Count > 0) _bgListBox.SelectedIndex = 0;
            _bgListBox.EndUpdate();
            _bgListCard.Invalidate();
            RenderEmbeddedBgDetail();
        }

        private void DrawEmbeddedBgListItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _bgListBox.Items.Count) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            if (sel)
            {
                using (LinearGradientBrush br = new LinearGradientBrush(e.Bounds, Color.FromArgb(128, 88, 34), Color.FromArgb(78, 52, 20), 90f))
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
                using (SolidBrush br = new SolidBrush(e.Index % 2 == 0 ? Theme.InputBg : Color.FromArgb(28, 18, 11)))
                {
                    e.Graphics.FillRectangle(br, e.Bounds);
                }
            }
            Rectangle r = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 14), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, _bgListBox.Items[e.Index].ToString(), Font, r,
                sel ? Color.FromArgb(255, 244, 214) : Theme.TextPrimary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private void RenderEmbeddedBgDetail()
        {
            int idx = _bgListBox.SelectedIndex;
            if (idx < 0 || idx >= _bgFilteredItems.Count)
            {
                _bgDetailTitle.Text = Loc.T("Ничего не выбрано", "Nothing selected");
                _bgDetailSub.Text = string.Empty;
                _bgDetailBodyHost.InnerBox.Text = string.Empty;
                return;
            }

            object obj = _bgFilteredItems[idx];
            StringBuilder sb = new StringBuilder();

            if (obj is BgCompEntry)
            {
                BgCompEntry c = (BgCompEntry)obj;
                _bgDetailTitle.Text = "[" + Loc.T("Тир ", "Tier ") + c.Tier + "] " + c.Name;
                _bgDetailSub.Text = (c.PrimaryTribe > 0 ? (Loc.T("Раса: ", "Tribe: ") + BgDataCore.GetRaceNameRu(c.PrimaryTribe)) : Loc.T("Гибрид", "Menagerie")) +
                    (c.AvgPlacement > 0f ? (Loc.T(" · Среднее место: ", " · Avg Place: ") + c.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture)) : "");
                sb.AppendLine(Loc.T("Ключевые карты (Core):", "Core Cards:"));
                AppendCardNames(sb, c.CoreDbfIds);
                if (!string.IsNullOrEmpty(c.Summary)) { sb.AppendLine(); sb.AppendLine(Loc.T("Суть: ", "Summary: ") + c.Summary); }
                if (!string.IsNullOrEmpty(c.HowToPlay)) { sb.AppendLine(); sb.AppendLine(Loc.T("Как играть: ", "How to play: ") + c.HowToPlay); }
            }
            else if (obj is BgTimewarpEntry)
            {
                BgTimewarpEntry tw = (BgTimewarpEntry)obj;
                _bgDetailTitle.Text = tw.NameRu;
                _bgDetailSub.Text = BgDataCore.FormatWarpTier(tw) + " · " + tw.Cost + Loc.T(" Хронума", " Chronum") +
                    (tw.AvgPlacement > 0f ? (Loc.T(" · Ср. место: ", " · Avg: ") + tw.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture)) : "");
                sb.AppendLine(tw.TextRu);
            }
            else if (obj is BgUniqueCardEntry)
            {
                BgUniqueCardEntry u = (BgUniqueCardEntry)obj;
                _bgDetailTitle.Text = u.NameRu;
                _bgDetailSub.Text = u.Kind + (u.Tier > 0 ? (" · T" + u.Tier) : "") + ((u.Atk > 0 || u.Hp > 0) ? (" · " + u.Atk + "/" + u.Hp) : "");
                sb.AppendLine(u.TextRu);
            }
            else if (obj is BgHeroEntry)
            {
                BgHeroEntry h = (BgHeroEntry)obj;
                _bgDetailTitle.Text = "[" + Loc.T("Тир ", "Tier ") + h.Tier + "] " + h.NameRu;
                _bgDetailSub.Text = (h.AvgPlacement > 0f ? (Loc.T("Ср. место: ", "Avg: ") + h.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture)) : "") +
                    Loc.T(" · Броня: ", " · Armor: ") + h.Armor;
                if (!string.IsNullOrEmpty(h.CurveName)) { sb.AppendLine(Loc.T("Кривая: ", "Curve: ") + h.CurveName); sb.AppendLine(); }
                if (!string.IsNullOrEmpty(h.Tip)) sb.AppendLine(h.Tip);
            }
            else if (obj is BgMatchRecord)
            {
                BgMatchRecord m = (BgMatchRecord)obj;
                _bgDetailTitle.Text = (m.Placement > 0 ? (Loc.T("Место #", "Place #") + m.Placement + " · ") : "") + m.HeroName;
                _bgDetailSub.Text = m.DateUtc + Loc.T(" · Ходов: ", " · Turns: ") + m.Turns;
                if (m.FinalBoard != null)
                {
                    for (int i = 0; i < m.FinalBoard.Count; i++) sb.AppendLine("  • " + m.FinalBoard[i]);
                }
            }
            _bgDetailBodyHost.InnerBox.Text = sb.ToString();
        }

        private void AppendCardNames(StringBuilder sb, List<int> dbfs)
        {
            if (dbfs == null || dbfs.Count == 0) { sb.AppendLine("  —"); return; }
            for (int i = 0; i < dbfs.Count; i++)
            {
                string name;
                if (!_bgCardNameByDbf.TryGetValue(dbfs[i], out name)) name = "#" + dbfs[i].ToString(CultureInfo.InvariantCulture);
                sb.AppendLine("  • " + name);
            }
        }

        // ------------------------------------------------------------------ diagnostics & progress helpers

        private void SetGlobalProgress(bool active, int value)
        {
            _progressBar.Active = active;
            _progressBar.Value = value;
            _overviewProgress.Active = active;
            _overviewProgress.Value = value;
        }

        private void SetGlobalProgressValue(int value)
        {
            _progressBar.Value = value;
            _overviewProgress.Value = value;
        }

        private void LoadPlayerLog()
        {
            Log("");
            Log(Loc.T("--- Строки [SpeedMod] из Player.log ---", "--- [SpeedMod] Lines from Player.log ---"));
            string path = InstallerCore.FindPlayerLogPath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                Log(Loc.T("Файл Player.log не найден (" + (path ?? "?") + "). Запустите Hearthstone хотя бы раз.",
                          "Player.log not found (" + (path ?? "?") + "). Launch Hearthstone at least once."));
                return;
            }

            string[] lines = InstallerCore.ReadModLogLines(40);
            if (lines.Length == 0)
            {
                Log(Loc.T("Записей [SpeedMod] в Player.log пока нет.", "No [SpeedMod] entries in Player.log yet."));
                return;
            }
            for (int i = 0; i < lines.Length; i++) Log(lines[i]);
        }

        private void CopyLog()
        {
            string text = _logHost.InnerBox.Text;
            if (!string.IsNullOrEmpty(text)) Clipboard.SetText(text);
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
            UpdateActionStates(_lastStatus);
        }

        private void CompleteAsyncOp(Action onUi)
        {
            if (IsDisposed) return;
            try { BeginInvoke(new Action(delegate { SetBusy(false); onUi(); })); }
            catch { }
        }

        private void LogAsync(string message)
        {
            if (IsDisposed) return;
            try { BeginInvoke(new Action(delegate { Log(message); })); }
            catch { }
        }

        private void Log(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                _logHost.InnerBox.AppendText(Environment.NewLine);
                return;
            }
            _logHost.InnerBox.AppendText(message + Environment.NewLine);
        }

        // ------------------------------------------------------------------ BG Database & Updater

        private void RefreshBgDbBanner()
        {
            _bgDb = BgDataCore.LoadDatabase(_resolvedGame);
            if (!string.IsNullOrEmpty(_resolvedGame)) _bgHistory = BgDataCore.LoadHistory(_resolvedGame);
            RebuildEmbeddedCardIndex();

            if (_bgDb == null)
            {
                string emptyMsg = Loc.T("База БГ: не загружена (нажмите «Обновить базу БГ»)", "BG Database: not loaded (click \"Update BG DB\")");
                _bgSummaryLabel.Text = emptyMsg;
                _bgSummaryLabel.ForeColor = Theme.Amber;
                _bgOverviewLabel.Text = emptyMsg;
                _bgOverviewLabel.ForeColor = Theme.Amber;
            }
            else
            {
                string summary = string.Format(CultureInfo.InvariantCulture,
                    Loc.T("База БГ: {0} компов · {1} карт Хрономалии · {2} уник. · {3} героев",
                          "BG Database: {0} comps · {1} Timewarped · {2} unique · {3} heroes"),
                    _bgDb.Comps.Count, _bgDb.Timewarped.Count, _bgDb.UniqueCards.Count, _bgDb.Heroes.Count);
                _bgSummaryLabel.Text = summary;
                _bgSummaryLabel.ForeColor = Theme.Green;
                _bgOverviewLabel.Text = summary;
                _bgOverviewLabel.ForeColor = Theme.Green;
            }

            if (_activePage == 2) PopulateEmbeddedBgList();
        }

        private void OpenBgBrowser()
        {
            if (_bgDb == null) _bgDb = BgDataCore.LoadDatabase(_resolvedGame);
            using (BgBrowserForm dlg = new BgBrowserForm(_resolvedGame, Icon, _bgDb, delegate(BgDatabase updated)
            {
                _bgDb = updated;
                RefreshBgDbBanner();
            }))
            {
                dlg.ShowDialog(this);
            }
        }

        private void DoUpdateBgDatabase(bool silent)
        {
            if (_bgUpdating) return;
            _bgUpdating = true;
            UpdateActionStates(_lastStatus);
            string updatingMsg = Loc.T("База БГ: обновление из публичных источников...", "BG Database: updating from public sources...");
            _bgSummaryLabel.Text = updatingMsg;
            _bgSummaryLabel.ForeColor = Theme.TextMuted;
            _bgOverviewLabel.Text = updatingMsg;
            _bgOverviewLabel.ForeColor = Theme.TextMuted;

            if (!silent)
            {
                _bgProgressBar.Active = true;
                _bgProgressBar.Value = 5;
                SetGlobalProgress(true, 5);
                Log("");
                Log(Loc.T("--- Обновление базы Battlegrounds ---", "--- Updating Battlegrounds Database ---"));
            }

            string gamePath = _resolvedGame;
            ThreadPool.QueueUserWorkItem(delegate
            {
                OpResult res = BgDataCore.UpdateDatabase(gamePath,
                    silent ? (Action<string>)null : LogAsync,
                    delegate(int pct)
                    {
                        if (silent || IsDisposed) return;
                        try
                        {
                            BeginInvoke(new Action(delegate
                            {
                                _bgProgressBar.Value = pct;
                                SetGlobalProgressValue(pct);
                            }));
                        }
                        catch { }
                    });

                BgDatabase loaded = res.Success ? BgDataCore.LoadDatabase(gamePath) : null;
                if (IsDisposed) return;

                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        _bgUpdating = false;
                        if (!silent)
                        {
                            _bgProgressBar.Active = false;
                            _bgProgressBar.Value = 0;
                            SetGlobalProgress(false, 0);
                        }
                        if (loaded != null) _bgDb = loaded;
                        RefreshBgDbBanner();
                        UpdateActionStates(_lastStatus);
                        if (!silent && !res.Success)
                        {
                            MessageBox.Show(this, res.Message, Loc.T("Ошибка обновления базы БГ", "BG Database Update Error"),
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }));
                }
                catch { }
            });
        }

        private void StartBackgroundUpdateCheck(bool verbose)
        {
            if (_checkingAppUpdate || _selfUpdating) return;
            _checkingAppUpdate = true;
            ThreadPool.QueueUserWorkItem(delegate
            {
                UpdateCheckResult res = GitHubUpdater.CheckLatestRelease();
                if (IsDisposed) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        _checkingAppUpdate = false;
                        if (res.Success && res.UpdateAvailable)
                        {
                            _pendingAppUpdate = res;
                            _appUpdateButton.Visible = true;
                            _appUpdateButton.Text = Loc.T("Обновить ", "Update ") + res.TagName;
                            _toolTip.SetToolTip(_appUpdateButton, Loc.T(
                                "Доступна новая версия " + res.TagName + " на GitHub. Нажмите для автообновления.",
                                "New release " + res.TagName + " available on GitHub. Click to auto-update."));
                            Log(Loc.T("GitHub: найдено обновление SpeedMod ", "GitHub: update available — SpeedMod ") + res.TagName);
                        }
                        else
                        {
                            _pendingAppUpdate = null;
                            _appUpdateButton.Visible = false;
                            if (verbose && res.Success)
                            {
                                Log(Loc.T("GitHub: установлена актуальная версия v", "GitHub: up to date (v") + res.CurrentVersion + ").");
                            }
                        }
                        UpdateActionStates(_lastStatus);
                    }));
                }
                catch { }
            });
        }

        private void DoSelfUpdateFromGitHub()
        {
            if (_pendingAppUpdate == null || !_pendingAppUpdate.UpdateAvailable || _busy || _selfUpdating) return;
            string notes = string.IsNullOrEmpty(_pendingAppUpdate.ReleaseNotes)
                ? string.Empty
                : ("\n\n" + (_pendingAppUpdate.ReleaseNotes.Length > 360
                    ? _pendingAppUpdate.ReleaseNotes.Substring(0, 360) + "..."
                    : _pendingAppUpdate.ReleaseNotes));

            DialogResult ask = MessageBox.Show(this,
                Loc.T("Скачать и установить SpeedMod " + _pendingAppUpdate.TagName + " с GitHub?\nЛаунчер автоматически закроется и перезапустится с новой версией." + notes,
                      "Download and install SpeedMod " + _pendingAppUpdate.TagName + " from GitHub?\nThe launcher will close and restart with the new version automatically." + notes),
                Loc.T("Обновление SpeedMod", "Update SpeedMod"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ask != DialogResult.Yes) return;

            if (string.IsNullOrEmpty(_pendingAppUpdate.DownloadUrl))
            {
                try { Process.Start(_pendingAppUpdate.ReleaseUrl ?? GitHubUpdater.RepoHtmlUrl + "/releases"); }
                catch { }
                return;
            }

            _selfUpdating = true;
            SetBusy(true);
            SetGlobalProgress(true, 10);
            Log("");
            Log(Loc.T("--- Скачивание обновления SpeedMod " + _pendingAppUpdate.TagName + " ---",
                      "--- Downloading SpeedMod " + _pendingAppUpdate.TagName + " ---"));

            UpdateCheckResult info = _pendingAppUpdate;
            string currentExe = Application.ExecutablePath;
            ThreadPool.QueueUserWorkItem(delegate
            {
                OpResult res = GitHubUpdater.DownloadAndStartSelfUpdate(info, currentExe, delegate(int pct)
                {
                    try { if (!IsDisposed) BeginInvoke(new Action(delegate { SetGlobalProgressValue(pct); })); }
                    catch { }
                });
                if (IsDisposed) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        SetGlobalProgress(false, 0);
                        if (res.Success)
                        {
                            Log(res.Message);
                            Application.Exit();
                        }
                        else
                        {
                            _selfUpdating = false;
                            SetBusy(false);
                            Log(Loc.T("ОШИБКА обновления: ", "Update ERROR: ") + res.Message);
                            MessageBox.Show(this, res.Message, Loc.T("Ошибка обновления", "Update Error"),
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }));
                }
                catch { }
            });
        }
    }
}
