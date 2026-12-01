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

        private readonly RoundButton[] _tabButtons = new RoundButton[6];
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
        private int _activeTab; // 0=Comps, 1=DarkGift, 2=Trinkets, 3=Unique, 4=Heroes, 5=History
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

        private void BuildUi()
        {
            int margin = 16;
            int width = ClientSize.Width - margin * 2;

            string[] names = new string[]
            {
                Loc.T("Компы", "Comps"),
                Loc.T("Тёмный дар", "Dark Gift"),
                Loc.T("Аксессуары", "Trinkets"),
                Loc.T("Уникальные", "Unique"),
                Loc.T("Герои", "Heroes"),
                Loc.T("Моя история", "My History")
            };
            int tabW = 116;
            int gap = 8;
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                RoundButton btn = new RoundButton();
                btn.Text = names[i];
                btn.Size = new Size(tabW, 32);
                btn.Location = new Point(margin + i * (tabW + gap), 14);
                btn.Font = new Font("Segoe UI Semibold", 8.75f);
                btn.Click += delegate { SelectTab(idx); };
                Controls.Add(btn);
                _tabButtons[i] = btn;
            }

            _updateBtn.Text = Loc.T("Обновить базу БГ", "Update BG DB");
            _updateBtn.IconKind = IconKind.Refresh;
            _updateBtn.Style = ButtonStyle.GoldAccent;
            _updateBtn.Size = new Size(162, 32);
            _updateBtn.Location = new Point(ClientSize.Width - margin - 162, 14);
            _updateBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _updateBtn.Click += delegate { RunUpdate(); };
            Controls.Add(_updateBtn);

            _searchHost.Location = new Point(margin, 56);
            _searchHost.Size = new Size(340, 28);
            _searchHost.InnerBox.Font = new Font("Segoe UI", 9f);
            _searchHost.InnerBox.TextChanged += delegate { PopulateList(); };
            Controls.Add(_searchHost);

            _metaLabel.Location = new Point(margin + 354, 61);
            _metaLabel.Size = new Size(width - 354, 20);
            _metaLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _metaLabel.ForeColor = Theme.TextMuted;
            _metaLabel.BackColor = Theme.Bg;
            _metaLabel.AutoEllipsis = true;
            Controls.Add(_metaLabel);

            _progress.Location = new Point(margin, 90);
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
            _detailTitle.Font = new Font("Segoe UI Semibold", 12.5f);
            _detailTitle.ForeColor = Theme.GoldBright;
            _detailTitle.BackColor = Theme.CardBg;
            _detailTitle.AutoEllipsis = true;
            _detailCard.Controls.Add(_detailTitle);

            _detailSub.Location = new Point(16, 70);
            _detailSub.Size = new Size(_detailCard.Width - 32, 20);
            _detailSub.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            _detailSub.Font = new Font("Segoe UI", 8.75f);
            _detailSub.ForeColor = Theme.TextMuted;
            _detailSub.BackColor = Theme.CardBg;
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
            if (_db == null && _activeTab != 5)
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
                _listCard.Title = Loc.T("Тёмный дар (сезонная механика BG36 — по ходам)", "Dark Gift (BG36 Season — by Turn)");
                for (int i = 0; i < _db.DarkGifts.Count; i++)
                {
                    BgDarkGiftEntry g = _db.DarkGifts[i];
                    if (Matches(query, g.NameRu, g.TurnGroup, g.Category, g.RestrictionRu, g.TextRu))
                    {
                        _filteredItems.Add(g);
                        _listBox.Items.Add("[" + BgDataCore.FormatDarkGiftTurnWindow(g) + "] " + g.NameRu +
                            " · " + (!string.IsNullOrEmpty(g.TurnGroup) ? g.TurnGroup : g.Category));
                    }
                }
            }
            else if (_activeTab == 2)
            {
                _listCard.Title = Loc.T("Аксессуары (Firestone + HSReplay)", "Trinkets (Firestone + HSReplay)");
                for (int i = 0; i < _db.Trinkets.Count; i++)
                {
                    BgTrinketEntry tr = _db.Trinkets[i];
                    if (tr.AvgPlacement <= 0f && string.IsNullOrEmpty(tr.Tip)) continue;
                    if (Matches(query, tr.NameRu, tr.TextRu, tr.Tip))
                    {
                        _filteredItems.Add(tr);
                        _listBox.Items.Add(tr.NameRu +
                            (tr.AvgPlacement > 0f ? (" (" + tr.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture) + ")") : ""));
                    }
                }
            }
            else if (_activeTab == 3)
            {
                _listCard.Title = Loc.T("Уникальные карты (вне Бестиария)", "Unique Cards (Non-Bestiary)");
                for (int i = 0; i < _db.UniqueCards.Count; i++)
                {
                    BgUniqueCardEntry u = _db.UniqueCards[i];
                    string kindLabel = u.Kind == "T7" ? Loc.T("Тир 7", "Tier 7")
                        : (u.Kind == "Buddy" ? Loc.T("Компаньон", "Buddy")
                        : (u.Kind == "Prize" ? Loc.T("Приз", "Prize") : Loc.T("Квест", "Quest")));
                    if (Matches(query, u.NameRu, kindLabel, u.OwnerHeroNameRu, u.TextRu))
                    {
                        _filteredItems.Add(u);
                        _listBox.Items.Add("[" + kindLabel + "] " + u.NameRu);
                    }
                }
            }
            else if (_activeTab == 4)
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
            using (SolidBrush br = new SolidBrush(sel ? Theme.Blue : Theme.InputBg))
            {
                e.Graphics.FillRectangle(br, e.Bounds);
            }
            Rectangle r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 12), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, _listBox.Items[e.Index].ToString(), Font, r,
                sel ? Color.White : Theme.TextPrimary,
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
            else if (obj is BgDarkGiftEntry)
            {
                BgDarkGiftEntry g = (BgDarkGiftEntry)obj;
                _detailTitle.Text = g.NameRu;
                _detailSub.Text = Loc.T("Окно ходов: ", "Turn window: ") + BgDataCore.FormatDarkGiftTurnWindow(g) +
                    " (" + g.TurnGroup + ") · " + g.Category +
                    (!string.IsNullOrEmpty(g.RestrictionRu) ? (Loc.T(" · Условие: ", " · Condition: ") + g.RestrictionRu) : "");
                sb.AppendLine(Loc.T("Эффект:", "Effect:"));
                sb.AppendLine(g.TextRu);
                if (!string.IsNullOrEmpty(g.RestrictionRu))
                {
                    sb.AppendLine();
                    sb.AppendLine(Loc.T("Условие появления: ", "Condition: ") + g.RestrictionRu);
                }
                sb.AppendLine();
                sb.AppendLine(Loc.T("Рекомендуемые синергии:", "Recommended synergies:"));
                sb.AppendLine(g.SynergyTip);
            }
            else if (obj is BgTrinketEntry)
            {
                BgTrinketEntry tr = (BgTrinketEntry)obj;
                _detailTitle.Text = tr.NameRu;
                _detailSub.Text = (tr.AvgPlacement > 0f ? (Loc.T("Среднее место: ", "Avg Placement: ") + tr.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture)) : Loc.T("Нет статы", "No stats")) +
                    (tr.PickRate > 0f ? (Loc.T(" · Пик: ", " · Pick: ") + (tr.PickRate * 100f).ToString("0.0", CultureInfo.InvariantCulture) + "%") : "") +
                    (tr.DataPoints > 0 ? (Loc.T(" · Матчей: ", " · Games: ") + tr.DataPoints) : "");
                sb.AppendLine(Loc.T("Описание:", "Description:"));
                sb.AppendLine(tr.TextRu);
                if (!string.IsNullOrEmpty(tr.Tip)) { sb.AppendLine(); sb.AppendLine(Loc.T("Совет (HSReplay / Firestone):", "Tip (HSReplay / Firestone):")); sb.AppendLine(tr.Tip); }
            }
            else if (obj is BgUniqueCardEntry)
            {
                BgUniqueCardEntry u = (BgUniqueCardEntry)obj;
                _detailTitle.Text = u.NameRu;
                string kindRu = u.Kind == "T7" ? Loc.T("Тир 7 (вне Бестиария)", "Tier 7 (Non-Bestiary)")
                    : (u.Kind == "Buddy" ? Loc.T("Компаньон героя", "Hero Buddy")
                    : (u.Kind == "Prize" ? Loc.T("Приз Новолуния", "Darkmoon Prize") : Loc.T("Награда за квест", "Quest Reward")));
                _detailSub.Text = kindRu +
                    (u.Tier > 0 ? (" · T" + u.Tier) : "") +
                    ((u.Atk > 0 || u.Hp > 0) ? (" · " + u.Atk + "/" + u.Hp) : "") +
                    (!string.IsNullOrEmpty(u.OwnerHeroNameRu) ? (Loc.T(" · Герой: ", " · Hero: ") + u.OwnerHeroNameRu) : "");
                sb.AppendLine(u.TextRu);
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
