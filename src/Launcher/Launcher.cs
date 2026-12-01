using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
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
        private readonly Panel _headerPanel = new Panel();
        private readonly PictureBox _iconBox = new PictureBox();
        private readonly StatusPill _versionPill = new StatusPill();
        private readonly Label _subtitleLabel = new Label();
        private readonly RoundButton _appUpdateButton = new RoundButton();
        private readonly StatusPill _gameRunningPill = new StatusPill();
        private readonly RoundButton _langButton = new RoundButton();
        private readonly RoundButton _refreshButton = new RoundButton();

        private readonly DarkCard _statusCard = new DarkCard();
        private readonly DarkTextBoxHost _gamePathHost = new DarkTextBoxHost();
        private readonly RoundButton _browseButton = new RoundButton();
        private readonly RoundButton _openFolderButton = new RoundButton();
        private readonly Panel _statusDot = new Panel();
        private readonly Label _statusTitle = new Label();
        private readonly Label _statusDetail = new Label();
        private readonly Label _cascSummaryLabel = new Label();
        private readonly RoundButton _checkCascButton = new RoundButton();
        private readonly RoundButton _recoverCascButton = new RoundButton();
        private readonly Label _bgSummaryLabel = new Label();
        private readonly RoundButton _openBgBrowserButton = new RoundButton();
        private readonly RoundButton _updateBgButton = new RoundButton();

        private readonly RoundButton _launchButton = new RoundButton();
        private readonly RoundButton _installButton = new RoundButton();
        private readonly RoundButton _restoreButton = new RoundButton();
        private readonly DarkToggle _closeOnLaunchToggle = new DarkToggle();

        private readonly DarkCard _controlsCard = new DarkCard();
        private readonly RoundButton _minusButton = new RoundButton();
        private readonly DarkSlider _speedSlider = new DarkSlider();
        private readonly RoundButton _plusButton = new RoundButton();
        private readonly StatusPill _speedReadout = new StatusPill();
        private readonly RoundButton _resetQuickButton = new RoundButton();
        private readonly RoundButton _maxQuickButton = new RoundButton();
        private readonly RoundButton _reconnectButton = new RoundButton();

        private readonly DarkStepper _stepStepper = new DarkStepper();
        private readonly Label _stepLabel = new Label();
        private readonly DarkStepper _maxStepper = new DarkStepper();
        private readonly Label _maxLabel = new Label();
        private readonly DarkToggle _showOverlayToggle = new DarkToggle();
        private readonly DarkToggle _showBgHelperToggle = new DarkToggle();
        private readonly DarkToggle _showStatusToggle = new DarkToggle();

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

        private readonly DarkCard _logCard = new DarkCard();
        private readonly RoundButton _playerLogButton = new RoundButton();
        private readonly RoundButton _copyLogButton = new RoundButton();
        private readonly RoundButton _clearLogButton = new RoundButton();
        private readonly DarkProgressBar _progressBar = new DarkProgressBar();
        private readonly DarkTextBoxHost _logHost = new DarkTextBoxHost();

        private readonly ToolTip _toolTip = new ToolTip();
        private readonly System.Windows.Forms.Timer _pollTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _saveFlashTimer = new System.Windows.Forms.Timer();

        private string _resolvedGame;
        private InstallStatus _lastStatus;
        private CascDumpReport _cascReport;
        private OnlineBuildInfo _onlineInfo;
        private BgDatabase _bgDb;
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

            Text = Loc.T("SpeedMod Launcher — Hearthstone", "SpeedMod Launcher — Hearthstone");
            Font = new Font("Segoe UI", 9f);
            BackColor = Theme.Bg;
            ForeColor = Theme.TextPrimary;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;

            Icon icon = LoadAppIcon();
            if (icon != null)
            {
                Icon = icon;
            }

            ClientSize = new Size(920, 856);
            MinimumSize = new Size(920, 810);
            StartPosition = FormStartPosition.CenterScreen;

            BuildUi(icon);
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

        private void BuildUi(Icon appIcon)
        {
            int margin = 16;
            int cardW = ClientSize.Width - margin * 2;

            _toolTip.AutoPopDelay = 7000;
            _toolTip.InitialDelay = 400;
            _toolTip.ReshowDelay = 200;

            // ---- Header bar
            _headerPanel.Location = new Point(0, 0);
            _headerPanel.Size = new Size(ClientSize.Width, 68);
            _headerPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _headerPanel.BackColor = Theme.HeaderBg;
            _headerPanel.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.CardBorder, 1f))
                {
                    e.Graphics.DrawLine(p, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
                }
            };
            Controls.Add(_headerPanel);

            _iconBox.Location = new Point(18, 16);
            _iconBox.Size = new Size(36, 36);
            _iconBox.SizeMode = PictureBoxSizeMode.Zoom;
            _iconBox.BackColor = Theme.HeaderBg;
            if (appIcon != null)
            {
                _iconBox.Image = appIcon.ToBitmap();
            }
            _headerPanel.Controls.Add(_iconBox);

            Label title = new Label();
            title.Text = "SpeedMod";
            title.Font = new Font("Segoe UI Semibold", 15.5f);
            title.ForeColor = Theme.TextPrimary;
            title.BackColor = Theme.HeaderBg;
            title.AutoSize = true;
            title.Location = new Point(62, 11);
            _headerPanel.Controls.Add(title);

            _versionPill.Text = "v" + InstallerCore.AppVersion;
            _versionPill.ShowDot = false;
            _versionPill.FillColor = Theme.GoldBg;
            _versionPill.BorderColor = Theme.GoldBorder;
            _versionPill.ForeColor = Theme.GoldBright;
            _versionPill.Font = new Font("Segoe UI Semibold", 8.25f);
            Size pillTextSize = TextRenderer.MeasureText(_versionPill.Text, _versionPill.Font);
            _versionPill.Size = new Size(Math.Max(50, pillTextSize.Width + 18), Math.Max(22, pillTextSize.Height + 6));
            _headerPanel.Controls.Add(_versionPill);

            _subtitleLabel.Text = "Ускорение анимаций Hearthstone · оверлей · проверка CASC";
            _subtitleLabel.Font = new Font("Segoe UI", 8.75f);
            _subtitleLabel.ForeColor = Theme.TextMuted;
            _subtitleLabel.BackColor = Theme.HeaderBg;
            _subtitleLabel.AutoSize = false;
            _subtitleLabel.Size = new Size(358, 18);
            _subtitleLabel.AutoEllipsis = true;
            _headerPanel.Controls.Add(_subtitleLabel);

            Action layoutHeader = delegate
            {
                _versionPill.Location = new Point(
                    title.Right + 10,
                    title.Top + Math.Max(0, (title.Height - _versionPill.Height) / 2));
                _subtitleLabel.Location = new Point(64, Math.Max(41, title.Bottom + 1));
            };
            layoutHeader();
            title.SizeChanged += delegate { layoutHeader(); };
            Load += delegate { layoutHeader(); };

            // Right-side header controls (right to left: Refresh [94], Lang [86], GamePill [162], UpdateBtn [106])
            _refreshButton.Text = "Обновить";
            _refreshButton.IconKind = IconKind.Refresh;
            _refreshButton.Style = ButtonStyle.Subtle;
            _refreshButton.Font = new Font("Segoe UI Semibold", 8.5f);
            _refreshButton.Size = new Size(94, 28);
            _refreshButton.Location = new Point(_headerPanel.Width - 18 - 94, 20);
            _refreshButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _refreshButton.Click += delegate { RefreshAllWithCasc(); };
            _headerPanel.Controls.Add(_refreshButton);

            _langButton.Text = FormatLanguageButtonText();
            _langButton.Style = ButtonStyle.Subtle;
            _langButton.Font = new Font("Segoe UI Semibold", 8.25f);
            _langButton.Size = new Size(86, 28);
            _langButton.Location = new Point(_refreshButton.Left - 8 - 86, 20);
            _langButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _langButton.Click += delegate { CycleLanguage(); };
            _headerPanel.Controls.Add(_langButton);

            _gameRunningPill.Size = new Size(162, 28);
            _gameRunningPill.Location = new Point(_langButton.Left - 8 - 162, 20);
            _gameRunningPill.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _gameRunningPill.Text = "Игра не запущена";
            _headerPanel.Controls.Add(_gameRunningPill);

            _appUpdateButton.Text = "Update";
            _appUpdateButton.Style = ButtonStyle.GoldAccent;
            _appUpdateButton.Font = new Font("Segoe UI Semibold", 8.25f);
            _appUpdateButton.Size = new Size(106, 28);
            _appUpdateButton.Location = new Point(_gameRunningPill.Left - 8 - 106, 20);
            _appUpdateButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _appUpdateButton.Visible = false;
            _appUpdateButton.Click += delegate { DoSelfUpdateFromGitHub(); };
            _headerPanel.Controls.Add(_appUpdateButton);

            // ---- Card 1: Game folder, CASC & BG DB status
            _statusCard.Title = "Папка игры, CASC-дамп и база Battlegrounds";
            _statusCard.Location = new Point(margin, 78);
            _statusCard.Size = new Size(cardW, 184);
            _statusCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_statusCard);

            _gamePathHost.Location = new Point(16, 42);
            _gamePathHost.Size = new Size(cardW - 16 - 100 - 8 - 106 - 24, 28);
            _gamePathHost.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _gamePathHost.InnerBox.ReadOnly = true;
            _gamePathHost.InnerBox.TabStop = false;
            _gamePathHost.InnerBox.Font = new Font("Segoe UI", 9f);
            _statusCard.Controls.Add(_gamePathHost);

            _browseButton.Text = "Обзор…";
            _browseButton.Style = ButtonStyle.Secondary;
            _browseButton.Size = new Size(106, 28);
            _browseButton.Location = new Point(cardW - 16 - 100 - 8 - 106, 42);
            _browseButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _browseButton.Click += delegate { BrowseGame(); };
            _statusCard.Controls.Add(_browseButton);

            _openFolderButton.Text = "Папка";
            _openFolderButton.IconKind = IconKind.Folder;
            _openFolderButton.Style = ButtonStyle.Subtle;
            _openFolderButton.Size = new Size(100, 28);
            _openFolderButton.Location = new Point(cardW - 16 - 100, 42);
            _openFolderButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _openFolderButton.Click += delegate { OpenManagedFolder(); };
            _statusCard.Controls.Add(_openFolderButton);
            _toolTip.SetToolTip(_openFolderButton, "Открыть папку с файлами мода и SpeedMod.json");

            _statusDot.Location = new Point(16, 86);
            _statusDot.Size = new Size(10, 10);
            _statusDot.BackColor = Theme.CardBg;
            _statusDot.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(_statusDotColor))
                {
                    e.Graphics.FillEllipse(b, 0, 0, 9, 9);
                }
            };
            _statusCard.Controls.Add(_statusDot);

            _statusTitle.Location = new Point(34, 79);
            _statusTitle.AutoSize = true;
            _statusTitle.UseMnemonic = false;
            _statusTitle.Font = new Font("Segoe UI Semibold", 10.5f);
            _statusTitle.BackColor = Theme.CardBg;
            _statusTitle.ForeColor = Theme.TextPrimary;
            _statusCard.Controls.Add(_statusTitle);

            _statusDetail.Location = new Point(34, 101);
            _statusDetail.Size = new Size(cardW - 50, 18);
            _statusDetail.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _statusDetail.UseMnemonic = false;
            _statusDetail.Font = new Font("Segoe UI", 8.75f);
            _statusDetail.BackColor = Theme.CardBg;
            _statusDetail.ForeColor = Theme.TextMuted;
            _statusDetail.AutoEllipsis = true;
            _statusCard.Controls.Add(_statusDetail);

            _cascSummaryLabel.Location = new Point(16, 125);
            _cascSummaryLabel.Size = new Size(cardW - 16 - 164 - 8 - 130 - 26, 20);
            _cascSummaryLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _cascSummaryLabel.UseMnemonic = false;
            _cascSummaryLabel.Font = new Font("Segoe UI", 8.25f);
            _cascSummaryLabel.BackColor = Theme.CardBg;
            _cascSummaryLabel.ForeColor = Theme.TextMuted;
            _cascSummaryLabel.AutoEllipsis = true;
            _cascSummaryLabel.Text = "CASC: ожидание проверки...";
            _statusCard.Controls.Add(_cascSummaryLabel);

            _checkCascButton.Text = "Проверить CASC";
            _checkCascButton.Style = ButtonStyle.Subtle;
            _checkCascButton.Font = new Font("Segoe UI Semibold", 8.25f);
            _checkCascButton.Size = new Size(130, 25);
            _checkCascButton.Location = new Point(cardW - 16 - 164 - 8 - 130, 121);
            _checkCascButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _checkCascButton.Click += delegate { RunCascCheckManually(); };
            _statusCard.Controls.Add(_checkCascButton);
            _toolTip.SetToolTip(_checkCascButton, "Сверить Assembly-CSharp.dll с локальным хранилищем CASC, проверить 5 хуков мода и актуальный билд Blizzard");

            _recoverCascButton.Text = "Восстановить из CASC";
            _recoverCascButton.Style = ButtonStyle.Subtle;
            _recoverCascButton.Font = new Font("Segoe UI Semibold", 8.25f);
            _recoverCascButton.Size = new Size(164, 25);
            _recoverCascButton.Location = new Point(cardW - 16 - 164, 121);
            _recoverCascButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _recoverCascButton.Click += delegate { DoRecoverFromCasc(); };
            _statusCard.Controls.Add(_recoverCascButton);
            _toolTip.SetToolTip(_recoverCascButton, "Скачать/извлечь чистый ванильный Assembly-CSharp.dll из CASC с проверкой MD5 (полезно вместо Scan and Repair)");

            _bgSummaryLabel.Location = new Point(16, 154);
            _bgSummaryLabel.Size = new Size(cardW - 16 - 146 - 8 - 134 - 26, 20);
            _bgSummaryLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _bgSummaryLabel.Font = new Font("Segoe UI", 8.25f);
            _bgSummaryLabel.BackColor = Theme.CardBg;
            _bgSummaryLabel.ForeColor = Theme.TextMuted;
            _bgSummaryLabel.AutoEllipsis = true;
            _bgSummaryLabel.Text = "База БГ: проверка...";
            _statusCard.Controls.Add(_bgSummaryLabel);

            _openBgBrowserButton.Text = "Справочник БГ";
            _openBgBrowserButton.Style = ButtonStyle.Subtle;
            _openBgBrowserButton.Font = new Font("Segoe UI Semibold", 8.25f);
            _openBgBrowserButton.Size = new Size(134, 25);
            _openBgBrowserButton.Location = new Point(cardW - 16 - 146 - 8 - 134, 150);
            _openBgBrowserButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _openBgBrowserButton.Click += delegate { OpenBgBrowser(); };
            _statusCard.Controls.Add(_openBgBrowserButton);
            _toolTip.SetToolTip(_openBgBrowserButton, "Открыть справочник компов, Хрономальной таверны, механик S15, уникальных карт и истории БГ");

            _updateBgButton.Text = "Обновить базу БГ";
            _updateBgButton.Style = ButtonStyle.Subtle;
            _updateBgButton.Font = new Font("Segoe UI Semibold", 8.25f);
            _updateBgButton.Size = new Size(146, 25);
            _updateBgButton.Location = new Point(cardW - 16 - 146, 150);
            _updateBgButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _updateBgButton.Click += delegate { DoUpdateBgDatabase(false); };
            _statusCard.Controls.Add(_updateBgButton);
            _toolTip.SetToolTip(_updateBgButton, "Скачать свежие данные БГ с HearthstoneJSON, Firestone и HSReplay");

            // ---- Primary actions row
            int actionsY = 274;
            _launchButton.Text = "Запустить игру";
            _launchButton.Style = ButtonStyle.PrimaryBlue;
            _launchButton.Font = new Font("Segoe UI Semibold", 10f);
            _launchButton.Location = new Point(margin, actionsY);
            _launchButton.Size = new Size(188, 42);
            _launchButton.Click += delegate { DoLaunch(); };
            Controls.Add(_launchButton);
            _toolTip.SetToolTip(_launchButton, "Автоматически установит/обновит мод при необходимости, сохранит настройки и запустит Hearthstone");

            _installButton.Text = "Установить";
            _installButton.Style = ButtonStyle.GoldAccent;
            _installButton.Font = new Font("Segoe UI Semibold", 9.5f);
            _installButton.Location = new Point(margin + 200, actionsY);
            _installButton.Size = new Size(168, 42);
            _installButton.Click += delegate { DoInstall(); };
            Controls.Add(_installButton);

            _restoreButton.Text = "Вернуть оригинал";
            _restoreButton.Style = ButtonStyle.Danger;
            _restoreButton.Font = new Font("Segoe UI Semibold", 9.25f);
            _restoreButton.Location = new Point(margin + 380, actionsY);
            _restoreButton.Size = new Size(172, 42);
            _restoreButton.Click += delegate { DoRestore(); };
            Controls.Add(_restoreButton);

            _closeOnLaunchToggle.Text = "Закрывать после запуска";
            _closeOnLaunchToggle.BackColor = Theme.Bg;
            _closeOnLaunchToggle.Size = new Size(208, 24);
            _closeOnLaunchToggle.Location = new Point(ClientSize.Width - margin - 208, actionsY + 9);
            _closeOnLaunchToggle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bool closePref = !string.Equals(InstallerCore.LoadLauncherPref("CloseOnLaunch", "true"), "false", StringComparison.OrdinalIgnoreCase);
            _closeOnLaunchToggle.SetCheckedSilent(closePref);
            _closeOnLaunchToggle.CheckedChanged += delegate
            {
                InstallerCore.SaveLauncherPref("CloseOnLaunch", _closeOnLaunchToggle.Checked ? "true" : "false");
            };
            Controls.Add(_closeOnLaunchToggle);
            _toolTip.SetToolTip(_closeOnLaunchToggle, "Выключите, если держите лаунчер на втором мониторе для управления мышью");

            // ---- Card 2: Speed, mouse controls, overlay & hotkeys
            _controlsCard.Title = "Управление скоростью, оверлей и горячие клавиши";
            _controlsCard.GoldHeaderAccent = true;
            _controlsCard.Location = new Point(margin, 328);
            _controlsCard.Size = new Size(cardW, 270);
            _controlsCard.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_controlsCard);

            // Row 1: Mouse controls (-, slider, +, xN badge, x1, MAX, Reconnect)
            _minusButton.IconKind = IconKind.Minus;
            _minusButton.Style = ButtonStyle.IconCompact;
            _minusButton.Location = new Point(16, 46);
            _minusButton.Size = new Size(36, 34);
            _minusButton.Click += delegate { AdjustSpeedBy(-(float)_stepStepper.Value); };
            _controlsCard.Controls.Add(_minusButton);
            _toolTip.SetToolTip(_minusButton, "Уменьшить скорость на шаг");

            _speedSlider.MinValue = 1f;
            _speedSlider.MaxValue = 10f;
            _speedSlider.StepSize = 0.25f;
            _speedSlider.Location = new Point(60, 46);
            _speedSlider.Size = new Size(cardW - 60 - 442, 36);
            _speedSlider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _speedSlider.ValueChanged += delegate { SliderChanged(); };
            _speedSlider.DragCompleted += delegate { ApplyQuickControlChange(); };
            _controlsCard.Controls.Add(_speedSlider);

            _plusButton.IconKind = IconKind.Plus;
            _plusButton.Style = ButtonStyle.IconCompact;
            _plusButton.Location = new Point(cardW - 434, 46);
            _plusButton.Size = new Size(36, 34);
            _plusButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _plusButton.Click += delegate { AdjustSpeedBy((float)_stepStepper.Value); };
            _controlsCard.Controls.Add(_plusButton);
            _toolTip.SetToolTip(_plusButton, "Увеличить скорость на шаг");

            _speedReadout.Text = "x3";
            _speedReadout.ShowDot = false;
            _speedReadout.FillColor = Theme.InputBg;
            _speedReadout.BorderColor = Theme.GoldBorder;
            _speedReadout.Font = new Font("Segoe UI Semibold", 11.5f);
            _speedReadout.ForeColor = Theme.GoldBright;
            _speedReadout.Cursor = Cursors.Hand;
            _speedReadout.Location = new Point(cardW - 390, 46);
            _speedReadout.Size = new Size(72, 34);
            _speedReadout.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _speedReadout.Click += delegate { ToggleSpeedFromLauncher(); };
            _controlsCard.Controls.Add(_speedReadout);
            _toolTip.SetToolTip(_speedReadout, "Нажмите для переключения x1 ↔ предыдущая скорость");

            _resetQuickButton.Text = "x1";
            _resetQuickButton.Style = ButtonStyle.Subtle;
            _resetQuickButton.Location = new Point(cardW - 310, 46);
            _resetQuickButton.Size = new Size(44, 34);
            _resetQuickButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _resetQuickButton.Click += delegate { SetSpeedDirect(1f); };
            _controlsCard.Controls.Add(_resetQuickButton);
            _toolTip.SetToolTip(_resetQuickButton, "Быстрый сброс на x1");

            _maxQuickButton.Text = "MAX";
            _maxQuickButton.Style = ButtonStyle.Subtle;
            _maxQuickButton.Font = new Font("Segoe UI Semibold", 8.25f);
            _maxQuickButton.Location = new Point(cardW - 258, 46);
            _maxQuickButton.Size = new Size(52, 34);
            _maxQuickButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _maxQuickButton.Click += delegate { SetSpeedDirect((float)_maxStepper.Value); };
            _controlsCard.Controls.Add(_maxQuickButton);
            _toolTip.SetToolTip(_maxQuickButton, "Быстро установить максимум скорости");

            _reconnectButton.Text = "Реконнект";
            _reconnectButton.IconKind = IconKind.Reconnect;
            _reconnectButton.Style = ButtonStyle.PrimaryBlue;
            _reconnectButton.Location = new Point(cardW - 196, 46);
            _reconnectButton.Size = new Size(180, 34);
            _reconnectButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _reconnectButton.Click += delegate { DoLauncherReconnect(); };
            _controlsCard.Controls.Add(_reconnectButton);
            _toolTip.SetToolTip(_reconnectButton, "Быстрое переподключение к текущему матчу в запущенном Hearthstone");

            // Row 2: Step, Max, Overlay & Status toggles
            _stepLabel.Text = "Шаг";
            _stepLabel.ForeColor = Theme.TextMuted;
            _stepLabel.BackColor = Theme.CardBg;
            _stepLabel.AutoSize = true;
            _stepLabel.Location = new Point(16, 100);
            _controlsCard.Controls.Add(_stepLabel);

            _stepStepper.MinValue = 0.25m;
            _stepStepper.MaxValue = 2.0m;
            _stepStepper.Increment = 0.25m;
            _stepStepper.DecimalPlaces = 2;
            _stepStepper.Location = new Point(48, 94);
            _stepStepper.Size = new Size(88, 28);
            _stepStepper.ValueChanged += delegate { MarkDirty(); };
            _controlsCard.Controls.Add(_stepStepper);

            _maxLabel.Text = "Макс. (F4)";
            _maxLabel.ForeColor = Theme.TextMuted;
            _maxLabel.BackColor = Theme.CardBg;
            _maxLabel.AutoSize = true;
            _maxLabel.Location = new Point(148, 100);
            _controlsCard.Controls.Add(_maxLabel);

            _maxStepper.MinValue = 2m;
            _maxStepper.MaxValue = 10m;
            _maxStepper.Increment = 1m;
            _maxStepper.DecimalPlaces = 0;
            _maxStepper.Location = new Point(220, 94);
            _maxStepper.Size = new Size(84, 28);
            _maxStepper.ValueChanged += delegate
            {
                _speedSlider.MaxValue = (float)_maxStepper.Value;
                UpdateSpeedReadoutStyle();
                MarkDirty();
            };
            _controlsCard.Controls.Add(_maxStepper);

            _showOverlayToggle.Text = "Кнопки (−/+/BG)";
            _showOverlayToggle.Location = new Point(322, 96);
            _showOverlayToggle.Size = new Size(176, 24);
            _showOverlayToggle.CheckedChanged += delegate { ApplyQuickControlChange(); };
            _controlsCard.Controls.Add(_showOverlayToggle);
            _toolTip.SetToolTip(_showOverlayToggle, "Включить/отключить перетаскиваемую мини-панель с кнопками прямо поверх окна Hearthstone");

            _showBgHelperToggle.Text = "Помощник БГ";
            _showBgHelperToggle.Location = new Point(508, 96);
            _showBgHelperToggle.Size = new Size(164, 24);
            _showBgHelperToggle.CheckedChanged += delegate { ApplyQuickControlChange(); };
            _controlsCard.Controls.Add(_showBgHelperToggle);
            _toolTip.SetToolTip(_showBgHelperToggle, "Включить оверлей Battlegrounds (выбор героя, компы, Хрономальная таверна, столы соперников, кнопка BG / F6)");

            _showStatusToggle.Text = "Статус в игре";
            _showStatusToggle.Location = new Point(682, 96);
            _showStatusToggle.Size = new Size(190, 24);
            _showStatusToggle.CheckedChanged += delegate { ApplyQuickControlChange(); };
            _controlsCard.Controls.Add(_showStatusToggle);
            _toolTip.SetToolTip(_showStatusToggle, "Показывать всплывающие уведомления о скорости и переподключении в игре");

            // Row 3: 6 evenly spaced hotkey dropdowns
            AddKeyColumn(_controlsCard, 0, "Медленнее", _keyDown, 16, 138, 134);
            AddKeyColumn(_controlsCard, 1, "Быстрее", _keyUp, 160, 138, 134);
            AddKeyColumn(_controlsCard, 2, "Сброс / Возврат", _keyReset, 304, 138, 134);
            AddKeyColumn(_controlsCard, 3, "Максимум", _keyMax, 448, 138, 134);
            AddKeyColumn(_controlsCard, 4, "Реконнект", _keyReconnect, 592, 138, 134);
            AddKeyColumn(_controlsCard, 5, "Панель БГ", _keyBgPanel, 736, 138, 136);

            // Row 4: Footer
            _settingsHint.Location = new Point(16, 229);
            _settingsHint.Size = new Size(520, 20);
            _settingsHint.Font = new Font("Segoe UI", 8.5f);
            _settingsHint.BackColor = Theme.CardBg;
            _settingsHint.ForeColor = Theme.TextMuted;
            _settingsHint.Text = "Изменения применяются в запущенной игре автоматически.";
            _controlsCard.Controls.Add(_settingsHint);

            _defaultsButton.Text = "По умолчанию";
            _defaultsButton.Style = ButtonStyle.Subtle;
            _defaultsButton.Location = new Point(cardW - 178 - 10 - 134, 222);
            _defaultsButton.Size = new Size(134, 32);
            _defaultsButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _defaultsButton.Click += delegate { ResetToDefaults(); };
            _controlsCard.Controls.Add(_defaultsButton);

            _saveSettingsButton.Text = "Сохранить настройки";
            _saveSettingsButton.Style = ButtonStyle.Secondary;
            _saveSettingsButton.Location = new Point(cardW - 178, 222);
            _saveSettingsButton.Size = new Size(162, 32);
            _saveSettingsButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _saveSettingsButton.Click += delegate { SaveSettings(false); };
            _controlsCard.Controls.Add(_saveSettingsButton);

            // ---- Card 3: Diagnostics & log
            _logCard.Title = "Журнал и диагностика";
            _logCard.Location = new Point(margin, 610);
            _logCard.Size = new Size(cardW, ClientSize.Height - 610 - 16);
            _logCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_logCard);

            _playerLogButton.Text = "Лог игры";
            _playerLogButton.Style = ButtonStyle.Subtle;
            _playerLogButton.Font = new Font("Segoe UI Semibold", 8f);
            _playerLogButton.Size = new Size(90, 24);
            _playerLogButton.Location = new Point(cardW - 16 - 84 - 6 - 94 - 6 - 90, 6);
            _playerLogButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _playerLogButton.Click += delegate { LoadPlayerLog(); };
            _logCard.Controls.Add(_playerLogButton);
            _toolTip.SetToolTip(_playerLogButton, "Показать последние записи [SpeedMod] из Player.log");

            _copyLogButton.Text = "Копировать";
            _copyLogButton.Style = ButtonStyle.Subtle;
            _copyLogButton.Font = new Font("Segoe UI Semibold", 8f);
            _copyLogButton.Size = new Size(94, 24);
            _copyLogButton.Location = new Point(cardW - 16 - 84 - 6 - 94, 6);
            _copyLogButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _copyLogButton.Click += delegate { CopyLog(); };
            _logCard.Controls.Add(_copyLogButton);

            _clearLogButton.Text = "Очистить";
            _clearLogButton.Style = ButtonStyle.Subtle;
            _clearLogButton.Font = new Font("Segoe UI Semibold", 8f);
            _clearLogButton.Size = new Size(84, 24);
            _clearLogButton.Location = new Point(cardW - 16 - 84, 6);
            _clearLogButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _clearLogButton.Click += delegate { _logHost.InnerBox.Clear(); };
            _logCard.Controls.Add(_clearLogButton);

            _progressBar.Location = new Point(16, 38);
            _progressBar.Size = new Size(cardW - 32, 6);
            _progressBar.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _logCard.Controls.Add(_progressBar);

            _logHost.Location = new Point(16, 48);
            _logHost.Size = new Size(cardW - 32, _logCard.Height - 62);
            _logHost.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _logHost.InnerBox.Multiline = true;
            _logHost.InnerBox.ReadOnly = true;
            _logHost.InnerBox.ScrollBars = ScrollBars.Vertical;
            _logHost.InnerBox.Font = new Font("Consolas", 8.5f);
            _logHost.InnerBox.ForeColor = Color.FromArgb(204, 214, 232);
            _logCard.Controls.Add(_logHost);

            AcceptButton = null;
        }

        private void AddKeyColumn(Control parent, int index, string caption, DarkComboBox box, int left, int top, int width)
        {
            Label label = new Label();
            label.Text = caption;
            label.ForeColor = Theme.TextMuted;
            label.BackColor = Theme.CardBg;
            label.Font = new Font("Segoe UI", 8.5f);
            label.Location = new Point(left, top);
            label.AutoSize = true;
            parent.Controls.Add(label);
            _keyLabels[index] = label;

            box.AddItems(KeyChoices);
            box.Location = new Point(left, top + 20);
            box.Size = new Size(width, 28);
            box.SelectedIndex = 1;
            box.SelectedIndexChanged += delegate { MarkDirty(); };
            parent.Controls.Add(box);
        }

        private string FormatLanguageButtonText()
        {
            if (Loc.Setting == "auto")
            {
                return "Auto (" + (Loc.IsRu ? "RU" : "EN") + ")";
            }
            return Loc.Setting == "ru" ? "Язык: RU" : "Lang: EN";
        }

        private void ApplyLocalization()
        {
            Text = Loc.T("SpeedMod Launcher — Hearthstone", "SpeedMod Launcher — Hearthstone");
            _subtitleLabel.Text = Loc.T(
                "Ускорение анимаций Hearthstone · оверлей · проверка CASC",
                "Hearthstone animation speed mod · overlay · CASC check");
            _refreshButton.Text = Loc.T("Обновить", "Refresh");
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
                    "Нажмите, чтобы скачать SpeedMod " + _pendingAppUpdate.TagName + " с GitHub и автоматически перезапустить лаунчер",
                    "Click to download SpeedMod " + _pendingAppUpdate.TagName + " from GitHub and automatically restart launcher"));
            }

            _statusCard.Title = Loc.T("Папка игры, CASC-дамп и база Battlegrounds", "Game Folder, CASC Verification & Battlegrounds DB");
            _browseButton.Text = Loc.T("Обзор…", "Browse…");
            _openFolderButton.Text = Loc.T("Папка", "Folder");
            _toolTip.SetToolTip(_openFolderButton, Loc.T("Открыть папку с файлами мода и SpeedMod.json", "Open folder containing mod files and SpeedMod.json"));
            _checkCascButton.Text = Loc.T("Проверить CASC", "Check CASC");
            _toolTip.SetToolTip(_checkCascButton, Loc.T(
                "Сверить Assembly-CSharp.dll с локальным хранилищем CASC, проверить 5 хуков мода и актуальный билд Blizzard",
                "Verify Assembly-CSharp.dll against local CASC storage, check all 5 mod hooks and live Blizzard build"));
            _recoverCascButton.Text = Loc.T("Восстановить из CASC", "Recover from CASC");
            _toolTip.SetToolTip(_recoverCascButton, Loc.T(
                "Скачать/извлечь чистый ванильный Assembly-CSharp.dll из CASC с проверкой MD5 (полезно вместо Scan and Repair)",
                "Extract or download clean vanilla Assembly-CSharp.dll from CASC with MD5 verification"));
            _openBgBrowserButton.Text = Loc.T("Справочник БГ", "BG Reference");
            _toolTip.SetToolTip(_openBgBrowserButton, Loc.T(
                "Открыть справочник компов, Хрономальной таверны, механик S15, уникальных карт и истории БГ",
                "Open Battlegrounds comps, Timewarped Tavern, S15 mechanics, unique cards & match history browser"));
            _updateBgButton.Text = Loc.T("Обновить базу БГ", "Update BG DB");
            _toolTip.SetToolTip(_updateBgButton, Loc.T(
                "Скачать свежие данные БГ с HearthstoneJSON, Firestone и HSReplay",
                "Download latest Battlegrounds data from HearthstoneJSON, Firestone and HSReplay"));

            _launchButton.Text = Loc.T("Запустить игру", "Launch Game");
            _toolTip.SetToolTip(_launchButton, Loc.T(
                "Автоматически установит/обновит мод при необходимости, сохранит настройки и запустит Hearthstone",
                "Automatically installs/updates the mod if needed, saves settings and launches Hearthstone"));
            _restoreButton.Text = Loc.T("Вернуть оригинал", "Restore Original");
            _closeOnLaunchToggle.Text = Loc.T("Закрывать после запуска", "Close after launch");
            _toolTip.SetToolTip(_closeOnLaunchToggle, Loc.T(
                "Выключите, если держите лаунчер на втором мониторе для управления мышью",
                "Turn off if you keep the launcher open on a second monitor for mouse control"));

            _controlsCard.Title = Loc.T("Управление скоростью, оверлей и горячие клавиши", "Speed Control, Overlay & Hotkeys");
            _toolTip.SetToolTip(_minusButton, Loc.T("Уменьшить скорость на шаг", "Decrease speed by step"));
            _toolTip.SetToolTip(_plusButton, Loc.T("Увеличить скорость на шаг", "Increase speed by step"));
            _toolTip.SetToolTip(_speedReadout, Loc.T("Нажмите для переключения x1 ↔ предыдущая скорость", "Click to toggle x1 <-> remembered speed"));
            _toolTip.SetToolTip(_resetQuickButton, Loc.T("Быстрый сброс на x1", "Quick reset to x1"));
            _toolTip.SetToolTip(_maxQuickButton, Loc.T("Быстро установить максимум скорости", "Quickly set maximum speed"));
            _toolTip.SetToolTip(_reconnectButton, Loc.T("Быстрое переподключение к текущему матчу в запущенном Hearthstone", "Fast reconnect to active match in running Hearthstone"));

            _stepLabel.Text = Loc.T("Шаг", "Step");
            _maxLabel.Text = Loc.T("Макс. (F4)", "Max (F4)");
            _showOverlayToggle.Text = Loc.T("Кнопки (−/+/BG)", "Buttons (−/+/BG)");
            _toolTip.SetToolTip(_showOverlayToggle, Loc.T(
                "Включить/отключить перетаскиваемую мини-панель с кнопками прямо поверх окна Hearthstone",
                "Show/hide draggable speed & BG mini-overlay on top of Hearthstone"));
            _showBgHelperToggle.Text = Loc.T("Помощник БГ", "BG Assistant");
            _toolTip.SetToolTip(_showBgHelperToggle, Loc.T(
                "Включить оверлей Battlegrounds (выбор героя, компы, Хрономальная таверна, столы соперников, кнопка BG / F6)",
                "Enable Battlegrounds overlay (hero picker, meta comps, Timewarped Tavern, opponent boards, BG / F6)"));
            _showStatusToggle.Text = Loc.T("Статус в игре", "In-game status");
            _toolTip.SetToolTip(_showStatusToggle, Loc.T(
                "Показывать всплывающие уведомления о скорости и переподключении в игре",
                "Show speed & reconnect toast notifications inside Hearthstone"));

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
                _settingsHint.Text = Loc.T("Есть несохранённые изменения (применятся после сохранения или запуска игры).", "Unsaved changes (will apply on Save or Launch).");
            }

            _logCard.Title = Loc.T("Журнал и диагностика", "Log & Diagnostics");
            _playerLogButton.Text = Loc.T("Лог игры", "Game Log");
            _toolTip.SetToolTip(_playerLogButton, Loc.T("Показать последние записи [SpeedMod] из Player.log", "Show latest [SpeedMod] lines from Player.log"));
            _copyLogButton.Text = Loc.T("Копировать", "Copy");
            _clearLogButton.Text = Loc.T("Очистить", "Clear");

            _statusCard.Invalidate();
            _controlsCard.Invalidate();
            _logCard.Invalidate();
        }

        private void CycleLanguage()
        {
            string cur = Loc.Setting;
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
            if (_busy)
            {
                return;
            }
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
            if (!EnsureGameSelected() || _busy)
            {
                return;
            }
            RefreshFastState();
            StartBackgroundCascCheck(true);
        }

        private void BrowseGame()
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = Loc.T(
                    "Выберите папку Hearthstone (та, где лежит Hearthstone_Data)",
                    "Select Hearthstone folder (the one containing Hearthstone_Data)");
                if (!string.IsNullOrEmpty(_resolvedGame) && Directory.Exists(_resolvedGame))
                {
                    dialog.SelectedPath = _resolvedGame;
                }

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                if (!InstallerCore.LooksLikeHearthstone(dialog.SelectedPath))
                {
                    MessageBox.Show(this,
                        Loc.T("В этой папке нет Hearthstone_Data\\Managed\\Assembly-CSharp.dll.\nВыберите корневую папку игры.",
                              "Hearthstone_Data\\Managed\\Assembly-CSharp.dll was not found in this folder.\nSelect the root Hearthstone folder."),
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
            if (!EnsureGameSelected())
            {
                return;
            }

            string cfgPath = InstallerCore.ConfigPathFor(_resolvedGame);
            string managed = InstallerCore.ManagedDirFor(_resolvedGame);
            try
            {
                if (File.Exists(cfgPath))
                {
                    Process.Start("explorer.exe", "/select,\"" + cfgPath + "\"");
                }
                else if (Directory.Exists(managed))
                {
                    Process.Start("explorer.exe", "\"" + managed + "\"");
                }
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

            string readyReconnectText = Loc.T("Реконнект", "Reconnect");
            if (_reconnectCooldownUntil > DateTime.UtcNow)
            {
                UpdateActionStates(_lastStatus);
            }
            else if (_reconnectButton.Text != readyReconnectText)
            {
                _reconnectButton.Text = readyReconnectText;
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
            if (_cascReport != null)
            {
                status.Casc = _cascReport;
            }
            _lastStatus = status;
            _lastGameRunning = status.GameRunning;

            if (status.GameRunning)
            {
                _gameRunningPill.Text = Loc.T("Hearthstone запущен", "Hearthstone running");
                _gameRunningPill.DotColor = Theme.Green;
                _gameRunningPill.BorderColor = Color.FromArgb(42, 118, 82);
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
                        : Loc.T("Мод активен. Кнопки − / + / Реконнект работают в реальном времени.",
                                "Mod is active. − / + / Reconnect controls apply live."))
                    : Loc.T("Игра запущена без мода. Закройте игру для установки.",
                            "Game is running without the mod. Close Hearthstone to install.");
                SetStatusDisplay(Theme.BlueHover, Loc.T("Игра запущена", "Game running"), detail, Theme.BlueHover);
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
                    Loc.T("Нажмите «Восстановить из CASC» (или Scan and Repair в Battle.net), затем установите этот мод.",
                          "Click \"Recover from CASC\" (or Battle.net Scan & Repair), then install SpeedMod."), Theme.Amber);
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
                    Loc.T("Скорость, оверлей и переподключение готовы к работе.",
                          "Speed control, overlay and reconnect are ready."), Theme.Green);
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
                _installButton.Style = ButtonStyle.GoldAccent;
            }
            else
            {
                _installButton.Text = Loc.T("Установить", "Install");
                _installButton.Style = (hasGame && status.Ready) ? ButtonStyle.Secondary : ButtonStyle.GoldAccent;
            }

            bool onCooldown = _reconnectCooldownUntil > DateTime.UtcNow;
            if (onCooldown)
            {
                double sec = (_reconnectCooldownUntil - DateTime.UtcNow).TotalSeconds;
                _reconnectButton.Text = Loc.T("Повтор ", "Wait ") + Math.Ceiling(sec).ToString("0", CultureInfo.InvariantCulture) + Loc.T("с", "s");
            }
            else
            {
                _reconnectButton.Text = Loc.T("Реконнект", "Reconnect");
            }
            _reconnectButton.Enabled = !_busy && running && status.Patched && status.RuntimeExists && !onCooldown;
        }

        private void UpdateCascBanner()
        {
            if (string.IsNullOrEmpty(_resolvedGame))
            {
                _cascSummaryLabel.Text = Loc.T("CASC: папка игры не выбрана.", "CASC: game folder not selected.");
                _cascSummaryLabel.ForeColor = Theme.TextMuted;
                return;
            }

            if (_cascReport == null)
            {
                _cascSummaryLabel.Text = Loc.T("CASC: автоматическая проверка хранилища и хуков...", "CASC: checking local storage & hooks...");
                _cascSummaryLabel.ForeColor = Theme.TextMuted;
                return;
            }

            if (!_cascReport.Available)
            {
                _cascSummaryLabel.Text = "CASC: " + (_cascReport.Error ?? Loc.T("недоступно", "unavailable"));
                _cascSummaryLabel.ForeColor = Theme.Amber;
                return;
            }

            int totalHooks = _cascReport.HookChecks.Count;
            int okHooks = 0;
            for (int i = 0; i < totalHooks; i++)
            {
                if (_cascReport.HookChecks[i].Ok)
                {
                    okHooks++;
                }
            }

            string buildPart = string.IsNullOrEmpty(_cascReport.BuildName) ? Loc.T("неизвестен", "unknown") : _cascReport.BuildName;
            string originPart;
            if (_cascReport.CurrentMatchesVanilla)
            {
                originPart = Loc.T("Оригинал подтверждён", "Vanilla verified");
            }
            else if (_cascReport.BackupMatchesVanilla)
            {
                originPart = Loc.T("Чистый бэкап подтверждён", "Clean backup verified");
            }
            else
            {
                originPart = _cascReport.CanRecoverFromCdn
                    ? Loc.T("Нет чистого бэкапа (можно восстановить)", "No clean backup (recoverable)")
                    : Loc.T("Нет чистого бэкапа", "No clean backup");
            }

            string onlinePart = string.Empty;
            if (_onlineInfo != null)
            {
                if (_onlineInfo.Success)
                {
                    onlinePart = _onlineInfo.MatchesLocalBuild
                        ? Loc.T(" · Онлайн: актуален", " · Live: up to date")
                        : (Loc.T(" · Онлайн: доступно обновление ", " · Live update: ") + _onlineInfo.LiveVersionName);
                }
                else
                {
                    onlinePart = Loc.T(" · Онлайн: нет связи", " · Live: offline");
                }
            }

            bool allGood = (okHooks == totalHooks && totalHooks > 0) &&
                           (_cascReport.CurrentMatchesVanilla || _cascReport.BackupMatchesVanilla);

            _cascSummaryLabel.Text = string.Format(CultureInfo.InvariantCulture,
                Loc.T("CASC {0} Билд {1} · {2} · Хуки {3}/{4}{5}",
                      "CASC {0} Build {1} · {2} · Hooks {3}/{4}{5}"),
                allGood ? "✓" : "!",
                buildPart,
                originPart,
                okHooks,
                totalHooks,
                onlinePart);

            if (totalHooks > 0 && okHooks < totalHooks)
            {
                _cascSummaryLabel.ForeColor = Theme.Red;
            }
            else if (allGood && (_onlineInfo == null || !_onlineInfo.Success || _onlineInfo.MatchesLocalBuild))
            {
                _cascSummaryLabel.ForeColor = Theme.Green;
            }
            else
            {
                _cascSummaryLabel.ForeColor = Theme.Amber;
            }
        }

        private void StartBackgroundCascCheck(bool verboseLog)
        {
            if (string.IsNullOrEmpty(_resolvedGame) || !InstallerCore.LooksLikeHearthstone(_resolvedGame))
            {
                return;
            }

            string gamePath = _resolvedGame;
            int seq = Interlocked.Increment(ref _cascCheckSeq);

            if (verboseLog)
            {
                Log("");
                Log(Loc.T("--- Проверка дампа CASC ---", "--- CASC Verification Dump ---"));
                _cascSummaryLabel.Text = Loc.T("CASC: выполняется полная проверка...", "CASC: running full verification...");
                _cascSummaryLabel.ForeColor = Theme.TextMuted;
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

                if (IsDisposed)
                {
                    return;
                }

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

                        if (verboseLog && _cascReport != null)
                        {
                            WriteCascDumpToLog(_cascReport, _onlineInfo);
                        }

                        UpdateCascBanner();
                        if (_lastStatus != null)
                        {
                            // Re-evaluate StaleBackup / Ready if CASC discovered a mismatch.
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

        // ------------------------------------------------------------------ actions

        private void DoInstall()
        {
            if (!EnsureGameSelected() || _busy)
            {
                return;
            }

            string gamePath = _resolvedGame;
            bool applyUiAfter = _dirty && !File.Exists(InstallerCore.ConfigPathFor(gamePath));
            SetBusy(true);
            _progressBar.Active = true;
            _progressBar.Value = 25;
            Log("");
            Log(Loc.T("--- Установка ---", "--- Install ---"));

            ThreadPool.QueueUserWorkItem(delegate
            {
                OpResult result = null;
                Exception error = null;
                try
                {
                    result = InstallerCore.Install(gamePath, false, LogAsync);
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                CompleteAsyncOp(delegate
                {
                    _progressBar.Active = false;
                    _progressBar.Value = 0;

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
                            if (ask == DialogResult.Yes)
                            {
                                DoRecoverFromCasc();
                            }
                            return;
                        }
                        MessageBox.Show(this, result.Message, Loc.T("Установка не выполнена", "Install Failed"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    else
                    {
                        Log(Loc.T("Готово. Мод установлен.", "Done. Mod installed."));
                        if (applyUiAfter)
                        {
                            SaveSettings(true);
                        }
                    }

                    RefreshAllWithCasc();
                });
            });
        }

        private void DoRestore()
        {
            if (!EnsureGameSelected() || _busy)
            {
                return;
            }

            DialogResult confirm = MessageBox.Show(this,
                Loc.T("Вернуть оригинальный Assembly-CSharp.dll и убрать SpeedMod?",
                      "Restore original Assembly-CSharp.dll and remove SpeedMod?"),
                "SpeedMod", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes)
            {
                return;
            }

            string gamePath = _resolvedGame;
            SetBusy(true);
            _progressBar.Active = true;
            _progressBar.Value = 40;
            Log("");
            Log(Loc.T("--- Откат ---", "--- Restore Original ---"));

            ThreadPool.QueueUserWorkItem(delegate
            {
                OpResult result = null;
                Exception error = null;
                try
                {
                    result = InstallerCore.Restore(gamePath, LogAsync);
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                CompleteAsyncOp(delegate
                {
                    _progressBar.Active = false;
                    _progressBar.Value = 0;

                    if (error != null)
                    {
                        HandleOperationException(Loc.T("Откат не выполнен", "Restore Failed"), error);
                    }
                    else if (!result.Success)
                    {
                        Log(Loc.T("ОШИБКА: ", "ERROR: ") + result.Message);
                        MessageBox.Show(this, result.Message, Loc.T("Откат не выполнен", "Restore Failed"),
                            MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    else
                    {
                        Log(result.Message);
                    }

                    RefreshAllWithCasc();
                });
            });
        }

        private void DoRecoverFromCasc()
        {
            if (!EnsureGameSelected() || _busy)
            {
                return;
            }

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
            if (confirm != DialogResult.Yes)
            {
                return;
            }

            string gamePath = _resolvedGame;
            SetBusy(true);
            _progressBar.Active = true;
            _progressBar.Value = 2;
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
                        try
                        {
                            if (!IsDisposed)
                            {
                                BeginInvoke(new Action(delegate { _progressBar.Value = pct; }));
                            }
                        }
                        catch
                        {
                        }
                    });
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                CompleteAsyncOp(delegate
                {
                    _progressBar.Active = false;
                    _progressBar.Value = 0;

                    if (error != null)
                    {
                        HandleOperationException(Loc.T("Ошибка восстановления из CASC", "CASC Recovery Error"), error);
                    }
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
            if (!EnsureGameSelected() || _busy)
            {
                return;
            }

            string cfgPath = InstallerCore.ConfigPathFor(_resolvedGame);
            bool hadConfig = File.Exists(cfgPath);
            bool hadDirty = _dirty;
            if (hadDirty && hadConfig)
            {
                if (!SaveSettings(true))
                {
                    return;
                }
            }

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
                _progressBar.Active = true;
                _progressBar.Value = 30;
                Log("");
                Log(Loc.T("--- Подготовка к запуску ---", "--- Preparing Launch ---"));

                ThreadPool.QueueUserWorkItem(delegate
                {
                    OpResult result = null;
                    Exception error = null;
                    try
                    {
                        result = InstallerCore.Install(gamePath, false, LogAsync);
                    }
                    catch (Exception ex)
                    {
                        error = ex;
                    }

                    CompleteAsyncOp(delegate
                    {
                        _progressBar.Active = false;
                        _progressBar.Value = 0;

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
                            if (choice != DialogResult.Yes)
                            {
                                return;
                            }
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

                if (_closeOnLaunchToggle.Checked)
                {
                    BeginInvoke(new Action(delegate { Close(); }));
                }
                else
                {
                    RefreshFastState();
                }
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
                if (res == DialogResult.Yes)
                {
                    TryRestartElevated();
                }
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

        // ------------------------------------------------------------------ live mouse controls & settings

        private void ApplyDefaults()
        {
            _loadingUi = true;
            try
            {
                SpeedConfig defaults = new SpeedConfig();
                ApplyConfigToUi(defaults);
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
            if (_speedSlider.Value > 1.01f)
            {
                _rememberedSpeed = _speedSlider.Value;
            }

            decimal step = (decimal)cfg.Step;
            if (step < _stepStepper.MinValue) step = _stepStepper.MinValue;
            if (step > _stepStepper.MaxValue) step = _stepStepper.MaxValue;
            _stepStepper.SetValueSilent(step);

            _showOverlayToggle.SetCheckedSilent(cfg.ShowOverlay);
            _showBgHelperToggle.SetCheckedSilent(cfg.ShowBgHelper);
            _showStatusToggle.SetCheckedSilent(cfg.ShowStatus);

            SelectKey(_keyDown, cfg.KeySpeedDown);
            SelectKey(_keyUp, cfg.KeySpeedUp);
            SelectKey(_keyReset, cfg.KeyReset);
            SelectKey(_keyMax, cfg.KeyMax);
            SelectKey(_keyReconnect, cfg.KeyReconnect);
            SelectKey(_keyBgPanel, cfg.KeyBgPanel);
        }

        private void SliderChanged()
        {
            if (_loadingUi)
            {
                return;
            }

            UpdateSpeedReadoutStyle();
            if (_speedSlider.Value > 1.01f)
            {
                _rememberedSpeed = _speedSlider.Value;
            }
            MarkDirty();
        }

        private void UpdateSpeedReadoutStyle()
        {
            float v = _speedSlider.Value;
            _speedReadout.Text = "x" + FormatSpeed(v);
            bool boosted = v > 1.01f;
            _speedReadout.ForeColor = boosted ? Theme.GoldBright : Theme.TextMuted;
            _speedReadout.BorderColor = boosted ? Theme.GoldBorder : Theme.InputBorder;
            _speedReadout.FillColor = boosted ? Color.FromArgb(30, 26, 20) : Theme.InputBg;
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
            if (_speedSlider.Value > 1.01f)
            {
                _rememberedSpeed = _speedSlider.Value;
            }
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
            if (_loadingUi)
            {
                return;
            }

            if (string.IsNullOrEmpty(_resolvedGame) || !InstallerCore.LooksLikeHearthstone(_resolvedGame))
            {
                return;
            }

            string cfgPath = InstallerCore.ConfigPathFor(_resolvedGame);
            if (File.Exists(cfgPath))
            {
                SaveSettings(true);
            }
            else
            {
                MarkDirty();
            }
        }

        private void DoLauncherReconnect()
        {
            if (!EnsureGameSelected())
            {
                return;
            }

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
            if (string.IsNullOrEmpty(_resolvedGame))
            {
                return;
            }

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
            if (!EnsureGameSelected())
            {
                return false;
            }

            InstallStatus status = InstallerCore.GetStatus(_resolvedGame, false);
            if (!status.ConfigExists)
            {
                if (!silent)
                {
                    MessageBox.Show(this,
                        Loc.T("Конфиг ещё не создан. Сначала установите мод.",
                              "Config does not exist yet. Install the mod first."),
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
                config.ShowStatus = _showStatusToggle.Checked;
                config.ShowOverlay = _showOverlayToggle.Checked;
                config.ShowBgHelper = _showBgHelperToggle.Checked;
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
                if (string.IsNullOrEmpty(k) || string.Equals(k, "None", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (!seen.Add(k))
                {
                    return true;
                }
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
            if (_loadingUi)
            {
                return;
            }

            _dirty = true;
            _saveFlashTimer.Stop();
            _saveSettingsButton.Text = Loc.T("Сохранить настройки *", "Save Settings *");
            _saveSettingsButton.Style = ButtonStyle.GoldAccent;
            _settingsHint.Text = Loc.T(
                "Есть несохранённые изменения (применятся после сохранения или запуска игры).",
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

        // ------------------------------------------------------------------ diagnostics & helpers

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

            for (int i = 0; i < lines.Length; i++)
            {
                Log(lines[i]);
            }
        }

        private void CopyLog()
        {
            string text = _logHost.InnerBox.Text;
            if (!string.IsNullOrEmpty(text))
            {
                Clipboard.SetText(text);
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
            UpdateActionStates(_lastStatus);
        }

        private void CompleteAsyncOp(Action onUi)
        {
            if (IsDisposed)
            {
                return;
            }
            try
            {
                BeginInvoke(new Action(delegate
                {
                    SetBusy(false);
                    onUi();
                }));
            }
            catch
            {
            }
        }

        private void LogAsync(string message)
        {
            if (IsDisposed)
            {
                return;
            }
            try
            {
                BeginInvoke(new Action(delegate { Log(message); }));
            }
            catch
            {
            }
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

        // ------------------------------------------------------------------ Battlegrounds database & browser

        private void RefreshBgDbBanner()
        {
            _bgDb = BgDataCore.LoadDatabase(_resolvedGame);
            if (_bgDb == null)
            {
                _bgSummaryLabel.Text = Loc.T("База БГ: не загружена (нажмите «Обновить базу БГ»)", "BG Database: not loaded (click \"Update BG DB\")");
                _bgSummaryLabel.ForeColor = Theme.Amber;
                return;
            }

            _bgSummaryLabel.Text = string.Format(CultureInfo.InvariantCulture,
                Loc.T("База БГ: {0} компов · {1} карт Хрономалии · {2} уник. · {3} героев",
                      "BG Database: {0} comps · {1} Timewarped · {2} unique · {3} heroes"),
                _bgDb.Comps.Count, _bgDb.Timewarped.Count, _bgDb.UniqueCards.Count, _bgDb.Heroes.Count);
            _bgSummaryLabel.ForeColor = Theme.Green;
        }

        private void OpenBgBrowser()
        {
            if (_bgDb == null)
            {
                _bgDb = BgDataCore.LoadDatabase(_resolvedGame);
            }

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
            if (_bgUpdating)
            {
                return;
            }

            _bgUpdating = true;
            UpdateActionStates(_lastStatus);
            _bgSummaryLabel.Text = Loc.T("База БГ: обновление из публичных источников...", "BG Database: updating from public sources...");
            _bgSummaryLabel.ForeColor = Theme.TextMuted;

            if (!silent)
            {
                _progressBar.Active = true;
                _progressBar.Value = 5;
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
                        try { BeginInvoke(new Action(delegate { _progressBar.Value = pct; })); } catch { }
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
                            _progressBar.Active = false;
                            _progressBar.Value = 0;
                        }
                        if (loaded != null)
                        {
                            _bgDb = loaded;
                        }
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

        // ------------------------------------------------------------------ GitHub Releases auto-updater

        private void StartBackgroundUpdateCheck(bool verbose)
        {
            if (_checkingAppUpdate || _selfUpdating)
            {
                return;
            }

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
            if (_pendingAppUpdate == null || !_pendingAppUpdate.UpdateAvailable || _busy || _selfUpdating)
            {
                return;
            }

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
            if (ask != DialogResult.Yes)
            {
                return;
            }

            if (string.IsNullOrEmpty(_pendingAppUpdate.DownloadUrl))
            {
                try
                {
                    Process.Start(_pendingAppUpdate.ReleaseUrl ?? GitHubUpdater.RepoHtmlUrl + "/releases");
                }
                catch { }
                return;
            }

            _selfUpdating = true;
            SetBusy(true);
            _progressBar.Active = true;
            _progressBar.Value = 10;
            Log("");
            Log(Loc.T("--- Скачивание обновления SpeedMod " + _pendingAppUpdate.TagName + " ---",
                      "--- Downloading SpeedMod " + _pendingAppUpdate.TagName + " ---"));

            UpdateCheckResult info = _pendingAppUpdate;
            string currentExe = Application.ExecutablePath;
            ThreadPool.QueueUserWorkItem(delegate
            {
                OpResult res = GitHubUpdater.DownloadAndStartSelfUpdate(info, currentExe, delegate(int pct)
                {
                    try
                    {
                        if (!IsDisposed) BeginInvoke(new Action(delegate { _progressBar.Value = pct; }));
                    }
                    catch { }
                });

                if (IsDisposed) return;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        _progressBar.Active = false;
                        _progressBar.Value = 0;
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
