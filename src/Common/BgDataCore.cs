using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SpeedModCore
{
    /// <summary>
    /// Result of an install/uninstall/update operation.
    /// </summary>
    public sealed class OpResult
    {
        public bool Success;
        public string Message;

        public OpResult(bool success, string message)
        {
            Success = success;
            Message = message;
        }
    }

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
        public string Kind; // T7, Buddy, Prize, Quest, S15
        public int Tier;
        public int Atk;
        public int Hp;
        public List<int> Races = new List<int>();
        public string OwnerHeroCardId;
        public string OwnerHeroNameRu;
        public string TextRu;
        public string Keywords; // "", or comma-separated: Resilient, Mission, Invocation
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

    public sealed class BgTimewarpEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public string TextRu;
        public string WarpTier;    // "Minor" (T6, techLevel <= 3) or "Major" (T9, techLevel >= 5)
        public int Turn;           // 6 or 9
        public int Cost;           // Chronum cost (1, 2, or 3)
        public string CardKind;    // "Minion", "Spell", "HeroPower"
        public int Atk;
        public int Hp;
        public List<int> Races = new List<int>();
        public bool IsNewS15;      // true for BG37_*
        public string Keywords;    // "", or comma-separated: Resilient, Mission, Invocation
        public float AvgPlacement;
        public int DataPoints;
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
        public List<BgTimewarpEntry> Timewarped = new List<BgTimewarpEntry>();
        public List<BgAnomalyEntry> Anomalies = new List<BgAnomalyEntry>();
        public Dictionary<string, string> TranslationCache = new Dictionary<string, string>(StringComparer.Ordinal);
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
    /// Aggregates free public Hearthstone Battlegrounds data (HearthstoneJSON enUS/ruRU,
    /// Firestone static stats/strategies, HSReplay guides/comps) into SpeedMod.bgdata.json.
    /// Zero external dependencies; C# 5 compatible.
    /// </summary>
    public static class BgDataCore
    {
        public const string BgDataFileName = "SpeedMod.bgdata.json";
        public const string BgHistoryFileName = "SpeedMod.bghistory.json";
        public const string MirrorUrlRawTemplate = "https://raw.githubusercontent.com/NiceClown/HearthstoneSpeedMod/bg-data/bgdata_{0}.json.gz";
        public const string MirrorUrlJsDelivrTemplate = "https://cdn.jsdelivr.net/gh/NiceClown/HearthstoneSpeedMod@bg-data/bgdata_{0}.json.gz";

        private const int MirrorTimeoutMs = 10000;
        private const string DefaultUserAgent = "SpeedModLauncher/2.5.1";
        private const string UrlCardsTemplate = "https://api.hearthstonejson.com/v1/latest/{0}/cards.json";
        private const string UrlFirestoneHero50 = "https://static.zerotoheroes.com/api/bgs/hero-stats/mmr-50/last-patch/overview-from-hourly.gz.json";
        private const string UrlFirestoneHero100 = "https://static.zerotoheroes.com/api/bgs/hero-stats/mmr-100/last-patch/overview-from-hourly.gz.json";
        private const string UrlFirestoneHeroStrat = "https://static.zerotoheroes.com/hearthstone/data/battlegrounds-strategies/bgs-hero-strategies.gz.json";
        private const string UrlFirestoneCompStats = "https://static.zerotoheroes.com/api/bgs/comp-stats/last-patch/overview-from-hourly.gz.json";
        private const string UrlFirestoneCardStats = "https://static.zerotoheroes.com/api/bgs/card-stats/last-patch/overview-from-hourly.gz.json";
        private const string UrlHsReplayComps = "https://hsreplay.net/api/v1/battlegrounds/comp_guides/";
        private const string UrlHsReplayHeroes = "https://hsreplay.net/api/v1/battlegrounds/hero_guides/";
        private const string UrlHsReplayAnomalies = "https://hsreplay.net/api/v1/battlegrounds/anomaly_guides/";
        private const string UrlGoogleTranslateGtx = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=en&tl=ru&dt=t&q=";
        private const string UrlMyMemoryTranslate = "https://api.mymemory.translated.net/get?langpair=en|ru&q=";
        private const string TranslateUserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";
        private const int TranslateTimeoutMs = 6000;
        private const int GoogleMaxChunkChars = 1400;
        private const int MyMemoryMaxChunkChars = 450;
        private const int MaxConsecutiveTranslateFailures = 4;

        private static int s_translationNetworkCalls;
        private static int s_translationCacheHits;

        public static int TranslationNetworkCalls
        {
            get { return s_translationNetworkCalls; }
        }

        public static int TranslationCacheHits
        {
            get { return s_translationCacheHits; }
        }

        public static void ResetTranslationStats()
        {
            s_translationNetworkCalls = 0;
            s_translationCacheHits = 0;
        }

        public static bool IsRussianLocale(string locale)
        {
            if (string.IsNullOrEmpty(locale)) return false;
            string s = locale.Trim().ToLowerInvariant();
            return s == "ru" || s == "ruru" || s == "ru-ru" || s == "ru_ru" || s == "russian";
        }

        public static string CacheDirectoryOverride;

        private static string ManagedDirFor(string gamePath)
        {
            return Path.Combine(Path.Combine(gamePath, "Hearthstone_Data"), "Managed");
        }

        private static string BgDataPathFor(string gamePath)
        {
            return Path.Combine(ManagedDirFor(gamePath), BgDataFileName);
        }

        private static string BgHistoryPathFor(string gamePath)
        {
            return Path.Combine(ManagedDirFor(gamePath), BgHistoryFileName);
        }

        private static bool LooksLikeHearthstone(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return false;
            }
            try
            {
                return File.Exists(Path.Combine(ManagedDirFor(path), "Assembly-CSharp.dll"));
            }
            catch
            {
                return false;
            }
        }

        public static string GetCacheBgDataPath()
        {
            if (!string.IsNullOrEmpty(CacheDirectoryOverride))
            {
                return Path.Combine(CacheDirectoryOverride, BgDataFileName);
            }

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(local))
            {
                local = Path.GetTempPath();
            }
            return Path.Combine(Path.Combine(Path.Combine(local, "SpeedMod"), "bg_cache"), BgDataFileName);
        }

        public static bool IsDatabaseStale(string gamePath, int maxAgeHours)
        {
            try
            {
                string path = null;
                if (!string.IsNullOrEmpty(gamePath))
                {
                    string candidate = BgDataPathFor(gamePath);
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
                if (age.TotalHours >= maxAgeHours || new FileInfo(path).Length < 2048)
                {
                    return true;
                }

                // Force refresh if a pre-Season 15 schema file (without Timewarped) is cached on disk.
                string content = File.ReadAllText(path, Encoding.UTF8);
                return content.IndexOf("\"Timewarped\"", StringComparison.Ordinal) < 0;
            }
            catch
            {
                return true;
            }
        }

        public static bool TrySeedFromEmbedded(string gamePath, string lang)
        {
            try
            {
                string langCode = ResolveSeedLangCode(lang);
                string resourceName = (langCode == "ru")
                    ? EmbeddedAssets.BgSeedRuResource
                    : EmbeddedAssets.BgSeedEnResource;

                string json;
                using (Stream stream = EmbeddedAssets.Open(resourceName))
                {
                    if (stream == null)
                    {
                        return false;
                    }
                    using (GZipStream gz = new GZipStream(stream, CompressionMode.Decompress))
                    using (StreamReader sr = new StreamReader(gz, Encoding.UTF8))
                    {
                        json = sr.ReadToEnd();
                    }
                }

                if (string.IsNullOrEmpty(json))
                {
                    return false;
                }

                BgDatabase db = ParseDatabaseJson(json);
                if (!IsValidDatabase(db, langCode))
                {
                    return false;
                }

                bool wroteTarget = false;
                if (!string.IsNullOrEmpty(gamePath))
                {
                    WriteAtomicText(BgDataPathFor(gamePath), json);
                    wroteTarget = true;
                }

                string cachePath = GetCacheBgDataPath();
                if (!wroteTarget || !File.Exists(cachePath) || new FileInfo(cachePath).Length < 2048)
                {
                    WriteAtomicText(cachePath, json);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool EnsureOfflineSeed(string gamePath, string lang)
        {
            if (HasValidDatabaseOnDisk(gamePath))
            {
                return true;
            }
            return TrySeedFromEmbedded(gamePath, lang);
        }

        public static OpResult UpdateDatabase(string gamePath, Action<string> log, Action<int> progress)
        {
            return UpdateDatabase(gamePath, log, progress, false);
        }

        public static OpResult UpdateDatabase(string gamePath, Action<string> log, Action<int> progress, bool bypassMirrors)
        {
            Action<string> write = log ?? delegate { };
            Action<int> report = progress ?? delegate { };

            EnableTls12();
            report(5);

            string locale = Loc.HearthstoneJsonLocale;
            string langCode = IsRussianLocale(locale) ? "ru" : "en";

            if (!bypassMirrors)
            {
                string[] mirrorUrls = new string[]
                {
                    string.Format(CultureInfo.InvariantCulture, MirrorUrlRawTemplate, langCode),
                    string.Format(CultureInfo.InvariantCulture, MirrorUrlJsDelivrTemplate, langCode)
                };
                string[] mirrorNames = new string[]
                {
                    "GitHub Raw",
                    "jsDelivr CDN"
                };

                for (int m = 0; m < mirrorUrls.Length; m++)
                {
                    report(m == 0 ? 10 : 18);
                    write(Loc.T("Загрузка базы БГ с зеркала (", "Downloading BG database from mirror (") + mirrorNames[m] + ", " + langCode + ")...");
                    BgDatabase mirrorDb;
                    string mirrorJson;
                    if (TryFetchFromMirror(mirrorUrls[m], mirrorNames[m], langCode, gamePath, write, out mirrorDb, out mirrorJson))
                    {
                        report(88);
                        SaveSerializedDatabase(gamePath, mirrorJson, write);
                        write(Loc.T("База БГ загружена с зеркала: ", "BG database downloaded from mirror: ") + mirrorNames[m]);
                        report(100);
                        string mirrorSummary = FormatUpdateSummary(mirrorDb) + " [" + mirrorNames[m] + "]";
                        write(mirrorSummary);
                        return new OpResult(true, mirrorSummary);
                    }
                }

                write(Loc.T("Зеркала недоступны — переход к прямой загрузке из источников...", "Mirrors unavailable — falling back to direct upstream fetch..."));
            }

            string cardsUrl = string.Format(CultureInfo.InvariantCulture, UrlCardsTemplate, locale);
            write(Loc.T("Загрузка базы карт Hearthstone (" + locale + ")...", "Downloading Hearthstone card database (" + locale + ")..."));
            string cardsJson = TryHttpGet(cardsUrl, 35000, write, "HearthstoneJSON");
            if (string.IsNullOrEmpty(cardsJson))
            {
                OpResult seedFallback = TryOfflineSeedFallback(gamePath, langCode, bypassMirrors, write, report);
                if (seedFallback != null)
                {
                    return seedFallback;
                }
                return new OpResult(false, Loc.T("Не удалось загрузить базу карт HearthstoneJSON.", "Failed to download HearthstoneJSON card database."));
            }

            report(25);
            write(Loc.T("Разбор карт, героев, Хрономальной таверны и механик S15...", "Parsing cards, heroes, Timewarped Tavern and S15 mechanics..."));
            List<object> rawCards = MiniJson.Parse(cardsJson) as List<object>;
            if (rawCards == null || rawCards.Count == 0)
            {
                OpResult seedFallback = TryOfflineSeedFallback(gamePath, langCode, bypassMirrors, write, report);
                if (seedFallback != null)
                {
                    return seedFallback;
                }
                return new OpResult(false, Loc.T("HearthstoneJSON вернул пустой список карт.", "HearthstoneJSON returned an empty card list."));
            }

            BgDatabase db = new BgDatabase();
            db.UpdatedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
            db.Locale = locale;
            db.SeasonLabel = Loc.T("Искажённая Империя (S15)", "Warped Empire (S15)");
            if (IsRussianLocale(locale))
            {
                db.TranslationCache = LoadExistingTranslationCache(gamePath);
            }

            Dictionary<int, Dictionary<string, object>> cardByDbf = new Dictionary<int, Dictionary<string, object>>();
            Dictionary<string, Dictionary<string, object>> cardById = new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, string> nameRuByDbf = new Dictionary<int, string>();
            Dictionary<int, BgHeroEntry> heroByDbf = new Dictionary<int, BgHeroEntry>();
            Dictionary<string, BgHeroEntry> heroByCardId = new Dictionary<string, BgHeroEntry>(StringComparer.OrdinalIgnoreCase);
            Dictionary<int, BgHeroEntry> heroByBuddyDbf = new Dictionary<int, BgHeroEntry>();
            Dictionary<string, BgTimewarpEntry> timewarpById = new Dictionary<string, BgTimewarpEntry>(StringComparer.OrdinalIgnoreCase);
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

            // Second pass: Timewarped Tavern, Unique/S15 Cards, Anomalies, CardRefs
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
                bool isPoolMinion = MiniJson.GetBool(c, "isBattlegroundsPoolMinion");
                bool isPoolSpell = MiniJson.GetBool(c, "isBattlegroundsPoolSpell");
                bool isTimewarp = MiniJson.GetInt(c, "battlegroundsTimewarpCard", 0) > 0 &&
                                  !isGoldenDup &&
                                  !string.Equals(ctype, "ENCHANTMENT", StringComparison.OrdinalIgnoreCase) &&
                                  !string.IsNullOrEmpty(nameRu) &&
                                  nameRu.IndexOf("[DNT]", StringComparison.OrdinalIgnoreCase) < 0;

                // CardRefs for resolving names in Comps & Opponent Boards (includes Timewarped cards).
                if (isPoolMinion ||
                    isPoolSpell ||
                    MiniJson.GetBool(c, "battlegroundsHero") ||
                    isTimewarp ||
                    (cid.StartsWith("BG", StringComparison.OrdinalIgnoreCase) && techLevel > 0 && !isGoldenDup && ctype == "MINION"))
                {
                    AddCardRef(db, cardRefByDbf, cardRefById, dbf, cid, nameRu, techLevel);
                }

                // Timewarped Tavern (Season 15: Warped Empire — Minor T6 [techLevel 3] / Major T9 [techLevel 5])
                if (isTimewarp && !timewarpById.ContainsKey(cid))
                {
                    BgTimewarpEntry tw = new BgTimewarpEntry();
                    tw.CardId = cid;
                    tw.DbfId = dbf;
                    tw.NameRu = nameRu;
                    tw.TextRu = textRu;
                    bool isMinor = techLevel <= 3;
                    tw.WarpTier = isMinor ? "Minor" : "Major";
                    tw.Turn = isMinor ? 6 : 9;
                    tw.Cost = MiniJson.GetInt(c, "cost", 1);
                    if (cid.IndexOf("HeroPowerSpell", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        tw.CardKind = "HeroPower";
                    }
                    else if (string.Equals(ctype, "BATTLEGROUND_SPELL", StringComparison.OrdinalIgnoreCase))
                    {
                        tw.CardKind = "Spell";
                    }
                    else
                    {
                        tw.CardKind = "Minion";
                    }
                    tw.Atk = MiniJson.GetInt(c, "attack", 0);
                    tw.Hp = MiniJson.GetInt(c, "health", 0);
                    tw.Races = ParseCardRaces(c);
                    tw.IsNewS15 = cid.StartsWith("BG37_", StringComparison.OrdinalIgnoreCase);
                    tw.Keywords = DetectSeason15Keywords(cid, textRu);
                    if (tw.Races.Count == 0 && tw.Keywords.IndexOf("Invocation", StringComparison.Ordinal) >= 0)
                    {
                        tw.Races.Add(18);
                    }
                    db.Timewarped.Add(tw);
                    timewarpById[cid] = tw;
                }

                // Anomalies (reference for legacy/special events)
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

                // Unique & Season 15 Keyword Cards: T7, Buddies, Darkmoon Prizes, Quest Rewards, S15 pool keywords
                if (!isGoldenDup && !string.Equals(ctype, "ENCHANTMENT", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrEmpty(nameRu) && !uniqueById.ContainsKey(cid))
                {
                    string s15Keywords = (isPoolMinion || isPoolSpell || techLevel == 7)
                        ? DetectSeason15Keywords(cid, textRu)
                        : string.Empty;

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
                    else if ((isPoolMinion || isPoolSpell) && !string.IsNullOrEmpty(s15Keywords))
                    {
                        kind = "S15";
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
                        u.Keywords = s15Keywords;
                        if (u.Races.Count == 0 && s15Keywords.IndexOf("Invocation", StringComparison.Ordinal) >= 0)
                        {
                            u.Races.Add(18);
                        }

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
            write(Loc.T("Загрузка стратегий героев (Firestone)...", "Downloading hero strategies (Firestone)..."));
            string heroStratJson = TryHttpGet(UrlFirestoneHeroStrat, 12000, write, "Firestone hero-strategies");
            if (!string.IsNullOrEmpty(heroStratJson))
            {
                MergeFirestoneHeroStrategies(heroStratJson, heroByCardId);
            }

            report(68);
            write(Loc.T("Загрузка компов и гайдов (HSReplay + Firestone)...", "Downloading comps & guides (HSReplay + Firestone)..."));
            string compsJson = TryHttpGet(UrlHsReplayComps, 12000, write, "HSReplay comp_guides");
            if (!string.IsNullOrEmpty(compsJson))
            {
                MergeHsReplayComps(compsJson, db, nameRuByDbf, cardByDbf, cardRefByDbf, cardRefById);
            }

            FetchAndMergeFirestoneCompStats(db.Comps, 25000, write);

            report(78);
            string hsHeroGuides = TryHttpGet(UrlHsReplayHeroes, 12000, write, "HSReplay hero_guides");
            if (!string.IsNullOrEmpty(hsHeroGuides))
            {
                MergeHsReplayHeroGuides(hsHeroGuides, heroByDbf, nameRuByDbf);
            }

            string hsAnomalyGuides = TryHttpGet(UrlHsReplayAnomalies, 12000, write, "HSReplay anomaly_guides");
            if (!string.IsNullOrEmpty(hsAnomalyGuides))
            {
                MergeHsReplayAnomalyGuides(hsAnomalyGuides, anomalyByDbf, nameRuByDbf);
            }

            report(84);
            write(Loc.T("Загрузка статистики карт и Хрономальной таверны (Firestone)...", "Downloading card & Timewarped stats (Firestone)..."));
            string cardStatsJson = TryHttpGet(UrlFirestoneCardStats, 15000, write, "Firestone card-stats");
            if (!string.IsNullOrEmpty(cardStatsJson))
            {
                MergeFirestoneCardStats(cardStatsJson, cardRefById, uniqueById, timewarpById);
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
            db.Timewarped.Sort(delegate(BgTimewarpEntry a, BgTimewarpEntry b)
            {
                int tc = a.Turn.CompareTo(b.Turn);
                if (tc != 0) return tc;
                float ap = a.AvgPlacement > 0f ? a.AvgPlacement : 99f;
                float bp = b.AvgPlacement > 0f ? b.AvgPlacement : 99f;
                int pc = ap.CompareTo(bp);
                if (pc != 0) return pc;
                int cc = a.Cost.CompareTo(b.Cost);
                return cc != 0 ? cc : string.Compare(a.NameRu, b.NameRu, StringComparison.OrdinalIgnoreCase);
            });
            db.UniqueCards.Sort(delegate(BgUniqueCardEntry a, BgUniqueCardEntry b)
            {
                int kc = string.Compare(a.Kind, b.Kind, StringComparison.OrdinalIgnoreCase);
                if (kc != 0) return kc;
                int tc = a.Tier.CompareTo(b.Tier);
                return tc != 0 ? tc : string.Compare(a.NameRu, b.NameRu, StringComparison.OrdinalIgnoreCase);
            });

            if (IsRussianLocale(locale))
            {
                report(86);
                TranslateDatabaseGuides(db, locale, write, report, 86, 95);
            }

            report(96);
            string serialized = SerializeDatabase(db);
            SaveSerializedDatabase(gamePath, serialized, write);

            report(100);
            string summary = FormatUpdateSummary(db);
            write(summary);
            return new OpResult(true, summary);
        }

        private static string FormatUpdateSummary(BgDatabase db)
        {
            return string.Format(CultureInfo.InvariantCulture,
                Loc.T(
                    "Обновлено: {0} компов · {1} хрономальных карт · {2} уник./S15 · {3} героев.",
                    "Updated: {0} comps · {1} Timewarped · {2} unique/S15 · {3} heroes."),
                db.Comps.Count, db.Timewarped.Count, db.UniqueCards.Count, db.Heroes.Count);
        }

        private static void SaveSerializedDatabase(string gamePath, string serialized, Action<string> write)
        {
            string cachePath = GetCacheBgDataPath();
            WriteAtomicText(cachePath, serialized);

            if (!string.IsNullOrEmpty(gamePath) && LooksLikeHearthstone(gamePath))
            {
                string gameBgPath = BgDataPathFor(gamePath);
                WriteAtomicText(gameBgPath, serialized);
                write(Loc.T("База БГ сохранена: ", "BG database saved: ") + gameBgPath);
            }
            else
            {
                write(Loc.T("База БГ сохранена в кэш: ", "BG database saved to cache: ") + cachePath);
            }
        }

        private static string ResolveSeedLangCode(string lang)
        {
            if (string.IsNullOrEmpty(lang) || string.Equals(lang.Trim(), "auto", StringComparison.OrdinalIgnoreCase))
            {
                return Loc.ResolvedCode;
            }
            return IsRussianLocale(lang) ? "ru" : "en";
        }

        private static bool IsMatchingLanguage(string dbLocale, string expectedLangCode)
        {
            if (string.Equals(expectedLangCode, "ru", StringComparison.OrdinalIgnoreCase))
            {
                return IsRussianLocale(dbLocale);
            }
            return !string.IsNullOrEmpty(dbLocale) && !IsRussianLocale(dbLocale);
        }

        private static bool IsValidDatabase(BgDatabase db, string expectedLangCode)
        {
            return db != null &&
                   db.Heroes.Count >= 50 &&
                   db.Comps.Count >= 3 &&
                   IsMatchingLanguage(db.Locale, expectedLangCode);
        }

        private static bool HasValidDatabaseOnDisk(string gamePath)
        {
            try
            {
                string path = null;
                if (!string.IsNullOrEmpty(gamePath))
                {
                    string candidate = BgDataPathFor(gamePath);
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
                if (path == null || new FileInfo(path).Length < 2048)
                {
                    return false;
                }
                string content = File.ReadAllText(path, Encoding.UTF8);
                return content.IndexOf("\"Timewarped\"", StringComparison.Ordinal) >= 0;
            }
            catch
            {
                return false;
            }
        }

        private static OpResult TryOfflineSeedFallback(string gamePath, string langCode, bool bypassMirrors, Action<string> write, Action<int> report)
        {
            if (bypassMirrors || HasValidDatabaseOnDisk(gamePath))
            {
                return null;
            }

            if (TrySeedFromEmbedded(gamePath, langCode))
            {
                BgDatabase seeded = LoadDatabase(gamePath);
                string msg = Loc.T(
                    "Сеть недоступна — распакована встроенная офлайн-база БГ.",
                    "Network unavailable — unpacked embedded offline BG database.");
                if (seeded != null)
                {
                    msg = FormatUpdateSummary(seeded) + Loc.T(" [офлайн-копия]", " [offline seed]");
                }
                write(msg);
                report(100);
                return new OpResult(true, msg);
            }

            return null;
        }

        private static bool TryFetchFromMirror(
            string url,
            string label,
            string expectedLangCode,
            string gamePath,
            Action<string> write,
            out BgDatabase db,
            out string json)
        {
            db = null;
            json = null;

            byte[] raw = TryHttpGetBytes(url, MirrorTimeoutMs, write, label);
            if (raw == null || raw.Length < 64)
            {
                return false;
            }

            try
            {
                string decompressed = DecompressGzipToUtf8(raw);
                if (string.IsNullOrEmpty(decompressed))
                {
                    return false;
                }

                BgDatabase parsed = ParseDatabaseJson(decompressed);
                if (!IsValidDatabase(parsed, expectedLangCode))
                {
                    write(Loc.T("Предупреждение (", "Warning (") + label + Loc.T("): неполная или несовместимая база БГ.", "): invalid or mismatched BG database."));
                    return false;
                }

                string finalJson = decompressed;
                if (IsRussianLocale(parsed.Locale))
                {
                    Dictionary<string, string> localCache = LoadExistingTranslationCache(gamePath);
                    if (localCache.Count > 0)
                    {
                        bool addedLocal = false;
                        foreach (KeyValuePair<string, string> kv in localCache)
                        {
                            if (!parsed.TranslationCache.ContainsKey(kv.Key))
                            {
                                parsed.TranslationCache[kv.Key] = kv.Value;
                                addedLocal = true;
                            }
                        }
                        if (addedLocal)
                        {
                            finalJson = SerializeDatabase(parsed);
                        }
                    }
                }

                db = parsed;
                json = finalJson;
                return true;
            }
            catch (Exception ex)
            {
                write(Loc.T("Предупреждение (", "Warning (") + label + "): " + ex.Message);
                return false;
            }
        }

        private static string DecompressGzipToUtf8(byte[] data)
        {
            if (data == null || data.Length == 0)
            {
                return null;
            }

            if (data.Length >= 2 && data[0] == 0x1F && data[1] == 0x8B)
            {
                using (MemoryStream ms = new MemoryStream(data))
                using (GZipStream gz = new GZipStream(ms, CompressionMode.Decompress))
                using (StreamReader sr = new StreamReader(gz, Encoding.UTF8))
                {
                    return sr.ReadToEnd();
                }
            }

            return Encoding.UTF8.GetString(data);
        }

        public static BgDatabase LoadDatabase(string gamePath)
        {
            string path = null;
            if (!string.IsNullOrEmpty(gamePath))
            {
                string p = BgDataPathFor(gamePath);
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

            return LoadDatabaseFromFile(path);
        }

        public static BgDatabase LoadDatabaseFromFile(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                return ParseDatabaseJson(File.ReadAllText(path, Encoding.UTF8));
            }
            catch
            {
                return null;
            }
        }

        public static BgDatabase ParseDatabaseJson(string json)
        {
            if (string.IsNullOrEmpty(json))
            {
                return null;
            }

            try
            {
                Dictionary<string, object> root = MiniJson.Parse(json) as Dictionary<string, object>;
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
                        u.Keywords = MiniJson.GetStr(d, "Keywords");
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

                List<object> tws = MiniJson.GetList(root, "Timewarped");
                if (tws != null)
                {
                    for (int i = 0; i < tws.Count; i++)
                    {
                        Dictionary<string, object> d = tws[i] as Dictionary<string, object>;
                        if (d == null) continue;
                        BgTimewarpEntry tw = new BgTimewarpEntry();
                        tw.CardId = MiniJson.GetStr(d, "CardId");
                        tw.DbfId = MiniJson.GetInt(d, "DbfId", 0);
                        tw.NameRu = MiniJson.GetStr(d, "NameRu");
                        tw.TextRu = MiniJson.GetStr(d, "TextRu");
                        tw.WarpTier = MiniJson.GetStr(d, "WarpTier");
                        tw.Turn = MiniJson.GetInt(d, "Turn", string.Equals(tw.WarpTier, "Minor", StringComparison.OrdinalIgnoreCase) ? 6 : 9);
                        tw.Cost = MiniJson.GetInt(d, "Cost", 1);
                        tw.CardKind = MiniJson.GetStr(d, "CardKind");
                        tw.Atk = MiniJson.GetInt(d, "Atk", 0);
                        tw.Hp = MiniJson.GetInt(d, "Hp", 0);
                        tw.Races = ReadIntList(d, "Races");
                        tw.IsNewS15 = MiniJson.GetBool(d, "IsNewS15");
                        tw.Keywords = MiniJson.GetStr(d, "Keywords");
                        tw.AvgPlacement = MiniJson.GetFloat(d, "AvgPlacement", 0f);
                        tw.DataPoints = MiniJson.GetInt(d, "DataPoints", 0);
                        db.Timewarped.Add(tw);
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

                Dictionary<string, object> tcache = MiniJson.GetDict(root, "TranslationCache");
                if (tcache != null)
                {
                    foreach (KeyValuePair<string, object> kv in tcache)
                    {
                        string val = kv.Value as string;
                        if (!string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(val))
                        {
                            db.TranslationCache[kv.Key] = val;
                        }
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

            string path = BgHistoryPathFor(gamePath);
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

        private static void FetchAndMergeFirestoneCompStats(List<BgCompEntry> comps, int timeoutMs, Action<string> log)
        {
            if (comps == null || comps.Count == 0) return;

            // Stream the ~80 MB decompressed comp-stats payload in 64 KB chunks so we extract only
            // (archetype, averagePlacement) pairs without allocating an 80 MB string or MiniJson DOM tree.
            Regex rx = new Regex(
                "\"archetype\"\\s*:\\s*\"([^\"]+)\"[^{]{0,300}?\"averagePlacement\"\\s*:\\s*([0-9]+(?:\\.[0-9]+)?)",
                RegexOptions.CultureInvariant);

            Dictionary<string, float> avgByArchetype = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(UrlFirestoneCompStats);
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.UserAgent = DefaultUserAgent;
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                {
                    char[] buf = new char[65536];
                    string tail = string.Empty;
                    int read;
                    while ((read = sr.Read(buf, 0, buf.Length)) > 0)
                    {
                        string chunk = tail + new string(buf, 0, read);
                        MatchCollection matches = rx.Matches(chunk);
                        for (int m = 0; m < matches.Count; m++)
                        {
                            string arch = matches[m].Groups[1].Value;
                            float avg;
                            if (!string.IsNullOrEmpty(arch) &&
                                !avgByArchetype.ContainsKey(arch) &&
                                float.TryParse(matches[m].Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out avg) &&
                                avg > 0f)
                            {
                                avgByArchetype[arch] = avg;
                            }
                        }

                        tail = chunk.Length > 512 ? chunk.Substring(chunk.Length - 512) : chunk;
                    }
                }
            }
            catch (Exception ex)
            {
                if (log != null)
                {
                    log(Loc.T("Предупреждение (Firestone comp-stats): ", "Warning (Firestone comp-stats): ") + ex.Message);
                }
                return;
            }

            foreach (KeyValuePair<string, float> kv in avgByArchetype)
            {
                string[] tokens = kv.Key.ToLowerInvariant().Split(new char[] { '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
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
                        comps[c].AvgPlacement = kv.Value;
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
            Dictionary<string, BgUniqueCardEntry> uniqueById,
            Dictionary<string, BgTimewarpEntry> timewarpById)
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
                int played = MiniJson.GetInt(item, "totalPlayed", 0);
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
                BgTimewarpEntry tw;
                if (timewarpById.TryGetValue(cid, out tw))
                {
                    tw.AvgPlacement = avg;
                    tw.DataPoints = played;
                }
            }
        }

        // ------------------------------------------------------------------ Season 15 helpers & text cleaning

        public static string DetectSeason15Keywords(string cardId, string cleanText)
        {
            string cid = cardId ?? string.Empty;
            string text = cleanText ?? string.Empty;
            List<string> tags = new List<string>();

            if (Regex.IsMatch(text, @"\bResilient\b", RegexOptions.IgnoreCase) ||
                text.IndexOf("Стойкост", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                tags.Add("Resilient");
            }

            if (Regex.IsMatch(text, @"\bMission\s*:", RegexOptions.IgnoreCase) ||
                text.IndexOf("Цель:", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                tags.Add("Mission");
            }

            bool isInvocationSpell =
                string.Equals(cid, "BG37_890", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cid, "BG37_891", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cid, "BG37_892", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cid, "BG37_893", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cid, "BG37_894", StringComparison.OrdinalIgnoreCase);

            if (isInvocationSpell ||
                text.IndexOf("Elemental Invocation", StringComparison.OrdinalIgnoreCase) >= 0 ||
                (text.IndexOf("воззвани", StringComparison.OrdinalIgnoreCase) >= 0 &&
                 text.IndexOf("стихи", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                tags.Add("Invocation");
            }

            return tags.Count > 0 ? string.Join(",", tags.ToArray()) : string.Empty;
        }

        public static string FormatWarpTier(BgTimewarpEntry tw)
        {
            if (tw == null) return string.Empty;
            return string.Equals(tw.WarpTier, "Minor", StringComparison.OrdinalIgnoreCase)
                ? Loc.T("Малая (Х6)", "Minor (T6)")
                : Loc.T("Ключевая (Х9)", "Major (T9)");
        }

        public static string FormatWarpShort(BgTimewarpEntry tw)
        {
            if (tw == null) return string.Empty;
            string turn = string.Equals(tw.WarpTier, "Minor", StringComparison.OrdinalIgnoreCase)
                ? Loc.T("Х6", "T6")
                : Loc.T("Х9", "T9");
            return turn + " · " + tw.Cost + Loc.T(" Хр", " Chr");
        }

        public static string FormatCardKind(string cardKind)
        {
            if (string.Equals(cardKind, "HeroPower", StringComparison.OrdinalIgnoreCase))
            {
                return Loc.T("2-я сила героя", "2nd Hero Power");
            }
            if (string.Equals(cardKind, "Spell", StringComparison.OrdinalIgnoreCase))
            {
                return Loc.T("Заклинание", "Spell");
            }
            return Loc.T("Существо", "Minion");
        }

        public static string FormatKeywords(string keywords)
        {
            if (string.IsNullOrEmpty(keywords)) return string.Empty;
            string[] parts = keywords.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> labels = new List<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string k = parts[i].Trim();
                if (string.Equals(k, "Resilient", StringComparison.OrdinalIgnoreCase))
                {
                    labels.Add(Loc.T("Стойкость", "Resilient"));
                }
                else if (string.Equals(k, "Mission", StringComparison.OrdinalIgnoreCase))
                {
                    labels.Add(Loc.T("Цель", "Mission"));
                }
                else if (string.Equals(k, "Invocation", StringComparison.OrdinalIgnoreCase))
                {
                    labels.Add(Loc.T("Воззвание", "Invocation"));
                }
            }
            return string.Join(" · ", labels.ToArray());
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
            AddRacesFromList(card, "races", result);
            if (result.Count == 0)
            {
                int single = MapRaceNameToInt(MiniJson.GetStr(card, "race"));
                if (single > 0)
                {
                    result.Add(single);
                }
            }
            AddRacesFromList(card, "battlegroundsAssociatedRaces", result);
            return result;
        }

        private static void AddRacesFromList(Dictionary<string, object> card, string key, List<int> target)
        {
            List<object> races = MiniJson.GetList(card, key);
            if (races == null) return;
            for (int i = 0; i < races.Count; i++)
            {
                int r = MapRaceNameToInt(races[i] as string);
                if (r > 0 && !target.Contains(r))
                {
                    target.Add(r);
                }
            }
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

        // ------------------------------------------------------------------ Free RU auto-translation & hash cache

        private sealed class GlossaryRule
        {
            public readonly Regex Pattern;
            public readonly string RuLower;

            public GlossaryRule(string pattern, string ruLower)
            {
                Pattern = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                RuLower = ruLower;
            }
        }

        private static readonly Regex s_maskTokenRx = new Regex(@"«[^»]+»|\[\[[^\]]+\]\]", RegexOptions.CultureInvariant);
        private static readonly Regex s_restoreTokenRx = new Regex(@"\[\s*[CcСс]\s*(\d+)\s*\]", RegexOptions.CultureInvariant);
        private static readonly Regex s_placeholderStripRx = new Regex(@"\[\s*[Cc]\s*\d+\s*\]", RegexOptions.CultureInvariant);
        private static readonly Regex s_htmlNumericEntityRx = new Regex(@"&#(?:x([0-9a-fA-F]+)|(\d+));", RegexOptions.CultureInvariant);

        private static readonly GlossaryRule[] s_bgGlossaryRules = new GlossaryRule[]
        {
            // Untranslated English Battlegrounds terms (plural / longer forms first)
            new GlossaryRule(@"\bdeathrattles\b", "предсмертные хрипы"),
            new GlossaryRule(@"\bdeathrattle\b", "предсмертный хрип"),
            new GlossaryRule(@"\breborns\b", "перерождения"),
            new GlossaryRule(@"\breborn\b", "перерождение"),
            new GlossaryRule(@"\bdivine\s+shields\b", "божественные щиты"),
            new GlossaryRule(@"\bdivine\s+shield\b", "божественный щит"),
            new GlossaryRule(@"\btaunts\b", "провокации"),
            new GlossaryRule(@"\btaunt\b", "провокация"),
            new GlossaryRule(@"\bavenge\b", "месть"),
            new GlossaryRule(@"\bbattlecries\b", "боевые кличи"),
            new GlossaryRule(@"\bbattlecry\b", "боевой клич"),
            new GlossaryRule(@"\bblood\s+gems\b", "кровавые самоцветы"),
            new GlossaryRule(@"\bblood\s+gem\b", "кровавый самоцвет"),
            new GlossaryRule(@"\btavern\s+tiers\b", "уровни таверны"),
            new GlossaryRule(@"\btavern\s+tier\b", "уровень таверны"),
            new GlossaryRule(@"\bspellcrafts\b", "чародейства"),
            new GlossaryRule(@"\bspellcraft\b", "чародейство"),
            new GlossaryRule(@"\bmagnetiz(?:e|ed|ing)\b", "магнетизм"),
            new GlossaryRule(@"\bmagnetic\b", "магнетизм"),
            new GlossaryRule(@"\bvenomous\b", "токсичность"),
            new GlossaryRule(@"\bwindfury\b", "неистовство ветра"),
            new GlossaryRule(@"\bstealth\b", "маскировка"),
            new GlossaryRule(@"\bend[\s-]+of[\s-]+turn\b", "в конце хода"),
            new GlossaryRule(@"\btimewarped\b", "хрономальный"),
            new GlossaryRule(@"\btimewarp\b", "хрономалия"),
            new GlossaryRule(@"\bhero\s+power\b", "сила героя"),

            // Common literal machine-translation artifacts -> official Hearthstone RU BG terms
            new GlossaryRule(@"\bпредсмертная\s+агония\b", "предсмертный хрип"),
            new GlossaryRule(@"\bпредсмертной\s+агонии\b", "предсмертного хрипа"),
            new GlossaryRule(@"\bпредсмертную\s+агонию\b", "предсмертный хрип"),
            new GlossaryRule(@"\bпосмертный\s+хрип\b", "предсмертный хрип"),
            new GlossaryRule(@"\bсвятой\s+щит\b", "божественный щит"),
            new GlossaryRule(@"\bсвятым\s+щитом\b", "божественным щитом"),
            new GlossaryRule(@"\bсвятого\s+щита\b", "божественного щита"),
            new GlossaryRule(@"\bбоевой\s+клик\b", "боевой клич"),
            new GlossaryRule(@"\bбоевого\s+клика\b", "боевого клича"),
            new GlossaryRule(@"\bярость\s+ветра\b", "неистовство ветра"),
            new GlossaryRule(@"\bяростью\s+ветра\b", "неистовством ветра"),
            new GlossaryRule(@"\bкровавый\s+камень\b", "кровавый самоцвет"),
            new GlossaryRule(@"\bкровавого\s+камня\b", "кровавого самоцвета"),
            new GlossaryRule(@"\bкровавые\s+камни\b", "кровавые самоцветы"),
            new GlossaryRule(@"\bкровавых\s+камней\b", "кровавых самоцветов"),
            new GlossaryRule(@"\bкровавыми\s+камнями\b", "кровавыми самоцветами"),
            new GlossaryRule(@"\bвозрождение\b", "перерождение"),
            new GlossaryRule(@"\bвозрождением\b", "перерождением"),
            new GlossaryRule(@"\bвозрождения\b", "перерождения"),
            new GlossaryRule(@"\bвозрожд[её]нных\b", "перерождённых"),
            new GlossaryRule(@"\bвозрожд[её]нным\b", "перерождённым"),
            new GlossaryRule(@"\bвозрожд[её]нные\b", "перерождённые"),
            new GlossaryRule(@"\bвозрожд[её]нного\b", "перерождённого"),
            new GlossaryRule(@"\bвозрожд[её]нный\b", "перерождённый"),
            new GlossaryRule(@"\bнасмехайтесь\s+над\b", "дайте провокацию"),
            new GlossaryRule(@"\bнасмешка\b", "провокация"),
            new GlossaryRule(@"\bнасмешкой\b", "провокацией"),
            new GlossaryRule(@"\bнасмешку\b", "провокацию"),
            new GlossaryRule(@"\bнасмешки\b", "провокации"),
            new GlossaryRule(@"\bнамагничивание\b", "магнетизм"),
            new GlossaryRule(@"\bнамагничивания\b", "магнетизма"),
            new GlossaryRule(@"\bядовитость\b", "токсичность"),
            new GlossaryRule(@"\bядовитости\b", "токсичности"),
            new GlossaryRule(@"\bядовитостью\b", "токсичностью"),
            new GlossaryRule(@"\bминьонов\b", "существ"),
            new GlossaryRule(@"\bминьонам\b", "существам"),
            new GlossaryRule(@"\bминьонами\b", "существами"),
            new GlossaryRule(@"\bминьонах\b", "существах"),
            new GlossaryRule(@"\bминьоном\b", "существом"),
            new GlossaryRule(@"\bминьону\b", "существу"),
            new GlossaryRule(@"\bминьоне\b", "существе"),
            new GlossaryRule(@"\bминьоны\b", "существа"),
            new GlossaryRule(@"\bминьона\b", "существа"),
            new GlossaryRule(@"\bминьон\b", "существо"),
            new GlossaryRule(@"\bквилборов\b", "свинобразов"),
            new GlossaryRule(@"\bквилборы\b", "свинобразы"),
            new GlossaryRule(@"\bквилбоар\b", "свинобраз")
        };

        public static string ComputeTranslationKey(string maskedSource)
        {
            string normalized = (maskedSource ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n").Trim();
            byte[] bytes = Encoding.UTF8.GetBytes(normalized);
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
            {
                hash = sha.ComputeHash(bytes);
            }
            StringBuilder sb = new StringBuilder(35);
            sb.Append("ru:");
            for (int i = 0; i < 16 && i < hash.Length; i++)
            {
                sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        public static string ApplyBgGlossaryRu(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            // Protect any «...» or [[...]] tokens if caller invokes ApplyBgGlossaryRu directly on unmasked text.
            List<string> protectedTokens = null;
            string work = text;
            if (work.IndexOf('«') >= 0 || work.IndexOf("[[", StringComparison.Ordinal) >= 0)
            {
                work = MaskCardTokens(work, out protectedTokens);
            }

            for (int i = 0; i < s_bgGlossaryRules.Length; i++)
            {
                GlossaryRule rule = s_bgGlossaryRules[i];
                work = rule.Pattern.Replace(work, delegate(Match m)
                {
                    if (IsSentenceStart(work, m.Index))
                    {
                        return CapitalizeFirst(rule.RuLower);
                    }
                    return rule.RuLower;
                });
            }

            if (protectedTokens != null && protectedTokens.Count > 0)
            {
                work = RestoreCardTokens(work, protectedTokens);
            }
            return work;
        }

        public static string TranslateGuideToRu(string text, Dictionary<string, string> cache)
        {
            bool fromCache;
            bool translatedFresh;
            return TranslateGuideToRuInternal(text, cache, true, out fromCache, out translatedFresh);
        }

        public static string TranslateGuideToRu(string text, Dictionary<string, string> cache, bool allowNetwork)
        {
            bool fromCache;
            bool translatedFresh;
            return TranslateGuideToRuInternal(text, cache, allowNetwork, out fromCache, out translatedFresh);
        }

        public static void TranslateDatabaseGuides(
            BgDatabase db,
            string locale,
            Action<string> log,
            Action<int> progress,
            int progressStart,
            int progressEnd)
        {
            if (db == null || !IsRussianLocale(locale))
            {
                return;
            }

            if (db.TranslationCache == null)
            {
                db.TranslationCache = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            Action<string> write = log ?? delegate { };
            Action<int> report = progress ?? delegate { };

            int totalFields = (db.Comps.Count * 3) + db.Anomalies.Count + (db.Heroes.Count * 2);
            if (totalFields <= 0)
            {
                return;
            }

            write(Loc.T("Перевод гайдов и стратегий на русский (кэш + бесплатный переводчик)...", "Translating guides & strategies to Russian (cache + free translator)..."));

            int processed = 0;
            int freshCount = 0;
            int cacheHitCount = 0;
            int consecutiveFailures = 0;
            bool networkEnabled = true;

            // 1. Meta Comps (Summary, WhenToCommit, HowToPlay)
            for (int i = 0; i < db.Comps.Count; i++)
            {
                BgCompEntry comp = db.Comps[i];
                comp.Summary = TranslateFieldInBatch(comp.Summary, db.TranslationCache, ref networkEnabled, ref consecutiveFailures, ref cacheHitCount, ref freshCount);
                processed++;
                comp.WhenToCommit = TranslateFieldInBatch(comp.WhenToCommit, db.TranslationCache, ref networkEnabled, ref consecutiveFailures, ref cacheHitCount, ref freshCount);
                processed++;
                comp.HowToPlay = TranslateFieldInBatch(comp.HowToPlay, db.TranslationCache, ref networkEnabled, ref consecutiveFailures, ref cacheHitCount, ref freshCount);
                processed++;
                ReportBatchProgress(report, progressStart, progressEnd, processed, totalFields);
            }

            // 2. Anomaly tips
            for (int i = 0; i < db.Anomalies.Count; i++)
            {
                BgAnomalyEntry an = db.Anomalies[i];
                an.Tip = TranslateFieldInBatch(an.Tip, db.TranslationCache, ref networkEnabled, ref consecutiveFailures, ref cacheHitCount, ref freshCount);
                processed++;
                ReportBatchProgress(report, progressStart, progressEnd, processed, totalFields);
            }

            // 3. Hero curve names (only ~15 unique names; subsequent heroes hit cache instantly)
            for (int i = 0; i < db.Heroes.Count; i++)
            {
                BgHeroEntry h = db.Heroes[i];
                h.CurveName = TranslateFieldInBatch(h.CurveName, db.TranslationCache, ref networkEnabled, ref consecutiveFailures, ref cacheHitCount, ref freshCount);
                processed++;
                if ((i & 7) == 7)
                {
                    ReportBatchProgress(report, progressStart, progressEnd, processed, totalFields);
                }
            }

            // 4. Hero strategy tips
            for (int i = 0; i < db.Heroes.Count; i++)
            {
                BgHeroEntry h = db.Heroes[i];
                h.Tip = TranslateFieldInBatch(h.Tip, db.TranslationCache, ref networkEnabled, ref consecutiveFailures, ref cacheHitCount, ref freshCount);
                processed++;
                if ((i & 3) == 3 || i + 1 == db.Heroes.Count)
                {
                    ReportBatchProgress(report, progressStart, progressEnd, processed, totalFields);
                }
            }

            write(string.Format(CultureInfo.InvariantCulture,
                Loc.T(
                    "Перевод гайдов (RU): новых {0} · из кэша {1} · всего в кэше {2}.",
                    "Guide translation (RU): fresh {0} · cached {1} · cache total {2}."),
                freshCount, cacheHitCount, db.TranslationCache.Count));
        }

        private static void ReportBatchProgress(Action<int> report, int start, int end, int done, int total)
        {
            if (total <= 0) return;
            int pct = start + (int)(((long)(end - start) * done) / total);
            if (pct < start) pct = start;
            if (pct > end) pct = end;
            report(pct);
        }

        private static string TranslateFieldInBatch(
            string text,
            Dictionary<string, string> cache,
            ref bool networkEnabled,
            ref int consecutiveFailures,
            ref int cacheHitCount,
            ref int freshCount)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            bool fromCache;
            bool translatedFresh;
            bool attemptedNetwork;
            string result = TranslateGuideToRuCore(text, cache, networkEnabled, out fromCache, out translatedFresh, out attemptedNetwork);

            if (fromCache)
            {
                cacheHitCount++;
            }
            else if (translatedFresh)
            {
                freshCount++;
                consecutiveFailures = 0;
            }
            else if (attemptedNetwork)
            {
                consecutiveFailures++;
                if (consecutiveFailures >= MaxConsecutiveTranslateFailures)
                {
                    networkEnabled = false;
                }
            }

            return result;
        }

        private static string TranslateGuideToRuInternal(
            string text,
            Dictionary<string, string> cache,
            bool allowNetwork,
            out bool fromCache,
            out bool translatedFresh)
        {
            bool attemptedNetwork;
            return TranslateGuideToRuCore(text, cache, allowNetwork, out fromCache, out translatedFresh, out attemptedNetwork);
        }

        private static string TranslateGuideToRuCore(
            string text,
            Dictionary<string, string> cache,
            bool allowNetwork,
            out bool fromCache,
            out bool translatedFresh,
            out bool attemptedNetwork)
        {
            fromCache = false;
            translatedFresh = false;
            attemptedNetwork = false;

            if (string.IsNullOrEmpty(text))
            {
                return text ?? string.Empty;
            }

            List<string> tokens;
            string masked = MaskCardTokens(text, out tokens);
            if (!NeedsEnglishToRuTranslation(masked))
            {
                return text;
            }

            string key = ComputeTranslationKey(masked);
            if (cache != null)
            {
                string cachedTemplate;
                if (cache.TryGetValue(key, out cachedTemplate) && !string.IsNullOrEmpty(cachedTemplate))
                {
                    Interlocked.Increment(ref s_translationCacheHits);
                    fromCache = true;
                    return RestoreCardTokens(cachedTemplate, tokens);
                }
            }

            if (!allowNetwork)
            {
                return text;
            }

            attemptedNetwork = true;
            EnableTls12();

            string rawTranslated = TranslateWithGoogleGtx(masked);
            if (string.IsNullOrEmpty(rawTranslated) || !HasCyrillic(rawTranslated))
            {
                rawTranslated = TranslateWithMyMemory(masked);
            }

            if (string.IsNullOrEmpty(rawTranslated) || !HasCyrillic(rawTranslated))
            {
                // Silent fallback to original English — never cache failed attempts.
                return text;
            }

            string cleanedTemplate = NormalizeTranslatedSpacing(ApplyBgGlossaryRu(rawTranslated));
            if (cache != null)
            {
                cache[key] = cleanedTemplate;
            }
            translatedFresh = true;
            return RestoreCardTokens(cleanedTemplate, tokens);
        }

        private static string MaskCardTokens(string text, out List<string> tokens)
        {
            List<string> list = new List<string>();
            string masked = s_maskTokenRx.Replace(text, delegate(Match m)
            {
                int idx = list.Count;
                list.Add(m.Value);
                return "[C" + idx.ToString(CultureInfo.InvariantCulture) + "]";
            });
            tokens = list;
            return masked;
        }

        private static string RestoreCardTokens(string text, List<string> tokens)
        {
            if (string.IsNullOrEmpty(text) || tokens == null || tokens.Count == 0)
            {
                return text ?? string.Empty;
            }

            return s_restoreTokenRx.Replace(text, delegate(Match m)
            {
                int idx;
                if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out idx) &&
                    idx >= 0 && idx < tokens.Count)
                {
                    return tokens[idx];
                }
                return m.Value;
            });
        }

        private static bool NeedsEnglishToRuTranslation(string maskedText)
        {
            if (string.IsNullOrEmpty(maskedText))
            {
                return false;
            }

            string stripped = s_placeholderStripRx.Replace(maskedText, " ");
            int latin = 0;
            int lowerLatin = 0;
            int cyrillic = 0;
            for (int i = 0; i < stripped.Length; i++)
            {
                char c = stripped[i];
                if (c >= 'a' && c <= 'z')
                {
                    latin++;
                    lowerLatin++;
                }
                else if (c >= 'A' && c <= 'Z')
                {
                    latin++;
                }
                else if (c >= '\u0400' && c <= '\u04FF')
                {
                    cyrillic++;
                }
            }

            if (latin < 2)
            {
                return false;
            }
            if (latin < 4 && lowerLatin == 0)
            {
                return false;
            }
            if (cyrillic >= 4 && cyrillic >= latin)
            {
                return false;
            }
            return true;
        }

        private static bool HasCyrillic(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '\u0400' && c <= '\u04FF')
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsSentenceStart(string text, int index)
        {
            int i = index - 1;
            while (i >= 0)
            {
                char c = text[i];
                if (c == ' ' || c == '\t')
                {
                    i--;
                    continue;
                }
                return c == '.' || c == '!' || c == '?' || c == '\n' || c == ':';
            }
            return true;
        }

        private static string CapitalizeFirst(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return char.ToUpper(s[0], CultureInfo.InvariantCulture) + s.Substring(1);
        }

        private static string NormalizeTranslatedSpacing(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            string normalized = s.Replace("\r\n", "\n").Replace("\r", "\n");
            normalized = Regex.Replace(normalized, @"[ \t]{2,}", " ");
            normalized = Regex.Replace(normalized, @" +([,\.\!\?;:])", "$1");
            return normalized.Trim();
        }

        private static string TranslateWithGoogleGtx(string maskedText)
        {
            return TranslateChunked(maskedText, GoogleMaxChunkChars, TranslateGoogleGtxChunk);
        }

        private static string TranslateGoogleGtxChunk(string chunk)
        {
            if (string.IsNullOrEmpty(chunk)) return string.Empty;
            string url = UrlGoogleTranslateGtx + Uri.EscapeDataString(chunk);
            string body = TryTranslateHttpGet(url, TranslateTimeoutMs);
            if (string.IsNullOrEmpty(body))
            {
                return null;
            }

            try
            {
                List<object> root = MiniJson.Parse(body) as List<object>;
                if (root == null || root.Count == 0)
                {
                    return null;
                }
                List<object> segments = root[0] as List<object>;
                if (segments == null || segments.Count == 0)
                {
                    return null;
                }

                StringBuilder sb = new StringBuilder(chunk.Length + 32);
                for (int i = 0; i < segments.Count; i++)
                {
                    List<object> seg = segments[i] as List<object>;
                    if (seg != null && seg.Count > 0)
                    {
                        string part = seg[0] as string;
                        if (!string.IsNullOrEmpty(part))
                        {
                            sb.Append(part);
                        }
                    }
                }
                string res = sb.ToString();
                return string.IsNullOrEmpty(res) ? null : res;
            }
            catch
            {
                return null;
            }
        }

        private static string TranslateWithMyMemory(string maskedText)
        {
            return TranslateChunked(maskedText, MyMemoryMaxChunkChars, TranslateMyMemoryChunk);
        }

        private static string TranslateMyMemoryChunk(string chunk)
        {
            if (string.IsNullOrEmpty(chunk)) return string.Empty;
            string url = UrlMyMemoryTranslate + Uri.EscapeDataString(chunk);
            string body = TryTranslateHttpGet(url, TranslateTimeoutMs);
            if (string.IsNullOrEmpty(body))
            {
                return null;
            }

            try
            {
                Dictionary<string, object> root = MiniJson.Parse(body) as Dictionary<string, object>;
                if (root == null)
                {
                    return null;
                }
                int status = MiniJson.GetInt(root, "responseStatus", 0);
                if (status != 200)
                {
                    return null;
                }
                Dictionary<string, object> data = MiniJson.GetDict(root, "responseData");
                if (data == null)
                {
                    return null;
                }
                string translated = MiniJson.GetStr(data, "translatedText");
                if (string.IsNullOrEmpty(translated))
                {
                    return null;
                }
                if (translated.IndexOf("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    translated.IndexOf("QUERY LENGTH LIMIT EXCEEDED", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    translated.IndexOf("PLEASE SELECT TWO DISTINCT LANGUAGES", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    translated.IndexOf("INVALID LANGUAGE PAIR", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return null;
                }
                return DecodeBasicHtmlEntities(translated);
            }
            catch
            {
                return null;
            }
        }

        private static string DecodeBasicHtmlEntities(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf('&') < 0)
            {
                return s;
            }

            string decoded = s
                .Replace("&quot;", "\"")
                .Replace("&#39;", "'")
                .Replace("&#x27;", "'")
                .Replace("&apos;", "'")
                .Replace("&lt;", "<")
                .Replace("&gt;", ">")
                .Replace("&nbsp;", " ")
                .Replace("&amp;", "&");

            if (decoded.IndexOf("&#", StringComparison.Ordinal) >= 0)
            {
                decoded = s_htmlNumericEntityRx.Replace(decoded, delegate(Match m)
                {
                    int code;
                    if (!string.IsNullOrEmpty(m.Groups[1].Value))
                    {
                        if (int.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code) && code > 0 && code <= 0xFFFF)
                        {
                            return ((char)code).ToString();
                        }
                    }
                    else if (!string.IsNullOrEmpty(m.Groups[2].Value))
                    {
                        if (int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out code) && code > 0 && code <= 0xFFFF)
                        {
                            return ((char)code).ToString();
                        }
                    }
                    return m.Value;
                });
            }
            return decoded;
        }

        private static string TranslateChunked(string text, int maxChunkChars, Func<string, string> translateChunk)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            if (text.Length <= maxChunkChars)
            {
                return translateChunk(text);
            }

            string normalized = text.Replace("\r\n", "\n").Replace("\r", "\n");
            string[] lines = normalized.Split('\n');
            StringBuilder result = new StringBuilder(text.Length + 32);
            StringBuilder lineBatch = new StringBuilder();

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length > maxChunkChars)
                {
                    if (lineBatch.Length > 0)
                    {
                        string trBatch = translateChunk(lineBatch.ToString());
                        if (string.IsNullOrEmpty(trBatch)) return null;
                        if (result.Length > 0) result.Append('\n');
                        result.Append(trBatch);
                        lineBatch.Length = 0;
                    }

                    string trLine = TranslateLongParagraph(line, maxChunkChars, translateChunk);
                    if (string.IsNullOrEmpty(trLine)) return null;
                    if (result.Length > 0) result.Append('\n');
                    result.Append(trLine);
                }
                else if (lineBatch.Length > 0 && lineBatch.Length + 1 + line.Length > maxChunkChars)
                {
                    string trBatch = translateChunk(lineBatch.ToString());
                    if (string.IsNullOrEmpty(trBatch)) return null;
                    if (result.Length > 0) result.Append('\n');
                    result.Append(trBatch);
                    lineBatch.Length = 0;
                    lineBatch.Append(line);
                }
                else
                {
                    if (lineBatch.Length > 0) lineBatch.Append('\n');
                    lineBatch.Append(line);
                }
            }

            if (lineBatch.Length > 0)
            {
                string trBatch = translateChunk(lineBatch.ToString());
                if (string.IsNullOrEmpty(trBatch)) return null;
                if (result.Length > 0) result.Append('\n');
                result.Append(trBatch);
            }

            return result.ToString();
        }

        private static string TranslateLongParagraph(string paragraph, int maxChunkChars, Func<string, string> translateChunk)
        {
            List<string> chunks = SplitParagraphIntoChunks(paragraph, maxChunkChars);
            StringBuilder sb = new StringBuilder(paragraph.Length + 32);
            for (int i = 0; i < chunks.Count; i++)
            {
                string tr = translateChunk(chunks[i]);
                if (string.IsNullOrEmpty(tr))
                {
                    return null;
                }
                if (sb.Length > 0)
                {
                    sb.Append(' ');
                }
                sb.Append(tr.Trim());
            }
            return sb.ToString();
        }

        private static List<string> SplitParagraphIntoChunks(string paragraph, int maxChunkChars)
        {
            List<string> chunks = new List<string>();
            int pos = 0;
            int len = paragraph.Length;

            while (pos < len)
            {
                while (pos < len && paragraph[pos] == ' ') pos++;
                if (pos >= len) break;

                if (len - pos <= maxChunkChars)
                {
                    chunks.Add(paragraph.Substring(pos).Trim());
                    break;
                }

                int limit = pos + maxChunkChars;
                int splitAt = -1;

                // Prefer sentence boundary (. / ! / ? followed by space)
                for (int i = limit - 1; i > pos + (maxChunkChars / 3); i--)
                {
                    char c = paragraph[i];
                    if ((c == '.' || c == '!' || c == '?') && i + 1 < len && paragraph[i + 1] == ' ')
                    {
                        splitAt = i + 1;
                        break;
                    }
                }

                // Fallback to last whitespace before limit
                if (splitAt < 0)
                {
                    for (int i = limit; i > pos; i--)
                    {
                        if (paragraph[i] == ' ' || paragraph[i] == '\t')
                        {
                            splitAt = i;
                            break;
                        }
                    }
                }

                // Hard fallback if no whitespace exists; avoid splitting inside a [C0] token
                if (splitAt <= pos)
                {
                    splitAt = limit;
                    int openBracket = paragraph.LastIndexOf('[', splitAt - 1);
                    if (openBracket > pos && paragraph.IndexOf(']', openBracket) >= splitAt)
                    {
                        splitAt = openBracket;
                    }
                    if (splitAt <= pos)
                    {
                        splitAt = limit;
                    }
                }

                string piece = paragraph.Substring(pos, splitAt - pos).Trim();
                if (!string.IsNullOrEmpty(piece))
                {
                    chunks.Add(piece);
                }
                pos = splitAt;
            }

            return chunks;
        }

        private static string TryTranslateHttpGet(string url, int timeoutMs)
        {
            Interlocked.Increment(ref s_translationNetworkCalls);
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.UserAgent = TranslateUserAgent;
                req.Accept = "application/json, text/plain, */*";
                req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if ((int)resp.StatusCode != 200)
                    {
                        return null;
                    }
                    using (Stream s = resp.GetResponseStream())
                    using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                    {
                        return sr.ReadToEnd();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static Dictionary<string, string> LoadExistingTranslationCache(string gamePath)
        {
            Dictionary<string, string> merged = new Dictionary<string, string>(StringComparer.Ordinal);
            string cachePath = GetCacheBgDataPath();
            MergeTranslationCacheFromFile(cachePath, merged);

            if (!string.IsNullOrEmpty(gamePath))
            {
                string gameBgPath = BgDataPathFor(gamePath);
                if (!string.Equals(gameBgPath, cachePath, StringComparison.OrdinalIgnoreCase))
                {
                    MergeTranslationCacheFromFile(gameBgPath, merged);
                }
            }

            return merged;
        }

        private static void MergeTranslationCacheFromFile(string path, Dictionary<string, string> target)
        {
            if (string.IsNullOrEmpty(path) || target == null || !File.Exists(path))
            {
                return;
            }

            try
            {
                Dictionary<string, object> root = MiniJson.Parse(File.ReadAllText(path, Encoding.UTF8)) as Dictionary<string, object>;
                Dictionary<string, object> rawCache = MiniJson.GetDict(root, "TranslationCache");
                if (rawCache == null)
                {
                    return;
                }
                foreach (KeyValuePair<string, object> kv in rawCache)
                {
                    string val = kv.Value as string;
                    if (!string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(val))
                    {
                        target[kv.Key] = val;
                    }
                }
            }
            catch
            {
            }
        }

        // ------------------------------------------------------------------ JSON serializer & HTTP

        public static void SaveDatabaseToFile(BgDatabase db, string path)
        {
            if (db == null || string.IsNullOrEmpty(path)) return;
            WriteAtomicText(path, SerializeDatabase(db));
        }

        public static string SerializeDatabase(BgDatabase db)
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
                  .Append(",\"Keywords\":").Append(JsonStr(u.Keywords))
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

            sb.Append("  \"Timewarped\": [\n");
            for (int i = 0; i < db.Timewarped.Count; i++)
            {
                BgTimewarpEntry tw = db.Timewarped[i];
                sb.Append("    {\"CardId\":").Append(JsonStr(tw.CardId))
                  .Append(",\"DbfId\":").Append(tw.DbfId)
                  .Append(",\"NameRu\":").Append(JsonStr(tw.NameRu))
                  .Append(",\"TextRu\":").Append(JsonStr(tw.TextRu))
                  .Append(",\"WarpTier\":").Append(JsonStr(tw.WarpTier))
                  .Append(",\"Turn\":").Append(tw.Turn)
                  .Append(",\"Cost\":").Append(tw.Cost)
                  .Append(",\"CardKind\":").Append(JsonStr(tw.CardKind))
                  .Append(",\"Atk\":").Append(tw.Atk)
                  .Append(",\"Hp\":").Append(tw.Hp)
                  .Append(",\"Races\":");
                AppendIntArray(sb, tw.Races);
                sb.Append(",\"IsNewS15\":").Append(tw.IsNewS15 ? "true" : "false")
                  .Append(",\"Keywords\":").Append(JsonStr(tw.Keywords))
                  .Append(",\"AvgPlacement\":").Append(JsonFloat(tw.AvgPlacement))
                  .Append(",\"DataPoints\":").Append(tw.DataPoints)
                  .Append("}").Append(i + 1 < db.Timewarped.Count ? ",\n" : "\n");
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
            sb.Append("  ],\n");

            sb.Append("  \"TranslationCache\": {\n");
            if (db.TranslationCache != null && db.TranslationCache.Count > 0)
            {
                List<string> keys = new List<string>(db.TranslationCache.Keys);
                keys.Sort(StringComparer.Ordinal);
                for (int i = 0; i < keys.Count; i++)
                {
                    string k = keys[i];
                    string v = db.TranslationCache[k];
                    sb.Append("    ").Append(JsonStr(k)).Append(": ").Append(JsonStr(v))
                      .Append(i + 1 < keys.Count ? ",\n" : "\n");
                }
            }
            sb.Append("  }\n");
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

        private static byte[] TryHttpGetBytes(string url, int timeoutMs, Action<string> log, string label)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;
                req.UserAgent = DefaultUserAgent;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (MemoryStream ms = new MemoryStream())
                {
                    if (s == null)
                    {
                        return null;
                    }
                    s.CopyTo(ms);
                    return ms.ToArray();
                }
            }
            catch (Exception ex)
            {
                if (log != null && !string.IsNullOrEmpty(label))
                {
                    log(Loc.T("Предупреждение (", "Warning (") + label + "): " + ex.Message);
                }
                return null;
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
                req.UserAgent = DefaultUserAgent;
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
                    log(Loc.T("Предупреждение (", "Warning (") + label + "): " + ex.Message);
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

        public static Dictionary<string, object> GetDict(Dictionary<string, object> d, string key)
        {
            if (d == null) return null;
            object v;
            return d.TryGetValue(key, out v) ? (v as Dictionary<string, object>) : null;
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
