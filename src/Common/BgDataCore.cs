using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace SpeedModCore
{
    public sealed class BgTribeImpact
    {
        public int Tribe;
        public float Impact;
    }

    public sealed class BgCardRef
    {
        public int DbfId;
        public string CardId;
        public string NameRu;
        public int Tier;
        public float AvgPlacement;
    }

    public sealed class BgUniqueCardEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public string Kind; // T7, Buddy, Prize, Quest
        public int Tier;
        public int Atk;
        public int Hp;
        public List<int> Races = new List<int>();
        public string OwnerHeroCardId;
        public string OwnerHeroNameRu;
        public string TextRu;
        public float AvgPlacement;
    }

    public sealed class BgHeroEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public int Armor;
        public int BuddyDbfId;
        public float AvgPlacement;
        public float PickRate;
        public int DataPoints;
        public string Tier; // S, A, B, C, D
        public string CurveName;
        public string Tip;
        public List<BgTribeImpact> TribeImpacts = new List<BgTribeImpact>();
    }

    public sealed class BgCompEntry
    {
        public int Id;
        public string Name;
        public int Tier; // 1, 2, 3
        public int Difficulty;
        public int PrimaryTribe;
        public float AvgPlacement;
        public List<int> CoreDbfIds = new List<int>();
        public List<int> AddonDbfIds = new List<int>();
        public string Summary;
        public string WhenToCommit;
        public string HowToPlay;
    }

    public sealed class BgDarkGiftEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public string TextRu;
        public string Category;
        public string SynergyTip;
        public int MinTurn;
        public int MaxTurn;       // 0 = без ограничения (до конца матча)
        public string TurnGroup;  // "Ранние (3–5)", "Мидгейм (4–8)", "Лейтгейм (6+)", "Любой ход (3+)"
        public string RestrictionRu;
    }

    public sealed class BgTrinketEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public string TextRu;
        public string TrinketType; // Lesser / Greater / ""
        public List<int> Tribes = new List<int>();
        public float AvgPlacement;
        public float PickRate;
        public int DataPoints;
        public string Tip;
    }

    public sealed class BgAnomalyEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public string TextRu;
        public string Tip;
    }

    public sealed class BgDatabase
    {
        public string UpdatedUtc;
        public string Locale;
        public string SeasonLabel;
        public List<BgHeroEntry> Heroes = new List<BgHeroEntry>();
        public List<BgCompEntry> Comps = new List<BgCompEntry>();
        public List<BgUniqueCardEntry> UniqueCards = new List<BgUniqueCardEntry>();
        public List<BgCardRef> CardRefs = new List<BgCardRef>();
        public List<BgDarkGiftEntry> DarkGifts = new List<BgDarkGiftEntry>();
        public List<BgTrinketEntry> Trinkets = new List<BgTrinketEntry>();
        public List<BgAnomalyEntry> Anomalies = new List<BgAnomalyEntry>();
    }

    public sealed class BgMatchRecord
    {
        public string DateUtc;
        public string HeroCardId;
        public string HeroName;
        public int Placement;
        public int Turns;
        public List<int> LobbyTribes = new List<int>();
        public List<string> FinalBoard = new List<string>();
    }

    public sealed class BgHistoryData
    {
        public List<BgMatchRecord> Matches = new List<BgMatchRecord>();
    }

    /// <summary>
    /// Aggregates free public Hearthstone Battlegrounds data (HearthstoneJSON ruRU,
    /// Firestone static stats/strategies, HSReplay guides/comps) into SpeedMod.bgdata.json.
    /// Zero external dependencies; C# 5 compatible.
    /// </summary>
    public static class BgDataCore
    {
        private const string UrlCardsTemplate = "https://api.hearthstonejson.com/v1/latest/{0}/cards.json";
        private const string UrlFirestoneHero50 = "https://static.zerotoheroes.com/api/bgs/hero-stats/mmr-50/last-patch/overview-from-hourly.gz.json";
        private const string UrlFirestoneHero100 = "https://static.zerotoheroes.com/api/bgs/hero-stats/mmr-100/last-patch/overview-from-hourly.gz.json";
        private const string UrlFirestoneHeroStrat = "https://static.zerotoheroes.com/hearthstone/data/battlegrounds-strategies/bgs-hero-strategies.gz.json";
        private const string UrlFirestoneCompStats = "https://static.zerotoheroes.com/api/bgs/comp-stats/last-patch/overview-from-hourly.gz.json";
        private const string UrlFirestoneTrinketStats = "https://static.zerotoheroes.com/api/bgs/trinket-stats/last-patch/overview-from-hourly.gz.json";
        private const string UrlFirestoneTrinketStrat = "https://static.zerotoheroes.com/hearthstone/data/battlegrounds-strategies/bgs-trinket-strategies.gz.json";
        private const string UrlFirestoneCardStats = "https://static.zerotoheroes.com/api/bgs/card-stats/last-patch/overview-from-hourly.gz.json";
        private const string UrlHsReplayComps = "https://hsreplay.net/api/v1/battlegrounds/comp_guides/";
        private const string UrlHsReplayHeroes = "https://hsreplay.net/api/v1/battlegrounds/hero_guides/";
        private const string UrlHsReplayTrinkets = "https://hsreplay.net/api/v1/battlegrounds/trinket_guides/";
        private const string UrlHsReplayAnomalies = "https://hsreplay.net/api/v1/battlegrounds/anomaly_guides/";

        public static string GetCacheBgDataPath()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local))
            {
                local = Path.GetTempPath();
            }
            return Path.Combine(Path.Combine(Path.Combine(local, "SpeedMod"), "bg_cache"), InstallerCore.BgDataFileName);
        }

        public static bool IsDatabaseStale(string gamePath, int maxAgeHours)
        {
            try
            {
                string path = null;
                if (!string.IsNullOrEmpty(gamePath))
                {
                    string candidate = InstallerCore.BgDataPathFor(gamePath);
                    if (File.Exists(candidate))
                    {
                        path = candidate;
                    }
                }
                if (path == null)
                {
                    string cached = GetCacheBgDataPath();
                    if (File.Exists(cached))
                    {
                        path = cached;
                    }
                }
                if (path == null)
                {
                    return true;
                }

                TimeSpan age = DateTime.UtcNow - File.GetLastWriteTimeUtc(path);
                return age.TotalHours >= maxAgeHours || new FileInfo(path).Length < 2048;
            }
            catch
            {
                return true;
            }
        }

        public static OpResult UpdateDatabase(string gamePath, Action<string> log, Action<int> progress)
        {
            Action<string> write = log ?? delegate { };
            Action<int> report = progress ?? delegate { };

            EnableTls12();
            report(5);

            string locale = Loc.HearthstoneJsonLocale;
            string cardsUrl = string.Format(CultureInfo.InvariantCulture, UrlCardsTemplate, locale);
            write(Loc.T("Загрузка базы карт Hearthstone (" + locale + ")...", "Downloading Hearthstone card database (" + locale + ")..."));
            string cardsJson = TryHttpGet(cardsUrl, 35000, write, "HearthstoneJSON");
            if (string.IsNullOrEmpty(cardsJson))
            {
                return new OpResult(false, Loc.T("Не удалось загрузить базу карт HearthstoneJSON.", "Failed to download HearthstoneJSON card database."));
            }

            report(25);
            write(Loc.T("Разбор карт, героев, уникальных карт и Тёмных даров...", "Parsing cards, heroes, unique cards and Dark Gifts..."));
            List<object> rawCards = MiniJson.Parse(cardsJson) as List<object>;
            if (rawCards == null || rawCards.Count == 0)
            {
                return new OpResult(false, Loc.T("HearthstoneJSON вернул пустой список карт.", "HearthstoneJSON returned an empty card list."));
            }

            BgDatabase db = new BgDatabase();
            db.UpdatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            db.Locale = locale;
            db.SeasonLabel = Loc.T("Тёмный дар (BG36+)", "Dark Gifts (BG36+)");

            Dictionary<int, Dictionary<string, object>> cardByDbf = new Dictionary<int, Dictionary<string, object>>();
            Dictionary<string, Dictionary<string, object>> cardById = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, string> nameRuByDbf = new Dictionary<int, string>();
            Dictionary<int, BgHeroEntry> heroByDbf = new Dictionary<int, BgHeroEntry>();
            Dictionary<string, BgHeroEntry> heroByCardId = new Dictionary<string, BgHeroEntry>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, BgHeroEntry> heroByBuddyDbf = new Dictionary<int, BgHeroEntry>();
            Dictionary<string, BgTrinketEntry> trinketByCardId = new Dictionary<string, BgTrinketEntry>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, BgTrinketEntry> trinketByDbf = new Dictionary<int, BgTrinketEntry>();
            Dictionary<int, BgAnomalyEntry> anomalyByDbf = new Dictionary<int, BgAnomalyEntry>();
            Dictionary<int, BgCardRef> cardRefByDbf = new Dictionary<int, BgCardRef>();
            Dictionary<string, BgCardRef> cardRefById = new Dictionary<string, BgCardRef>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, BgUniqueCardEntry> uniqueById = new Dictionary<string, BgUniqueCardEntry>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < rawCards.Count; i++)
            {
                Dictionary<string, object> c = rawCards[i] as Dictionary<string, object>;
                if (c == null)
                {
                    continue;
                }

                string cid = MiniJson.GetStr(c, "id");
                int dbf = MiniJson.GetInt(c, "dbfId", 0);
                string nameRu = CleanCardText(MiniJson.GetStr(c, "name"));
                if (string.IsNullOrEmpty(cid) || dbf <= 0)
                {
                    continue;
                }

                cardByDbf[dbf] = c;
                cardById[cid] = c;
                if (!string.IsNullOrEmpty(nameRu))
                {
                    nameRuByDbf[dbf] = nameRu;
                }
            }

            // First pass: Heroes
            for (int i = 0; i < rawCards.Count; i++)
            {
                Dictionary<string, object> c = rawCards[i] as Dictionary<string, object>;
                if (c == null || !MiniJson.GetBool(c, "battlegroundsHero"))
                {
                    continue;
                }

                string cid = MiniJson.GetStr(c, "id");
                if (string.IsNullOrEmpty(cid) || cid.IndexOf("_SKIN_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    MiniJson.GetInt(c, "battlegroundsSkinParentId", 0) > 0)
                {
                    continue;
                }

                int dbf = MiniJson.GetInt(c, "dbfId", 0);
                if (dbf <= 0 || heroByCardId.ContainsKey(cid))
                {
                    continue;
                }

                BgHeroEntry h = new BgHeroEntry();
                h.CardId = cid;
                h.DbfId = dbf;
                h.NameRu = CleanCardText(MiniJson.GetStr(c, "name"));
                h.Armor = MiniJson.GetInt(c, "armor", 0);
                h.BuddyDbfId = MiniJson.GetInt(c, "battlegroundsBuddyDbfId", 0);
                h.Tier = "C";
                db.Heroes.Add(h);
                heroByDbf[dbf] = h;
                heroByCardId[cid] = h;
                if (h.BuddyDbfId > 0 && !heroByBuddyDbf.ContainsKey(h.BuddyDbfId))
                {
                    heroByBuddyDbf[h.BuddyDbfId] = h;
                }
            }

            // Second pass: Unique Non-Bestiary Cards, Dark Gifts, Trinkets, Anomalies, CardRefs
            for (int i = 0; i < rawCards.Count; i++)
            {
                Dictionary<string, object> c = rawCards[i] as Dictionary<string, object>;
                if (c == null)
                {
                    continue;
                }

                string cid = MiniJson.GetStr(c, "id");
                string ctype = MiniJson.GetStr(c, "type");
                int dbf = MiniJson.GetInt(c, "dbfId", 0);
                if (string.IsNullOrEmpty(cid) || dbf <= 0)
                {
                    continue;
                }

                string nameRu = CleanCardText(MiniJson.GetStr(c, "name"));
                string textRu = CleanCardText(MiniJson.GetStr(c, "text"));
                int techLevel = MiniJson.GetInt(c, "techLevel", 0);
                bool isGoldenDup = MiniJson.GetInt(c, "battlegroundsNormalDbfId", 0) > 0;

                // CardRefs for resolving names in Comps & Opponent Boards (NOT shown as a Bestiary clone).
                if (MiniJson.GetBool(c, "isBattlegroundsPoolMinion") ||
                    MiniJson.GetBool(c, "isBattlegroundsPoolSpell") ||
                    MiniJson.GetBool(c, "battlegroundsHero") ||
                    (cid.StartsWith("BG", StringComparison.OrdinalIgnoreCase) && techLevel > 0 && !isGoldenDup && ctype == "MINION"))
                {
                    AddCardRef(db, cardRefByDbf, cardRefById, dbf, cid, nameRu, techLevel);
                }

                // Dark Gifts (season mechanic: BG36_MidGameEffect*, non-enchantment, skip [DNT])
                if (cid.StartsWith("BG36_MidGameEffect", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(ctype, "ENCHANTMENT", StringComparison.OrdinalIgnoreCase) &&
                    !isGoldenDup && !string.IsNullOrEmpty(nameRu) &&
                    cid != "BG36_MidGameEffect_010" &&
                    nameRu.IndexOf("[DNT]", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    BgDarkGiftEntry dg = new BgDarkGiftEntry();
                    dg.CardId = cid;
                    dg.DbfId = dbf;
                    dg.NameRu = nameRu;
                    dg.TextRu = textRu;
                    dg.Category = ClassifyDarkGift(textRu);
                    dg.SynergyTip = BuildDarkGiftSynergyTip(textRu);
                    ApplyDarkGiftTurnMetadata(dg);
                    db.DarkGifts.Add(dg);
                }

                // Trinkets
                if (string.Equals(ctype, "BATTLEGROUND_TRINKET", StringComparison.OrdinalIgnoreCase) &&
                    !isGoldenDup && !string.IsNullOrEmpty(nameRu) && !trinketByCardId.ContainsKey(cid))
                {
                    BgTrinketEntry tr = new BgTrinketEntry();
                    tr.CardId = cid;
                    tr.DbfId = dbf;
                    tr.NameRu = nameRu;
                    tr.TextRu = textRu;
                    tr.Tribes = ParseCardRaces(c);
                    db.Trinkets.Add(tr);
                    trinketByCardId[cid] = tr;
                    trinketByDbf[dbf] = tr;
                }

                // Anomalies
                if (string.Equals(ctype, "BATTLEGROUND_ANOMALY", StringComparison.OrdinalIgnoreCase) &&
                    !isGoldenDup && !string.IsNullOrEmpty(nameRu) && !anomalyByDbf.ContainsKey(dbf))
                {
                    BgAnomalyEntry an = new BgAnomalyEntry();
                    an.CardId = cid;
                    an.DbfId = dbf;
                    an.NameRu = nameRu;
                    an.TextRu = textRu;
                    db.Anomalies.Add(an);
                    anomalyByDbf[dbf] = an;
                }

                // Unique Non-Bestiary Cards: T7, Buddies, Darkmoon Prizes, Quest Rewards
                if (!isGoldenDup && !string.Equals(ctype, "ENCHANTMENT", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrEmpty(nameRu) && !uniqueById.ContainsKey(cid))
                {
                    string kind = null;
                    if (string.Equals(ctype, "MINION", StringComparison.OrdinalIgnoreCase) && techLevel == 7)
                    {
                        kind = "T7";
                    }
                    else if (MiniJson.GetBool(c, "isBattlegroundsBuddy"))
                    {
                        kind = "Buddy";
                    }
                    else if (cid.StartsWith("BGS_Treasures_", StringComparison.OrdinalIgnoreCase) &&
                             !cid.EndsWith("e", StringComparison.OrdinalIgnoreCase))
                    {
                        kind = "Prize";
                    }
                    else if (string.Equals(ctype, "BATTLEGROUND_QUEST_REWARD", StringComparison.OrdinalIgnoreCase))
                    {
                        kind = "Quest";
                    }

                    if (kind != null)
                    {
                        BgUniqueCardEntry u = new BgUniqueCardEntry();
                        u.CardId = cid;
                        u.DbfId = dbf;
                        u.NameRu = nameRu;
                        u.Kind = kind;
                        u.Tier = techLevel;
                        u.Atk = MiniJson.GetInt(c, "attack", 0);
                        u.Hp = MiniJson.GetInt(c, "health", 0);
                        u.Races = ParseCardRaces(c);
                        u.TextRu = textRu;

                        if (kind == "Buddy")
                        {
                            BgHeroEntry owner;
                            if (heroByBuddyDbf.TryGetValue(dbf, out owner))
                            {
                                u.OwnerHeroCardId = owner.CardId;
                                u.OwnerHeroNameRu = owner.NameRu;
                            }
                            else
                            {
                                string prefix = cid.Replace("_Buddy", string.Empty);
                                if (heroByCardId.TryGetValue(prefix, out owner))
                                {
                                    u.OwnerHeroCardId = owner.CardId;
                                    u.OwnerHeroNameRu = owner.NameRu;
                                }
                            }
                        }

                        db.UniqueCards.Add(u);
                        uniqueById[cid] = u;
                    }
                }
            }

            report(45);
            write(Loc.T("Загрузка статистики героев (Firestone)...", "Downloading hero stats (Firestone)..."));
            string heroStatsJson = TryHttpGet(UrlFirestoneHero50, 12000, null, null);
            if (string.IsNullOrEmpty(heroStatsJson))
            {
                heroStatsJson = TryHttpGet(UrlFirestoneHero100, 12000, write, "Firestone hero-stats");
            }
            if (!string.IsNullOrEmpty(heroStatsJson))
            {
                MergeFirestoneHeroStats(heroStatsJson, heroByCardId);
            }

            report(55);
            write(Loc.T("Загрузка стратегий героев и тринкетов (Firestone)...", "Downloading hero & trinket strategies (Firestone)..."));
            string heroStratJson = TryHttpGet(UrlFirestoneHeroStrat, 12000, write, "Firestone hero-strategies");
            if (!string.IsNullOrEmpty(heroStratJson))
            {
                MergeFirestoneHeroStrategies(heroStratJson, heroByCardId);
            }

            string trinketStatsJson = TryHttpGet(UrlFirestoneTrinketStats, 12000, write, "Firestone trinket-stats");
            if (!string.IsNullOrEmpty(trinketStatsJson))
            {
                MergeFirestoneTrinketStats(trinketStatsJson, trinketByCardId);
            }

            string trinketStratJson = TryHttpGet(UrlFirestoneTrinketStrat, 12000, write, "Firestone trinket-strategies");
            if (!string.IsNullOrEmpty(trinketStratJson))
            {
                MergeFirestoneTrinketStrategies(trinketStratJson, trinketByCardId);
            }

            report(70);
            write(Loc.T("Загрузка компов и гайдов (HSReplay + Firestone)...", "Downloading comps & guides (HSReplay + Firestone)..."));
            string compsJson = TryHttpGet(UrlHsReplayComps, 12000, write, "HSReplay comp_guides");
            if (!string.IsNullOrEmpty(compsJson))
            {
                MergeHsReplayComps(compsJson, db, nameRuByDbf, cardByDbf, cardRefByDbf, cardRefById);
            }

            string compStatsJson = TryHttpGet(UrlFirestoneCompStats, 12000, write, "Firestone comp-stats");
            if (!string.IsNullOrEmpty(compStatsJson))
            {
                MergeFirestoneCompStats(compStatsJson, db.Comps);
            }

            report(82);
            string hsHeroGuides = TryHttpGet(UrlHsReplayHeroes, 12000, write, "HSReplay hero_guides");
            if (!string.IsNullOrEmpty(hsHeroGuides))
            {
                MergeHsReplayHeroGuides(hsHeroGuides, heroByDbf, nameRuByDbf);
            }

            string hsTrinketGuides = TryHttpGet(UrlHsReplayTrinkets, 12000, write, "HSReplay trinket_guides");
            if (!string.IsNullOrEmpty(hsTrinketGuides))
            {
                MergeHsReplayTrinketGuides(hsTrinketGuides, trinketByDbf, nameRuByDbf);
            }

            string hsAnomalyGuides = TryHttpGet(UrlHsReplayAnomalies, 12000, write, "HSReplay anomaly_guides");
            if (!string.IsNullOrEmpty(hsAnomalyGuides))
            {
                MergeHsReplayAnomalyGuides(hsAnomalyGuides, anomalyByDbf, nameRuByDbf);
            }

            report(90);
            string cardStatsJson = TryHttpGet(UrlFirestoneCardStats, 12000, write, "Firestone card-stats");
            if (!string.IsNullOrEmpty(cardStatsJson))
            {
                MergeFirestoneCardStats(cardStatsJson, cardRefById, uniqueById);
            }

            // Sort lists cleanly so UI presentation is immediate and predictable.
            db.Heroes.Sort(delegate(BgHeroEntry a, BgHeroEntry b)
            {
                float ap = a.AvgPlacement > 0f ? a.AvgPlacement : 99f;
                float bp = b.AvgPlacement > 0f ? b.AvgPlacement : 99f;
                int c = ap.CompareTo(bp);
                return c != 0 ? c : string.Compare(a.NameRu, b.NameRu, StringComparison.OrdinalIgnoreCase);
            });
            db.Comps.Sort(delegate(BgCompEntry a, BgCompEntry b)
            {
                int tc = a.Tier.CompareTo(b.Tier);
                if (tc != 0) return tc;
                float ap = a.AvgPlacement > 0f ? a.AvgPlacement : 99f;
                float bp = b.AvgPlacement > 0f ? b.AvgPlacement : 99f;
                int c = ap.CompareTo(bp);
                return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            db.Trinkets.Sort(delegate(BgTrinketEntry a, BgTrinketEntry b)
            {
                float ap = a.AvgPlacement > 0f ? a.AvgPlacement : 99f;
                float bp = b.AvgPlacement > 0f ? b.AvgPlacement : 99f;
                int c = ap.CompareTo(bp);
                return c != 0 ? c : string.Compare(a.NameRu, b.NameRu, StringComparison.OrdinalIgnoreCase);
            });
            db.DarkGifts.Sort(delegate(BgDarkGiftEntry a, BgDarkGiftEntry b)
            {
                int tc = a.MinTurn.CompareTo(b.MinTurn);
                if (tc != 0) return tc;
                int amax = a.MaxTurn > 0 ? a.MaxTurn : 99;
                int bmax = b.MaxTurn > 0 ? b.MaxTurn : 99;
                int mc = amax.CompareTo(bmax);
                return mc != 0 ? mc : string.Compare(a.NameRu, b.NameRu, StringComparison.OrdinalIgnoreCase);
            });

            report(95);
            string serialized = SerializeDatabase(db);
            string cachePath = GetCacheBgDataPath();
            WriteAtomicText(cachePath, serialized);

            if (!string.IsNullOrEmpty(gamePath) && InstallerCore.LooksLikeHearthstone(gamePath))
            {
                string gameBgPath = InstallerCore.BgDataPathFor(gamePath);
                WriteAtomicText(gameBgPath, serialized);
                write(Loc.T("База БГ сохранена: ", "BG database saved: ") + gameBgPath);
            }
            else
            {
                write(Loc.T("База БГ сохранена в кэш: ", "BG database saved to cache: ") + cachePath);
            }

            report(100);
            string summary = string.Format(CultureInfo.InvariantCulture,
                Loc.T(
                    "Обновлено: {0} компов · {1} Тёмных даров · {2} уник. карт · {3} героев · {4} аксессуаров.",
                    "Updated: {0} comps · {1} Dark Gifts · {2} unique · {3} heroes · {4} trinkets."),
                db.Comps.Count, db.DarkGifts.Count, db.UniqueCards.Count, db.Heroes.Count, db.Trinkets.Count);
            write(summary);
            return new OpResult(true, summary);
        }

        public static BgDatabase LoadDatabase(string gamePath)
        {
            string path = null;
            if (!string.IsNullOrEmpty(gamePath))
            {
                string p = InstallerCore.BgDataPathFor(gamePath);
                if (File.Exists(p))
                {
                    path = p;
                }
            }
            if (path == null)
            {
                string cached = GetCacheBgDataPath();
                if (File.Exists(cached))
                {
                    path = cached;
                }
            }
            if (path == null)
            {
                return null;
            }

            try
            {
                Dictionary<string, object> root = MiniJson.Parse(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
                if (root == null)
                {
                    return null;
                }

                BgDatabase db = new BgDatabase();
                db.UpdatedUtc = MiniJson.GetStr(root, "UpdatedUtc");
                db.Locale = MiniJson.GetStr(root, "Locale");
                db.SeasonLabel = MiniJson.GetStr(root, "SeasonLabel");

                List<object> heroes = MiniJson.GetList(root, "Heroes");
                if (heroes != null)
                {
                    for (int i = 0; i < heroes.Count; i++)
                    {
                        Dictionary<string, object> d = heroes[i] as Dictionary<string, object>;
                        if (d == null) continue;
                        BgHeroEntry h = new BgHeroEntry();
                        h.CardId = MiniJson.GetStr(d, "CardId");
                        h.DbfId = MiniJson.GetInt(d, "DbfId", 0);
                        h.NameRu = MiniJson.GetStr(d, "NameRu");
                        h.Armor = MiniJson.GetInt(d, "Armor", 0);
                        h.BuddyDbfId = MiniJson.GetInt(d, "BuddyDbfId", 0);
                        h.AvgPlacement = MiniJson.GetFloat(d, "AvgPlacement", 0f);
                        h.PickRate = MiniJson.GetFloat(d, "PickRate", 0f);
                        h.DataPoints = MiniJson.GetInt(d, "DataPoints", 0);
                        h.Tier = MiniJson.GetStr(d, "Tier");
                        h.CurveName = MiniJson.GetStr(d, "CurveName");
                        h.Tip = MiniJson.GetStr(d, "Tip");
                        List<object> ti = MiniJson.GetList(d, "TribeImpacts");
                        if (ti != null)
                        {
                            for (int j = 0; j < ti.Count; j++)
                            {
                                Dictionary<string, object> tid = ti[j] as Dictionary<string, object>;
                                if (tid != null)
                                {
                                    BgTribeImpact imp = new BgTribeImpact();
                                    imp.Tribe = MiniJson.GetInt(tid, "Tribe", 0);
                                    imp.Impact = MiniJson.GetFloat(tid, "Impact", 0f);
                                    h.TribeImpacts.Add(imp);
                                }
                            }
                        }
                        db.Heroes.Add(h);
                    }
                }

                List<object> comps = MiniJson.GetList(root, "Comps");
                if (comps != null)
                {
                    for (int i = 0; i < comps.Count; i++)
                    {
                        Dictionary<string, object> d = comps[i] as Dictionary<string, object>;
                        if (d == null) continue;
                        BgCompEntry c = new BgCompEntry();
                        c.Id = MiniJson.GetInt(d, "Id", 0);
                        c.Name = MiniJson.GetStr(d, "Name");
                        c.Tier = MiniJson.GetInt(d, "Tier", 2);
                        c.Difficulty = MiniJson.GetInt(d, "Difficulty", 1);
                        c.PrimaryTribe = MiniJson.GetInt(d, "PrimaryTribe", 0);
                        c.AvgPlacement = MiniJson.GetFloat(d, "AvgPlacement", 0f);
                        c.CoreDbfIds = ReadIntList(d, "CoreDbfIds");
                        c.AddonDbfIds = ReadIntList(d, "AddonDbfIds");
                        c.Summary = MiniJson.GetStr(d, "Summary");
                        c.WhenToCommit = MiniJson.GetStr(d, "WhenToCommit");
                        c.HowToPlay = MiniJson.GetStr(d, "HowToPlay");
                        db.Comps.Add(c);
                    }
                }

                List<object> uniq = MiniJson.GetList(root, "UniqueCards");
                if (uniq != null)
                {
                    for (int i = 0; i < uniq.Count; i++)
                    {
                        Dictionary<string, object> d = uniq[i] as Dictionary<string, object>;
                        if (d == null) continue;
                        BgUniqueCardEntry u = new BgUniqueCardEntry();
                        u.CardId = MiniJson.GetStr(d, "CardId");
                        u.DbfId = MiniJson.GetInt(d, "DbfId", 0);
                        u.NameRu = MiniJson.GetStr(d, "NameRu");
                        u.Kind = MiniJson.GetStr(d, "Kind");
                        u.Tier = MiniJson.GetInt(d, "Tier", 0);
                        u.Atk = MiniJson.GetInt(d, "Atk", 0);
                        u.Hp = MiniJson.GetInt(d, "Hp", 0);
                        u.Races = ReadIntList(d, "Races");
                        u.OwnerHeroCardId = MiniJson.GetStr(d, "OwnerHeroCardId");
                        u.OwnerHeroNameRu = MiniJson.GetStr(d, "OwnerHeroNameRu");
                        u.TextRu = MiniJson.GetStr(d, "TextRu");
                        u.AvgPlacement = MiniJson.GetFloat(d, "AvgPlacement", 0f);
                        db.UniqueCards.Add(u);
                    }
                }

                List<object> refs = MiniJson.GetList(root, "CardRefs");
                if (refs != null)
                {
                    for (int i = 0; i < refs.Count; i++)
                    {
                        Dictionary<string, object> d = refs[i] as Dictionary<string, object>;
                        if (d == null) continue;
                        BgCardRef r = new BgCardRef();
                        r.DbfId = MiniJson.GetInt(d, "DbfId", 0);
                        r.CardId = MiniJson.GetStr(d, "CardId");
                        r.NameRu = MiniJson.GetStr(d, "NameRu");
                        r.Tier = MiniJson.GetInt(d, "Tier", 0);
                        r.AvgPlacement = MiniJson.GetFloat(d, "AvgPlacement", 0f);
                        db.CardRefs.Add(r);
                    }
                }

                List<object> gifts = MiniJson.GetList(root, "DarkGifts");
                if (gifts != null)
                {
                    for (int i = 0; i < gifts.Count; i++)
                    {
                        Dictionary<string, object> d = gifts[i] as Dictionary<string, object>;
                        if (d == null) continue;
                        BgDarkGiftEntry g = new BgDarkGiftEntry();
                        g.CardId = MiniJson.GetStr(d, "CardId");
                        g.DbfId = MiniJson.GetInt(d, "DbfId", 0);
                        g.NameRu = MiniJson.GetStr(d, "NameRu");
                        g.TextRu = MiniJson.GetStr(d, "TextRu");
                        g.Category = MiniJson.GetStr(d, "Category");
                        g.SynergyTip = MiniJson.GetStr(d, "SynergyTip");
                        g.MinTurn = MiniJson.GetInt(d, "MinTurn", 0);
                        g.MaxTurn = MiniJson.GetInt(d, "MaxTurn", 0);
                        g.TurnGroup = MiniJson.GetStr(d, "TurnGroup");
                        g.RestrictionRu = MiniJson.GetStr(d, "RestrictionRu");
                        if (g.MinTurn <= 0 || string.IsNullOrEmpty(g.TurnGroup))
                        {
                            ApplyDarkGiftTurnMetadata(g);
                        }
                        db.DarkGifts.Add(g);
                    }
                }

                List<object> trs = MiniJson.GetList(root, "Trinkets");
                if (trs != null)
                {
                    for (int i = 0; i < trs.Count; i++)
                    {
                        Dictionary<string, object> d = trs[i] as Dictionary<string, object>;
                        if (d == null) continue;
                        BgTrinketEntry tr = new BgTrinketEntry();
                        tr.CardId = MiniJson.GetStr(d, "CardId");
                        tr.DbfId = MiniJson.GetInt(d, "DbfId", 0);
                        tr.NameRu = MiniJson.GetStr(d, "NameRu");
                        tr.TextRu = MiniJson.GetStr(d, "TextRu");
                        tr.TrinketType = MiniJson.GetStr(d, "TrinketType");
                        tr.Tribes = ReadIntList(d, "Tribes");
                        tr.AvgPlacement = MiniJson.GetFloat(d, "AvgPlacement", 0f);
                        tr.PickRate = MiniJson.GetFloat(d, "PickRate", 0f);
                        tr.DataPoints = MiniJson.GetInt(d, "DataPoints", 0);
                        tr.Tip = MiniJson.GetStr(d, "Tip");
                        db.Trinkets.Add(tr);
                    }
                }

                List<object> ans = MiniJson.GetList(root, "Anomalies");
                if (ans != null)
                {
                    for (int i = 0; i < ans.Count; i++)
                    {
                        Dictionary<string, object> d = ans[i] as Dictionary<string, object>;
                        if (d == null) continue;
                        BgAnomalyEntry an = new BgAnomalyEntry();
                        an.CardId = MiniJson.GetStr(d, "CardId");
                        an.DbfId = MiniJson.GetInt(d, "DbfId", 0);
                        an.NameRu = MiniJson.GetStr(d, "NameRu");
                        an.TextRu = MiniJson.GetStr(d, "TextRu");
                        an.Tip = MiniJson.GetStr(d, "Tip");
                        db.Anomalies.Add(an);
                    }
                }

                return db;
            }
            catch
            {
                return null;
            }
        }

        public static BgHistoryData LoadHistory(string gamePath)
        {
            BgHistoryData hist = new BgHistoryData();
            if (string.IsNullOrEmpty(gamePath))
            {
                return hist;
            }

            string path = InstallerCore.BgHistoryPathFor(gamePath);
            if (!File.Exists(path))
            {
                return hist;
            }

            try
            {
                Dictionary<string, object> root = MiniJson.Parse(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
                List<object> list = MiniJson.GetList(root, "Matches");
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        Dictionary<string, object> d = list[i] as Dictionary<string, object>;
                        if (d == null) continue;
                        BgMatchRecord r = new BgMatchRecord();
                        r.DateUtc = MiniJson.GetStr(d, "DateUtc");
                        r.HeroCardId = MiniJson.GetStr(d, "HeroCardId");
                        r.HeroName = MiniJson.GetStr(d, "HeroName");
                        r.Placement = MiniJson.GetInt(d, "Placement", 0);
                        r.Turns = MiniJson.GetInt(d, "Turns", 0);
                        r.LobbyTribes = ReadIntList(d, "LobbyTribes");
                        List<object> fb = MiniJson.GetList(d, "FinalBoard");
                        if (fb != null)
                        {
                            for (int j = 0; j < fb.Count; j++)
                            {
                                string s = fb[j] as string;
                                if (!string.IsNullOrEmpty(s))
                                {
                                    r.FinalBoard.Add(s);
                                }
                            }
                        }
                        hist.Matches.Add(r);
                    }
                }
            }
            catch
            {
            }

            return hist;
        }

        public static string GetRaceNameRu(int tagRace)
        {
            switch (tagRace)
            {
                case 11: return Loc.T("Нежить", "Undead");
                case 14: return Loc.T("Мурлоки", "Murlocs");
                case 15: return Loc.T("Демоны", "Demons");
                case 17: return Loc.T("Механизмы", "Mechs");
                case 18: return Loc.T("Элементали", "Elementals");
                case 20: return Loc.T("Звери", "Beasts");
                case 23: return Loc.T("Пираты", "Pirates");
                case 24: return Loc.T("Драконы", "Dragons");
                case 26: return Loc.T("Все", "All");
                case 43: return Loc.T("Свинобразы", "Quilboar");
                case 92: return Loc.T("Наги", "Naga");
                case 126: return Loc.T("Аберрации", "Aberrations");
                case 0: return Loc.T("Нейтрал", "Neutral");
                default: return Loc.T("Раса #", "Tribe #") + tagRace.ToString(CultureInfo.InvariantCulture);
            }
        }

        public static string GetRaceShortRu(int tagRace)
        {
            switch (tagRace)
            {
                case 11: return Loc.T("Неж", "Und");
                case 14: return Loc.T("Мур", "Mrl");
                case 15: return Loc.T("Дем", "Dem");
                case 17: return Loc.T("Мех", "Mech");
                case 18: return Loc.T("Элем", "Elem");
                case 20: return Loc.T("Звер", "Bst");
                case 23: return Loc.T("Пир", "Pir");
                case 24: return Loc.T("Драк", "Drg");
                case 26: return Loc.T("Все", "All");
                case 43: return Loc.T("Свин", "Quil");
                case 92: return Loc.T("Наг", "Naga");
                case 126: return Loc.T("Абер", "Aber");
                case 0: return Loc.T("Нейтр", "Neut");
                default: return "#" + tagRace.ToString(CultureInfo.InvariantCulture);
            }
        }

        // ------------------------------------------------------------------ merge helpers

        private static void MergeFirestoneHeroStats(string json, Dictionary<string, BgHeroEntry> heroByCardId)
        {
            Dictionary<string, object> root = MiniJson.Parse(json) as Dictionary<string, object>;
            List<object> list = MiniJson.GetList(root, "heroStats");
            if (list == null)
            {
                return;
            }

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null) continue;
                string cid = MiniJson.GetStr(item, "heroCardId");
                BgHeroEntry hero;
                if (string.IsNullOrEmpty(cid) || !heroByCardId.TryGetValue(cid, out hero))
                {
                    continue;
                }

                float avg = MiniJson.GetFloat(item, "averagePosition", 0f);
                int offered = MiniJson.GetInt(item, "totalOffered", 0);
                int picked = MiniJson.GetInt(item, "totalPicked", 0);
                hero.AvgPlacement = avg;
                hero.DataPoints = MiniJson.GetInt(item, "dataPoints", 0);
                hero.PickRate = offered > 0 ? ((float)picked / offered) : 0f;
                hero.Tier = TierFromPlacement(avg);

                List<object> tribes = MiniJson.GetList(item, "tribeStats");
                if (tribes != null)
                {
                    hero.TribeImpacts.Clear();
                    for (int t = 0; t < tribes.Count; t++)
                    {
                        Dictionary<string, object> td = tribes[t] as Dictionary<string, object>;
                        if (td == null) continue;
                        BgTribeImpact imp = new BgTribeImpact();
                        imp.Tribe = MiniJson.GetInt(td, "tribe", 0);
                        imp.Impact = MiniJson.GetFloat(td, "impactAveragePosition", 0f);
                        if (imp.Tribe > 0)
                        {
                            hero.TribeImpacts.Add(imp);
                        }
                    }
                }
            }
        }

        private static string TierFromPlacement(float avg)
        {
            if (avg <= 0f) return "C";
            if (avg <= 3.85f) return "S";
            if (avg <= 4.15f) return "A";
            if (avg <= 4.45f) return "B";
            if (avg <= 4.75f) return "C";
            return "D";
        }

        private static void MergeFirestoneHeroStrategies(string json, Dictionary<string, BgHeroEntry> heroByCardId)
        {
            Dictionary<string, object> root = MiniJson.Parse(json) as Dictionary<string, object>;
            if (root == null) return;

            Dictionary<string, string> curveNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<object> curves = MiniJson.GetList(root, "curves");
            if (curves != null)
            {
                for (int i = 0; i < curves.Count; i++)
                {
                    Dictionary<string, object> c = curves[i] as Dictionary<string, object>;
                    if (c == null) continue;
                    string id = MiniJson.GetStr(c, "id");
                    string name = MiniJson.GetStr(c, "name");
                    if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(name))
                    {
                        curveNames[id] = name;
                    }
                }
            }

            List<object> heroes = MiniJson.GetList(root, "heroes");
            if (heroes == null) return;

            for (int i = 0; i < heroes.Count; i++)
            {
                Dictionary<string, object> item = heroes[i] as Dictionary<string, object>;
                if (item == null) continue;
                string cid = MiniJson.GetStr(item, "cardId");
                BgHeroEntry hero;
                if (string.IsNullOrEmpty(cid) || !heroByCardId.TryGetValue(cid, out hero))
                {
                    continue;
                }

                List<object> tips = MiniJson.GetList(item, "tips");
                if (tips != null && tips.Count > 0)
                {
                    Dictionary<string, object> tipObj = tips[0] as Dictionary<string, object>;
                    if (tipObj != null)
                    {
                        string summary = MiniJson.GetStr(tipObj, "summary");
                        if (!string.IsNullOrEmpty(summary))
                        {
                            hero.Tip = summary;
                        }
                        string curveId = MiniJson.GetStr(tipObj, "curve");
                        if (!string.IsNullOrEmpty(curveId))
                        {
                            string resolved;
                            hero.CurveName = curveNames.TryGetValue(curveId, out resolved) ? resolved : curveId;
                        }
                    }
                }
            }
        }

        private static void MergeFirestoneTrinketStats(string json, Dictionary<string, BgTrinketEntry> trinketByCardId)
        {
            Dictionary<string, object> root = MiniJson.Parse(json) as Dictionary<string, object>;
            List<object> list = MiniJson.GetList(root, "trinketStats");
            if (list == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null) continue;
                string cid = MiniJson.GetStr(item, "trinketCardId");
                BgTrinketEntry tr;
                if (string.IsNullOrEmpty(cid) || !trinketByCardId.TryGetValue(cid, out tr))
                {
                    continue;
                }

                tr.AvgPlacement = MiniJson.GetFloat(item, "averagePlacement", tr.AvgPlacement);
                tr.PickRate = MiniJson.GetFloat(item, "pickRate", tr.PickRate);
                tr.DataPoints = MiniJson.GetInt(item, "dataPoints", tr.DataPoints);
            }
        }

        private static void MergeFirestoneTrinketStrategies(string json, Dictionary<string, BgTrinketEntry> trinketByCardId)
        {
            List<object> list = MiniJson.Parse(json) as List<object>;
            if (list == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null) continue;
                string cid = MiniJson.GetStr(item, "cardId");
                BgTrinketEntry tr;
                if (string.IsNullOrEmpty(cid) || !trinketByCardId.TryGetValue(cid, out tr))
                {
                    continue;
                }

                List<object> tips = MiniJson.GetList(item, "tips");
                if (tips != null && tips.Count > 0)
                {
                    Dictionary<string, object> tipObj = tips[0] as Dictionary<string, object>;
                    if (tipObj != null)
                    {
                        string summary = MiniJson.GetStr(tipObj, "summary");
                        if (!string.IsNullOrEmpty(summary) && string.IsNullOrEmpty(tr.Tip))
                        {
                            tr.Tip = summary;
                        }
                    }
                }
            }
        }

        private static void MergeHsReplayComps(
            string json,
            BgDatabase db,
            Dictionary<int, string> nameRuByDbf,
            Dictionary<int, Dictionary<string, object>> cardByDbf,
            Dictionary<int, BgCardRef> cardRefByDbf,
            Dictionary<string, BgCardRef> cardRefById)
        {
            List<object> list = MiniJson.Parse(json) as List<object>;
            if (list == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null || MiniJson.GetBool(item, "hidden"))
                {
                    continue;
                }

                BgCompEntry comp = new BgCompEntry();
                comp.Id = MiniJson.GetInt(item, "id", 0);
                comp.Name = MiniJson.GetStr(item, "name");
                comp.Tier = MiniJson.GetInt(item, "tier", 2);
                comp.Difficulty = MiniJson.GetInt(item, "difficulty", 1);
                comp.PrimaryTribe = MiniJson.GetInt(item, "primary_tribe", 0);
                comp.CoreDbfIds = ReadIntList(item, "core_cards");
                comp.AddonDbfIds = ReadIntList(item, "addon_cards");
                comp.Summary = ResolveCardPlaceholders(MiniJson.GetStr(item, "summary"), nameRuByDbf);
                comp.WhenToCommit = ResolveCardPlaceholders(MiniJson.GetStr(item, "when_to_commit"), nameRuByDbf);
                comp.HowToPlay = ResolveCardPlaceholders(MiniJson.GetStr(item, "how_to_play"), nameRuByDbf);

                EnsureCardRefsForDbfs(comp.CoreDbfIds, db, cardByDbf, cardRefByDbf, cardRefById);
                EnsureCardRefsForDbfs(comp.AddonDbfIds, db, cardByDbf, cardRefByDbf, cardRefById);

                if (!string.IsNullOrEmpty(comp.Name))
                {
                    db.Comps.Add(comp);
                }
            }
        }

        private static void EnsureCardRefsForDbfs(
            List<int> dbfs,
            BgDatabase db,
            Dictionary<int, Dictionary<string, object>> cardByDbf,
            Dictionary<int, BgCardRef> cardRefByDbf,
            Dictionary<string, BgCardRef> cardRefById)
        {
            for (int i = 0; i < dbfs.Count; i++)
            {
                int dbf = dbfs[i];
                if (dbf <= 0 || cardRefByDbf.ContainsKey(dbf))
                {
                    continue;
                }
                Dictionary<string, object> c;
                if (cardByDbf.TryGetValue(dbf, out c))
                {
                    AddCardRef(db, cardRefByDbf, cardRefById, dbf,
                        MiniJson.GetStr(c, "id"),
                        CleanCardText(MiniJson.GetStr(c, "name")),
                        MiniJson.GetInt(c, "techLevel", 0));
                }
            }
        }

        private static void AddCardRef(
            BgDatabase db,
            Dictionary<int, BgCardRef> byDbf,
            Dictionary<string, BgCardRef> byId,
            int dbf,
            string cid,
            string nameRu,
            int tier)
        {
            if (dbf <= 0 || string.IsNullOrEmpty(cid) || string.IsNullOrEmpty(nameRu) || byDbf.ContainsKey(dbf))
            {
                return;
            }
            BgCardRef r = new BgCardRef();
            r.DbfId = dbf;
            r.CardId = cid;
            r.NameRu = nameRu;
            r.Tier = tier;
            db.CardRefs.Add(r);
            byDbf[dbf] = r;
            if (!byId.ContainsKey(cid))
            {
                byId[cid] = r;
            }
        }

        private static void MergeFirestoneCompStats(string json, List<BgCompEntry> comps)
        {
            Dictionary<string, object> root = MiniJson.Parse(json) as Dictionary<string, object>;
            List<object> list = MiniJson.GetList(root, "compStats");
            if (list == null || comps.Count == 0) return;

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> stat = list[i] as Dictionary<string, object>;
                if (stat == null) continue;
                string arch = MiniJson.GetStr(stat, "archetype");
                float avg = MiniJson.GetFloat(stat, "averagePlacement", 0f);
                if (string.IsNullOrEmpty(arch) || avg <= 0f) continue;

                string[] tokens = arch.ToLowerInvariant().Split(new char[] { '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
                for (int c = 0; c < comps.Count; c++)
                {
                    if (comps[c].AvgPlacement > 0f) continue;
                    string cname = (comps[c].Name ?? string.Empty).ToLowerInvariant();
                    int hits = 0;
                    for (int t = 0; t < tokens.Length; t++)
                    {
                        if (tokens[t].Length >= 4 && cname.IndexOf(tokens[t], StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            hits++;
                        }
                    }
                    if (hits >= 2 || (tokens.Length == 1 && hits == 1))
                    {
                        comps[c].AvgPlacement = avg;
                    }
                }
            }
        }

        private static void MergeHsReplayHeroGuides(string json, Dictionary<int, BgHeroEntry> heroByDbf, Dictionary<int, string> nameRuByDbf)
        {
            List<object> list = MiniJson.Parse(json) as List<object>;
            if (list == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null || MiniJson.GetBool(item, "hidden")) continue;
                int dbf = MiniJson.GetInt(item, "hero", 0);
                BgHeroEntry hero;
                if (dbf <= 0 || !heroByDbf.TryGetValue(dbf, out hero)) continue;

                string guide = ResolveCardPlaceholders(MiniJson.GetStr(item, "published_guide"), nameRuByDbf);
                if (!string.IsNullOrEmpty(guide))
                {
                    hero.Tip = guide;
                }
            }
        }

        private static void MergeHsReplayTrinketGuides(string json, Dictionary<int, BgTrinketEntry> trinketByDbf, Dictionary<int, string> nameRuByDbf)
        {
            List<object> list = MiniJson.Parse(json) as List<object>;
            if (list == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null || MiniJson.GetBool(item, "hidden")) continue;
                int dbf = MiniJson.GetInt(item, "trinket", 0);
                BgTrinketEntry tr;
                if (dbf <= 0 || !trinketByDbf.TryGetValue(dbf, out tr)) continue;

                string guide = ResolveCardPlaceholders(MiniJson.GetStr(item, "published_guide"), nameRuByDbf);
                if (!string.IsNullOrEmpty(guide))
                {
                    tr.Tip = guide;
                }

                string ttype = MiniJson.GetStr(item, "trinket_type");
                if (!string.IsNullOrEmpty(ttype))
                {
                    tr.TrinketType = ttype;
                }

                List<int> fav = ReadIntList(item, "favorable_tribes");
                if (fav.Count > 0)
                {
                    for (int f = 0; f < fav.Count; f++)
                    {
                        if (!tr.Tribes.Contains(fav[f]))
                        {
                            tr.Tribes.Add(fav[f]);
                        }
                    }
                }
            }
        }

        private static void MergeHsReplayAnomalyGuides(string json, Dictionary<int, BgAnomalyEntry> anomalyByDbf, Dictionary<int, string> nameRuByDbf)
        {
            List<object> list = MiniJson.Parse(json) as List<object>;
            if (list == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null || MiniJson.GetBool(item, "hidden")) continue;
                int dbf = MiniJson.GetInt(item, "anomaly", 0);
                BgAnomalyEntry an;
                if (dbf <= 0 || !anomalyByDbf.TryGetValue(dbf, out an)) continue;

                string guide = ResolveCardPlaceholders(MiniJson.GetStr(item, "published_guide"), nameRuByDbf);
                if (!string.IsNullOrEmpty(guide))
                {
                    an.Tip = guide;
                }
            }
        }

        private static void MergeFirestoneCardStats(
            string json,
            Dictionary<string, BgCardRef> cardRefById,
            Dictionary<string, BgUniqueCardEntry> uniqueById)
        {
            Dictionary<string, object> root = MiniJson.Parse(json) as Dictionary<string, object>;
            List<object> list = MiniJson.GetList(root, "cardStats");
            if (list == null) return;

            for (int i = 0; i < list.Count; i++)
            {
                Dictionary<string, object> item = list[i] as Dictionary<string, object>;
                if (item == null) continue;
                string cid = MiniJson.GetStr(item, "cardId");
                if (string.IsNullOrEmpty(cid)) continue;

                float avg = MiniJson.GetFloat(item, "averagePlacement", 0f);
                BgCardRef cr;
                if (cardRefById.TryGetValue(cid, out cr))
                {
                    cr.AvgPlacement = avg;
                }
                BgUniqueCardEntry u;
                if (uniqueById.TryGetValue(cid, out u))
                {
                    u.AvgPlacement = avg;
                }
            }
        }

        // ------------------------------------------------------------------ Dark Gift helpers & text cleaning

        private static string ClassifyDarkGift(string text)
        {
            string lower = (text ?? string.Empty).ToLowerInvariant();
            if (lower.IndexOf("клич", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("хрип", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("конце", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("battlecr", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("deathrattle", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("end of", StringComparison.Ordinal) >= 0)
            {
                return Loc.T("Кличи/Хрипы", "Battlecry/DR");
            }
            if (lower.IndexOf("золот", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("копи", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("golden", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("copy", StringComparison.Ordinal) >= 0)
            {
                return Loc.T("Копии/Золочение", "Copies/Golden");
            }
            if (lower.IndexOf("божествен", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("перерожд", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("неистовств", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("провокац", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("divine shield", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("reborn", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("windfury", StringComparison.Ordinal) >= 0)
            {
                return Loc.T("Щит/Перерождение", "Shield/Reborn");
            }
            if (lower.IndexOf("+") >= 0 || lower.IndexOf("атак", StringComparison.Ordinal) >= 0 || lower.IndexOf("здоров", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("attack", StringComparison.Ordinal) >= 0 || lower.IndexOf("health", StringComparison.Ordinal) >= 0)
            {
                return Loc.T("Баффы/Статы", "Buffs/Stats");
            }
            return Loc.T("Особое", "Special");
        }

        public static string FormatDarkGiftTurnWindow(BgDarkGiftEntry g)
        {
            string pfx = Loc.T("Х", "T");
            if (g == null || g.MinTurn <= 0) return pfx + "3+";
            if (g.MaxTurn > 0 && g.MaxTurn == g.MinTurn) return pfx + g.MinTurn;
            if (g.MaxTurn > 0) return pfx + g.MinTurn + "–" + g.MaxTurn;
            return pfx + g.MinTurn + "+";
        }

        private static void SetDgMeta(BgDarkGiftEntry g, int minT, int maxT, string groupRu, string groupEn, string restrRu, string restrEn)
        {
            g.MinTurn = minT;
            g.MaxTurn = maxT;
            g.TurnGroup = Loc.T(groupRu, groupEn);
            g.RestrictionRu = Loc.T(restrRu, restrEn);
        }

        internal static void ApplyDarkGiftTurnMetadata(BgDarkGiftEntry g)
        {
            if (g == null) return;
            string cid = (g.CardId ?? string.Empty).ToUpperInvariant();
            if (cid.EndsWith("_000T73", StringComparison.Ordinal)) { SetDgMeta(g, 3, 3, "Ранние (3–5)", "Early (3–5)", "", ""); return; }
            if (cid.EndsWith("_000T82", StringComparison.Ordinal)) { SetDgMeta(g, 3, 4, "Ранние (3–5)", "Early (3–5)", "С типом существа", "Has minion type"); return; }
            if (cid.EndsWith("_000T80", StringComparison.Ordinal)) { SetDgMeta(g, 3, 5, "Ранние (3–5)", "Early (3–5)", "", ""); return; }
            if (cid.EndsWith("_000T74", StringComparison.Ordinal)) { SetDgMeta(g, 3, 5, "Ранние (3–5)", "Early (3–5)", "", ""); return; }
            if (cid.EndsWith("_000T75", StringComparison.Ordinal)) { SetDgMeta(g, 3, 5, "Ранние (3–5)", "Early (3–5)", "", ""); return; }
            if (cid.EndsWith("_000T51", StringComparison.Ordinal)) { SetDgMeta(g, 3, 5, "Ранние (3–5)", "Early (3–5)", "", ""); return; }
            if (cid.EndsWith("_000T52", StringComparison.Ordinal)) { SetDgMeta(g, 4, 5, "Ранние (3–5)", "Early (3–5)", "", ""); return; }

            if (cid.EndsWith("_000T28T", StringComparison.Ordinal)) { SetDgMeta(g, 4, 6, "Мидгейм (4–8)", "Midgame (4–8)", "Кличи в матче", "Battlecries played"); return; }
            if (cid.EndsWith("_000T29T", StringComparison.Ordinal)) { SetDgMeta(g, 4, 6, "Мидгейм (4–8)", "Midgame (4–8)", "Хрипы в матче", "Deathrattles triggered"); return; }
            if (cid.EndsWith("_000T18", StringComparison.Ordinal)) { SetDgMeta(g, 4, 7, "Мидгейм (4–8)", "Midgame (4–8)", "", ""); return; }
            if (cid.EndsWith("_000T64", StringComparison.Ordinal)) { SetDgMeta(g, 4, 7, "Мидгейм (4–8)", "Midgame (4–8)", "С типом существа", "Has minion type"); return; }
            if (cid.EndsWith("_000T14", StringComparison.Ordinal)) { SetDgMeta(g, 4, 8, "Мидгейм (4–8)", "Midgame (4–8)", "", ""); return; }
            if (cid.EndsWith("_000T30T", StringComparison.Ordinal)) { SetDgMeta(g, 5, 6, "Мидгейм (4–8)", "Midgame (4–8)", "Заклинания таверны", "Tavern spells cast"); return; }
            if (cid.EndsWith("_000T66", StringComparison.Ordinal)) { SetDgMeta(g, 5, 8, "Мидгейм (4–8)", "Midgame (4–8)", "Натиск / Демоны", "Rally / Demons"); return; }
            if (cid.EndsWith("_000T5", StringComparison.Ordinal)) { SetDgMeta(g, 5, 8, "Мидгейм (4–8)", "Midgame (4–8)", "", ""); return; }
            if (cid.EndsWith("_000T21", StringComparison.Ordinal)) { SetDgMeta(g, 5, 8, "Мидгейм (4–8)", "Midgame (4–8)", "Эффект конца хода", "End-of-turn minion"); return; }
            if (cid.EndsWith("_000T65", StringComparison.Ordinal)) { SetDgMeta(g, 5, 8, "Мидгейм (4–8)", "Midgame (4–8)", "Таверна Т3+", "Tavern Tier 3+"); return; }
            if (cid.EndsWith("_000T71", StringComparison.Ordinal)) { SetDgMeta(g, 5, 9, "Мидгейм (4–8)", "Midgame (4–8)", "", ""); return; }
            if (cid.EndsWith("_000T7", StringComparison.Ordinal)) { SetDgMeta(g, 5, 9, "Мидгейм (4–8)", "Midgame (4–8)", "", ""); return; }
            if (cid.EndsWith("_000T4", StringComparison.Ordinal)) { SetDgMeta(g, 6, 8, "Мидгейм (4–8)", "Midgame (4–8)", "", ""); return; }
            if (cid.EndsWith("_000T3", StringComparison.Ordinal)) { SetDgMeta(g, 6, 9, "Мидгейм (4–8)", "Midgame (4–8)", "", ""); return; }
            if (cid.EndsWith("_000T", StringComparison.Ordinal)) { SetDgMeta(g, 6, 9, "Мидгейм (4–8)", "Midgame (4–8)", "С типом существа", "Has minion type"); return; }
            if (cid.EndsWith("_000T2", StringComparison.Ordinal)) { SetDgMeta(g, 6, 9, "Мидгейм (4–8)", "Midgame (4–8)", "С типом существа", "Has minion type"); return; }

            if (cid.EndsWith("_000T15", StringComparison.Ordinal)) { SetDgMeta(g, 5, 0, "Лейтгейм (6+)", "Late (6+)", "С божеств. щитом", "Divine Shield minion"); return; }
            if (cid.EndsWith("_000T11", StringComparison.Ordinal)) { SetDgMeta(g, 5, 0, "Лейтгейм (6+)", "Late (6+)", "", ""); return; }
            if (cid.EndsWith("_000T16", StringComparison.Ordinal)) { SetDgMeta(g, 5, 0, "Лейтгейм (6+)", "Late (6+)", "С предсм. хрипом", "Deathrattle minion"); return; }
            if (cid.EndsWith("_000T50", StringComparison.Ordinal)) { SetDgMeta(g, 6, 0, "Лейтгейм (6+)", "Late (6+)", "Только драконы", "Dragons only"); return; }
            if (cid.EndsWith("_000T10", StringComparison.Ordinal)) { SetDgMeta(g, 6, 0, "Лейтгейм (6+)", "Late (6+)", "С боевым кличем", "Battlecry minion"); return; }
            if (cid.EndsWith("_000T9", StringComparison.Ordinal)) { SetDgMeta(g, 6, 0, "Лейтгейм (6+)", "Late (6+)", "", ""); return; }
            if (cid.EndsWith("_000T89", StringComparison.Ordinal)) { SetDgMeta(g, 6, 0, "Лейтгейм (6+)", "Late (6+)", "", ""); return; }
            if (cid.EndsWith("_000T28", StringComparison.Ordinal)) { SetDgMeta(g, 7, 0, "Лейтгейм (6+)", "Late (6+)", "Кличи в матче", "Battlecries played"); return; }
            if (cid.EndsWith("_000T29", StringComparison.Ordinal)) { SetDgMeta(g, 7, 0, "Лейтгейм (6+)", "Late (6+)", "Хрипы в матче", "Deathrattles triggered"); return; }
            if (cid.EndsWith("_000T30", StringComparison.Ordinal)) { SetDgMeta(g, 7, 0, "Лейтгейм (6+)", "Late (6+)", "Заклинания таверны", "Tavern spells cast"); return; }
            if (cid.EndsWith("_000T64T", StringComparison.Ordinal)) { SetDgMeta(g, 7, 0, "Лейтгейм (6+)", "Late (6+)", "С типом существа", "Has minion type"); return; }
            if (cid.EndsWith("_000T81", StringComparison.Ordinal)) { SetDgMeta(g, 8, 0, "Лейтгейм (6+)", "Late (6+)", "Без расы", "No minion type"); return; }
            if (cid.EndsWith("_000T22", StringComparison.Ordinal)) { SetDgMeta(g, 8, 0, "Лейтгейм (6+)", "Late (6+)", "Без расы", "No minion type"); return; }
            if (cid.EndsWith("_000T61", StringComparison.Ordinal)) { SetDgMeta(g, 9, 0, "Лейтгейм (6+)", "Late (6+)", "", ""); return; }
            if (cid.EndsWith("_000T69", StringComparison.Ordinal)) { SetDgMeta(g, 9, 0, "Лейтгейм (6+)", "Late (6+)", "Только мурлоки", "Murlocs only"); return; }
            if (cid.EndsWith("_000T12", StringComparison.Ordinal)) { SetDgMeta(g, 10, 0, "Лейтгейм (6+)", "Late (6+)", "", ""); return; }
            if (cid.EndsWith("_000T72", StringComparison.Ordinal)) { SetDgMeta(g, 11, 0, "Лейтгейм (6+)", "Late (6+)", "", ""); return; }
            if (cid.EndsWith("_000T60", StringComparison.Ordinal)) { SetDgMeta(g, 12, 0, "Лейтгейм (6+)", "Late (6+)", "", ""); return; }

            if (cid.EndsWith("_000T62", StringComparison.Ordinal)) { SetDgMeta(g, 3, 0, "Любой ход (3+)", "Any turn (3+)", "Наги / Чародейство", "Naga / Spellcraft"); return; }
            if (cid.EndsWith("_000T79", StringComparison.Ordinal)) { SetDgMeta(g, 3, 0, "Любой ход (3+)", "Any turn (3+)", "С местью", "Avenge minion"); return; }
            SetDgMeta(g, 3, 0, "Любой ход (3+)", "Any turn (3+)", "", "");
        }

        private static string BuildDarkGiftSynergyTip(string text)
        {
            string lower = (text ?? string.Empty).ToLowerInvariant();
            List<string> tips = new List<string>();
            if (lower.IndexOf("клич", StringComparison.Ordinal) >= 0 || lower.IndexOf("battlecr", StringComparison.Ordinal) >= 0)
            {
                tips.Add(Loc.T("Синергия с Бранном и клич-компами (Мурлоки/Драконы/Наги)", "Synergy with Brann & Battlecry comps (Murlocs/Dragons/Naga)"));
            }
            if (lower.IndexOf("хрип", StringComparison.Ordinal) >= 0 || lower.IndexOf("deathrattle", StringComparison.Ordinal) >= 0)
            {
                tips.Add(Loc.T("Синергия с Титом Ривендером и хрипами (Звери/Нежить/Мехи)", "Synergy with Titus Rivendare & Deathrattles (Beasts/Undead/Mechs)"));
            }
            if (lower.IndexOf("конце", StringComparison.Ordinal) >= 0 || lower.IndexOf("end of", StringComparison.Ordinal) >= 0)
            {
                tips.Add(Loc.T("Удваивается Драккари-заклинательницей", "Doubled by Drakkari Enchanter"));
            }
            if (lower.IndexOf("золот", StringComparison.Ordinal) >= 0 || lower.IndexOf("golden", StringComparison.Ordinal) >= 0)
            {
                tips.Add(Loc.T("Лучше вешать на ключевой энжин Т4–Т6", "Best on a core Tier 4–6 engine minion"));
            }
            if (lower.IndexOf("копи", StringComparison.Ordinal) >= 0 || lower.IndexOf("copy", StringComparison.Ordinal) >= 0)
            {
                tips.Add(Loc.T("Ускоряет триплет и даёт лишнюю экономику", "Accelerates Triples and extra economy"));
            }
            if (lower.IndexOf("всех типов", StringComparison.Ordinal) >= 0 || lower.IndexOf("all minion types", StringComparison.Ordinal) >= 0)
            {
                tips.Add(Loc.T("Превращает карту в универсальный таргет под любой бафф/менажери", "Turns minion into universal target for Menagerie/any buff"));
            }
            if (lower.IndexOf("божествен", StringComparison.Ordinal) >= 0 || lower.IndexOf("неистовств", StringComparison.Ordinal) >= 0 ||
                lower.IndexOf("divine shield", StringComparison.Ordinal) >= 0 || lower.IndexOf("windfury", StringComparison.Ordinal) >= 0)
            {
                tips.Add(Loc.T("Сильно на крупных тушах и кэрри с зачисткой (Элементали/Демоны/Мехи)", "Strong on big stats & cleave carries (Elementals/Demons/Mechs)"));
            }
            if (lower.IndexOf("перерожд", StringComparison.Ordinal) >= 0 || lower.IndexOf("reborn", StringComparison.Ordinal) >= 0)
            {
                tips.Add(Loc.T("Топ на ключевых хрипах и существах Нежити/Зверей", "Great on key Deathrattles, Undead and Beasts"));
            }
            return tips.Count > 0 ? string.Join("; ", tips.ToArray()) : Loc.T("Гибкий темпо-выбор под текущий стол", "Flexible tempo pick for current board");
        }

        private static string ResolveCardPlaceholders(string text, Dictionary<int, string> nameRuByDbf)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string resolved = Regex.Replace(text, @"\[\[([^|\]]+)\|\|(\d+)\]\]", delegate(Match m)
            {
                int dbf;
                if (int.TryParse(m.Groups[2].Value, out dbf))
                {
                    string ru;
                    if (nameRuByDbf.TryGetValue(dbf, out ru) && !string.IsNullOrEmpty(ru))
                    {
                        return "«" + ru + "»";
                    }
                }
                return "«" + m.Groups[1].Value + "»";
            });

            resolved = Regex.Replace(resolved, @"\[\[([^\]]+)\]\]", "«$1»");
            return resolved.Replace("\r", "").Replace("\n", " ").Trim();
        }

        private static string CleanCardText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string s = text.Replace("[x]", string.Empty).Replace("\r", " ").Replace("\n", " ").Replace("\u00A0", " ");
            s = Regex.Replace(s, "<[^>]+>", string.Empty);
            s = Regex.Replace(s, @"\|4\(([^,\)]+)[^\)]*\)", "$1");
            s = Regex.Replace(s, @"\s{2,}", " ").Trim();
            return s;
        }

        private static List<int> ParseCardRaces(Dictionary<string, object> card)
        {
            List<int> result = new List<int>();
            List<object> races = MiniJson.GetList(card, "races");
            if (races != null)
            {
                for (int i = 0; i < races.Count; i++)
                {
                    int r = MapRaceNameToInt(races[i] as string);
                    if (r > 0 && !result.Contains(r))
                    {
                        result.Add(r);
                    }
                }
            }
            if (result.Count == 0)
            {
                int single = MapRaceNameToInt(MiniJson.GetStr(card, "race"));
                if (single > 0)
                {
                    result.Add(single);
                }
            }
            return result;
        }

        private static int MapRaceNameToInt(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            switch (name.ToUpperInvariant())
            {
                case "UNDEAD": return 11;
                case "MURLOC": return 14;
                case "DEMON": return 15;
                case "MECHANICAL": return 17;
                case "ELEMENTAL": return 18;
                case "BEAST": return 20;
                case "PIRATE": return 23;
                case "DRAGON": return 24;
                case "ALL": return 26;
                case "QUILBOAR": return 43;
                case "NAGA": return 92;
                case "ABERRATION": return 126;
                default: return 0;
            }
        }

        private static List<int> ReadIntList(Dictionary<string, object> dict, string key)
        {
            List<int> res = new List<int>();
            List<object> raw = MiniJson.GetList(dict, key);
            if (raw == null) return res;
            for (int i = 0; i < raw.Count; i++)
            {
                if (raw[i] is double || raw[i] is int || raw[i] is long)
                {
                    res.Add(Convert.ToInt32(raw[i], CultureInfo.InvariantCulture));
                }
                else if (raw[i] is string)
                {
                    int mapped = MapRaceNameToInt((string)raw[i]);
                    if (mapped > 0)
                    {
                        res.Add(mapped);
                    }
                    else
                    {
                        int parsed;
                        if (int.TryParse((string)raw[i], out parsed))
                        {
                            res.Add(parsed);
                        }
                    }
                }
            }
            return res;
        }

        // ------------------------------------------------------------------ JSON serializer & HTTP

        private static string SerializeDatabase(BgDatabase db)
        {
            StringBuilder sb = new StringBuilder(262144);
            sb.Append("{\n");
            sb.Append("  \"UpdatedUtc\": ").Append(JsonStr(db.UpdatedUtc)).Append(",\n");
            sb.Append("  \"Locale\": ").Append(JsonStr(db.Locale)).Append(",\n");
            sb.Append("  \"SeasonLabel\": ").Append(JsonStr(db.SeasonLabel)).Append(",\n");

            sb.Append("  \"Heroes\": [\n");
            for (int i = 0; i < db.Heroes.Count; i++)
            {
                BgHeroEntry h = db.Heroes[i];
                sb.Append("    {\"CardId\":").Append(JsonStr(h.CardId))
                  .Append(",\"DbfId\":").Append(h.DbfId)
                  .Append(",\"NameRu\":").Append(JsonStr(h.NameRu))
                  .Append(",\"Armor\":").Append(h.Armor)
                  .Append(",\"BuddyDbfId\":").Append(h.BuddyDbfId)
                  .Append(",\"AvgPlacement\":").Append(JsonFloat(h.AvgPlacement))
                  .Append(",\"PickRate\":").Append(JsonFloat(h.PickRate))
                  .Append(",\"DataPoints\":").Append(h.DataPoints)
                  .Append(",\"Tier\":").Append(JsonStr(h.Tier))
                  .Append(",\"CurveName\":").Append(JsonStr(h.CurveName))
                  .Append(",\"Tip\":").Append(JsonStr(h.Tip))
                  .Append(",\"TribeImpacts\":[");
                for (int j = 0; j < h.TribeImpacts.Count; j++)
                {
                    if (j > 0) sb.Append(",");
                    sb.Append("{\"Tribe\":").Append(h.TribeImpacts[j].Tribe)
                      .Append(",\"Impact\":").Append(JsonFloat(h.TribeImpacts[j].Impact)).Append("}");
                }
                sb.Append("]}").Append(i + 1 < db.Heroes.Count ? ",\n" : "\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"Comps\": [\n");
            for (int i = 0; i < db.Comps.Count; i++)
            {
                BgCompEntry c = db.Comps[i];
                sb.Append("    {\"Id\":").Append(c.Id)
                  .Append(",\"Name\":").Append(JsonStr(c.Name))
                  .Append(",\"Tier\":").Append(c.Tier)
                  .Append(",\"Difficulty\":").Append(c.Difficulty)
                  .Append(",\"PrimaryTribe\":").Append(c.PrimaryTribe)
                  .Append(",\"AvgPlacement\":").Append(JsonFloat(c.AvgPlacement))
                  .Append(",\"CoreDbfIds\":");
                AppendIntArray(sb, c.CoreDbfIds);
                sb.Append(",\"AddonDbfIds\":");
                AppendIntArray(sb, c.AddonDbfIds);
                sb.Append(",\"Summary\":").Append(JsonStr(c.Summary))
                  .Append(",\"WhenToCommit\":").Append(JsonStr(c.WhenToCommit))
                  .Append(",\"HowToPlay\":").Append(JsonStr(c.HowToPlay))
                  .Append("}").Append(i + 1 < db.Comps.Count ? ",\n" : "\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"UniqueCards\": [\n");
            for (int i = 0; i < db.UniqueCards.Count; i++)
            {
                BgUniqueCardEntry u = db.UniqueCards[i];
                sb.Append("    {\"CardId\":").Append(JsonStr(u.CardId))
                  .Append(",\"DbfId\":").Append(u.DbfId)
                  .Append(",\"NameRu\":").Append(JsonStr(u.NameRu))
                  .Append(",\"Kind\":").Append(JsonStr(u.Kind))
                  .Append(",\"Tier\":").Append(u.Tier)
                  .Append(",\"Atk\":").Append(u.Atk)
                  .Append(",\"Hp\":").Append(u.Hp)
                  .Append(",\"Races\":");
                AppendIntArray(sb, u.Races);
                sb.Append(",\"OwnerHeroCardId\":").Append(JsonStr(u.OwnerHeroCardId))
                  .Append(",\"OwnerHeroNameRu\":").Append(JsonStr(u.OwnerHeroNameRu))
                  .Append(",\"TextRu\":").Append(JsonStr(u.TextRu))
                  .Append(",\"AvgPlacement\":").Append(JsonFloat(u.AvgPlacement))
                  .Append("}").Append(i + 1 < db.UniqueCards.Count ? ",\n" : "\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"CardRefs\": [\n");
            for (int i = 0; i < db.CardRefs.Count; i++)
            {
                BgCardRef r = db.CardRefs[i];
                sb.Append("    {\"DbfId\":").Append(r.DbfId)
                  .Append(",\"CardId\":").Append(JsonStr(r.CardId))
                  .Append(",\"NameRu\":").Append(JsonStr(r.NameRu))
                  .Append(",\"Tier\":").Append(r.Tier)
                  .Append(",\"AvgPlacement\":").Append(JsonFloat(r.AvgPlacement))
                  .Append("}").Append(i + 1 < db.CardRefs.Count ? ",\n" : "\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"DarkGifts\": [\n");
            for (int i = 0; i < db.DarkGifts.Count; i++)
            {
                BgDarkGiftEntry g = db.DarkGifts[i];
                sb.Append("    {\"CardId\":").Append(JsonStr(g.CardId))
                  .Append(",\"DbfId\":").Append(g.DbfId)
                  .Append(",\"NameRu\":").Append(JsonStr(g.NameRu))
                  .Append(",\"TextRu\":").Append(JsonStr(g.TextRu))
                  .Append(",\"Category\":").Append(JsonStr(g.Category))
                  .Append(",\"SynergyTip\":").Append(JsonStr(g.SynergyTip))
                  .Append(",\"MinTurn\":").Append(g.MinTurn)
                  .Append(",\"MaxTurn\":").Append(g.MaxTurn)
                  .Append(",\"TurnGroup\":").Append(JsonStr(g.TurnGroup))
                  .Append(",\"RestrictionRu\":").Append(JsonStr(g.RestrictionRu))
                  .Append("}").Append(i + 1 < db.DarkGifts.Count ? ",\n" : "\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"Trinkets\": [\n");
            for (int i = 0; i < db.Trinkets.Count; i++)
            {
                BgTrinketEntry tr = db.Trinkets[i];
                sb.Append("    {\"CardId\":").Append(JsonStr(tr.CardId))
                  .Append(",\"DbfId\":").Append(tr.DbfId)
                  .Append(",\"NameRu\":").Append(JsonStr(tr.NameRu))
                  .Append(",\"TextRu\":").Append(JsonStr(tr.TextRu))
                  .Append(",\"TrinketType\":").Append(JsonStr(tr.TrinketType))
                  .Append(",\"Tribes\":");
                AppendIntArray(sb, tr.Tribes);
                sb.Append(",\"AvgPlacement\":").Append(JsonFloat(tr.AvgPlacement))
                  .Append(",\"PickRate\":").Append(JsonFloat(tr.PickRate))
                  .Append(",\"DataPoints\":").Append(tr.DataPoints)
                  .Append(",\"Tip\":").Append(JsonStr(tr.Tip))
                  .Append("}").Append(i + 1 < db.Trinkets.Count ? ",\n" : "\n");
            }
            sb.Append("  ],\n");

            sb.Append("  \"Anomalies\": [\n");
            for (int i = 0; i < db.Anomalies.Count; i++)
            {
                BgAnomalyEntry an = db.Anomalies[i];
                sb.Append("    {\"CardId\":").Append(JsonStr(an.CardId))
                  .Append(",\"DbfId\":").Append(an.DbfId)
                  .Append(",\"NameRu\":").Append(JsonStr(an.NameRu))
                  .Append(",\"TextRu\":").Append(JsonStr(an.TextRu))
                  .Append(",\"Tip\":").Append(JsonStr(an.Tip))
                  .Append("}").Append(i + 1 < db.Anomalies.Count ? ",\n" : "\n");
            }
            sb.Append("  ]\n");
            sb.Append("}\n");
            return sb.ToString();
        }

        private static void AppendIntArray(StringBuilder sb, List<int> list)
        {
            sb.Append("[");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(",");
                sb.Append(list[i]);
            }
            sb.Append("]");
        }

        private static string JsonFloat(float val)
        {
            return val.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string JsonStr(string val)
        {
            if (val == null) return "\"\"";
            StringBuilder sb = new StringBuilder(val.Length + 4);
            sb.Append('"');
            for (int i = 0; i < val.Length; i++)
            {
                char ch = val[i];
                if (ch == '"') sb.Append("\\\"");
                else if (ch == '\\') sb.Append("\\\\");
                else if (ch == '\n') sb.Append("\\n");
                else if (ch == '\r') sb.Append("\\r");
                else if (ch == '\t') sb.Append("\\t");
                else if (ch < 32) sb.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                else sb.Append(ch);
            }
            sb.Append('"');
            return sb.ToString();
        }

        private static void WriteAtomicText(string path, string content)
        {
            string dir = Path.GetDirectoryName(path);
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(tmp, content, new UTF8Encoding(false));
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tmp, path);
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }

        private static void EnableTls12()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            }
            catch
            {
            }
        }

        private static string TryHttpGet(string url, int timeoutMs, Action<string> log, string label)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.UserAgent = "SpeedModLauncher/" + InstallerCore.AppVersion;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }
            catch (Exception ex)
            {
                if (log != null && !string.IsNullOrEmpty(label))
                {
                    log("Предупреждение (" + label + "): " + ex.Message);
                }
                return null;
            }
        }
    }

    /// <summary>
    /// Lightweight zero-dependency recursive-descent JSON parser (C# 5).
    /// </summary>
    internal sealed class MiniJson
    {
        private readonly string _s;
        private int _pos;

        private MiniJson(string json)
        {
            _s = json ?? string.Empty;
        }

        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }
            MiniJson p = new MiniJson(json);
            return p.ParseValue();
        }

        public static string GetStr(Dictionary<string, object> d, string key)
        {
            if (d == null) return string.Empty;
            object v;
            return (d.TryGetValue(key, out v) && v != null) ? Convert.ToString(v, CultureInfo.InvariantCulture) : string.Empty;
        }

        public static int GetInt(Dictionary<string, object> d, string key, int fallback)
        {
            if (d == null) return fallback;
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return fallback;
            try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { return fallback; }
        }

        public static float GetFloat(Dictionary<string, object> d, string key, float fallback)
        {
            if (d == null) return fallback;
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return fallback;
            try { return Convert.ToSingle(v, CultureInfo.InvariantCulture); } catch { return fallback; }
        }

        public static bool GetBool(Dictionary<string, object> d, string key)
        {
            if (d == null) return false;
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return false;
            if (v is bool) return (bool)v;
            return string.Equals(Convert.ToString(v, CultureInfo.InvariantCulture), "true", StringComparison.OrdinalIgnoreCase);
        }

        public static List<object> GetList(Dictionary<string, object> d, string key)
        {
            if (d == null) return null;
            object v;
            return d.TryGetValue(key, out v) ? (v as List<object>) : null;
        }

        private void SkipWs()
        {
            while (_pos < _s.Length)
            {
                char c = _s[_pos];
                if (c == ' ' || c == '\t' || c == '\r' || c == '\n') _pos++;
                else break;
            }
        }

        private object ParseValue()
        {
            SkipWs();
            if (_pos >= _s.Length) return null;
            char c = _s[_pos];
            if (c == '{') return ParseObject();
            if (c == '[') return ParseArray();
            if (c == '"') return ParseString();
            if (c == 't' && MatchWord("true")) return true;
            if (c == 'f' && MatchWord("false")) return false;
            if (c == 'n' && MatchWord("null")) return null;
            return ParseNumber();
        }

        private bool MatchWord(string word)
        {
            if (_pos + word.Length <= _s.Length && string.CompareOrdinal(_s, _pos, word, 0, word.Length) == 0)
            {
                _pos += word.Length;
                return true;
            }
            return false;
        }

        private Dictionary<string, object> ParseObject()
        {
            Dictionary<string, object> dict = new Dictionary<string, object>(StringComparer.Ordinal);
            _pos++; // '{'
            while (true)
            {
                SkipWs();
                if (_pos >= _s.Length) break;
                if (_s[_pos] == '}') { _pos++; break; }
                if (_s[_pos] == ',') { _pos++; continue; }
                string key = ParseString();
                SkipWs();
                if (_pos < _s.Length && _s[_pos] == ':') _pos++;
                object val = ParseValue();
                if (key != null) dict[key] = val;
            }
            return dict;
        }

        private List<object> ParseArray()
        {
            List<object> list = new List<object>();
            _pos++; // '['
            while (true)
            {
                SkipWs();
                if (_pos >= _s.Length) break;
                if (_s[_pos] == ']') { _pos++; break; }
                if (_s[_pos] == ',') { _pos++; continue; }
                list.Add(ParseValue());
            }
            return list;
        }

        private string ParseString()
        {
            if (_pos >= _s.Length || _s[_pos] != '"') return string.Empty;
            _pos++;
            StringBuilder sb = new StringBuilder();
            while (_pos < _s.Length)
            {
                char c = _s[_pos++];
                if (c == '"') return sb.ToString();
                if (c == '\\' && _pos < _s.Length)
                {
                    char esc = _s[_pos++];
                    if (esc == '"' || esc == '\\' || esc == '/') sb.Append(esc);
                    else if (esc == 'b') sb.Append('\b');
                    else if (esc == 'f') sb.Append('\f');
                    else if (esc == 'n') sb.Append('\n');
                    else if (esc == 'r') sb.Append('\r');
                    else if (esc == 't') sb.Append('\t');
                    else if (esc == 'u' && _pos + 4 <= _s.Length)
                    {
                        int code;
                        if (int.TryParse(_s.Substring(_pos, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                        {
                            sb.Append((char)code);
                        }
                        _pos += 4;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private object ParseNumber()
        {
            int start = _pos;
            while (_pos < _s.Length)
            {
                char c = _s[_pos];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                    _pos++;
                else
                    break;
            }
            string raw = _s.Substring(start, _pos - start);
            double d;
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
            {
                return d;
            }
            return 0.0;
        }
    }
}
