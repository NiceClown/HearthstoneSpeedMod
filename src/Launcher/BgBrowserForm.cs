using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using SpeedModCore;

namespace SpeedModLauncher
{
    internal sealed class BgBrowserForm : Form
    {
        private readonly string _gamePath;
        private readonly Action<BgDatabase> _onDatabaseUpdated;

        private readonly RoundButton[] _tabButtons = new RoundButton[5];
        private readonly DarkTextBoxHost _searchHost = new DarkTextBoxHost();
        private readonly RoundButton _updateBtn = new RoundButton();
        private readonly DarkProgressBar _progress = new DarkProgressBar();
        private readonly Label _metaLabel = new Label();

        private readonly DarkCard _listCard = new DarkCard();
        private readonly ListBox _listBox = new ListBox();
        private readonly DarkCard _detailCard = new DarkCard();
        private readonly Label _detailTitle = new Label();
        private readonly Label _detailSub = new Label();
        private readonly DarkTextBoxHost _detailBodyHost = new DarkTextBoxHost();

        private BgDatabase _db;
        private BgHistoryData _history;
        private Dictionary<int, string> _cardNameByDbf = new Dictionary<int, string>();
        private int _activeTab; // 0=Comps, 1=Timewarped, 2=Unique/S15, 3=Heroes, 4=History
        private readonly List<object> _filteredItems = new List<object>();
        private bool _updating;

        public BgBrowserForm(string gamePath, Icon icon, BgDatabase db, Action<BgDatabase> onDatabaseUpdated)
        {
            _gamePath = gamePath;
            _db = db;
            _onDatabaseUpdated = onDatabaseUpdated;
            _history = BgDataCore.LoadHistory(gamePath);

            Text = Loc.T("Справочник Battlegrounds — SpeedMod", "Battlegrounds Reference — SpeedMod");
            Font = new Font("Segoe UI", 9f);
            BackColor = Theme.Bg;
            ForeColor = Theme.TextPrimary;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            ClientSize = new Size(960, 680);
            MinimumSize = new Size(860, 580);
            StartPosition = FormStartPosition.CenterParent;
            if (icon != null)
            {
                Icon = icon;
            }

            BuildUi();
            RebuildCardIndex();
            PopulateList();
        }

        private Bitmap _backdrop;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.ApplyWoodTitleBar(this);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED: no flicker over transparent children
                return cp;
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_backdrop != null && _backdrop.Size != ClientSize)
            {
                _backdrop.Dispose();
                _backdrop = null;
            }
            Invalidate(true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
            {
                return;
            }
            if (_backdrop == null)
            {
                // One uniform parchment/leather background, same art as the launcher content area.
                _backdrop = Skin.NewBitmap(ClientSize.Width, ClientSize.Height);
                using (Graphics g = Graphics.FromImage(_backdrop))
                {
                    Skin.HighQuality(g);
                    Rectangle full = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
                    Bitmap bg = Skin.Raw("bg_content.jpg");
                    if (bg != null)
                    {
                        float scale = Math.Max(full.Width / (float)bg.Width, full.Height / (float)bg.Height);
                        float sw = full.Width / scale;
                        float sh = full.Height / scale;
                        g.DrawImage(bg, full, new RectangleF((bg.Width - sw) * 0.5f, (bg.Height - sh) * 0.5f, sw, sh), GraphicsUnit.Pixel);
                    }
                    else
                    {
                        Skin.PaintProcContent(g, full);
                    }
                    Skin.InnerShadow(g, full, 10, 170);
                }
            }
            Rectangle r = Rectangle.Intersect(e.ClipRectangle, new Rectangle(Point.Empty, _backdrop.Size));
            if (r.Width > 0 && r.Height > 0)
            {
                e.Graphics.DrawImage(_backdrop, r, r, GraphicsUnit.Pixel);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_backdrop != null)
            {
                _backdrop.Dispose();
                _backdrop = null;
            }
            base.OnFormClosed(e);
        }

        private void BuildUi()
        {
            int margin = 16;
            int width = ClientSize.Width - margin * 2;

            string[] names = new string[]
            {
                Loc.T("Компы", "Comps"),
                Loc.T("Хрономалия", "Timewarped"),
                Loc.T("Уникальные", "Unique"),
                Loc.T("Герои", "Heroes"),
                Loc.T("Моя история", "My History")
            };
            int tabW = 132;
            int gap = 8;
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                RoundButton btn = new RoundButton();
                btn.Text = names[i];
                btn.Size = new Size(tabW, 32);
                btn.Location = new Point(margin + i * (tabW + gap), 14);
                btn.Font = new Font("Segoe UI Semibold", 9.75f);
                btn.Click += delegate { SelectTab(idx); };
                Controls.Add(btn);
                _tabButtons[i] = btn;
            }

            _updateBtn.Text = Loc.T("Обновить базу БГ", "Update BG DB");
            _updateBtn.IconKind = IconKind.Refresh;
            _updateBtn.Style = ButtonStyle.GoldAccent;
            _updateBtn.Size = new Size(176, 32);
            _updateBtn.Location = new Point(ClientSize.Width - margin - 176, 14);
            _updateBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _updateBtn.Click += delegate { RunUpdate(); };
            Controls.Add(_updateBtn);

            _searchHost.Location = new Point(margin, 56);
            _searchHost.Size = new Size(340, 30);
            _searchHost.InnerBox.Font = new Font("Segoe UI", 9f);
            _searchHost.InnerBox.TextChanged += delegate { PopulateList(); };
            Controls.Add(_searchHost);

            _metaLabel.Location = new Point(margin + 354, 61);
            _metaLabel.Size = new Size(width - 354, 20);
            _metaLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _metaLabel.ForeColor = Theme.TextMuted;
            _metaLabel.BackColor = Color.Transparent;
            _metaLabel.AutoEllipsis = true;
            Controls.Add(_metaLabel);

            _progress.Location = new Point(margin, 92);
            _progress.Size = new Size(width, 5);
            _progress.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_progress);

            int bodyTop = 102;
            int bodyH = ClientSize.Height - bodyTop - margin;

            _listCard.Title = Loc.T("Список", "List");
            _listCard.Location = new Point(margin, bodyTop);
            _listCard.Size = new Size(380, bodyH);
            _listCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(_listCard);

            _listBox.Location = new Point(12, 42);
            _listBox.Size = new Size(356, bodyH - 54);
            _listBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _listBox.BorderStyle = BorderStyle.None;
            _listBox.DrawMode = DrawMode.OwnerDrawFixed;
            _listBox.ItemHeight = 28;
            _listBox.BackColor = Theme.InputBg;
            _listBox.ForeColor = Theme.TextPrimary;
            _listBox.IntegralHeight = false;
            _listBox.HandleCreated += delegate { Theme.ApplyDarkScrollbars(_listBox); };
            _listBox.DrawItem += DrawListItem;
            _listBox.SelectedIndexChanged += delegate { RenderSelectedDetail(); };
            _listCard.Controls.Add(_listBox);

            _detailCard.Title = Loc.T("Подробности", "Details");
            _detailCard.GoldHeaderAccent = true;
            _detailCard.Location = new Point(margin + 392, bodyTop);
            _detailCard.Size = new Size(width - 392, bodyH);
            _detailCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_detailCard);

            _detailTitle.Location = new Point(16, 42);
            _detailTitle.Size = new Size(_detailCard.Width - 32, 26);
            _detailTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _detailTitle.Font = Skin.Serif(13f);
            _detailTitle.ForeColor = Theme.GoldBright;
            _detailTitle.BackColor = Color.Transparent;
            _detailTitle.AutoEllipsis = true;
            _detailCard.Controls.Add(_detailTitle);

            _detailSub.Location = new Point(16, 70);
            _detailSub.Size = new Size(_detailCard.Width - 32, 20);
            _detailSub.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _detailSub.Font = new Font("Segoe UI", 8.75f);
            _detailSub.ForeColor = Theme.TextMuted;
            _detailSub.BackColor = Color.Transparent;
            _detailSub.AutoEllipsis = true;
            _detailCard.Controls.Add(_detailSub);

            _detailBodyHost.Location = new Point(16, 98);
            _detailBodyHost.Size = new Size(_detailCard.Width - 32, bodyH - 114);
            _detailBodyHost.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            _detailBodyHost.InnerBox.Multiline = true;
            _detailBodyHost.InnerBox.ReadOnly = true;
            _detailBodyHost.InnerBox.ScrollBars = ScrollBars.Vertical;
            _detailBodyHost.InnerBox.Font = new Font("Segoe UI", 9.5f);
            _detailBodyHost.InnerBox.ForeColor = Theme.TextPrimary;
            _detailCard.Controls.Add(_detailBodyHost);

            UpdateTabStyles();
        }

        private void SelectTab(int tab)
        {
            _activeTab = tab;
            UpdateTabStyles();
            PopulateList();
        }

        private void UpdateTabStyles()
        {
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                _tabButtons[i].Style = (i == _activeTab) ? ButtonStyle.PrimaryBlue : ButtonStyle.Subtle;
            }
        }

        private void RebuildCardIndex()
        {
            _cardNameByDbf.Clear();
            if (_db == null) return;
            for (int i = 0; i < _db.CardRefs.Count; i++)
            {
                BgCardRef r = _db.CardRefs[i];
                if (r.DbfId > 0 && !string.IsNullOrEmpty(r.NameRu))
                {
                    _cardNameByDbf[r.DbfId] = r.NameRu;
                }
            }
        }

        private void PopulateList()
        {
            _filteredItems.Clear();
            _listBox.BeginUpdate();
            _listBox.Items.Clear();

            string query = (_searchHost.InnerBox.Text ?? string.Empty).Trim().ToLowerInvariant();
            if (_db == null && _activeTab != 4)
            {
                _metaLabel.Text = Loc.T("База БГ не загружена. Нажмите «Обновить базу БГ».", "BG database not loaded. Click \"Update BG DB\".");
                _listBox.EndUpdate();
                RenderSelectedDetail();
                return;
            }

            if (_activeTab == 0)
            {
                _listCard.Title = Loc.T("Мета-компы (HSReplay + Firestone)", "Meta Comps (HSReplay + Firestone)");
                for (int i = 0; i < _db.Comps.Count; i++)
                {
                    BgCompEntry c = _db.Comps[i];
                    string tribe = c.PrimaryTribe > 0 ? BgDataCore.GetRaceNameRu(c.PrimaryTribe) : "";
                    if (Matches(query, c.Name, tribe, c.Summary))
                    {
                        _filteredItems.Add(c);
                        _listBox.Items.Add("[T" + c.Tier + "] " + c.Name +
                            (c.AvgPlacement > 0f ? (" (" + c.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture) + ")") : ""));
                    }
                }
            }
            else if (_activeTab == 1)
            {
                _listCard.Title = Loc.T("Хрономальная таверна (S15: Х6 и Х9)", "Timewarped Tavern (S15: T6 & T9)");
                for (int i = 0; i < _db.Timewarped.Count; i++)
                {
                    BgTimewarpEntry tw = _db.Timewarped[i];
                    string warpTier = BgDataCore.FormatWarpTier(tw);
                    string warpShort = BgDataCore.FormatWarpShort(tw);
                    string kindLabel = BgDataCore.FormatCardKind(tw.CardKind);
                    string kwLabel = BgDataCore.FormatKeywords(tw.Keywords);
                    string racesLabel = FormatRaceList(tw.Races);
                    string s15Tag = tw.IsNewS15 ? "s15 new bg37 новая" : "";
                    if (Matches(query, tw.NameRu, warpTier, warpShort, kindLabel, kwLabel, tw.Keywords, racesLabel, s15Tag, tw.TextRu))
                    {
                        _filteredItems.Add(tw);
                        _listBox.Items.Add("[" + warpShort + "] " + tw.NameRu +
                            (tw.IsNewS15 ? " [S15]" : "") +
                            (tw.AvgPlacement > 0f ? (" (" + tw.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture) + ")") : ""));
                    }
                }
            }
            else if (_activeTab == 2)
            {
                _listCard.Title = Loc.T("Уникальные карты и механики S15", "Unique Cards & S15 Mechanics");
                for (int i = 0; i < _db.UniqueCards.Count; i++)
                {
                    BgUniqueCardEntry u = _db.UniqueCards[i];
                    string kindLabel = FormatUniqueKindShort(u.Kind);
                    string kwLabel = BgDataCore.FormatKeywords(u.Keywords);
                    string racesLabel = FormatRaceList(u.Races);
                    if (Matches(query, u.NameRu, kindLabel, kwLabel, u.Keywords, racesLabel, u.OwnerHeroNameRu, u.TextRu))
                    {
                        _filteredItems.Add(u);
                        _listBox.Items.Add("[" + kindLabel + "] " + u.NameRu +
                            (!string.IsNullOrEmpty(kwLabel) ? (" · " + kwLabel) : ""));
                    }
                }
            }
            else if (_activeTab == 3)
            {
                _listCard.Title = Loc.T("Герои (Firestone тир-лист и кривые)", "Heroes (Firestone Tier List & Curves)");
                for (int i = 0; i < _db.Heroes.Count; i++)
                {
                    BgHeroEntry h = _db.Heroes[i];
                    if (Matches(query, h.NameRu, h.Tier, h.CurveName, h.Tip))
                    {
                        _filteredItems.Add(h);
                        _listBox.Items.Add("[" + h.Tier + "] " + h.NameRu +
                            (h.AvgPlacement > 0f ? (" (" + h.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture) + ")") : ""));
                    }
                }
            }
            else
            {
                _listCard.Title = Loc.T("История ваших матчей БГ", "Your BG Match History");
                List<BgMatchRecord> matches = _history != null ? _history.Matches : new List<BgMatchRecord>();
                for (int i = 0; i < matches.Count; i++)
                {
                    BgMatchRecord m = matches[i];
                    if (Matches(query, m.HeroName, m.DateUtc))
                    {
                        _filteredItems.Add(m);
                        _listBox.Items.Add((m.Placement > 0 ? ("#" + m.Placement + " ") : "") + m.HeroName + " · " + m.Turns + Loc.T(" х.", "t"));
                    }
                }
            }

            if (_db != null)
            {
                _metaLabel.Text = string.Format(CultureInfo.InvariantCulture,
                    Loc.T("Показано: {0} · Обновлено: {1}", "Shown: {0} · Updated: {1}"), _filteredItems.Count, _db.UpdatedUtc ?? "-");
            }
            else
            {
                _metaLabel.Text = Loc.T("Записей: ", "Entries: ") + _filteredItems.Count;
            }

            if (_listBox.Items.Count > 0)
            {
                _listBox.SelectedIndex = 0;
            }
            _listBox.EndUpdate();
            RenderSelectedDetail();
        }

        private static bool Matches(string query, params string[] fields)
        {
            if (string.IsNullOrEmpty(query)) return true;
            for (int i = 0; i < fields.Length; i++)
            {
                if (!string.IsNullOrEmpty(fields[i]) && fields[i].ToLowerInvariant().IndexOf(query, StringComparison.Ordinal) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private void DrawListItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _listBox.Items.Count) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            if (sel)
            {
                using (System.Drawing.Drawing2D.LinearGradientBrush br = new System.Drawing.Drawing2D.LinearGradientBrush(
                    e.Bounds, Color.FromArgb(128, 88, 34), Color.FromArgb(78, 52, 20), 90f))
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
            TextRenderer.DrawText(e.Graphics, _listBox.Items[e.Index].ToString(), Font, r,
                sel ? Color.FromArgb(255, 244, 214) : Theme.TextPrimary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        private void RenderSelectedDetail()
        {
            int idx = _listBox.SelectedIndex;
            if (idx < 0 || idx >= _filteredItems.Count)
            {
                _detailTitle.Text = Loc.T("Ничего не выбрано", "Nothing selected");
                _detailSub.Text = string.Empty;
                _detailBodyHost.InnerBox.Text = string.Empty;
                return;
            }

            object obj = _filteredItems[idx];
            StringBuilder sb = new StringBuilder();

            if (obj is BgCompEntry)
            {
                BgCompEntry c = (BgCompEntry)obj;
                _detailTitle.Text = "[" + Loc.T("Тир ", "Tier ") + c.Tier + "] " + c.Name;
                _detailSub.Text = (c.PrimaryTribe > 0 ? (Loc.T("Раса: ", "Tribe: ") + BgDataCore.GetRaceNameRu(c.PrimaryTribe)) : Loc.T("Гибрид", "Menagerie / Hybrid")) +
                    (c.AvgPlacement > 0f ? (Loc.T(" · Среднее место (Firestone): ", " · Avg Placement (Firestone): ") + c.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture)) : "");
                sb.AppendLine(Loc.T("Ключевые карты (Core):", "Core Cards:"));
                AppendCardNames(sb, c.CoreDbfIds);
                sb.AppendLine();
                sb.AppendLine(Loc.T("Добор / усиление (Addon):", "Support / Addon Cards:"));
                AppendCardNames(sb, c.AddonDbfIds);
                if (!string.IsNullOrEmpty(c.Summary)) { sb.AppendLine(); sb.AppendLine(Loc.T("Суть: ", "Summary: ") + c.Summary); }
                if (!string.IsNullOrEmpty(c.WhenToCommit)) { sb.AppendLine(); sb.AppendLine(Loc.T("Когда заходить: ", "When to commit: ") + c.WhenToCommit); }
                if (!string.IsNullOrEmpty(c.HowToPlay)) { sb.AppendLine(); sb.AppendLine(Loc.T("Как играть: ", "How to play: ") + c.HowToPlay); }
            }
            else if (obj is BgTimewarpEntry)
            {
                BgTimewarpEntry tw = (BgTimewarpEntry)obj;
                _detailTitle.Text = tw.NameRu + (tw.IsNewS15 ? " [S15]" : "");
                string races = FormatRaceList(tw.Races);
                _detailSub.Text = BgDataCore.FormatWarpTier(tw) +
                    " · " + tw.Cost + Loc.T(" Хронум", " Chronum") +
                    " · " + BgDataCore.FormatCardKind(tw.CardKind) +
                    ((tw.Atk > 0 || tw.Hp > 0) ? (" · " + tw.Atk + "/" + tw.Hp) : "") +
                    (!string.IsNullOrEmpty(races) ? (" · " + races) : "");
                sb.AppendLine(Loc.T("Эффект:", "Effect:"));
                sb.AppendLine(tw.TextRu);
                string kw = BgDataCore.FormatKeywords(tw.Keywords);
                if (!string.IsNullOrEmpty(kw))
                {
                    sb.AppendLine();
                    sb.AppendLine(Loc.T("Ключевые механики S15: ", "Season 15 Keywords: ") + kw);
                }
                if (tw.AvgPlacement > 0f || tw.DataPoints > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine(Loc.T("Статистика (Firestone):", "Stats (Firestone):"));
                    if (tw.AvgPlacement > 0f)
                    {
                        sb.AppendLine("  " + Loc.T("Среднее место: ", "Avg Placement: ") + tw.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture));
                    }
                    if (tw.DataPoints > 0)
                    {
                        sb.AppendLine("  " + Loc.T("Игр в выборке: ", "Games played: ") + tw.DataPoints.ToString(CultureInfo.InvariantCulture));
                    }
                }
                sb.AppendLine();
                sb.AppendLine(tw.IsNewS15
                    ? Loc.T("Новинка сезона 15: Искажённая Империя (патч 37.2).", "New in Season 15: Warped Empire (Patch 37.2).")
                    : Loc.T("Возвращённая карта Хрономальной таверны (S15).", "Returning Timewarped Tavern card (S15)."));
            }
            else if (obj is BgUniqueCardEntry)
            {
                BgUniqueCardEntry u = (BgUniqueCardEntry)obj;
                _detailTitle.Text = u.NameRu;
                string kindRu = FormatUniqueKindLong(u.Kind);
                string races = FormatRaceList(u.Races);
                _detailSub.Text = kindRu +
                    (u.Tier > 0 ? (" · T" + u.Tier) : "") +
                    ((u.Atk > 0 || u.Hp > 0) ? (" · " + u.Atk + "/" + u.Hp) : "") +
                    (!string.IsNullOrEmpty(races) ? (" · " + races) : "") +
                    (!string.IsNullOrEmpty(u.OwnerHeroNameRu) ? (Loc.T(" · Герой: ", " · Hero: ") + u.OwnerHeroNameRu) : "");
                sb.AppendLine(u.TextRu);
                string kw = BgDataCore.FormatKeywords(u.Keywords);
                if (!string.IsNullOrEmpty(kw))
                {
                    sb.AppendLine();
                    sb.AppendLine(Loc.T("Ключевые механики S15: ", "Season 15 Keywords: ") + kw);
                }
                if (u.AvgPlacement > 0f)
                {
                    sb.AppendLine();
                    sb.AppendLine(Loc.T("Среднее место (Firestone): ", "Avg Placement (Firestone): ") + u.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture));
                }
            }
            else if (obj is BgHeroEntry)
            {
                BgHeroEntry h = (BgHeroEntry)obj;
                _detailTitle.Text = "[" + Loc.T("Тир ", "Tier ") + h.Tier + "] " + h.NameRu;
                _detailSub.Text = (h.AvgPlacement > 0f ? (Loc.T("Среднее место: ", "Avg Placement: ") + h.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture)) : "") +
                    (h.PickRate > 0f ? (Loc.T(" · Пик: ", " · Pick: ") + (h.PickRate * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%") : "") +
                    (Loc.T(" · Броня: ", " · Armor: ") + h.Armor);
                if (!string.IsNullOrEmpty(h.CurveName)) { sb.AppendLine(Loc.T("Оптимальная кривая: ", "Best curve: ") + h.CurveName); sb.AppendLine(); }
                if (!string.IsNullOrEmpty(h.Tip)) { sb.AppendLine(Loc.T("Гайд / стратегия:", "Guide / Strategy:")); sb.AppendLine(h.Tip); sb.AppendLine(); }
                if (h.TribeImpacts != null && h.TribeImpacts.Count > 0)
                {
                    sb.AppendLine(Loc.T("Влияние рас на место (< 0 лучше, > 0 хуже):", "Tribe placement impact (< 0 better, > 0 worse):"));
                    for (int i = 0; i < h.TribeImpacts.Count; i++)
                    {
                        BgTribeImpact imp = h.TribeImpacts[i];
                        sb.AppendLine("  " + BgDataCore.GetRaceNameRu(imp.Tribe) + ": " +
                            (imp.Impact >= 0f ? "+" : "") + imp.Impact.ToString("0.00", CultureInfo.InvariantCulture));
                    }
                }
            }
            else if (obj is BgMatchRecord)
            {
                BgMatchRecord m = (BgMatchRecord)obj;
                _detailTitle.Text = (m.Placement > 0 ? (Loc.T("Место #", "Place #") + m.Placement + " · ") : "") + m.HeroName;
                _detailSub.Text = Loc.T("Дата: ", "Date: ") + m.DateUtc + Loc.T(" · Ходов: ", " · Turns: ") + m.Turns;
                if (m.FinalBoard != null && m.FinalBoard.Count > 0)
                {
                    sb.AppendLine(Loc.T("Финальный стол:", "Final board:"));
                    for (int i = 0; i < m.FinalBoard.Count; i++)
                    {
                        sb.AppendLine("  • " + m.FinalBoard[i]);
                    }
                }
            }

            _detailBodyHost.InnerBox.Text = sb.ToString();
        }

        private static string FormatUniqueKindShort(string kind)
        {
            if (kind == "S15") return "S15";
            if (kind == "T7") return Loc.T("Тир 7", "Tier 7");
            if (kind == "Buddy") return Loc.T("Компаньон", "Buddy");
            if (kind == "Prize") return Loc.T("Приз", "Prize");
            return Loc.T("Квест", "Quest");
        }

        private static string FormatUniqueKindLong(string kind)
        {
            if (kind == "S15") return Loc.T("Механика S15 (пул таверны)", "S15 Mechanic (Tavern Pool)");
            if (kind == "T7") return Loc.T("Тир 7 (вне Бестиария)", "Tier 7 (Non-Bestiary)");
            if (kind == "Buddy") return Loc.T("Компаньон героя", "Hero Buddy");
            if (kind == "Prize") return Loc.T("Приз Новолуния", "Darkmoon Prize");
            return Loc.T("Награда за квест", "Quest Reward");
        }

        private static string FormatRaceList(List<int> races)
        {
            if (races == null || races.Count == 0) return string.Empty;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < races.Count; i++)
            {
                if (races[i] <= 0) continue;
                if (sb.Length > 0) sb.Append(" / ");
                sb.Append(BgDataCore.GetRaceNameRu(races[i]));
            }
            return sb.ToString();
        }

        private void AppendCardNames(StringBuilder sb, List<int> dbfs)
        {
            if (dbfs == null || dbfs.Count == 0)
            {
                sb.AppendLine("  —");
                return;
            }
            for (int i = 0; i < dbfs.Count; i++)
            {
                string name;
                if (!_cardNameByDbf.TryGetValue(dbfs[i], out name))
                {
                    name = "#" + dbfs[i].ToString(CultureInfo.InvariantCulture);
                }
                sb.AppendLine("  • " + name);
            }
        }

        private void RunUpdate()
        {
            if (_updating) return;
            _updating = true;
            _updateBtn.Enabled = false;
            _progress.Active = true;
            _progress.Value = 5;
            _metaLabel.Text = Loc.T("Загрузка публичной статистики БГ...", "Downloading public BG statistics...");

            ThreadPool.QueueUserWorkItem(delegate
            {
                OpResult res = BgDataCore.UpdateDatabase(_gamePath, null, delegate(int pct)
                {
                    try
                    {
                        if (!IsDisposed)
                        {
                            BeginInvoke(new Action(delegate { _progress.Value = pct; }));
                        }
                    }
                    catch { }
                });

                BgDatabase reloaded = res.Success ? BgDataCore.LoadDatabase(_gamePath) : null;
                if (IsDisposed) return;

                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        _updating = false;
                        _updateBtn.Enabled = true;
                        _progress.Active = false;
                        _progress.Value = 0;
                        if (reloaded != null)
                        {
                            _db = reloaded;
                            RebuildCardIndex();
                            if (_onDatabaseUpdated != null) _onDatabaseUpdated(reloaded);
                        }
                        PopulateList();
                        if (!res.Success)
                        {
                            MessageBox.Show(this, res.Message, Loc.T("Ошибка обновления базы БГ", "BG Database Update Error"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }));
                }
                catch { }
            });
        }
    }
}
