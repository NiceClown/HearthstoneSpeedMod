using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace SpeedMod
{
    #region Serializable Models (must mirror BgDataCore in SpeedMod.bgdata.json)

    [Serializable]
    public class BgTribeImpact
    {
        public int Tribe;
        public float Impact;
    }

    [Serializable]
    public class BgCardRef
    {
        public int DbfId;
        public string CardId;
        public string NameRu;
        public int Tier;
        public float AvgPlacement;
    }

    [Serializable]
    public class BgUniqueCardEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public string Kind;
        public int Tier;
        public int Atk;
        public int Hp;
        public List<int> Races = new List<int>();
        public string OwnerHeroCardId;
        public string OwnerHeroNameRu;
        public string TextRu;
        public string Keywords;
        public float AvgPlacement;
    }

    [Serializable]
    public class BgHeroEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public int Armor;
        public int BuddyDbfId;
        public float AvgPlacement;
        public float PickRate;
        public int DataPoints;
        public string Tier;
        public string CurveName;
        public string Tip;
        public List<BgTribeImpact> TribeImpacts = new List<BgTribeImpact>();
    }

    [Serializable]
    public class BgCompEntry
    {
        public int Id;
        public string Name;
        public int Tier;
        public int Difficulty;
        public int PrimaryTribe;
        public float AvgPlacement;
        public List<int> CoreDbfIds = new List<int>();
        public List<int> AddonDbfIds = new List<int>();
        public string Summary;
        public string WhenToCommit;
        public string HowToPlay;
    }

    [Serializable]
    public class BgTimewarpEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public string TextRu;
        public string WarpTier;
        public int Turn;
        public int Cost;
        public string CardKind;
        public int Atk;
        public int Hp;
        public List<int> Races = new List<int>();
        public bool IsNewS15;
        public string Keywords;
        public float AvgPlacement;
        public int DataPoints;
    }

    [Serializable]
    public class BgAnomalyEntry
    {
        public string CardId;
        public int DbfId;
        public string NameRu;
        public string TextRu;
        public string Tip;
    }

    [Serializable]
    public class BgDatabase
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
    }

    [Serializable]
    public class BgMatchRecord
    {
        public string DateUtc;
        public string HeroCardId;
        public string HeroName;
        public int Placement;
        public int Turns;
        public List<int> LobbyTribes = new List<int>();
        public List<string> FinalBoard = new List<string>();
    }

    [Serializable]
    public class BgHistoryData
    {
        public List<BgMatchRecord> Matches = new List<BgMatchRecord>();
    }

    #endregion

    public static class BgDataStore
    {
        private static string s_dataPath;
        private static string s_historyPath;
        private static DateTime s_dataStamp = DateTime.MinValue;

        public static BgDatabase Db;
        public static BgHistoryData History = new BgHistoryData();

        public static readonly Dictionary<string, BgHeroEntry> HeroesByCardId = new Dictionary<string, BgHeroEntry>(StringComparer.OrdinalIgnoreCase);
        public static readonly Dictionary<int, BgHeroEntry> HeroesByDbfId = new Dictionary<int, BgHeroEntry>();
        public static readonly Dictionary<int, BgCardRef> CardRefsByDbfId = new Dictionary<int, BgCardRef>();
        public static readonly Dictionary<string, BgCardRef> CardRefsByCardId = new Dictionary<string, BgCardRef>(StringComparer.OrdinalIgnoreCase);
        public static readonly Dictionary<string, BgTimewarpEntry> TimewarpedByCardId = new Dictionary<string, BgTimewarpEntry>(StringComparer.OrdinalIgnoreCase);
        public static readonly Dictionary<string, BgAnomalyEntry> AnomaliesByCardId = new Dictionary<string, BgAnomalyEntry>(StringComparer.OrdinalIgnoreCase);

        public static void Initialize(string managedDir)
        {
            s_dataPath = Path.Combine(managedDir, "SpeedMod.bgdata.json");
            s_historyPath = Path.Combine(managedDir, "SpeedMod.bghistory.json");
            ReloadIfChanged();
            LoadHistory();
        }

        public static void ReloadIfChanged()
        {
            if (string.IsNullOrEmpty(s_dataPath) || !File.Exists(s_dataPath))
            {
                return;
            }

            try
            {
                DateTime stamp = File.GetLastWriteTimeUtc(s_dataPath);
                if (stamp == s_dataStamp && Db != null)
                {
                    return;
                }
                s_dataStamp = stamp;

                string json = File.ReadAllText(s_dataPath);
                if (string.IsNullOrEmpty(json))
                {
                    return;
                }

                BgDatabase loaded = ParseDatabaseJson(json);
                if (loaded == null)
                {
                    return;
                }

                Db = loaded;
                RebuildIndices();
                Debug.Log("[SpeedMod] BG database loaded: heroes=" + Db.Heroes.Count.ToString(CultureInfo.InvariantCulture) +
                          ", comps=" + Db.Comps.Count.ToString(CultureInfo.InvariantCulture) +
                          ", unique=" + Db.UniqueCards.Count.ToString(CultureInfo.InvariantCulture) +
                          ", timewarped=" + Db.Timewarped.Count.ToString(CultureInfo.InvariantCulture));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SpeedMod] Could not load BG database: " + ex.Message);
            }
        }

        public static BgHeroEntry FindHero(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            BgHeroEntry h;
            if (HeroesByCardId.TryGetValue(cardId, out h))
            {
                return h;
            }
            int skinIdx = cardId.IndexOf("_SKIN_", StringComparison.OrdinalIgnoreCase);
            if (skinIdx > 0)
            {
                string baseId = cardId.Substring(0, skinIdx);
                if (HeroesByCardId.TryGetValue(baseId, out h))
                {
                    return h;
                }
            }
            return null;
        }

        private static void RebuildIndices()
        {
            HeroesByCardId.Clear();
            HeroesByDbfId.Clear();
            CardRefsByDbfId.Clear();
            CardRefsByCardId.Clear();
            TimewarpedByCardId.Clear();
            AnomaliesByCardId.Clear();

            if (Db == null) return;

            for (int i = 0; i < Db.Heroes.Count; i++)
            {
                BgHeroEntry h = Db.Heroes[i];
                if (!string.IsNullOrEmpty(h.CardId)) HeroesByCardId[h.CardId] = h;
                if (h.DbfId > 0) HeroesByDbfId[h.DbfId] = h;
            }
            for (int i = 0; i < Db.CardRefs.Count; i++)
            {
                BgCardRef r = Db.CardRefs[i];
                if (r.DbfId > 0) CardRefsByDbfId[r.DbfId] = r;
                if (!string.IsNullOrEmpty(r.CardId)) CardRefsByCardId[r.CardId] = r;
            }
            for (int i = 0; i < Db.Timewarped.Count; i++)
            {
                BgTimewarpEntry tw = Db.Timewarped[i];
                if (!string.IsNullOrEmpty(tw.CardId)) TimewarpedByCardId[tw.CardId] = tw;
            }
            for (int i = 0; i < Db.Anomalies.Count; i++)
            {
                BgAnomalyEntry an = Db.Anomalies[i];
                if (!string.IsNullOrEmpty(an.CardId)) AnomaliesByCardId[an.CardId] = an;
            }
        }

        public static string ResolveCardName(int dbfId)
        {
            BgCardRef cr;
            if (CardRefsByDbfId.TryGetValue(dbfId, out cr) && !string.IsNullOrEmpty(cr.NameRu))
            {
                return cr.NameRu;
            }
            return "#" + dbfId.ToString(CultureInfo.InvariantCulture);
        }

        public static string ResolveCardNameById(string cardId, string fallback)
        {
            if (string.IsNullOrEmpty(cardId)) return fallback ?? string.Empty;
            BgCardRef cr;
            if (CardRefsByCardId.TryGetValue(cardId, out cr) && !string.IsNullOrEmpty(cr.NameRu))
            {
                return cr.NameRu;
            }
            return !string.IsNullOrEmpty(fallback) ? fallback : cardId;
        }

        public static string GetRaceNameRu(int tagRace)
        {
            switch (tagRace)
            {
                case 11: return ModEntry.Loc("Нежить", "Undead");
                case 14: return ModEntry.Loc("Мурлоки", "Murlocs");
                case 15: return ModEntry.Loc("Демоны", "Demons");
                case 17: return ModEntry.Loc("Механизмы", "Mechs");
                case 18: return ModEntry.Loc("Элементали", "Elementals");
                case 20: return ModEntry.Loc("Звери", "Beasts");
                case 23: return ModEntry.Loc("Пираты", "Pirates");
                case 24: return ModEntry.Loc("Драконы", "Dragons");
                case 26: return ModEntry.Loc("Все", "All");
                case 43: return ModEntry.Loc("Свинобразы", "Quilboar");
                case 92: return ModEntry.Loc("Наги", "Naga");
                case 126: return ModEntry.Loc("Аберрации", "Aberrations");
                case 0: return ModEntry.Loc("Нейтрал", "Neutral");
                default: return "#" + tagRace.ToString(CultureInfo.InvariantCulture);
            }
        }

        public static string GetRaceShortRu(int tagRace)
        {
            switch (tagRace)
            {
                case 11: return ModEntry.Loc("Неж", "Und");
                case 14: return ModEntry.Loc("Мур", "Mrl");
                case 15: return ModEntry.Loc("Дем", "Dem");
                case 17: return ModEntry.Loc("Мех", "Mech");
                case 18: return ModEntry.Loc("Элем", "Elem");
                case 20: return ModEntry.Loc("Звер", "Bst");
                case 23: return ModEntry.Loc("Пир", "Pir");
                case 24: return ModEntry.Loc("Драк", "Drg");
                case 26: return ModEntry.Loc("Все", "All");
                case 43: return ModEntry.Loc("Свин", "Quil");
                case 92: return ModEntry.Loc("Наг", "Naga");
                case 126: return ModEntry.Loc("Абер", "Aber");
                case 0: return ModEntry.Loc("Нейтр", "Neut");
                default: return "#" + tagRace.ToString(CultureInfo.InvariantCulture);
            }
        }

        public static float ComputeAdjustedPlacement(BgHeroEntry hero, List<int> lobbyRaces)
        {
            if (hero == null || hero.AvgPlacement <= 0f) return 0f;
            if (lobbyRaces == null || lobbyRaces.Count == 0 || hero.TribeImpacts == null || hero.TribeImpacts.Count == 0)
            {
                return hero.AvgPlacement;
            }

            float delta = 0f;
            int count = 0;
            for (int i = 0; i < hero.TribeImpacts.Count; i++)
            {
                if (lobbyRaces.Contains(hero.TribeImpacts[i].Tribe))
                {
                    delta += hero.TribeImpacts[i].Impact;
                    count++;
                }
            }

            // Moderate sum of tribe impacts so extreme outliers stay realistic.
            float adj = hero.AvgPlacement + (count > 0 ? (delta * 0.45f) : 0f);
            if (adj < 1.5f) adj = 1.5f;
            if (adj > 7.5f) adj = 7.5f;
            return adj;
        }

        private static void LoadHistory()
        {
            if (string.IsNullOrEmpty(s_historyPath) || !File.Exists(s_historyPath))
            {
                return;
            }

            try
            {
                string json = File.ReadAllText(s_historyPath);
                BgHistoryData loaded = ParseHistoryJson(json);
                if (loaded != null && loaded.Matches != null)
                {
                    History = loaded;
                }
            }
            catch
            {
            }
        }

        public static void RecordMatch(BgMatchRecord rec)
        {
            if (rec == null || rec.Turns < 2 || string.IsNullOrEmpty(s_historyPath))
            {
                return;
            }

            try
            {
                if (History == null) History = new BgHistoryData();
                if (History.Matches == null) History.Matches = new List<BgMatchRecord>();
                History.Matches.Insert(0, rec);
                if (History.Matches.Count > 100)
                {
                    History.Matches.RemoveRange(100, History.Matches.Count - 100);
                }

                string json = SerializeHistoryJson(History);
                File.WriteAllText(s_historyPath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SpeedMod] Could not save BG history: " + ex.Message);
            }
        }

        public static BgDatabase ParseDatabaseJson(string json)
        {
            Dictionary<string, object> root = BgMiniJson.Parse(json) as Dictionary<string, object>;
            if (root == null) return null;

            BgDatabase db = new BgDatabase();
            db.UpdatedUtc = BgMiniJson.GetStr(root, "UpdatedUtc");
            db.Locale = BgMiniJson.GetStr(root, "Locale");
            db.SeasonLabel = BgMiniJson.GetStr(root, "SeasonLabel");

            List<object> heroes = BgMiniJson.GetList(root, "Heroes");
            if (heroes != null)
            {
                for (int i = 0; i < heroes.Count; i++)
                {
                    Dictionary<string, object> d = heroes[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    BgHeroEntry h = new BgHeroEntry();
                    h.CardId = BgMiniJson.GetStr(d, "CardId");
                    h.DbfId = BgMiniJson.GetInt(d, "DbfId", 0);
                    h.NameRu = BgMiniJson.GetStr(d, "NameRu");
                    h.Armor = BgMiniJson.GetInt(d, "Armor", 0);
                    h.BuddyDbfId = BgMiniJson.GetInt(d, "BuddyDbfId", 0);
                    h.AvgPlacement = BgMiniJson.GetFloat(d, "AvgPlacement", 0f);
                    h.PickRate = BgMiniJson.GetFloat(d, "PickRate", 0f);
                    h.DataPoints = BgMiniJson.GetInt(d, "DataPoints", 0);
                    h.Tier = BgMiniJson.GetStr(d, "Tier");
                    h.CurveName = BgMiniJson.GetStr(d, "CurveName");
                    h.Tip = BgMiniJson.GetStr(d, "Tip");
                    List<object> ti = BgMiniJson.GetList(d, "TribeImpacts");
                    if (ti != null)
                    {
                        for (int j = 0; j < ti.Count; j++)
                        {
                            Dictionary<string, object> tid = ti[j] as Dictionary<string, object>;
                            if (tid == null) continue;
                            BgTribeImpact imp = new BgTribeImpact();
                            imp.Tribe = BgMiniJson.GetInt(tid, "Tribe", 0);
                            imp.Impact = BgMiniJson.GetFloat(tid, "Impact", 0f);
                            h.TribeImpacts.Add(imp);
                        }
                    }
                    db.Heroes.Add(h);
                }
            }

            List<object> comps = BgMiniJson.GetList(root, "Comps");
            if (comps != null)
            {
                for (int i = 0; i < comps.Count; i++)
                {
                    Dictionary<string, object> d = comps[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    BgCompEntry c = new BgCompEntry();
                    c.Id = BgMiniJson.GetInt(d, "Id", 0);
                    c.Name = BgMiniJson.GetStr(d, "Name");
                    c.Tier = BgMiniJson.GetInt(d, "Tier", 2);
                    c.Difficulty = BgMiniJson.GetInt(d, "Difficulty", 1);
                    c.PrimaryTribe = BgMiniJson.GetInt(d, "PrimaryTribe", 0);
                    c.AvgPlacement = BgMiniJson.GetFloat(d, "AvgPlacement", 0f);
                    c.CoreDbfIds = ReadIntList(d, "CoreDbfIds");
                    c.AddonDbfIds = ReadIntList(d, "AddonDbfIds");
                    c.Summary = BgMiniJson.GetStr(d, "Summary");
                    c.WhenToCommit = BgMiniJson.GetStr(d, "WhenToCommit");
                    c.HowToPlay = BgMiniJson.GetStr(d, "HowToPlay");
                    db.Comps.Add(c);
                }
            }

            List<object> uniq = BgMiniJson.GetList(root, "UniqueCards");
            if (uniq != null)
            {
                for (int i = 0; i < uniq.Count; i++)
                {
                    Dictionary<string, object> d = uniq[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    BgUniqueCardEntry u = new BgUniqueCardEntry();
                    u.CardId = BgMiniJson.GetStr(d, "CardId");
                    u.DbfId = BgMiniJson.GetInt(d, "DbfId", 0);
                    u.NameRu = BgMiniJson.GetStr(d, "NameRu");
                    u.Kind = BgMiniJson.GetStr(d, "Kind");
                    u.Tier = BgMiniJson.GetInt(d, "Tier", 0);
                    u.Atk = BgMiniJson.GetInt(d, "Atk", 0);
                    u.Hp = BgMiniJson.GetInt(d, "Hp", 0);
                    u.Races = ReadIntList(d, "Races");
                    u.OwnerHeroCardId = BgMiniJson.GetStr(d, "OwnerHeroCardId");
                    u.OwnerHeroNameRu = BgMiniJson.GetStr(d, "OwnerHeroNameRu");
                    u.TextRu = BgMiniJson.GetStr(d, "TextRu");
                    u.Keywords = BgMiniJson.GetStr(d, "Keywords");
                    u.AvgPlacement = BgMiniJson.GetFloat(d, "AvgPlacement", 0f);
                    db.UniqueCards.Add(u);
                }
            }

            List<object> refs = BgMiniJson.GetList(root, "CardRefs");
            if (refs != null)
            {
                for (int i = 0; i < refs.Count; i++)
                {
                    Dictionary<string, object> d = refs[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    BgCardRef r = new BgCardRef();
                    r.DbfId = BgMiniJson.GetInt(d, "DbfId", 0);
                    r.CardId = BgMiniJson.GetStr(d, "CardId");
                    r.NameRu = BgMiniJson.GetStr(d, "NameRu");
                    r.Tier = BgMiniJson.GetInt(d, "Tier", 0);
                    r.AvgPlacement = BgMiniJson.GetFloat(d, "AvgPlacement", 0f);
                    db.CardRefs.Add(r);
                }
            }

            List<object> tws = BgMiniJson.GetList(root, "Timewarped");
            if (tws != null)
            {
                for (int i = 0; i < tws.Count; i++)
                {
                    Dictionary<string, object> d = tws[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    BgTimewarpEntry tw = new BgTimewarpEntry();
                    tw.CardId = BgMiniJson.GetStr(d, "CardId");
                    tw.DbfId = BgMiniJson.GetInt(d, "DbfId", 0);
                    tw.NameRu = BgMiniJson.GetStr(d, "NameRu");
                    tw.TextRu = BgMiniJson.GetStr(d, "TextRu");
                    tw.WarpTier = BgMiniJson.GetStr(d, "WarpTier");
                    tw.Turn = BgMiniJson.GetInt(d, "Turn", 6);
                    tw.Cost = BgMiniJson.GetInt(d, "Cost", 1);
                    tw.CardKind = BgMiniJson.GetStr(d, "CardKind");
                    tw.Atk = BgMiniJson.GetInt(d, "Atk", 0);
                    tw.Hp = BgMiniJson.GetInt(d, "Hp", 0);
                    tw.Races = ReadIntList(d, "Races");
                    tw.IsNewS15 = BgMiniJson.GetBool(d, "IsNewS15");
                    tw.Keywords = BgMiniJson.GetStr(d, "Keywords");
                    tw.AvgPlacement = BgMiniJson.GetFloat(d, "AvgPlacement", 0f);
                    tw.DataPoints = BgMiniJson.GetInt(d, "DataPoints", 0);
                    db.Timewarped.Add(tw);
                }
            }

            List<object> ans = BgMiniJson.GetList(root, "Anomalies");
            if (ans != null)
            {
                for (int i = 0; i < ans.Count; i++)
                {
                    Dictionary<string, object> d = ans[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    BgAnomalyEntry an = new BgAnomalyEntry();
                    an.CardId = BgMiniJson.GetStr(d, "CardId");
                    an.DbfId = BgMiniJson.GetInt(d, "DbfId", 0);
                    an.NameRu = BgMiniJson.GetStr(d, "NameRu");
                    an.TextRu = BgMiniJson.GetStr(d, "TextRu");
                    an.Tip = BgMiniJson.GetStr(d, "Tip");
                    db.Anomalies.Add(an);
                }
            }

            return db;
        }

        public static BgHistoryData ParseHistoryJson(string json)
        {
            BgHistoryData hist = new BgHistoryData();
            Dictionary<string, object> root = BgMiniJson.Parse(json) as Dictionary<string, object>;
            List<object> list = BgMiniJson.GetList(root, "Matches");
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    Dictionary<string, object> d = list[i] as Dictionary<string, object>;
                    if (d == null) continue;
                    BgMatchRecord r = new BgMatchRecord();
                    r.DateUtc = BgMiniJson.GetStr(d, "DateUtc");
                    r.HeroCardId = BgMiniJson.GetStr(d, "HeroCardId");
                    r.HeroName = BgMiniJson.GetStr(d, "HeroName");
                    r.Placement = BgMiniJson.GetInt(d, "Placement", 0);
                    r.Turns = BgMiniJson.GetInt(d, "Turns", 0);
                    r.LobbyTribes = ReadIntList(d, "LobbyTribes");
                    List<object> fb = BgMiniJson.GetList(d, "FinalBoard");
                    if (fb != null)
                    {
                        for (int j = 0; j < fb.Count; j++)
                        {
                            string s = fb[j] as string;
                            if (!string.IsNullOrEmpty(s)) r.FinalBoard.Add(s);
                        }
                    }
                    hist.Matches.Add(r);
                }
            }
            return hist;
        }

        private static string SerializeHistoryJson(BgHistoryData hist)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\n  \"Matches\": [");
            List<BgMatchRecord> list = hist != null && hist.Matches != null ? hist.Matches : new List<BgMatchRecord>();
            for (int i = 0; i < list.Count; i++)
            {
                BgMatchRecord r = list[i];
                if (i > 0) sb.Append(",");
                sb.Append("\n    {\"DateUtc\":").Append(BgMiniJson.Quote(r.DateUtc));
                sb.Append(",\"HeroCardId\":").Append(BgMiniJson.Quote(r.HeroCardId));
                sb.Append(",\"HeroName\":").Append(BgMiniJson.Quote(r.HeroName));
                sb.Append(",\"Placement\":").Append(r.Placement.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"Turns\":").Append(r.Turns.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"LobbyTribes\":[");
                if (r.LobbyTribes != null)
                {
                    for (int t = 0; t < r.LobbyTribes.Count; t++)
                    {
                        if (t > 0) sb.Append(",");
                        sb.Append(r.LobbyTribes[t].ToString(CultureInfo.InvariantCulture));
                    }
                }
                sb.Append("],\"FinalBoard\":[");
                if (r.FinalBoard != null)
                {
                    for (int b = 0; b < r.FinalBoard.Count; b++)
                    {
                        if (b > 0) sb.Append(",");
                        sb.Append(BgMiniJson.Quote(r.FinalBoard[b]));
                    }
                }
                sb.Append("]}");
            }
            sb.Append("\n  ]\n}");
            return sb.ToString();
        }

        private static List<int> ReadIntList(Dictionary<string, object> dict, string key)
        {
            List<int> res = new List<int>();
            List<object> raw = BgMiniJson.GetList(dict, key);
            if (raw != null)
            {
                for (int i = 0; i < raw.Count; i++)
                {
                    res.Add(BgMiniJson.AsInt(raw[i], 0));
                }
            }
            return res;
        }

        public static string FormatWarpTier(BgTimewarpEntry tw)
        {
            if (tw == null) return string.Empty;
            return string.Equals(tw.WarpTier, "Minor", StringComparison.OrdinalIgnoreCase)
                ? ModEntry.Loc("Малая (Х6)", "Minor (T6)")
                : ModEntry.Loc("Ключевая (Х9)", "Major (T9)");
        }

        public static string FormatWarpShort(BgTimewarpEntry tw)
        {
            if (tw == null) return string.Empty;
            string turn = string.Equals(tw.WarpTier, "Minor", StringComparison.OrdinalIgnoreCase)
                ? ModEntry.Loc("Х6", "T6")
                : ModEntry.Loc("Х9", "T9");
            return turn + " · " + tw.Cost.ToString(CultureInfo.InvariantCulture) + ModEntry.Loc(" Хр", " Chr");
        }

        public static string FormatCardKind(string cardKind)
        {
            if (string.Equals(cardKind, "HeroPower", StringComparison.OrdinalIgnoreCase))
            {
                return ModEntry.Loc("2-я сила героя", "2nd Hero Power");
            }
            if (string.Equals(cardKind, "Spell", StringComparison.OrdinalIgnoreCase))
            {
                return ModEntry.Loc("Заклинание", "Spell");
            }
            return ModEntry.Loc("Существо", "Minion");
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
                    labels.Add(ModEntry.Loc("Стойкость", "Resilient"));
                }
                else if (string.Equals(k, "Mission", StringComparison.OrdinalIgnoreCase))
                {
                    labels.Add(ModEntry.Loc("Цель", "Mission"));
                }
                else if (string.Equals(k, "Invocation", StringComparison.OrdinalIgnoreCase))
                {
                    labels.Add(ModEntry.Loc("Воззвание", "Invocation"));
                }
            }
            return string.Join(" · ", labels.ToArray());
        }

        public static string FormatRacesShort(List<int> races)
        {
            if (races == null || races.Count == 0) return string.Empty;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < races.Count; i++)
            {
                if (races[i] <= 0) continue;
                if (sb.Length > 0) sb.Append("/");
                sb.Append(GetRaceShortRu(races[i]));
            }
            return sb.ToString();
        }
    }

    internal static class BgPortraitCache
    {
        private const int MaxEntries = 96;
        private static readonly Dictionary<string, Texture> s_textures = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> s_lruOrder = new List<string>();
        private static readonly List<IDisposable> s_ownedDisposables = new List<IDisposable>();

        private static bool s_resolved;
        private static MethodInfo s_entGetCard;
        private static MethodInfo s_cardGetActor;
        private static MethodInfo s_actorGetPortrait;
        private static MethodInfo s_actorGetStaticPortrait;

        private static MethodInfo s_defLoaderGet;
        private static MethodInfo s_defLoaderGetCardDefStr;
        private static MethodInfo s_dispGetCardDef;
        private static MethodInfo s_cardDefGetPortrait3;
        private static MethodInfo s_cardDefGetPortrait4;
        private static object s_tagPremiumNormal;
        private static PropertyInfo s_assetProp;

        public static void Clear()
        {
            s_textures.Clear();
            s_lruOrder.Clear();
            for (int i = 0; i < s_ownedDisposables.Count; i++)
            {
                try { if (s_ownedDisposables[i] != null) s_ownedDisposables[i].Dispose(); } catch { }
            }
            s_ownedDisposables.Clear();
        }

        public static void CacheFromEntity(string cardId, object entity)
        {
            if (string.IsNullOrEmpty(cardId) || entity == null) return;
            Texture existing;
            if (s_textures.TryGetValue(cardId, out existing) && existing != null) return;

            EnsureReflection();
            if (s_entGetCard == null || s_cardGetActor == null) return;

            try
            {
                object card = s_entGetCard.Invoke(entity, null);
                if (card == null) return;
                object actor = s_cardGetActor.Invoke(card, null);
                if (actor == null) return;

                Texture tex = s_actorGetPortrait != null ? (s_actorGetPortrait.Invoke(actor, null) as Texture) : null;
                if (tex == null && s_actorGetStaticPortrait != null)
                {
                    tex = s_actorGetStaticPortrait.Invoke(actor, null) as Texture;
                }
                if (tex != null)
                {
                    StoreTexture(cardId, tex);
                }
            }
            catch
            {
            }
        }

        public static Texture GetTexture(string cardId)
        {
            if (string.IsNullOrEmpty(cardId)) return null;
            Texture existing;
            if (s_textures.TryGetValue(cardId, out existing) && existing != null)
            {
                return existing;
            }

            EnsureReflection();
            if (s_defLoaderGet == null || s_defLoaderGetCardDefStr == null || s_dispGetCardDef == null ||
                (s_cardDefGetPortrait4 == null && s_cardDefGetPortrait3 == null))
            {
                return null;
            }

            try
            {
                object loader = s_defLoaderGet.Invoke(null, null);
                if (loader == null) return null;
                object dispDef = s_defLoaderGetCardDefStr.Invoke(loader, new object[] { cardId });
                if (dispDef == null) return null;

                if (dispDef is IDisposable) TrackDisposable((IDisposable)dispDef);
                object cardDef = s_dispGetCardDef.Invoke(dispDef, null);
                if (cardDef == null)
                {
                    if (s_textures.Count < MaxEntries) StoreTexture(cardId, null);
                    return null;
                }

                object assetHandle = s_cardDefGetPortrait4 != null
                    ? s_cardDefGetPortrait4.Invoke(cardDef, new object[] { s_tagPremiumNormal, 0, true, false })
                    : s_cardDefGetPortrait3.Invoke(cardDef, new object[] { s_tagPremiumNormal, false, false });
                if (assetHandle == null)
                {
                    StoreTexture(cardId, null);
                    return null;
                }

                if (assetHandle is IDisposable) TrackDisposable((IDisposable)assetHandle);
                if (s_assetProp == null)
                {
                    s_assetProp = assetHandle.GetType().GetProperty("Asset", BindingFlags.Public | BindingFlags.Instance);
                }
                Texture tex = s_assetProp != null ? (s_assetProp.GetValue(assetHandle, null) as Texture) : null;
                StoreTexture(cardId, tex);
                return tex;
            }
            catch
            {
                StoreTexture(cardId, null);
                return null;
            }
        }

        private static void StoreTexture(string cardId, Texture tex)
        {
            if (s_textures.Count >= MaxEntries && !s_textures.ContainsKey(cardId) && s_lruOrder.Count > 0)
            {
                string oldest = s_lruOrder[0];
                s_lruOrder.RemoveAt(0);
                s_textures.Remove(oldest);
            }
            s_textures[cardId] = tex;
            if (!s_lruOrder.Contains(cardId)) s_lruOrder.Add(cardId);
        }

        private static void TrackDisposable(IDisposable d)
        {
            if (d == null) return;
            s_ownedDisposables.Add(d);
            if (s_ownedDisposables.Count > MaxEntries * 2)
            {
                IDisposable old = s_ownedDisposables[0];
                s_ownedDisposables.RemoveAt(0);
                try { if (old != null) old.Dispose(); } catch { }
            }
        }

        private static void EnsureReflection()
        {
            if (s_resolved) return;
            s_resolved = true;

            Type ent = FindType("Entity");
            if (ent != null) s_entGetCard = ent.GetMethod("GetCard", Type.EmptyTypes);

            Type card = FindType("Card");
            if (card != null) s_cardGetActor = card.GetMethod("GetActor", Type.EmptyTypes);

            Type actor = FindType("Actor");
            if (actor != null)
            {
                s_actorGetPortrait = actor.GetMethod("GetPortraitTexture", Type.EmptyTypes);
                s_actorGetStaticPortrait = actor.GetMethod("GetStaticPortraitTexture", Type.EmptyTypes);
            }

            Type dl = FindType("DefLoader");
            if (dl != null)
            {
                s_defLoaderGet = dl.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                s_defLoaderGetCardDefStr = dl.GetMethod("GetCardDef", new Type[] { typeof(string) });
                Type dispType = dl.GetNestedType("DisposableCardDef", BindingFlags.Public | BindingFlags.NonPublic);
                if (dispType != null)
                {
                    s_dispGetCardDef = dispType.GetMethod("get_CardDef", Type.EmptyTypes);
                }
            }

            Type cdef = FindType("CardDef");
            if (cdef != null)
            {
                MethodInfo[] methods = cdef.GetMethods(BindingFlags.Public | BindingFlags.Instance);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo m = methods[i];
                    if (m.Name != "GetPortraitTexture") continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 4 && ps[1].ParameterType == typeof(int) && ps[2].ParameterType == typeof(bool) && ps[3].ParameterType == typeof(bool))
                    {
                        s_cardDefGetPortrait4 = m;
                        if (s_tagPremiumNormal == null)
                        {
                            s_tagPremiumNormal = ps[0].ParameterType.IsEnum ? Enum.ToObject(ps[0].ParameterType, 0) : (object)0;
                        }
                    }
                    else if (ps.Length == 3 && ps[1].ParameterType == typeof(bool) && ps[2].ParameterType == typeof(bool))
                    {
                        s_cardDefGetPortrait3 = m;
                        if (s_tagPremiumNormal == null)
                        {
                            s_tagPremiumNormal = ps[0].ParameterType.IsEnum ? Enum.ToObject(ps[0].ParameterType, 0) : (object)0;
                        }
                    }
                }
            }
        }

        private static Type FindType(string name)
        {
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < asms.Length; i++)
            {
                Type t = asms[i].GetType(name);
                if (t != null) return t;
            }
            return null;
        }
    }

    public sealed class BgOpponentMinion
    {
        public int EntityId;
        public string CardId;
        public string NameRu;
        public int Atk;
        public int Hp;
        public bool Golden;
        public string Keywords;
    }

    public sealed class BgOpponentBoardSnapshot
    {
        public int PlayerId;
        public int TurnSeen;
        public List<BgOpponentMinion> Minions = new List<BgOpponentMinion>();
    }

    public sealed class BgLastCombatResult
    {
        public int OpponentPlayerId;
        public string OpponentHeroCardId;
        public int Turn;
        public int Outcome; // 1=Win, -1=Loss, 0=Draw
        public int Damage;
    }

    public sealed class BgOpponentInfo
    {
        public int PlayerId;
        public int Place;
        public int TechLevel;
        public int Triples;
        public int Hp;
        public int Armor;
        public string HeroCardId;
        public string HeroNameRu;
        public bool IsNextOpponent;
        public bool IsLocalPlayer;
        public float TileScreenX;
        public float TileScreenY;
        public bool HasTileScreenPos;
    }

    public static class BgGameTracker
    {
        public static bool InBgMatch;
        public static int Turn;
        public static bool InCombat;
        public static bool InShop;
        public static bool InHeroPick;
        public static bool IsGameOver;
        public static int LocalPlayerId;
        public static string LocalHeroCardId;
        public static string LocalHeroNameRu;
        public static int LocalPlace;
        public static string AnomalyCardId;
        public static bool HeroBannerDismissed;
        public static int HoveredPlayerId;
        public static BgLastCombatResult LastCombat;

        public static readonly List<int> LobbyRaces = new List<int>();
        public static readonly List<string> OfferedHeroCardIds = new List<string>();
        public static readonly Dictionary<string, string> OfferedHeroFallbackNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public static readonly HashSet<string> OfferedHeroLockedCardIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public static readonly List<string> LobbyHeroCardIds = new List<string>();
        public static readonly List<string> OwnedCardIds = new List<string>();
        public static readonly List<string> ActiveTimewarpCardIds = new List<string>();
        public static readonly List<BgOpponentInfo> Players = new List<BgOpponentInfo>();
        public static readonly Dictionary<int, BgOpponentBoardSnapshot> OpponentBoards = new Dictionary<int, BgOpponentBoardSnapshot>();
        public static readonly List<string> LastKnownLocalBoard = new List<string>();

        private static float s_reconnectGraceUntil;
        private static float s_autoSpeedReconnectUntil;
        private static string s_savedLocalHero;
        private static readonly List<string> s_savedLobbyHeroes = new List<string>();
        private static readonly Dictionary<int, BgOpponentBoardSnapshot> s_savedBoards = new Dictionary<int, BgOpponentBoardSnapshot>();
        private static BgLastCombatResult s_savedLastCombat;
        private static bool s_reconnectRestoreAttempted;

        private static bool s_wasInCombat;
        private static int s_preCombatLocalTotal = -1;
        private static int s_preCombatOppId;
        private static string s_preCombatOppHeroCardId;
        private static int s_preCombatOppTotal = -1;
        private static int s_lastCombatTrackedTurn = -1;

        private static bool s_typesResolved;
        private static MethodInfo s_gameMgrGet;
        private static MethodInfo s_isBg;

        private static MethodInfo s_gameStateGet;
        private static MethodInfo s_getTurn;
        private static MethodInfo s_getGameEntity;
        private static MethodInfo s_getRaces;
        private static MethodInfo s_getAnomaly;
        private static MethodInfo s_getLocalPlayerId;
        private static MethodInfo s_getOpposingSidePlayer;
        private static MethodInfo s_getEntityMap;
        private static MethodInfo s_getFriendlyChoices;
        private static MethodInfo s_getEntityById;
        private static MethodInfo s_isMulliganPhase;
        private static MethodInfo s_isGameOverNowOrPending;
        private static MethodInfo s_sceneMgrGet;
        private static MethodInfo s_sceneMgrGetMode;

        private static MethodInfo s_playerGetHero;
        private static MethodInfo s_playerGetHeroCard;
        private static MethodInfo s_playerGetBattlefieldZone;
        private static MethodInfo s_zoneGetCards;

        private static MethodInfo s_mmGet;
        private static MethodInfo s_mmIsActive;
        private static MethodInfo s_mmGetStartingCards;
        private static MethodInfo s_cardGetEntity;
        private static MethodInfo s_cardIsShown;
        private static MethodInfo s_cardGetZone;
        private static PropertyInfo s_ecEntitiesProp;

        private static MethodInfo s_isInCombat;
        private static MethodInfo s_isInShop;
        private static MethodInfo s_entGetTagInt;

        private static MethodInfo s_plmGet;
        private static MethodInfo s_plmGetAllTiles;
        private static MethodInfo s_plmIsMousedOver;
        private static MethodInfo s_plmGetCombatHist;
        private static FieldInfo s_plmMousedOverTileField;
        private static MethodInfo s_plcGetEntity;
        private static MethodInfo s_plcGetNextOpp;
        private static MethodInfo s_plcGetHeroName;
        private static MethodInfo s_plcIsMousedOver;
        private static FieldInfo s_rciOwnerId;
        private static FieldInfo s_rciOpponentId;
        private static FieldInfo s_rciDamageTarget;
        private static FieldInfo s_rciDamage;

        private static MethodInfo s_eGetEntityId;
        private static MethodInfo s_eGetCardId;
        private static MethodInfo s_eGetName;
        private static MethodInfo s_eGetTag;
        private static MethodInfo s_eGetAtk;
        private static MethodInfo s_eGetHp;
        private static MethodInfo s_eGetRealTimeAtk;
        private static FieldInfo s_eRealTimeHealthField;
        private static MethodInfo s_eGetArmor;
        private static MethodInfo s_eGetDamage;
        private static MethodInfo s_eGetZone;
        private static MethodInfo s_eGetZonePos;
        private static MethodInfo s_eGetControllerId;
        private static MethodInfo s_eIsHero;
        private static MethodInfo s_eIsMinion;
        private static MethodInfo s_eIsControlledByLocal;
        private static MethodInfo s_eIsControlledByOpposing;

        private static bool s_matchRecorded;
        private static int s_maxTurnSeen;
        private static bool s_trackerErrorLogged;

        public static bool IsInAutoSpeedReconnectGrace
        {
            get { return Time.realtimeSinceStartup < s_autoSpeedReconnectUntil; }
        }

        public static void NotifyReconnectRequested()
        {
            float now = Time.realtimeSinceStartup;
            s_reconnectGraceUntil = now + 90f;
            s_autoSpeedReconnectUntil = now + 12f;
            SaveReconnectSnapshot();
        }

        private static void SaveReconnectSnapshot()
        {
            if (OpponentBoards.Count == 0 && LastCombat == null)
            {
                return;
            }

            s_savedLocalHero = LocalHeroCardId;
            s_savedLobbyHeroes.Clear();
            s_savedLobbyHeroes.AddRange(LobbyHeroCardIds);

            s_savedBoards.Clear();
            foreach (KeyValuePair<int, BgOpponentBoardSnapshot> kv in OpponentBoards)
            {
                BgOpponentBoardSnapshot copy = new BgOpponentBoardSnapshot();
                copy.PlayerId = kv.Value.PlayerId;
                copy.TurnSeen = kv.Value.TurnSeen;
                for (int i = 0; i < kv.Value.Minions.Count; i++)
                {
                    BgOpponentMinion m = kv.Value.Minions[i];
                    BgOpponentMinion mc = new BgOpponentMinion();
                    mc.EntityId = m.EntityId;
                    mc.CardId = m.CardId;
                    mc.NameRu = m.NameRu;
                    mc.Atk = m.Atk;
                    mc.Hp = m.Hp;
                    mc.Golden = m.Golden;
                    mc.Keywords = m.Keywords;
                    copy.Minions.Add(mc);
                }
                s_savedBoards[kv.Key] = copy;
            }

            if (LastCombat != null)
            {
                s_savedLastCombat = new BgLastCombatResult();
                s_savedLastCombat.OpponentPlayerId = LastCombat.OpponentPlayerId;
                s_savedLastCombat.OpponentHeroCardId = LastCombat.OpponentHeroCardId;
                s_savedLastCombat.Turn = LastCombat.Turn;
                s_savedLastCombat.Outcome = LastCombat.Outcome;
                s_savedLastCombat.Damage = LastCombat.Damage;
            }
        }

        private static void TryRestoreReconnectSnapshot()
        {
            if (s_reconnectRestoreAttempted || s_savedBoards.Count == 0 && s_savedLastCombat == null)
            {
                return;
            }

            if (LocalPlayerId <= 0 || string.IsNullOrEmpty(LocalHeroCardId) || Players.Count < 2)
            {
                return;
            }

            bool grace = Time.realtimeSinceStartup <= s_reconnectGraceUntil;
            if (!grace && Turn <= 1)
            {
                s_reconnectRestoreAttempted = true;
                s_savedBoards.Clear();
                s_savedLastCombat = null;
                s_savedLobbyHeroes.Clear();
                return;
            }

            if (Turn < 2 && !grace)
            {
                return;
            }

            int overlap = 0;
            for (int i = 0; i < LobbyHeroCardIds.Count; i++)
            {
                if (s_savedLobbyHeroes.Contains(LobbyHeroCardIds[i]))
                {
                    overlap++;
                }
            }

            bool sameHero = string.Equals(LocalHeroCardId, s_savedLocalHero, StringComparison.OrdinalIgnoreCase);
            s_reconnectRestoreAttempted = true;
            if (sameHero && (overlap >= 2 || grace))
            {
                foreach (KeyValuePair<int, BgOpponentBoardSnapshot> kv in s_savedBoards)
                {
                    if (!OpponentBoards.ContainsKey(kv.Key))
                    {
                        OpponentBoards[kv.Key] = kv.Value;
                    }
                }
                if (LastCombat == null && s_savedLastCombat != null)
                {
                    LastCombat = s_savedLastCombat;
                }
                Debug.Log("[SpeedMod] Restored " + OpponentBoards.Count.ToString(CultureInfo.InvariantCulture) + " opponent boards after reconnect.");
            }
        }

        public static void Update()
        {
            try
            {
                if (!s_typesResolved)
                {
                    ResolveReflection();
                }
                if (s_gameMgrGet == null || s_isBg == null)
                {
                    return;
                }

                object gm = s_gameMgrGet.Invoke(null, null);
                bool inBg = gm != null && (bool)s_isBg.Invoke(gm, null);

                if (!inBg)
                {
                    if (InBgMatch)
                    {
                        SaveReconnectSnapshot();
                        FinalizeMatchIfNeeded();
                        ResetMatchState();
                    }
                    InBgMatch = false;
                    InCombat = false;
                    InShop = false;
                    InHeroPick = false;
                    IsGameOver = false;
                    if (IsInNonGameplayScene())
                    {
                        s_autoSpeedReconnectUntil = 0f;
                    }
                    return;
                }

                object gs = s_gameStateGet != null ? s_gameStateGet.Invoke(null, null) : null;
                if (gs == null)
                {
                    if (IsInNonGameplayScene())
                    {
                        s_autoSpeedReconnectUntil = 0f;
                    }
                    return;
                }

                if (!InBgMatch)
                {
                    ResetMatchState();
                    InBgMatch = true;
                }

                IsGameOver = s_isGameOverNowOrPending != null && SafeBool(s_isGameOverNowOrPending, gs);
                if (IsGameOver)
                {
                    s_autoSpeedReconnectUntil = 0f;
                }

                int rawTurn = s_getTurn != null ? Convert.ToInt32(s_getTurn.Invoke(gs, null)) : 0;
                Turn = rawTurn > 0 ? ((rawTurn + 1) / 2) : 0;
                if (Turn > s_maxTurnSeen) s_maxTurnSeen = Turn;

                LocalPlayerId = s_getLocalPlayerId != null ? Convert.ToInt32(s_getLocalPlayerId.Invoke(gs, null)) : 0;

                object ge = s_getGameEntity != null ? s_getGameEntity.Invoke(gs, null) : null;
                if (ge != null)
                {
                    InCombat = s_isInCombat != null && (bool)s_isInCombat.Invoke(ge, null);
                    InShop = s_isInShop != null && (bool)s_isInShop.Invoke(ge, null);
                }

                if (s_getAnomaly != null)
                {
                    string anom = s_getAnomaly.Invoke(gs, null) as string;
                    if (!string.IsNullOrEmpty(anom))
                    {
                        AnomalyCardId = anom;
                    }
                }

                if (LobbyRaces.Count == 0 && s_getRaces != null)
                {
                    IEnumerable racesEnum = s_getRaces.Invoke(gs, null) as IEnumerable;
                    if (racesEnum != null)
                    {
                        foreach (object r in racesEnum)
                        {
                            int rv = Convert.ToInt32(r);
                            if (rv > 0 && !LobbyRaces.Contains(rv))
                            {
                                LobbyRaces.Add(rv);
                            }
                        }
                    }
                }

                UpdateLeaderboardTiles();
                ScanEntities(gs, ge);
                InHeroPick = OfferedHeroCardIds.Count > 0 || (gs != null && s_gsIsMulliganPhaseCheck(gs) && !InCombat);
                if (IsGameOver || (InBgMatch && (InShop || InCombat || InHeroPick)))
                {
                    s_autoSpeedReconnectUntil = 0f;
                }
                TryRestoreReconnectSnapshot();
                UpdateLastCombatResult();
            }
            catch (Exception ex)
            {
                if (!s_trackerErrorLogged)
                {
                    s_trackerErrorLogged = true;
                    Debug.LogWarning("[SpeedMod] BgGameTracker error: " + ex.Message);
                }
            }
        }

        private static void UpdateLeaderboardTiles()
        {
            if (s_plmGet == null || s_plmGetAllTiles == null) return;
            object plm = s_plmGet.Invoke(null, null);
            if (plm == null) return;

            IEnumerable tiles = s_plmGetAllTiles.Invoke(plm, null) as IEnumerable;
            if (tiles == null) return;

            Players.Clear();
            LobbyHeroCardIds.Clear();

            Camera cam = null;
            try { cam = Camera.main; } catch { }

            foreach (object tile in tiles)
            {
                if (tile == null) continue;
                object ent = s_plcGetEntity != null ? s_plcGetEntity.Invoke(tile, null) : null;
                if (ent == null) continue;

                BgOpponentInfo info = new BgOpponentInfo();
                info.HeroCardId = SafeStr(s_eGetCardId, ent);
                string rawName = s_plcGetHeroName != null ? SafeStr(s_plcGetHeroName, tile) : SafeStr(s_eGetName, ent);
                info.HeroNameRu = BgDataStore.ResolveCardNameById(info.HeroCardId, rawName);
                int pid = GetEntityTag(ent, 30);           // GAME_TAG.PLAYER_ID
                if (pid <= 0) pid = SafeInt(s_eGetControllerId, ent);
                info.PlayerId = pid;
                info.Place = GetEntityTag(ent, 1373);       // PLAYER_LEADERBOARD_PLACE
                info.TechLevel = GetEntityTag(ent, 1377);   // PLAYER_TECH_LEVEL
                info.Triples = GetEntityTag(ent, 1447);     // PLAYER_TRIPLES
                int maxHp = SafeInt(s_eGetHp, ent);
                int dmg = SafeInt(s_eGetDamage, ent);
                info.Hp = Math.Max(0, maxHp - dmg);
                info.Armor = SafeInt(s_eGetArmor, ent);
                info.IsNextOpponent = s_plcGetNextOpp != null && (bool)s_plcGetNextOpp.Invoke(tile, null);
                info.IsLocalPlayer = (info.PlayerId != 0 && info.PlayerId == LocalPlayerId) || SafeBool(s_eIsControlledByLocal, ent);

                try
                {
                    Component comp = tile as Component;
                    if (cam != null && comp != null)
                    {
                        Vector3 sp = cam.WorldToScreenPoint(comp.transform.position);
                        if (sp.z > 0f)
                        {
                            float sy = Screen.height - sp.y;
                            if (sp.x > 0f && sp.x < Screen.width && sy > 0f && sy < Screen.height)
                            {
                                info.TileScreenX = sp.x;
                                info.TileScreenY = sy;
                                info.HasTileScreenPos = true;
                            }
                        }
                    }
                }
                catch
                {
                }

                if (info.IsLocalPlayer)
                {
                    if (!string.IsNullOrEmpty(info.HeroCardId)) LocalHeroCardId = info.HeroCardId;
                    if (!string.IsNullOrEmpty(info.HeroNameRu)) LocalHeroNameRu = info.HeroNameRu;
                    if (info.Place > 0) LocalPlace = info.Place;
                }

                if (!string.IsNullOrEmpty(info.HeroCardId) && !LobbyHeroCardIds.Contains(info.HeroCardId))
                {
                    LobbyHeroCardIds.Add(info.HeroCardId);
                }

                Players.Add(info);
            }

            Players.Sort(delegate(BgOpponentInfo a, BgOpponentInfo b)
            {
                int ap = a.Place > 0 ? a.Place : 99;
                int bp = b.Place > 0 ? b.Place : 99;
                return ap.CompareTo(bp);
            });
        }

        private static BgOpponentInfo FindPlayerById(int pid)
        {
            if (pid <= 0) return null;
            for (int i = 0; i < Players.Count; i++)
            {
                if (Players[i].PlayerId == pid) return Players[i];
            }
            return null;
        }

        private static void UpdateLastCombatResult()
        {
            if (InCombat && !InShop)
            {
                if (!s_wasInCombat)
                {
                    s_wasInCombat = true;
                    BgOpponentInfo localInfo = FindPlayerById(LocalPlayerId);
                    s_preCombatLocalTotal = localInfo != null ? (localInfo.Hp + localInfo.Armor) : -1;
                    s_preCombatOppId = 0;
                    s_preCombatOppHeroCardId = null;
                    s_preCombatOppTotal = -1;
                    for (int i = 0; i < Players.Count; i++)
                    {
                        if (!Players[i].IsLocalPlayer && Players[i].IsNextOpponent)
                        {
                            s_preCombatOppId = Players[i].PlayerId;
                            s_preCombatOppHeroCardId = Players[i].HeroCardId;
                            s_preCombatOppTotal = Players[i].Hp + Players[i].Armor;
                            break;
                        }
                    }
                }
                return;
            }

            // Read latest RecentCombatInfo from PlayerLeaderboardManager first, fallback to HP delta.
            if (s_wasInCombat || (InShop && Turn >= 2 && s_lastCombatTrackedTurn < Turn))
            {
                bool capturedFromPlm = TryReadLastCombatFromLeaderboard();
                if (!capturedFromPlm && s_wasInCombat && s_preCombatOppId > 0)
                {
                    BgOpponentInfo localAfter = FindPlayerById(LocalPlayerId);
                    BgOpponentInfo oppAfter = FindPlayerById(s_preCombatOppId);
                    if (localAfter != null && oppAfter != null && s_preCombatLocalTotal >= 0 && s_preCombatOppTotal >= 0)
                    {
                        int localLoss = Math.Max(0, s_preCombatLocalTotal - (localAfter.Hp + localAfter.Armor));
                        int oppLoss = Math.Max(0, s_preCombatOppTotal - (oppAfter.Hp + oppAfter.Armor));
                        BgLastCombatResult res = new BgLastCombatResult();
                        res.OpponentPlayerId = s_preCombatOppId;
                        res.OpponentHeroCardId = !string.IsNullOrEmpty(oppAfter.HeroCardId) ? oppAfter.HeroCardId : s_preCombatOppHeroCardId;
                        res.Turn = Turn;
                        if (oppLoss > 0 && localLoss == 0)
                        {
                            res.Outcome = 1;
                            res.Damage = oppLoss;
                        }
                        else if (localLoss > 0 && oppLoss == 0)
                        {
                            res.Outcome = -1;
                            res.Damage = localLoss;
                        }
                        else if (oppLoss > localLoss)
                        {
                            res.Outcome = 1;
                            res.Damage = oppLoss;
                        }
                        else if (localLoss > oppLoss)
                        {
                            res.Outcome = -1;
                            res.Damage = localLoss;
                        }
                        else
                        {
                            res.Outcome = 0;
                            res.Damage = 0;
                        }
                        LastCombat = res;
                        s_lastCombatTrackedTurn = Turn;
                    }
                }
                s_wasInCombat = false;
            }
        }

        private static bool TryReadLastCombatFromLeaderboard()
        {
            if (s_plmGet == null || s_plmGetCombatHist == null || s_rciOpponentId == null || LocalPlayerId <= 0)
            {
                return false;
            }

            try
            {
                object plm = s_plmGet.Invoke(null, null);
                if (plm == null) return false;
                IList list = s_plmGetCombatHist.Invoke(plm, new object[] { LocalPlayerId }) as IList;
                if (list == null || list.Count == 0) return false;

                object last = list[list.Count - 1];
                if (last == null) return false;

                int ownerId = Convert.ToInt32(s_rciOwnerId.GetValue(last));
                int oppId = Convert.ToInt32(s_rciOpponentId.GetValue(last));
                int dmgTarget = s_rciDamageTarget != null ? Convert.ToInt32(s_rciDamageTarget.GetValue(last)) : 0;
                int dmg = s_rciDamage != null ? Convert.ToInt32(s_rciDamage.GetValue(last)) : 0;
                if (oppId <= 0) return false;

                BgLastCombatResult res = new BgLastCombatResult();
                res.OpponentPlayerId = oppId;
                BgOpponentInfo opp = FindPlayerById(oppId);
                res.OpponentHeroCardId = opp != null ? opp.HeroCardId : null;
                res.Turn = Turn;
                res.Damage = Math.Max(0, dmg);
                if (res.Damage == 0)
                {
                    res.Outcome = 0;
                }
                else if (dmgTarget == oppId)
                {
                    res.Outcome = 1;
                }
                else if (dmgTarget == ownerId || dmgTarget == LocalPlayerId)
                {
                    res.Outcome = -1;
                }
                else
                {
                    res.Outcome = 0;
                }
                LastCombat = res;
                s_lastCombatTrackedTurn = Turn;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void ScanEntities(object gs, object ge)
        {
            if (s_getEntityMap == null) return;
            object map = s_getEntityMap.Invoke(gs, null);
            if (map == null) return;

            PropertyInfo valProp = map.GetType().GetProperty("Values");
            IEnumerable values = valProp != null ? (valProp.GetValue(map, null) as IEnumerable) : null;
            if (values == null) return;

            OfferedHeroCardIds.Clear();
            OfferedHeroFallbackNames.Clear();
            OfferedHeroLockedCardIds.Clear();
            OwnedCardIds.Clear();
            ActiveTimewarpCardIds.Clear();

            List<object> localBoardEntities = new List<object>();
            List<object> enemyBoardEntities = new List<object>();
            object enemyCombatHeroEnt = null;
            string enemyCombatHeroCardId = null;

            foreach (object ent in values)
            {
                if (ent == null) continue;
                string cid = SafeStr(s_eGetCardId, ent);
                if (string.IsNullOrEmpty(cid)) continue;

                int zone = GetEntityZone(ent);
                bool isLocal = SafeBool(s_eIsControlledByLocal, ent);
                bool isHero = SafeBool(s_eIsHero, ent);
                bool isMinion = SafeBool(s_eIsMinion, ent);

                if (isLocal)
                {
                    if ((zone == 1 || zone == 3) && !OwnedCardIds.Contains(cid))
                    {
                        OwnedCardIds.Add(cid);
                    }
                    if (zone == 1 && isMinion && InShop)
                    {
                        localBoardEntities.Add(ent);
                    }
                    if (isHero && string.IsNullOrEmpty(LocalHeroCardId))
                    {
                        LocalHeroCardId = cid;
                        LocalHeroNameRu = BgDataStore.ResolveCardNameById(cid, SafeStr(s_eGetName, ent));
                    }
                }

                // Timewarped Tavern cards (owned on board/hand, or currently offered in Timewarped shop)
                if (BgDataStore.TimewarpedByCardId.ContainsKey(cid) &&
                    ((isLocal && (zone == 1 || zone == 3)) || (InShop && !InCombat && (zone == 1 || zone == 3))))
                {
                    if (!ActiveTimewarpCardIds.Contains(cid))
                    {
                        ActiveTimewarpCardIds.Add(cid);
                    }
                }
            }

            if (InCombat && !InShop && s_getOpposingSidePlayer != null)
            {
                object oppPlayer = s_getOpposingSidePlayer.Invoke(gs, null);
                if (oppPlayer != null)
                {
                    if (s_playerGetHero != null)
                    {
                        object heroEnt = s_playerGetHero.Invoke(oppPlayer, null);
                        object heroCard = s_playerGetHeroCard != null ? s_playerGetHeroCard.Invoke(oppPlayer, null) : null;
                        if (heroEnt != null &&
                            (s_playerGetHeroCard == null || (heroCard != null && (s_cardIsShown == null || SafeBool(s_cardIsShown, heroCard)))))
                        {
                            string heroCid = SafeStr(s_eGetCardId, heroEnt);
                            if (!string.IsNullOrEmpty(heroCid))
                            {
                                enemyCombatHeroEnt = heroEnt;
                                enemyCombatHeroCardId = heroCid;
                            }
                        }
                    }

                    if (enemyCombatHeroEnt != null &&
                        s_playerGetBattlefieldZone != null &&
                        s_zoneGetCards != null &&
                        s_cardGetEntity != null)
                    {
                        object oppZone = s_playerGetBattlefieldZone.Invoke(oppPlayer, null);
                        if (oppZone != null)
                        {
                            IEnumerable cards = s_zoneGetCards.Invoke(oppZone, null) as IEnumerable;
                            if (cards != null)
                            {
                                foreach (object card in cards)
                                {
                                    if (card == null) continue;
                                    if (s_cardIsShown != null && !SafeBool(s_cardIsShown, card)) continue;
                                    if (s_cardGetZone != null && !ReferenceEquals(s_cardGetZone.Invoke(card, null), oppZone)) continue;
                                    object ent = s_cardGetEntity.Invoke(card, null);
                                    if (ent == null) continue;
                                    if (!SafeBool(s_eIsMinion, ent)) continue;
                                    if (!SafeBool(s_eIsControlledByOpposing, ent)) continue;
                                    if (GetEntityZone(ent) != 1) continue;
                                    if (string.IsNullOrEmpty(SafeStr(s_eGetCardId, ent))) continue;
                                    enemyBoardEntities.Add(ent);
                                }
                            }
                        }
                    }
                }
            }

            List<object> offeredHeroEntities = CollectLocalOfferedHeroEntities(gs, values);
            if (offeredHeroEntities.Count > 0)
            {
                bool hasPositiveZonePos = false;
                for (int i = 0; i < offeredHeroEntities.Count; i++)
                {
                    if (SafeInt(s_eGetZonePos, offeredHeroEntities[i]) > 0)
                    {
                        hasPositiveZonePos = true;
                        break;
                    }
                }
                if (hasPositiveZonePos)
                {
                    offeredHeroEntities.Sort(CompareByZonePos);
                }

                for (int i = 0; i < offeredHeroEntities.Count; i++)
                {
                    object ent = offeredHeroEntities[i];
                    string cid = SafeStr(s_eGetCardId, ent);
                    if (string.IsNullOrEmpty(cid) || OfferedHeroCardIds.Contains(cid)) continue;
                    OfferedHeroCardIds.Add(cid);
                    string rawName = SafeStr(s_eGetName, ent);
                    if (!string.IsNullOrEmpty(rawName))
                    {
                        OfferedHeroFallbackNames[cid] = rawName;
                    }
                    if (GetEntityTag(ent, 3877) == 1) // BACON_LOCKED_MULLIGAN_HERO
                    {
                        OfferedHeroLockedCardIds.Add(cid);
                    }
                }
            }

            if (localBoardEntities.Count > 0)
            {
                localBoardEntities.Sort(CompareByZonePos);
                LastKnownLocalBoard.Clear();
                for (int i = 0; i < localBoardEntities.Count; i++)
                {
                    object ent = localBoardEntities[i];
                    string cid = SafeStr(s_eGetCardId, ent);
                    string name = BgDataStore.ResolveCardNameById(cid, SafeStr(s_eGetName, ent));
                    int atk;
                    int hp;
                    ReadMinionBuffedStats(ent, out atk, out hp);
                    LastKnownLocalBoard.Add(name + " " + atk.ToString(CultureInfo.InvariantCulture) + "/" + hp.ToString(CultureInfo.InvariantCulture));
                }
            }

            // Never record Bartender Bob's tavern minions during combat-to-shop transitions:
            // require a real non-bartender opposing hero entity in Zone.PLAY, capture real buffed stats
            // (including delayed start-of-combat buffs / real-time tags), and preserve dead units.
            if (InCombat && !InShop &&
                enemyCombatHeroEnt != null &&
                !IsBartenderCardId(enemyCombatHeroCardId) &&
                GetEntityTag(enemyCombatHeroEnt, 2053) <= 0 &&
                enemyBoardEntities.Count > 0)
            {
                int combatPid = ResolveCombatOpponentPlayerId(enemyCombatHeroEnt, enemyCombatHeroCardId, ge);
                if (combatPid > 0 && combatPid != LocalPlayerId)
                {
                    if (s_wasInCombat && s_preCombatOppId <= 0)
                    {
                        s_preCombatOppId = combatPid;
                        s_preCombatOppHeroCardId = enemyCombatHeroCardId;
                        BgOpponentInfo oppBefore = FindPlayerById(combatPid);
                        if (oppBefore != null) s_preCombatOppTotal = oppBefore.Hp + oppBefore.Armor;
                    }
                    BgOpponentBoardSnapshot existing;
                    bool hasExisting = OpponentBoards.TryGetValue(combatPid, out existing) &&
                        existing.TurnSeen == Turn && existing.Minions.Count > 0;

                    if (!hasExisting)
                    {
                        OpponentBoards[combatPid] = CaptureBoardSnapshot(combatPid, enemyBoardEntities);
                    }
                    else
                    {
                        bool anyDamaged = false;
                        for (int i = 0; i < enemyBoardEntities.Count; i++)
                        {
                            if (SafeInt(s_eGetDamage, enemyBoardEntities[i]) > 0)
                            {
                                anyDamaged = true;
                                break;
                            }
                        }

                        if (!anyDamaged && enemyBoardEntities.Count > existing.Minions.Count)
                        {
                            // Full starting board finished spawning on combat start.
                            OpponentBoards[combatPid] = CaptureBoardSnapshot(combatPid, enemyBoardEntities);
                        }
                        else
                        {
                            // Refresh peak buffed stats & keywords on surviving start-of-combat entities.
                            for (int i = 0; i < existing.Minions.Count; i++)
                            {
                                BgOpponentMinion m = existing.Minions[i];
                                if (m.EntityId <= 0) continue;
                                for (int j = 0; j < enemyBoardEntities.Count; j++)
                                {
                                    object ent = enemyBoardEntities[j];
                                    if (SafeInt(s_eGetEntityId, ent) != m.EntityId) continue;

                                    int liveAtk;
                                    int liveHp;
                                    ReadMinionBuffedStats(ent, out liveAtk, out liveHp);
                                    if (liveAtk > m.Atk) m.Atk = liveAtk;
                                    if (liveHp > m.Hp) m.Hp = liveHp;
                                    if (GetEntityTag(ent, 12) > 0) m.Golden = true;
                                    string kw = BuildKeywordTags(ent);
                                    if (!string.IsNullOrEmpty(kw) && kw.Length >= (m.Keywords != null ? m.Keywords.Length : 0))
                                    {
                                        m.Keywords = kw;
                                    }
                                    BgPortraitCache.CacheFromEntity(m.CardId, ent);
                                    break;
                                }
                            }
                        }
                    }
                }
            }
        }

        private static BgOpponentBoardSnapshot CaptureBoardSnapshot(int combatPid, List<object> enemyBoardEntities)
        {
            enemyBoardEntities.Sort(CompareByZonePos);
            BgOpponentBoardSnapshot snap = new BgOpponentBoardSnapshot();
            snap.PlayerId = combatPid;
            snap.TurnSeen = Turn;

            for (int i = 0; i < enemyBoardEntities.Count; i++)
            {
                object ent = enemyBoardEntities[i];
                BgOpponentMinion m = new BgOpponentMinion();
                m.EntityId = SafeInt(s_eGetEntityId, ent);
                m.CardId = SafeStr(s_eGetCardId, ent);
                m.NameRu = BgDataStore.ResolveCardNameById(m.CardId, SafeStr(s_eGetName, ent));
                ReadMinionBuffedStats(ent, out m.Atk, out m.Hp);
                m.Golden = GetEntityTag(ent, 12) > 0; // PREMIUM
                m.Keywords = BuildKeywordTags(ent);
                BgPortraitCache.CacheFromEntity(m.CardId, ent);
                snap.Minions.Add(m);
            }
            return snap;
        }

        private static void ReadMinionBuffedStats(object ent, out int atk, out int hp)
        {
            int tagAtk = SafeInt(s_eGetAtk, ent);
            int rtAtk = SafeInt(s_eGetRealTimeAtk, ent);
            atk = Math.Max(tagAtk, rtAtk);

            int tagHp = SafeInt(s_eGetHp, ent);
            int rtHp = 0;
            if (s_eRealTimeHealthField != null && ent != null)
            {
                try { rtHp = Convert.ToInt32(s_eRealTimeHealthField.GetValue(ent)); } catch { rtHp = 0; }
            }
            hp = Math.Max(tagHp, rtHp);
        }

        private static List<object> CollectLocalOfferedHeroEntities(object gs, IEnumerable allEntities)
        {
            List<object> list = new List<object>();

            // 1. Primary: GameState.GetFriendlyEntityChoices().Entities (strictly local choices)
            if (s_getFriendlyChoices != null && s_getEntityById != null && gs != null)
            {
                try
                {
                    object choices = s_getFriendlyChoices.Invoke(gs, null);
                    if (choices != null)
                    {
                        if (s_ecEntitiesProp == null)
                        {
                            s_ecEntitiesProp = choices.GetType().GetProperty("Entities");
                        }
                        IEnumerable ids = s_ecEntitiesProp != null ? (s_ecEntitiesProp.GetValue(choices, null) as IEnumerable) : null;
                        if (ids != null)
                        {
                            foreach (object idObj in ids)
                            {
                                int eid = Convert.ToInt32(idObj);
                                object ent = s_getEntityById.Invoke(gs, new object[] { eid });
                                if (ent != null && SafeBool(s_eIsHero, ent))
                                {
                                    list.Add(ent);
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            if (list.Count > 0) return list;

            // 2. Fallback 1: MulliganManager.Get().GetStartingCards() while mulligan is active
            if (s_mmGet != null && s_mmIsActive != null && s_mmGetStartingCards != null && s_cardGetEntity != null)
            {
                try
                {
                    object mm = s_mmGet.Invoke(null, null);
                    if (mm != null && SafeBool(s_mmIsActive, mm))
                    {
                        IEnumerable cards = s_mmGetStartingCards.Invoke(mm, null) as IEnumerable;
                        if (cards != null)
                        {
                            foreach (object card in cards)
                            {
                                if (card == null) continue;
                                object ent = s_cardGetEntity.Invoke(card, null);
                                if (ent != null && SafeBool(s_eIsHero, ent))
                                {
                                    list.Add(ent);
                                }
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            if (list.Count > 0) return list;

            // 3. Fallback 2: strict local-hand draftable heroes during mulligan phase only
            if (allEntities != null && gs != null && s_gsIsMulliganPhaseCheck(gs))
            {
                foreach (object ent in allEntities)
                {
                    if (ent == null) continue;
                    if (SafeBool(s_eIsControlledByLocal, ent) &&
                        SafeBool(s_eIsHero, ent) &&
                        GetEntityZone(ent) == 3 &&
                        GetEntityTag(ent, 1491) == 1)
                    {
                        list.Add(ent);
                    }
                }
            }

            return list;
        }

        private static bool s_gsIsMulliganPhaseCheck(object gs)
        {
            return s_isMulliganPhase != null && SafeBool(s_isMulliganPhase, gs);
        }

        private static bool IsBartenderCardId(string cid)
        {
            if (string.IsNullOrEmpty(cid)) return true;
            if (cid.IndexOf("_HERO_", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (cid.StartsWith("TB_BaconShopBob", StringComparison.OrdinalIgnoreCase)) return true;
            if (cid.StartsWith("BG_Shop", StringComparison.OrdinalIgnoreCase)) return true;
            if (cid.IndexOf("Bartender", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (cid.IndexOf("Bob", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static int ResolveCombatOpponentPlayerId(object enemyHeroEnt, string enemyHeroCid, object ge)
        {
            int tagPid = GetEntityTag(enemyHeroEnt, 30);
            if (tagPid > 0 && tagPid != LocalPlayerId)
            {
                for (int i = 0; i < Players.Count; i++)
                {
                    if (!Players[i].IsLocalPlayer && Players[i].PlayerId == tagPid)
                    {
                        return tagPid;
                    }
                }
            }

            if (!string.IsNullOrEmpty(enemyHeroCid))
            {
                string baseCid = enemyHeroCid;
                int skinIdx = enemyHeroCid.IndexOf("_SKIN_", StringComparison.OrdinalIgnoreCase);
                if (skinIdx > 0) baseCid = enemyHeroCid.Substring(0, skinIdx);

                for (int i = 0; i < Players.Count; i++)
                {
                    if (Players[i].IsLocalPlayer || string.IsNullOrEmpty(Players[i].HeroCardId)) continue;
                    string pCid = Players[i].HeroCardId;
                    int pSkinIdx = pCid.IndexOf("_SKIN_", StringComparison.OrdinalIgnoreCase);
                    string pBase = pSkinIdx > 0 ? pCid.Substring(0, pSkinIdx) : pCid;
                    if (string.Equals(pCid, enemyHeroCid, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(pBase, baseCid, StringComparison.OrdinalIgnoreCase))
                    {
                        return Players[i].PlayerId;
                    }
                }
            }

            int geCombatPid = ge != null ? GetEntityTag(ge, 2989) : 0;
            if (geCombatPid > 0 && geCombatPid != LocalPlayerId)
            {
                return geCombatPid;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                if (!Players[i].IsLocalPlayer && Players[i].IsNextOpponent)
                {
                    return Players[i].PlayerId;
                }
            }
            return 0;
        }

        private static string BuildKeywordTags(object ent)
        {
            List<string> kw = new List<string>();
            if (GetEntityTag(ent, 194) > 0) kw.Add(ModEntry.Loc("Щит", "Shield"));
            if (GetEntityTag(ent, 190) > 0) kw.Add(ModEntry.Loc("Провок.", "Taunt"));
            if (GetEntityTag(ent, 1085) > 0) kw.Add(ModEntry.Loc("Перер.", "Reborn"));
            if (GetEntityTag(ent, 2853) > 0 || GetEntityTag(ent, 363) > 0) kw.Add(ModEntry.Loc("Яд", "Venom"));
            if (GetEntityTag(ent, 189) > 0) kw.Add(ModEntry.Loc("Неист.", "Windf."));
            return string.Join(" · ", kw.ToArray());
        }

        private static int CompareByZonePos(object a, object b)
        {
            return SafeInt(s_eGetZonePos, a).CompareTo(SafeInt(s_eGetZonePos, b));
        }

        private static void FinalizeMatchIfNeeded()
        {
            if (s_matchRecorded || s_maxTurnSeen < 2 || string.IsNullOrEmpty(LocalHeroCardId))
            {
                return;
            }
            s_matchRecorded = true;

            BgMatchRecord rec = new BgMatchRecord();
            rec.DateUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            rec.HeroCardId = LocalHeroCardId;
            rec.HeroName = !string.IsNullOrEmpty(LocalHeroNameRu) ? LocalHeroNameRu : LocalHeroCardId;
            rec.Placement = LocalPlace > 0 ? LocalPlace : 0;
            rec.Turns = s_maxTurnSeen;
            rec.LobbyTribes.AddRange(LobbyRaces);
            rec.FinalBoard.AddRange(LastKnownLocalBoard);
            BgDataStore.RecordMatch(rec);
        }

        private static void ResetMatchState()
        {
            Turn = 0;
            InCombat = false;
            InShop = false;
            InHeroPick = false;
            IsGameOver = false;
            LocalPlayerId = 0;
            LocalHeroCardId = null;
            LocalHeroNameRu = null;
            LocalPlace = 0;
            AnomalyCardId = null;
            HeroBannerDismissed = false;
            HoveredPlayerId = 0;
            LastCombat = null;
            s_reconnectRestoreAttempted = false;
            s_wasInCombat = false;
            s_preCombatLocalTotal = -1;
            s_preCombatOppId = 0;
            s_preCombatOppHeroCardId = null;
            s_preCombatOppTotal = -1;
            s_lastCombatTrackedTurn = -1;
            s_matchRecorded = false;
            BgPortraitCache.Clear();
            s_maxTurnSeen = 0;
            LobbyRaces.Clear();
            OfferedHeroCardIds.Clear();
            OfferedHeroFallbackNames.Clear();
            OfferedHeroLockedCardIds.Clear();
            LobbyHeroCardIds.Clear();
            OwnedCardIds.Clear();
            ActiveTimewarpCardIds.Clear();
            Players.Clear();
            OpponentBoards.Clear();
            LastKnownLocalBoard.Clear();
        }

        private static int GetEntityTag(object ent, int tagId)
        {
            if (s_eGetTag == null || ent == null) return 0;
            try
            {
                return Convert.ToInt32(s_eGetTag.Invoke(ent, new object[] { tagId }));
            }
            catch
            {
                return 0;
            }
        }

        private static int GetEntityZone(object ent)
        {
            if (s_eGetZone == null || ent == null) return 0;
            try
            {
                return Convert.ToInt32(s_eGetZone.Invoke(ent, null));
            }
            catch
            {
                return 0;
            }
        }

        private static string SafeStr(MethodInfo m, object inst)
        {
            if (m == null || inst == null) return string.Empty;
            try { return (m.Invoke(inst, null) as string) ?? string.Empty; } catch { return string.Empty; }
        }

        private static int SafeInt(MethodInfo m, object inst)
        {
            if (m == null || inst == null) return 0;
            try { return Convert.ToInt32(m.Invoke(inst, null)); } catch { return 0; }
        }

        private static bool SafeBool(MethodInfo m, object inst)
        {
            if (m == null || inst == null) return false;
            try { object v = m.Invoke(inst, null); return v is bool && (bool)v; } catch { return false; }
        }

        private static bool IsInNonGameplayScene()
        {
            if (s_sceneMgrGet == null || s_sceneMgrGetMode == null)
            {
                return false;
            }
            try
            {
                object sm = s_sceneMgrGet.Invoke(null, null);
                if (sm == null)
                {
                    return false;
                }
                object modeObj = s_sceneMgrGetMode.Invoke(sm, null);
                if (modeObj == null)
                {
                    return false;
                }
                int mode = Convert.ToInt32(modeObj, CultureInfo.InvariantCulture);
                // SceneMgr.Mode: INVALID = 0, GAMEPLAY = 4
                return mode != 4 && mode != 0;
            }
            catch
            {
                return false;
            }
        }

        private static void ResolveReflection()
        {
            s_typesResolved = true;
            Type gameMgr = FindType("GameMgr");
            if (gameMgr != null)
            {
                s_gameMgrGet = gameMgr.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                s_isBg = gameMgr.GetMethod("IsBattlegrounds", Type.EmptyTypes);
            }

            Type sceneMgr = FindType("SceneMgr");
            if (sceneMgr != null)
            {
                s_sceneMgrGet = sceneMgr.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                s_sceneMgrGetMode = sceneMgr.GetMethod("GetMode", Type.EmptyTypes);
            }

            Type gs = FindType("GameState");
            if (gs != null)
            {
                s_gameStateGet = gs.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                s_getTurn = gs.GetMethod("GetTurn", Type.EmptyTypes);
                s_getGameEntity = gs.GetMethod("GetGameEntity", Type.EmptyTypes);
                s_getRaces = gs.GetMethod("GetAvailableRacesInBattlegroundsExcludingAmalgam", Type.EmptyTypes);
                s_getAnomaly = gs.GetMethod("BattlegroundsAnomaly", Type.EmptyTypes);
                s_getLocalPlayerId = gs.GetMethod("GetLocalPlayerId", Type.EmptyTypes);
                s_getOpposingSidePlayer = gs.GetMethod("GetOpposingSidePlayer", Type.EmptyTypes);
                s_getEntityMap = gs.GetMethod("GetEntityMap", Type.EmptyTypes);
                s_getFriendlyChoices = gs.GetMethod("GetFriendlyEntityChoices", Type.EmptyTypes);
                s_getEntityById = gs.GetMethod("GetEntity", new Type[] { typeof(int) });
                s_isMulliganPhase = gs.GetMethod("IsMulliganPhase", Type.EmptyTypes);
                s_isGameOverNowOrPending = gs.GetMethod("IsGameOverNowOrPending", Type.EmptyTypes)
                    ?? gs.GetMethod("IsGameOver", Type.EmptyTypes);
            }

            Type playerType = FindType("Player");
            if (playerType != null)
            {
                s_playerGetHero = playerType.GetMethod("GetHero", Type.EmptyTypes);
                s_playerGetHeroCard = playerType.GetMethod("GetHeroCard", Type.EmptyTypes);
                s_playerGetBattlefieldZone = playerType.GetMethod("GetBattlefieldZone", Type.EmptyTypes);
            }

            Type zoneType = FindType("Zone");
            if (zoneType != null)
            {
                s_zoneGetCards = zoneType.GetMethod("GetCards", Type.EmptyTypes);
            }

            Type mm = FindType("MulliganManager");
            if (mm != null)
            {
                s_mmGet = mm.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                s_mmIsActive = mm.GetMethod("IsMulliganActive", Type.EmptyTypes);
                s_mmGetStartingCards = mm.GetMethod("GetStartingCards", Type.EmptyTypes);
            }

            Type cardType = FindType("Card");
            if (cardType != null)
            {
                s_cardGetEntity = cardType.GetMethod("GetEntity", Type.EmptyTypes);
                s_cardIsShown = cardType.GetMethod("IsShown", Type.EmptyTypes);
                s_cardGetZone = cardType.GetMethod("GetZone", Type.EmptyTypes);
            }

            Type ge = FindType("GameEntity");
            if (ge != null)
            {
                s_isInCombat = ge.GetMethod("IsInBattlegroundsCombatPhase", Type.EmptyTypes);
                s_isInShop = ge.GetMethod("IsInBattlegroundsShopPhase", Type.EmptyTypes);
                s_entGetTagInt = ge.GetMethod("GetTag", new Type[] { typeof(int) });
            }

            Type plm = FindType("PlayerLeaderboardManager");
            if (plm != null)
            {
                s_plmGet = plm.GetMethod("Get", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
                s_plmGetAllTiles = plm.GetMethod("GetAllTiles", Type.EmptyTypes);
                s_plmIsMousedOver = plm.GetMethod("IsMousedOver", Type.EmptyTypes);
                s_plmGetCombatHist = plm.GetMethod("GetRecentCombatHistoryForPlayer", new Type[] { typeof(int) });
                s_plmMousedOverTileField = plm.GetField("m_currentlyMousedOverTile", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            }

            Type rci = FindType("PlayerLeaderboardRecentCombatsPanel+RecentCombatInfo");
            if (rci != null)
            {
                s_rciOwnerId = rci.GetField("ownerId", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                s_rciOpponentId = rci.GetField("opponentId", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                s_rciDamageTarget = rci.GetField("damageTarget", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                s_rciDamage = rci.GetField("damage", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            }

            Type plc = FindType("PlayerLeaderboardCard");
            if (plc != null)
            {
                s_plcGetEntity = plc.GetMethod("get_Entity", Type.EmptyTypes);
                s_plcGetNextOpp = plc.GetMethod("GetNextOpponentState", Type.EmptyTypes);
                s_plcGetHeroName = plc.GetMethod("GetHeroName", Type.EmptyTypes);
                s_plcIsMousedOver = plc.GetMethod("IsMousedOver", Type.EmptyTypes);
            }

            Type ent = FindType("Entity");
            if (ent != null)
            {
                s_eGetEntityId = ent.GetMethod("GetEntityId", Type.EmptyTypes);
                s_eGetCardId = ent.GetMethod("GetCardId", Type.EmptyTypes);
                s_eGetName = ent.GetMethod("GetName", Type.EmptyTypes);
                s_eGetTag = ent.GetMethod("GetTag", new Type[] { typeof(int) });
                s_eGetAtk = ent.GetMethod("GetATK", Type.EmptyTypes);
                s_eGetHp = ent.GetMethod("GetHealth", Type.EmptyTypes);
                s_eGetRealTimeAtk = ent.GetMethod("GetRealTimeAttack", Type.EmptyTypes);
                s_eRealTimeHealthField = ent.GetField("m_realTimeHealth", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                s_eGetArmor = ent.GetMethod("GetArmor", Type.EmptyTypes);
                s_eGetDamage = ent.GetMethod("GetDamage", Type.EmptyTypes);
                s_eGetZone = ent.GetMethod("GetZone", Type.EmptyTypes);
                s_eGetZonePos = ent.GetMethod("GetZonePosition", Type.EmptyTypes);
                s_eGetControllerId = ent.GetMethod("GetControllerId", Type.EmptyTypes);
                s_eIsHero = ent.GetMethod("IsHero", Type.EmptyTypes);
                s_eIsMinion = ent.GetMethod("IsMinion", Type.EmptyTypes);
                s_eIsControlledByLocal = ent.GetMethod("IsControlledByLocalUser", Type.EmptyTypes);
                s_eIsControlledByOpposing = ent.GetMethod("IsControlledByOpposingSidePlayer", Type.EmptyTypes);
            }
        }

        private static Type FindType(string name)
        {
            Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < asms.Length; i++)
            {
                Type t = asms[i].GetType(name);
                if (t != null) return t;
            }
            return null;
        }

        public static void UpdateHoveredLeaderboardPlayer()
        {
            HoveredPlayerId = 0;
            if (!InBgMatch || s_plmGet == null) return;

            try
            {
                object plm = s_plmGet.Invoke(null, null);
                if (plm == null) return;
                if (s_plmIsMousedOver != null && !SafeBool(s_plmIsMousedOver, plm))
                {
                    return;
                }

                object hoveredTile = s_plmMousedOverTileField != null ? s_plmMousedOverTileField.GetValue(plm) : null;
                if (hoveredTile == null && s_plmGetAllTiles != null && s_plcIsMousedOver != null)
                {
                    IEnumerable tiles = s_plmGetAllTiles.Invoke(plm, null) as IEnumerable;
                    if (tiles != null)
                    {
                        foreach (object t in tiles)
                        {
                            if (t != null && SafeBool(s_plcIsMousedOver, t))
                            {
                                hoveredTile = t;
                                break;
                            }
                        }
                    }
                }

                if (hoveredTile == null || s_plcGetEntity == null) return;
                object ent = s_plcGetEntity.Invoke(hoveredTile, null);
                if (ent == null) return;

                int pid = GetEntityTag(ent, 30);
                if (pid <= 0) pid = SafeInt(s_eGetControllerId, ent);
                if (pid > 0) HoveredPlayerId = pid;
            }
            catch
            {
                HoveredPlayerId = 0;
            }
        }
    }

    public static class BgOverlayDrawer
    {
        public static bool IsOpen;

        private static int s_mainTab;       // 0=Comps, 1=Unique, 2=Season, 3=Boards, 4=History
        private static bool s_compsOnlyLobby = true;
        private static int s_expandedCompId = -1;

        private static string s_uniqueKind = "S15"; // S15, T7, Buddy, Prize, Quest
        private static bool s_buddiesOnlyLobby = true;

        private static int s_seasonSubTab;  // 0=Timewarped, 1=Hero/Anomaly
        private static string s_timewarpFilter = "auto";

        private static int s_selectedPlayerId = -1;

        private static Vector2 s_scroll;
        private static bool s_dragging;
        private static Vector2 s_dragOffset;
        private static string s_hoverTooltip;
        private static Vector2 s_screenMouse;

        private static Font s_cyrillicFont;
        private static float s_nextFontSearchTime;

        private static Texture2D s_panelBg;
        private static Texture2D s_cardBg;
        private static Texture2D s_cardHighlightBg;
        private static Texture2D s_headerBg;
        private static Texture2D s_tabNormal;
        private static Texture2D s_tabActive;
        private static Texture2D s_goldBorderTex;
        private static Texture2D s_shieldBorderTex;
        private static Texture2D s_slateBorderTex;
        private static Texture2D s_atkBgTex;
        private static Texture2D s_hpBgTex;
        private static Texture2D s_tooltipBg;
        private static Texture2D s_memWinTex;
        private static Texture2D s_memLossTex;
        private static Texture2D s_memDrawTex;

        private static GUIStyle s_titleStyle;
        private static GUIStyle s_sectionStyle;
        private static GUIStyle s_bodyStyle;
        private static GUIStyle s_mutedStyle;
        private static GUIStyle s_tabStyle;
        private static GUIStyle s_badgeStyle;

        public static Font GetCyrillicFont()
        {
            if (s_cyrillicFont == null && Time.realtimeSinceStartup >= s_nextFontSearchTime)
            {
                s_nextFontSearchTime = Time.realtimeSinceStartup + 1.0f;
                s_cyrillicFont = FindCyrillicFont();
            }
            return s_cyrillicFont;
        }

        public static void ToggleOpen()
        {
            IsOpen = !IsOpen;
        }

        public static void Draw(float scale, SpeedModSettings settings)
        {
            if (settings == null || !settings.ShowBgHelper)
            {
                return;
            }

            EnsureAssets();

            GUISkin skin = GUI.skin;
            Font prevSkinFont = skin != null ? skin.font : null;
            if (skin != null && s_cyrillicFont != null && prevSkinFont != s_cyrillicFont)
            {
                skin.font = s_cyrillicFont;
            }

            try
            {
                DrawCore(scale, settings);
            }
            finally
            {
                if (skin != null && prevSkinFont != null && skin.font != prevSkinFont)
                {
                    skin.font = prevSkinFont;
                }
            }
        }

        private static void DrawCore(float scale, SpeedModSettings settings)
        {
            s_hoverTooltip = null;
            Event ev = Event.current;
            s_screenMouse = ev != null ? ev.mousePosition : Vector2.zero;

            // 1. Compact hero pick banner when choosing hero in BG
            if (BgGameTracker.InBgMatch && BgGameTracker.OfferedHeroCardIds.Count > 1 && !BgGameTracker.HeroBannerDismissed)
            {
                DrawHeroPickBanner(scale);
            }

            // 2. Firestone / HDT-style board popup on hovering opponent tile in leaderboard
            if (BgGameTracker.InBgMatch)
            {
                BgGameTracker.UpdateHoveredLeaderboardPlayer();
                if (BgGameTracker.HoveredPlayerId > 0)
                {
                    DrawLeaderboardHoverBoard(scale);
                }
            }

            // 3. Opponent Memory badge next to previous combat opponent's tile
            if (settings.ShowOpponentMemory && BgGameTracker.InBgMatch &&
                BgGameTracker.LastCombat != null && BgGameTracker.OfferedHeroCardIds.Count <= 1)
            {
                DrawOpponentMemoryBadge(scale);
            }

            if (!IsOpen)
            {
                if (!string.IsNullOrEmpty(s_hoverTooltip))
                {
                    DrawFloatingTooltip(s_screenMouse, s_hoverTooltip, scale);
                }
                return;
            }

            float panelW = Mathf.Round(420f * scale);
            float panelH = Mathf.Round(530f * scale);
            float maxX = Mathf.Max(8f, Screen.width - panelW - 8f);
            float maxY = Mathf.Max(8f, Screen.height - panelH - 8f);
            float px = Mathf.Clamp(settings.BgPanelX * Screen.width, 8f, maxX);
            float py = Mathf.Clamp(settings.BgPanelY * Screen.height, 8f, maxY);

            Rect panelRect = new Rect(px, py, panelW, panelH);
            Rect headerRect = new Rect(px, py, panelW, Mathf.Round(34f * scale));
            Rect closeRect = new Rect(px + panelW - Mathf.Round(30f * scale), py + Mathf.Round(4f * scale),
                Mathf.Round(24f * scale), Mathf.Round(24f * scale));

            Event e = Event.current;
            Vector2 mouse = e != null ? e.mousePosition : Vector2.zero;

            if (e != null)
            {
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    if (closeRect.Contains(mouse))
                    {
                        IsOpen = false;
                        e.Use();
                        return;
                    }
                    if (!settings.LockOverlayPosition && headerRect.Contains(mouse))
                    {
                        s_dragging = true;
                        s_dragOffset = new Vector2(mouse.x - px, mouse.y - py);
                        e.Use();
                    }
                }
                else if (e.type == EventType.MouseDrag && s_dragging)
                {
                    float nx = Mathf.Clamp(mouse.x - s_dragOffset.x, 8f, maxX);
                    float ny = Mathf.Clamp(mouse.y - s_dragOffset.y, 8f, maxY);
                    settings.BgPanelX = Screen.width > 0 ? nx / Screen.width : settings.BgPanelX;
                    settings.BgPanelY = Screen.height > 0 ? ny / Screen.height : settings.BgPanelY;
                    e.Use();
                }
                else if (e.type == EventType.MouseUp && e.button == 0 && s_dragging)
                {
                    s_dragging = false;
                    ModEntry.SaveBgPanelPosition(settings.BgPanelX, settings.BgPanelY);
                    e.Use();
                }
            }

            GUI.depth = -950;
            Color prev = GUI.color;
            try
            {
                float panelAlpha = Mathf.Clamp(settings.OverlayOpacity, 0.35f, 1.0f);
                GUI.color = new Color(1f, 1f, 1f, panelAlpha);
                GUI.DrawTexture(panelRect, s_panelBg, ScaleMode.StretchToFill, true);
                GUI.DrawTexture(headerRect, s_headerBg, ScaleMode.StretchToFill, true);

                // Header text
                s_titleStyle.fontSize = Mathf.RoundToInt(13f * scale);
                s_titleStyle.normal.textColor = new Color(0.96f, 0.84f, 0.51f, 1f);
                string seasonTitle = (BgDataStore.Db != null && !string.IsNullOrEmpty(BgDataStore.Db.SeasonLabel))
                    ? BgDataStore.Db.SeasonLabel
                    : ModEntry.Loc("Искажённая Империя (S15)", "Warped Empire (S15)");
                GUI.Label(new Rect(px + Mathf.Round(10f * scale), py, panelW - Mathf.Round(44f * scale), headerRect.height),
                    ModEntry.Loc("BG Помощник · ", "BG Helper · ") + seasonTitle, s_titleStyle);

                // Close button
                if (DrawMiniBtn(closeRect, "×", closeRect.Contains(mouse), false, scale))
                {
                    IsOpen = false;
                }

                // Lobby summary strip
                float curY = py + headerRect.height + Mathf.Round(4f * scale);
                float pad = Mathf.Round(10f * scale);
                float innerW = panelW - pad * 2f;

                s_mutedStyle.fontSize = Mathf.RoundToInt(11f * scale);
                string lobbyText = BuildLobbySummaryLine();
                GUI.Label(new Rect(px + pad, curY, innerW, Mathf.Round(18f * scale)), lobbyText, s_mutedStyle);
                curY += Mathf.Round(22f * scale);

                // 5 Main tabs
                string[] tabNames = new string[] {
                    ModEntry.Loc("Компы", "Comps"),
                    ModEntry.Loc("Уникальные", "Unique"),
                    ModEntry.Loc("Сезон", "Season"),
                    ModEntry.Loc("Столы", "Boards"),
                    ModEntry.Loc("История", "History")
                };
                string[] tabTips = new string[] {
                    ModEntry.Loc("Топ компы меты, ключевые карты и гайды сборки (HSReplay + Firestone)", "Meta comps, core minions and build guides (HSReplay + Firestone)"),
                    ModEntry.Loc("Механики S15 (Стойкость, Цель, Воззвание) и карты вне Бестиария: Тир 7, Компаньоны, Призы, Квесты", "S15 keywords (Resilient, Mission, Invocation) & non-Bestiary cards: Tier 7, Buddies, Prizes, Quests"),
                    ModEntry.Loc("Сезон 15: Хрономальная таверна (Х6 Малая и Х9 Ключевая), герой и аномалия", "Season 15: Timewarped Tavern (T6 Minor & T9 Major), Hero & Anomaly"),
                    ModEntry.Loc("Соперники лобби и визуальные столы (также при наведении на портрет слева)", "Lobby opponents & visual boards (also shown on leaderboard hover)"),
                    ModEntry.Loc("Личная история и статистика матчей Battlegrounds", "Personal Battlegrounds match history & stats")
                };
                float gap = Mathf.Round(4f * scale);
                float tabW = (innerW - gap * 4f) / 5f;
                float tabH = Mathf.Round(24f * scale);
                for (int i = 0; i < 5; i++)
                {
                    Rect tr = new Rect(px + pad + i * (tabW + gap), curY, tabW, tabH);
                    if (tr.Contains(mouse)) s_hoverTooltip = tabTips[i];
                    if (DrawMiniBtn(tr, tabNames[i], tr.Contains(mouse), s_mainTab == i, scale))
                    {
                        s_mainTab = i;
                        s_scroll = Vector2.zero;
                    }
                }
                curY += tabH + Mathf.Round(8f * scale);

                // Body scroll area
                Rect viewRect = new Rect(px + pad, curY, innerW, panelRect.yMax - curY - pad);

                if (BgDataStore.Db == null && s_mainTab < 3)
                {
                    s_bodyStyle.fontSize = Mathf.RoundToInt(12f * scale);
                    GUI.Label(viewRect,
                        ModEntry.Loc(
                            "База БГ ещё не загружена.\nОткройте SpeedModLauncher и нажмите «Обновить базу БГ».",
                            "BG database is not loaded yet.\nOpen SpeedModLauncher and click \"Update BG DB\"."), s_bodyStyle);
                }
                else
                {
                    DrawScrollableBody(viewRect, scale, mouse);
                }

                // Consume clicks inside panel so they do not bleed into game controls underneath.
                if (e != null && (e.type == EventType.MouseDown || e.type == EventType.MouseUp) && panelRect.Contains(mouse))
                {
                    e.Use();
                }

                if (!string.IsNullOrEmpty(s_hoverTooltip))
                {
                    DrawFloatingTooltip(s_screenMouse, s_hoverTooltip, scale);
                }
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private static void DrawHeroPickBanner(float scale)
        {
            if (BgDataStore.Db == null) return;

            int count = Math.Min(4, BgGameTracker.OfferedHeroCardIds.Count);
            float cardW = Mathf.Round(190f * scale);
            float gap = Mathf.Round(8f * scale);
            float bannerW = count * cardW + (count - 1) * gap + Mathf.Round(44f * scale);
            float bannerH = Mathf.Round(90f * scale);
            float bx = (Screen.width - bannerW) * 0.5f;
            float by = Mathf.Round(6f * scale);

            Rect bannerRect = new Rect(bx, by, bannerW, bannerH);
            GUI.depth = -940;
            GUI.DrawTexture(bannerRect, s_panelBg, ScaleMode.StretchToFill, true);

            Rect dismissRect = new Rect(bannerRect.xMax - Mathf.Round(24f * scale), by + Mathf.Round(4f * scale),
                Mathf.Round(20f * scale), Mathf.Round(20f * scale));
            Vector2 mouse = Event.current != null ? Event.current.mousePosition : Vector2.zero;
            if (DrawMiniBtn(dismissRect, "×", dismissRect.Contains(mouse), false, scale))
            {
                BgGameTracker.HeroBannerDismissed = true;
                return;
            }

            float curX = bx + Mathf.Round(8f * scale);
            for (int i = 0; i < count; i++)
            {
                string cid = BgGameTracker.OfferedHeroCardIds[i];
                BgHeroEntry h = BgDataStore.FindHero(cid);
                bool locked = BgGameTracker.OfferedHeroLockedCardIds.Contains(cid);

                Rect cr = new Rect(curX, by + Mathf.Round(5f * scale), cardW, bannerH - Mathf.Round(10f * scale));
                Color oldCol = GUI.color;
                if (locked)
                {
                    GUI.color = new Color(oldCol.r, oldCol.g, oldCol.b, oldCol.a * 0.65f);
                }
                GUI.DrawTexture(cr, s_cardBg, ScaleMode.StretchToFill, true);

                if (h != null)
                {
                    float adj = BgDataStore.ComputeAdjustedPlacement(h, BgGameTracker.LobbyRaces);
                    string tierStr = !string.IsNullOrEmpty(h.Tier) ? h.Tier : "?";
                    s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                    s_sectionStyle.normal.textColor = TierColor(tierStr);
                    GUI.Label(new Rect(cr.x + 6, cr.y + 3, cr.width - 12, Mathf.Round(18f * scale)),
                        "[" + tierStr + "] " + h.NameRu + (locked ? ModEntry.Loc(" [БП]", " [Locked]") : ""), s_sectionStyle);

                    s_bodyStyle.fontSize = Mathf.RoundToInt(11f * scale);
                    string stats = (adj > 0f ? (ModEntry.Loc("Ср. место: ", "Avg: ") + adj.ToString("0.00", CultureInfo.InvariantCulture)) : ModEntry.Loc("Нет статы", "No stats")) +
                        (h.PickRate > 0f ? (ModEntry.Loc(" · Пик: ", " · Pick: ") + (h.PickRate * 100f).ToString("0", CultureInfo.InvariantCulture) + "%") : "");
                    GUI.Label(new Rect(cr.x + 6, cr.y + Mathf.Round(20f * scale), cr.width - 12, Mathf.Round(16f * scale)),
                        stats, s_bodyStyle);

                    s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);
                    string sub = !string.IsNullOrEmpty(h.CurveName) ? (ModEntry.Loc("Кривая: ", "Curve: ") + h.CurveName) : (!string.IsNullOrEmpty(h.Tip) ? h.Tip : "");
                    GUI.Label(new Rect(cr.x + 6, cr.y + Mathf.Round(36f * scale), cr.width - 12, cr.height - Mathf.Round(38f * scale)),
                        sub, s_mutedStyle);
                }
                else
                {
                    string fb;
                    BgGameTracker.OfferedHeroFallbackNames.TryGetValue(cid, out fb);
                    s_bodyStyle.fontSize = Mathf.RoundToInt(11f * scale);
                    GUI.Label(new Rect(cr.x + 6, cr.y + 8, cr.width - 12, 30), (!string.IsNullOrEmpty(fb) ? fb : cid) + (locked ? ModEntry.Loc(" [БП]", " [Locked]") : ""), s_bodyStyle);
                }

                if (locked)
                {
                    GUI.color = oldCol;
                }

                curX += cardW + gap;
            }
        }

        private static string BuildLobbySummaryLine()
        {
            string phase = BgGameTracker.InBgMatch
                ? (ModEntry.Loc("Ход ", "Turn ") + BgGameTracker.Turn + (BgGameTracker.InCombat ? ModEntry.Loc(" (Бой)", " (Combat)") : ModEntry.Loc(" (Таверна)", " (Shop)")))
                : ModEntry.Loc("Вне матча", "Out of match");

            if (BgGameTracker.LobbyRaces.Count == 0)
            {
                return phase + ModEntry.Loc(" · Справочник активен", " · Guide active");
            }

            StringBuilder sb = new StringBuilder();
            sb.Append(phase).Append(" · ");
            for (int i = 0; i < BgGameTracker.LobbyRaces.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(BgDataStore.GetRaceShortRu(BgGameTracker.LobbyRaces[i]));
            }
            return sb.ToString();
        }

        private static void DrawScrollableBody(Rect viewRect, float scale, Vector2 mouse)
        {
            float contentW = viewRect.width - Mathf.Round(18f * scale);

            // Handle sub-filter bars above scroll view cleanly per tab
            float subOffset = 0f;
            if (s_mainTab == 0 && BgGameTracker.LobbyRaces.Count > 0)
            {
                Rect fRect = new Rect(viewRect.x, viewRect.y, Mathf.Round(170f * scale), Mathf.Round(22f * scale));
                if (DrawMiniBtn(fRect, s_compsOnlyLobby ? ModEntry.Loc("Фильтр: только расы лобби", "Filter: lobby tribes") : ModEntry.Loc("Фильтр: все расы", "Filter: all tribes"),
                    fRect.Contains(mouse), s_compsOnlyLobby, scale))
                {
                    s_compsOnlyLobby = !s_compsOnlyLobby;
                    s_scroll = Vector2.zero;
                }
                subOffset = Mathf.Round(28f * scale);
            }
            else if (s_mainTab == 1)
            {
                subOffset = DrawUniqueSubFilters(viewRect, scale, mouse);
            }
            else if (s_mainTab == 2)
            {
                subOffset = DrawSeasonSubFilters(viewRect, scale, mouse);
            }

            Rect scrollViewRect = new Rect(viewRect.x, viewRect.y + subOffset, viewRect.width, Math.Max(40f, viewRect.height - subOffset));

            // Measure content height dynamically in pass 1 or draw cleanly using measured items.
            float totalH = MeasureAndDrawContent(scrollViewRect, contentW, scale, mouse, true);
            Rect contentRect = new Rect(0f, 0f, contentW, Math.Max(scrollViewRect.height, totalH));

            s_scroll = GUI.BeginScrollView(scrollViewRect, s_scroll, contentRect, false, false);
            MeasureAndDrawContent(new Rect(0f, 0f, contentW, totalH), contentW, scale,
                new Vector2(mouse.x - scrollViewRect.x + s_scroll.x, mouse.y - scrollViewRect.y + s_scroll.y), false);
            GUI.EndScrollView();
        }

        private static float DrawUniqueSubFilters(Rect viewRect, float scale, Vector2 mouse)
        {
            string[] kinds = new string[] { "S15", "T7", "Buddy", "Prize", "Quest" };
            string[] labels = new string[] {
                "S15",
                ModEntry.Loc("Тир 7", "Tier 7"),
                ModEntry.Loc("Комп.", "Buddies"),
                ModEntry.Loc("Призы", "Prizes"),
                ModEntry.Loc("Квесты", "Quests")
            };
            string[] tips = new string[] {
                ModEntry.Loc("Карты пула с новыми механиками S15: Стойкость, Цель и Воззвание к стихиям", "Pool cards with Season 15 keywords: Resilient, Mission & Elemental Invocation"),
                ModEntry.Loc("Существа 7-го тира таверны", "Tier 7 tavern minions"),
                ModEntry.Loc("Компаньоны героев", "Hero Buddies"),
                ModEntry.Loc("Призы Ярмарки Новолуния", "Darkmoon Prizes"),
                ModEntry.Loc("Награды за квесты", "Quest Rewards")
            };
            float gap = Mathf.Round(4f * scale);
            float btnW = (viewRect.width - gap * 4f) / 5f;
            float btnH = Mathf.Round(22f * scale);

            for (int i = 0; i < kinds.Length; i++)
            {
                Rect r = new Rect(viewRect.x + i * (btnW + gap), viewRect.y, btnW, btnH);
                if (r.Contains(mouse)) s_hoverTooltip = tips[i];
                if (DrawMiniBtn(r, labels[i], r.Contains(mouse), s_uniqueKind == kinds[i], scale))
                {
                    s_uniqueKind = kinds[i];
                    s_scroll = Vector2.zero;
                }
            }

            float extra = 0f;
            if (s_uniqueKind == "Buddy" && BgGameTracker.LobbyHeroCardIds.Count > 0)
            {
                Rect br = new Rect(viewRect.x, viewRect.y + btnH + gap, Mathf.Round(180f * scale), Mathf.Round(20f * scale));
                if (DrawMiniBtn(br, s_buddiesOnlyLobby ? ModEntry.Loc("Герои этого лобби", "Lobby heroes only") : ModEntry.Loc("Все компаньоны", "All buddies"),
                    br.Contains(mouse), s_buddiesOnlyLobby, scale))
                {
                    s_buddiesOnlyLobby = !s_buddiesOnlyLobby;
                    s_scroll = Vector2.zero;
                }
                extra = Mathf.Round(24f * scale);
            }
            return btnH + Mathf.Round(6f * scale) + extra;
        }

        private static float DrawSeasonSubFilters(Rect viewRect, float scale, Vector2 mouse)
        {
            string[] labels = new string[] {
                ModEntry.Loc("Хрономалия (Х6/Х9)", "Timewarped (T6/T9)"),
                ModEntry.Loc("Герой / Аномалия", "Hero / Anomaly")
            };
            float gap = Mathf.Round(4f * scale);
            float btnW = (viewRect.width - gap) / 2f;
            float btnH = Mathf.Round(22f * scale);

            for (int i = 0; i < 2; i++)
            {
                Rect r = new Rect(viewRect.x + i * (btnW + gap), viewRect.y, btnW, btnH);
                if (DrawMiniBtn(r, labels[i], r.Contains(mouse), s_seasonSubTab == i, scale))
                {
                    s_seasonSubTab = i;
                    s_scroll = Vector2.zero;
                }
            }

            float extra = 0f;
            if (s_seasonSubTab == 0)
            {
                string[] filterKeys = new string[] { "auto", "minor", "major", "hp", "s15", "all" };
                string[] filters = new string[] {
                    ModEntry.Loc("Авто", "Auto"),
                    ModEntry.Loc("Х6", "T6"),
                    ModEntry.Loc("Х9", "T9"),
                    ModEntry.Loc("2-я Сила", "2nd HP"),
                    "S15",
                    ModEntry.Loc("Все", "All")
                };
                string[] fTips = new string[] {
                    ModEntry.Loc("В матче: ходы 1–6 показывают Малую (Х6), ходы 7+ — Ключевую (Х9); вне матча — все карты", "In match: Turns 1–6 show Minor (T6), Turns 7+ show Major (T9); out of match shows all"),
                    ModEntry.Loc("Малая хрономалия (6-й ход): существа, заклинания и 2-е силы героя за 1–2 Хронума", "Minor Timewarp (Turn 6): minions, spells & 2nd Hero Powers for 1–2 Chronum"),
                    ModEntry.Loc("Ключевая хрономалия (9-й ход): сильные лейт-карты и готовые сборки за Хронум", "Major Timewarp (Turn 9): high-impact late-game cards & builds for Chronum"),
                    ModEntry.Loc("Заклинания «Сила ...» (Х6), дающие 2-ю силу героя", "\"Power of ...\" spells (T6) granting a 2nd Hero Power"),
                    ModEntry.Loc("Только новые карты Хрономальной таверны патча 37.2 (сезон 15)", "Only brand-new Patch 37.2 Season 15 Timewarped cards"),
                    ModEntry.Loc("Полный список карт Хрономальной таверны (с учётом рас лобби в матче)", "All Timewarped Tavern cards (filtered to lobby tribes during a match)")
                };
                float cw = (viewRect.width - gap * 5f) / 6f;
                float ch = Mathf.Round(20f * scale);
                for (int i = 0; i < filters.Length; i++)
                {
                    Rect cr = new Rect(viewRect.x + i * (cw + gap), viewRect.y + btnH + gap, cw, ch);
                    if (cr.Contains(mouse)) s_hoverTooltip = fTips[i];
                    if (DrawMiniBtn(cr, filters[i], cr.Contains(mouse), s_timewarpFilter == filterKeys[i], scale))
                    {
                        s_timewarpFilter = filterKeys[i];
                        s_scroll = Vector2.zero;
                    }
                }
                extra = ch + gap;
            }
            return btnH + Mathf.Round(6f * scale) + extra;
        }

        private static float MeasureAndDrawContent(Rect area, float width, float scale, Vector2 localMouse, bool measureOnly)
        {
            if (s_mainTab == 0) return RenderComps(width, scale, localMouse, measureOnly);
            if (s_mainTab == 1) return RenderUniqueCards(width, scale, localMouse, measureOnly);
            if (s_mainTab == 2) return RenderSeason(width, scale, localMouse, measureOnly);
            if (s_mainTab == 3) return RenderBoards(width, scale, localMouse, measureOnly);
            return RenderHistory(width, scale, measureOnly);
        }

        private static float RenderComps(float width, float scale, Vector2 mouse, bool measureOnly)
        {
            List<BgCompEntry> comps = BgDataStore.Db.Comps;
            float y = 0f;
            float pad = Mathf.Round(8f * scale);

            s_sectionStyle.fontSize = Mathf.RoundToInt(12f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(11f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(10.5f * scale);

            for (int i = 0; i < comps.Count; i++)
            {
                BgCompEntry c = comps[i];
                if (s_compsOnlyLobby && BgGameTracker.LobbyRaces.Count > 0 &&
                    c.PrimaryTribe > 0 && c.PrimaryTribe != 26 && !BgGameTracker.LobbyRaces.Contains(c.PrimaryTribe))
                {
                    continue;
                }

                string title = "[T" + c.Tier.ToString(CultureInfo.InvariantCulture) + "] " + c.Name +
                    (c.PrimaryTribe > 0 ? (" · " + BgDataStore.GetRaceNameRu(c.PrimaryTribe)) : "") +
                    (c.AvgPlacement > 0f ? (" (" + c.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture) + ")") : "");

                StringBuilder coreSb = new StringBuilder(ModEntry.Loc("Ядро: ", "Core: "));
                for (int k = 0; k < c.CoreDbfIds.Count; k++)
                {
                    if (k > 0) coreSb.Append(", ");
                    coreSb.Append(BgDataStore.ResolveCardName(c.CoreDbfIds[k]));
                }
                string coreLine = coreSb.ToString();

                bool expanded = (s_expandedCompId == c.Id);
                string extraText = expanded
                    ? ((!string.IsNullOrEmpty(c.WhenToCommit) ? (ModEntry.Loc("Когда собирать: ", "When to commit: ") + c.WhenToCommit + "\n") : "") +
                       (!string.IsNullOrEmpty(c.HowToPlay) ? (ModEntry.Loc("Как играть: ", "How to play: ") + c.HowToPlay) : ""))
                    : string.Empty;

                float titleH = s_sectionStyle.CalcHeight(new GUIContent(title), width - pad * 2f);
                float coreH = s_bodyStyle.CalcHeight(new GUIContent(coreLine), width - pad * 2f);
                float extraH = expanded && extraText.Length > 0
                    ? (s_mutedStyle.CalcHeight(new GUIContent(extraText), width - pad * 2f) + Mathf.Round(4f * scale))
                    : 0f;
                float cardH = pad * 2f + titleH + coreH + extraH + Mathf.Round(4f * scale);

                if (!measureOnly)
                {
                    Rect box = new Rect(0f, y, width, cardH);
                    GUI.DrawTexture(box, expanded ? s_cardHighlightBg : s_cardBg, ScaleMode.StretchToFill, true);

                    s_sectionStyle.normal.textColor = c.Tier == 1 ? new Color(0.96f, 0.84f, 0.51f, 1f)
                        : (c.Tier == 2 ? new Color(0.45f, 0.78f, 1f, 1f) : new Color(0.75f, 0.80f, 0.88f, 1f));
                    GUI.Label(new Rect(pad, y + pad, width - pad * 2f, titleH), title, s_sectionStyle);
                    GUI.Label(new Rect(pad, y + pad + titleH + 2f, width - pad * 2f, coreH), coreLine, s_bodyStyle);
                    if (expanded && extraText.Length > 0)
                    {
                        GUI.Label(new Rect(pad, y + pad + titleH + coreH + 6f, width - pad * 2f, extraH), extraText, s_mutedStyle);
                    }

                    if (Event.current != null && Event.current.type == EventType.MouseUp && Event.current.button == 0 && box.Contains(mouse))
                    {
                        s_expandedCompId = expanded ? -1 : c.Id;
                        Event.current.Use();
                    }
                }

                y += cardH + Mathf.Round(6f * scale);
            }

            if (y == 0f && !measureOnly)
            {
                GUI.Label(new Rect(0, 8, width, 30), ModEntry.Loc("Нет компов под текущий фильтр.", "No comps match this filter."), s_mutedStyle);
            }
            return y;
        }

        private static float RenderUniqueCards(float width, float scale, Vector2 mouse, bool measureOnly)
        {
            List<BgUniqueCardEntry> all = BgDataStore.Db.UniqueCards;
            float y = 0f;
            float pad = Mathf.Round(8f * scale);

            s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);

            for (int i = 0; i < all.Count; i++)
            {
                BgUniqueCardEntry u = all[i];
                if (!string.Equals(u.Kind, s_uniqueKind, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if ((s_uniqueKind == "T7" || s_uniqueKind == "S15") && BgGameTracker.LobbyRaces.Count > 0 && u.Races != null && u.Races.Count > 0)
                {
                    bool raceMatch = false;
                    for (int r = 0; r < u.Races.Count; r++)
                    {
                        if (u.Races[r] == 0 || u.Races[r] == 26 || BgGameTracker.LobbyRaces.Contains(u.Races[r]))
                        {
                            raceMatch = true;
                            break;
                        }
                    }
                    if (!raceMatch) continue;
                }

                if (s_uniqueKind == "Buddy" && s_buddiesOnlyLobby && BgGameTracker.LobbyHeroCardIds.Count > 0)
                {
                    if (string.IsNullOrEmpty(u.OwnerHeroCardId) || !BgGameTracker.LobbyHeroCardIds.Contains(u.OwnerHeroCardId))
                    {
                        continue;
                    }
                }

                string meta = string.Empty;
                if (u.Kind == "S15")
                {
                    string kw = BgDataStore.FormatKeywords(u.Keywords);
                    string rStr = BgDataStore.FormatRacesShort(u.Races);
                    meta = (u.Tier > 0 ? ("T" + u.Tier.ToString(CultureInfo.InvariantCulture)) : "S15") +
                        ((u.Atk > 0 || u.Hp > 0) ? (" · " + u.Atk.ToString(CultureInfo.InvariantCulture) + "/" + u.Hp.ToString(CultureInfo.InvariantCulture)) : "") +
                        (!string.IsNullOrEmpty(kw) ? (" · " + kw) : "") +
                        (!string.IsNullOrEmpty(rStr) ? (" · " + rStr) : "");
                }
                else if (u.Kind == "T7")
                {
                    string rStr = u.Races != null && u.Races.Count > 0 ? BgDataStore.GetRaceShortRu(u.Races[0]) : ModEntry.Loc("Нейтр", "Neut");
                    meta = "T7 · " + u.Atk.ToString(CultureInfo.InvariantCulture) + "/" + u.Hp.ToString(CultureInfo.InvariantCulture) + " · " + rStr;
                }
                else if (u.Kind == "Buddy")
                {
                    meta = "T" + u.Tier.ToString(CultureInfo.InvariantCulture) + " · " + u.Atk.ToString(CultureInfo.InvariantCulture) + "/" + u.Hp.ToString(CultureInfo.InvariantCulture) +
                        (!string.IsNullOrEmpty(u.OwnerHeroNameRu) ? (" · " + u.OwnerHeroNameRu) : "");
                }
                else if (u.Kind == "Prize")
                {
                    meta = ModEntry.Loc("Приз Новолуния", "Darkmoon Prize");
                }
                else
                {
                    meta = ModEntry.Loc("Награда за квест", "Quest Reward");
                }

                if (u.AvgPlacement > 0f)
                {
                    meta += ModEntry.Loc(" · Ср. ", " · Avg ") + u.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture);
                }

                string header = u.NameRu + "  (" + meta + ")";
                float h1 = s_sectionStyle.CalcHeight(new GUIContent(header), width - pad * 2f);
                float h2 = !string.IsNullOrEmpty(u.TextRu) ? s_bodyStyle.CalcHeight(new GUIContent(u.TextRu), width - pad * 2f) : 0f;
                float cardH = pad * 2f + h1 + h2 + 4f;

                if (!measureOnly)
                {
                    Rect box = new Rect(0f, y, width, cardH);
                    GUI.DrawTexture(box, s_cardBg, ScaleMode.StretchToFill, true);
                    s_sectionStyle.normal.textColor = new Color(0.96f, 0.84f, 0.51f, 1f);
                    GUI.Label(new Rect(pad, y + pad, width - pad * 2f, h1), header, s_sectionStyle);
                    if (h2 > 0f)
                    {
                        GUI.Label(new Rect(pad, y + pad + h1 + 2f, width - pad * 2f, h2), u.TextRu, s_bodyStyle);
                    }
                }

                y += cardH + Mathf.Round(5f * scale);
            }

            if (y == 0f && !measureOnly)
            {
                GUI.Label(new Rect(0, 8, width, 30), ModEntry.Loc("Нет карт в этом фильтре.", "No cards match this filter."), s_mutedStyle);
            }
            return y;
        }

        private static float RenderSeason(float width, float scale, Vector2 mouse, bool measureOnly)
        {
            if (s_seasonSubTab == 0) return RenderTimewarped(width, scale, measureOnly);
            return RenderHeroAndAnomaly(width, scale, measureOnly);
        }

        private static string GetTimewarpBannerTitle()
        {
            if (!BgGameTracker.InBgMatch)
            {
                return ModEntry.Loc("Хрономальная таверна · Х6 Малая и Х9 Ключевая", "Timewarped Tavern · T6 Minor & T9 Major");
            }
            int turn = BgGameTracker.Turn;
            if (turn < 6)
            {
                return ModEntry.Loc("Хрономальная таверна · Ход ", "Timewarped Tavern · Turn ") + turn +
                    ModEntry.Loc(" -> Малая на Х6", " -> Minor on T6");
            }
            if (turn == 6)
            {
                return ModEntry.Loc("МАЛАЯ ХРОНОМАЛИЯ · Ход 6 (сейчас!)", "MINOR TIMEWARP · Turn 6 (Now!)");
            }
            if (turn < 9)
            {
                return ModEntry.Loc("Хрономальная таверна · Ход ", "Timewarped Tavern · Turn ") + turn +
                    ModEntry.Loc(" -> Ключевая на Х9", " -> Major on T9");
            }
            if (turn == 9)
            {
                return ModEntry.Loc("КЛЮЧЕВАЯ ХРОНОМАЛИЯ · Ход 9 (сейчас!)", "MAJOR TIMEWARP · Turn 9 (Now!)");
            }
            return ModEntry.Loc("Хрономальная таверна · Ход ", "Timewarped Tavern · Turn ") + turn +
                ModEntry.Loc(" (Х6 и Х9 пройдены)", " (T6 & T9 visited)");
        }

        private static string GetTimewarpBannerBody()
        {
            if (!BgGameTracker.InBgMatch || BgGameTracker.Turn <= 6)
            {
                return ModEntry.Loc(
                    "Х6 Малая: 5 карт за Хронум (1–2), вкл. «Сила ...» (2-я сила героя) · Х9 Ключевая · Без обновления/заморозки.",
                    "T6 Minor: 5 cards for Chronum (1–2), incl. \"Power of ...\" (2nd Hero Power) · T9 Major · No Refresh/Freeze.");
            }
            return ModEntry.Loc(
                "Х9 Ключевая: 5 мощных карт за Хронум (1–3) под ваш стол · Триплеты только из одинаковых хронокарт.",
                "T9 Major: 5 build-tailored cards for Chronum (1–3) · Timewarped cards only triple with copies of themselves.");
        }

        private static bool MatchesTimewarpFilter(BgTimewarpEntry tw)
        {
            if (tw == null) return false;
            if (s_timewarpFilter == "all") return true;
            if (s_timewarpFilter == "minor") return tw.Turn <= 6 || string.Equals(tw.WarpTier, "Minor", StringComparison.OrdinalIgnoreCase);
            if (s_timewarpFilter == "major") return tw.Turn >= 9 || string.Equals(tw.WarpTier, "Major", StringComparison.OrdinalIgnoreCase);
            if (s_timewarpFilter == "hp") return string.Equals(tw.CardKind, "HeroPower", StringComparison.OrdinalIgnoreCase);
            if (s_timewarpFilter == "s15") return tw.IsNewS15;
            // "auto": in match show Minor on T1-6 and Major on T7+; out of match show all
            if (!BgGameTracker.InBgMatch) return true;
            if (BgGameTracker.Turn <= 6) return tw.Turn <= 6 || string.Equals(tw.WarpTier, "Minor", StringComparison.OrdinalIgnoreCase);
            return tw.Turn >= 9 || string.Equals(tw.WarpTier, "Major", StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesLobbyRaces(List<int> races)
        {
            if (BgGameTracker.LobbyRaces.Count == 0 || races == null || races.Count == 0)
            {
                return true;
            }
            for (int i = 0; i < races.Count; i++)
            {
                if (races[i] == 0 || races[i] == 26 || BgGameTracker.LobbyRaces.Contains(races[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static float RenderTimewarped(float width, float scale, bool measureOnly)
        {
            List<BgTimewarpEntry> list = BgDataStore.Db.Timewarped;
            float y = 0f;
            float pad = Mathf.Round(8f * scale);

            s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);

            // Live Season 15 Timewarped Tavern turn helper banner
            string bannerTitle = GetTimewarpBannerTitle();
            string bannerBody = GetTimewarpBannerBody();
            float bh1 = s_sectionStyle.CalcHeight(new GUIContent(bannerTitle), width - pad * 2f);
            float bh2 = s_bodyStyle.CalcHeight(new GUIContent(bannerBody), width - pad * 2f);
            float bCardH = pad * 2f + bh1 + bh2 + 4f;
            if (!measureOnly)
            {
                GUI.DrawTexture(new Rect(0f, y, width, bCardH), s_cardHighlightBg, ScaleMode.StretchToFill, true);
                s_sectionStyle.normal.textColor = new Color(0.96f, 0.84f, 0.51f, 1f);
                GUI.Label(new Rect(pad, y + pad, width - pad * 2f, bh1), bannerTitle, s_sectionStyle);
                GUI.Label(new Rect(pad, y + pad + bh1 + 2f, width - pad * 2f, bh2), bannerBody, s_bodyStyle);
            }
            y += bCardH + Mathf.Round(6f * scale);

            int shown = 0;
            int nonActiveShown = 0;
            bool truncated = false;
            const int MaxNonActiveShown = 90;

            for (int pass = 0; pass < 2; pass++)
            {
                bool activePass = (pass == 0);
                for (int i = 0; i < list.Count; i++)
                {
                    BgTimewarpEntry tw = list[i];
                    bool isActive = BgGameTracker.ActiveTimewarpCardIds.Contains(tw.CardId);
                    if (isActive != activePass) continue;

                    if (!activePass)
                    {
                        if (!MatchesTimewarpFilter(tw) || !MatchesLobbyRaces(tw.Races))
                        {
                            continue;
                        }
                        if (nonActiveShown >= MaxNonActiveShown)
                        {
                            truncated = true;
                            continue;
                        }
                        nonActiveShown++;
                    }

                    shown++;
                    string win = BgDataStore.FormatWarpShort(tw);
                    string header = (isActive ? ModEntry.Loc("[АКТИВНА] ", "[ACTIVE] ") : "") +
                        "[" + win + "] " + tw.NameRu +
                        (tw.IsNewS15 ? " [S15]" : "") +
                        (tw.AvgPlacement > 0f ? (ModEntry.Loc(" · Ср. ", " · Avg ") + tw.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture)) : "");

                    string races = BgDataStore.FormatRacesShort(tw.Races);
                    string kw = BgDataStore.FormatKeywords(tw.Keywords);
                    StringBuilder metaSb = new StringBuilder();
                    metaSb.Append(BgDataStore.FormatCardKind(tw.CardKind));
                    if (tw.Atk > 0 || tw.Hp > 0) metaSb.Append(" · ").Append(tw.Atk).Append("/").Append(tw.Hp);
                    if (!string.IsNullOrEmpty(races)) metaSb.Append(" · ").Append(races);
                    if (!string.IsNullOrEmpty(kw)) metaSb.Append(" · ").Append(kw);
                    if (tw.DataPoints > 0) metaSb.Append(ModEntry.Loc(" · Игр: ", " · Games: ")).Append(tw.DataPoints);
                    string metaLine = metaSb.ToString();

                    float h1 = s_sectionStyle.CalcHeight(new GUIContent(header), width - pad * 2f);
                    float h2 = !string.IsNullOrEmpty(tw.TextRu) ? s_bodyStyle.CalcHeight(new GUIContent(tw.TextRu), width - pad * 2f) : 0f;
                    float h3 = metaLine.Length > 0 ? s_mutedStyle.CalcHeight(new GUIContent(metaLine), width - pad * 2f) : 0f;
                    float cardH = pad * 2f + h1 + h2 + h3 + 6f;

                    if (!measureOnly)
                    {
                        Rect box = new Rect(0f, y, width, cardH);
                        GUI.DrawTexture(box, isActive ? s_cardHighlightBg : s_cardBg, ScaleMode.StretchToFill, true);
                        s_sectionStyle.normal.textColor = isActive
                            ? new Color(0.32f, 0.85f, 0.55f, 1f)
                            : (tw.IsNewS15 ? new Color(0.50f, 0.82f, 1f, 1f) : new Color(0.96f, 0.84f, 0.51f, 1f));
                        GUI.Label(new Rect(pad, y + pad, width - pad * 2f, h1), header, s_sectionStyle);
                        if (h2 > 0f)
                        {
                            GUI.Label(new Rect(pad, y + pad + h1 + 2f, width - pad * 2f, h2), tw.TextRu, s_bodyStyle);
                        }
                        if (h3 > 0f)
                        {
                            GUI.Label(new Rect(pad, y + pad + h1 + h2 + 4f, width - pad * 2f, h3), metaLine, s_mutedStyle);
                        }
                    }

                    y += cardH + Mathf.Round(5f * scale);
                }
            }

            if (truncated)
            {
                string note = ModEntry.Loc("Показаны топ-90 карт (полный поиск — в Справочнике БГ лаунчера).", "Showing top 90 cards (use Launcher BG Reference for full search).");
                float nh = s_mutedStyle.CalcHeight(new GUIContent(note), width - pad * 2f) + 6f;
                if (!measureOnly)
                {
                    GUI.Label(new Rect(pad, y, width - pad * 2f, nh), note, s_mutedStyle);
                }
                y += nh;
            }

            if (shown == 0)
            {
                if (!measureOnly)
                {
                    GUI.Label(new Rect(0, y, width, 28), ModEntry.Loc("Нет карт Хрономалии под выбранный фильтр. Обновите базу БГ в лаунчере.", "No Timewarped cards match this filter. Update BG DB in Launcher."), s_mutedStyle);
                }
                y += 30f;
            }
            return y;
        }

        private static float RenderHeroAndAnomaly(float width, float scale, bool measureOnly)
        {
            float y = 0f;
            float pad = Mathf.Round(8f * scale);
            s_sectionStyle.fontSize = Mathf.RoundToInt(12f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(11f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(10.5f * scale);

            BgHeroEntry hero = BgDataStore.FindHero(BgGameTracker.LocalHeroCardId);

            if (hero != null)
            {
                float adj = BgDataStore.ComputeAdjustedPlacement(hero, BgGameTracker.LobbyRaces);
                string title = "[" + hero.Tier + "] " + hero.NameRu;
                string info = ModEntry.Loc("Баз. ср. место: ", "Base Avg: ") + hero.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture) +
                    ModEntry.Loc(" · В этом лобби: ", " · Lobby Adj: ") + adj.ToString("0.00", CultureInfo.InvariantCulture) +
                    (!string.IsNullOrEmpty(hero.CurveName) ? (ModEntry.Loc("\nКривая: ", "\nCurve: ") + hero.CurveName) : "") +
                    (!string.IsNullOrEmpty(hero.Tip) ? (ModEntry.Loc("\nСовет: ", "\nTip: ") + hero.Tip) : "");
                float h1 = s_sectionStyle.CalcHeight(new GUIContent(title), width - pad * 2f);
                float h2 = s_bodyStyle.CalcHeight(new GUIContent(info), width - pad * 2f);
                float cardH = pad * 2f + h1 + h2 + 6f;

                if (!measureOnly)
                {
                    GUI.DrawTexture(new Rect(0, y, width, cardH), s_cardBg, ScaleMode.StretchToFill, true);
                    s_sectionStyle.normal.textColor = TierColor(hero.Tier);
                    GUI.Label(new Rect(pad, y + pad, width - pad * 2f, h1), title, s_sectionStyle);
                    GUI.Label(new Rect(pad, y + pad + h1 + 3f, width - pad * 2f, h2), info, s_bodyStyle);
                }
                y += cardH + Mathf.Round(8f * scale);
            }
            else if (!measureOnly)
            {
                GUI.Label(new Rect(0, y, width, 24), ModEntry.Loc("Герой определится после начала матча.", "Hero info will appear after match starts."), s_mutedStyle);
                y += 28f;
            }

            BgAnomalyEntry anom = null;
            if (!string.IsNullOrEmpty(BgGameTracker.AnomalyCardId))
            {
                BgDataStore.AnomaliesByCardId.TryGetValue(BgGameTracker.AnomalyCardId, out anom);
            }
            if (anom != null)
            {
                string atitle = ModEntry.Loc("Аномалия: ", "Anomaly: ") + anom.NameRu;
                string ainfo = anom.TextRu + (!string.IsNullOrEmpty(anom.Tip) ? (ModEntry.Loc("\nСовет: ", "\nTip: ") + anom.Tip) : "");
                float h1 = s_sectionStyle.CalcHeight(new GUIContent(atitle), width - pad * 2f);
                float h2 = s_bodyStyle.CalcHeight(new GUIContent(ainfo), width - pad * 2f);
                float cardH = pad * 2f + h1 + h2 + 6f;
                if (!measureOnly)
                {
                    GUI.DrawTexture(new Rect(0, y, width, cardH), s_cardBg, ScaleMode.StretchToFill, true);
                    s_sectionStyle.normal.textColor = new Color(0.55f, 0.80f, 1f, 1f);
                    GUI.Label(new Rect(pad, y + pad, width - pad * 2f, h1), atitle, s_sectionStyle);
                    GUI.Label(new Rect(pad, y + pad + h1 + 3f, width - pad * 2f, h2), ainfo, s_bodyStyle);
                }
                y += cardH + Mathf.Round(8f * scale);
            }
            return y;
        }

        private static float RenderBoards(float width, float scale, Vector2 mouse, bool measureOnly)
        {
            float y = 0f;
            float pad = Mathf.Round(6f * scale);
            s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);

            if (BgGameTracker.Players.Count == 0)
            {
                if (!measureOnly)
                {
                    GUI.Label(new Rect(0, 8, width, 30), ModEntry.Loc("Таблица соперников появится во время матча БГ.", "Lobby leaderboard will appear during a BG match."), s_mutedStyle);
                }
                return 36f;
            }

            // Default selection to next opponent
            if (s_selectedPlayerId <= 0)
            {
                for (int i = 0; i < BgGameTracker.Players.Count; i++)
                {
                    if (BgGameTracker.Players[i].IsNextOpponent)
                    {
                        s_selectedPlayerId = BgGameTracker.Players[i].PlayerId;
                        break;
                    }
                }
            }

            float rowH = Mathf.Round(24f * scale);
            for (int i = 0; i < BgGameTracker.Players.Count; i++)
            {
                BgOpponentInfo p = BgGameTracker.Players[i];
                bool selected = (p.PlayerId == s_selectedPlayerId);
                bool hasSnap = BgGameTracker.OpponentBoards.ContainsKey(p.PlayerId);

                if (!measureOnly)
                {
                    Rect row = new Rect(0, y, width, rowH);
                    GUI.DrawTexture(row, selected ? s_cardHighlightBg : s_cardBg, ScaleMode.StretchToFill, true);

                    string memTag = string.Empty;
                    if (BgGameTracker.LastCombat != null && !p.IsLocalPlayer &&
                        (p.PlayerId == BgGameTracker.LastCombat.OpponentPlayerId ||
                         (!string.IsNullOrEmpty(BgGameTracker.LastCombat.OpponentHeroCardId) &&
                          string.Equals(p.HeroCardId, BgGameTracker.LastCombat.OpponentHeroCardId, StringComparison.OrdinalIgnoreCase))))
                    {
                        if (BgGameTracker.LastCombat.Outcome > 0)
                        {
                            memTag = " [+" + BgGameTracker.LastCombat.Damage.ToString(CultureInfo.InvariantCulture) + "]";
                        }
                        else if (BgGameTracker.LastCombat.Outcome < 0)
                        {
                            memTag = " [-" + BgGameTracker.LastCombat.Damage.ToString(CultureInfo.InvariantCulture) + "]";
                        }
                        else
                        {
                            memTag = " [0]";
                        }
                    }

                    string line = "#" + p.Place.ToString(CultureInfo.InvariantCulture) + " " + p.HeroNameRu +
                        " · T" + p.TechLevel.ToString(CultureInfo.InvariantCulture) + " · " + p.Hp.ToString(CultureInfo.InvariantCulture) + "+" + p.Armor.ToString(CultureInfo.InvariantCulture) + " HP" +
                        (p.IsNextOpponent ? ModEntry.Loc(" [СЛЕД.]", " [NEXT]") : (p.IsLocalPlayer ? ModEntry.Loc(" [ВЫ]", " [YOU]") : "")) +
                        (hasSnap ? ModEntry.Loc(" [стол]", " [board]") : "") + memTag;

                    s_bodyStyle.normal.textColor = p.IsNextOpponent
                        ? new Color(1f, 0.78f, 0.35f, 1f)
                        : (p.IsLocalPlayer ? new Color(0.45f, 0.88f, 0.60f, 1f) : new Color(0.92f, 0.94f, 0.98f, 1f));
                    GUI.Label(new Rect(pad, y + 3f, width - pad * 2f, rowH - 6f), line, s_bodyStyle);

                    if (Event.current != null && Event.current.type == EventType.MouseUp && Event.current.button == 0 && row.Contains(mouse))
                    {
                        s_selectedPlayerId = p.PlayerId;
                        Event.current.Use();
                    }
                }
                y += rowH + 3f;
            }

            y += Mathf.Round(6f * scale);

            BgOpponentBoardSnapshot snap;
            if (s_selectedPlayerId > 0 && BgGameTracker.OpponentBoards.TryGetValue(s_selectedPlayerId, out snap))
            {
                string hdr = ModEntry.Loc("Последний известный стол (ход ", "Last seen board (Turn ") + snap.TurnSeen.ToString(CultureInfo.InvariantCulture) + "):";
                int cols = 4;
                float gap = Mathf.Round(6f * scale);
                float cW = Mathf.Floor((width - pad * 2f - gap * (cols - 1)) / cols);
                float cH = Mathf.Round(106f * scale);
                int rows = Math.Max(1, (snap.Minions.Count + cols - 1) / cols);
                float headerH = Mathf.Round(22f * scale);
                float cardH = pad * 2f + headerH + rows * cH + (rows - 1) * gap;

                if (!measureOnly)
                {
                    GUI.DrawTexture(new Rect(0, y, width, cardH), s_cardBg, ScaleMode.StretchToFill, true);
                    s_sectionStyle.normal.textColor = new Color(0.96f, 0.84f, 0.51f, 1f);
                    GUI.Label(new Rect(pad, y + pad, width - pad * 2f, headerH), hdr, s_sectionStyle);

                    float baseY = y + pad + headerH;
                    for (int m = 0; m < snap.Minions.Count; m++)
                    {
                        int col = m % cols;
                        int rowIdx = m / cols;
                        Rect mr = new Rect(pad + col * (cW + gap), baseY + rowIdx * (cH + gap), cW, cH);
                        DrawMinionPortraitCard(mr, snap.Minions[m], scale, mouse);
                    }
                }
                y += cardH + 6f;
            }
            else if (!measureOnly)
            {
                GUI.Label(new Rect(0, y, width, 24), ModEntry.Loc("Стол соперника сохранится после первого боя с ним.", "Opponent board will be saved after your first combat."), s_mutedStyle);
                y += 28f;
            }

            s_bodyStyle.normal.textColor = new Color(0.92f, 0.94f, 0.98f, 1f);
            return y;
        }

        private static void DrawLeaderboardHoverBoard(float scale)
        {
            BgOpponentInfo opp = null;
            for (int i = 0; i < BgGameTracker.Players.Count; i++)
            {
                if (BgGameTracker.Players[i].PlayerId == BgGameTracker.HoveredPlayerId)
                {
                    opp = BgGameTracker.Players[i];
                    break;
                }
            }
            if (opp == null || opp.IsLocalPlayer) return;

            BgOpponentBoardSnapshot snap;
            BgGameTracker.OpponentBoards.TryGetValue(opp.PlayerId, out snap);

            int cardCount = (snap != null && snap.Minions.Count > 0) ? Math.Min(7, snap.Minions.Count) : 0;
            float pad = Mathf.Round(10f * scale);
            float cardW = Mathf.Round(86f * scale);
            float cardH = Mathf.Round(112f * scale);
            float gap = Mathf.Round(6f * scale);
            float headerH = Mathf.Round(24f * scale);

            float contentW = cardCount > 0
                ? Math.Max(Mathf.Round(340f * scale), cardCount * cardW + (cardCount - 1) * gap)
                : Mathf.Round(340f * scale);
            float popupW = contentW + pad * 2f;
            float popupH = cardCount > 0
                ? (pad * 2f + headerH + Mathf.Round(4f * scale) + cardH)
                : (pad * 2f + headerH + Mathf.Round(26f * scale));

            float px = Mathf.Clamp((Screen.width - popupW) * 0.5f, 8f, Math.Max(8f, Screen.width - popupW - 8f));
            float py = Mathf.Round(8f * scale);

            Rect box = new Rect(px, py, popupW, popupH);
            Rect topHdr = new Rect(px, py, popupW, headerH + Mathf.Round(6f * scale));

            GUI.depth = -965;
            Color prev = GUI.color;
            try
            {
                GUI.color = new Color(1f, 1f, 1f, 0.97f);
                GUI.DrawTexture(box, s_panelBg, ScaleMode.StretchToFill, true);
                GUI.DrawTexture(topHdr, s_headerBg, ScaleMode.StretchToFill, true);

                string seenTxt = snap != null
                    ? (ModEntry.Loc("Стол на ходе ", "Board on Turn ") + snap.TurnSeen.ToString(CultureInfo.InvariantCulture))
                    : ModEntry.Loc("Ещё не встречались в бою", "Not fought yet");
                string title = "#" + opp.Place.ToString(CultureInfo.InvariantCulture) + " " + opp.HeroNameRu + " · T" + opp.TechLevel.ToString(CultureInfo.InvariantCulture) +
                    " · " + opp.Hp.ToString(CultureInfo.InvariantCulture) + "+" + opp.Armor.ToString(CultureInfo.InvariantCulture) + " HP · " + seenTxt;
                s_titleStyle.fontSize = Mathf.RoundToInt(12f * scale);
                s_titleStyle.normal.textColor = new Color(0.96f, 0.84f, 0.51f, 1f);
                GUI.Label(new Rect(px + pad, py + Mathf.Round(3f * scale), popupW - pad * 2f, headerH), title, s_titleStyle);

                if (cardCount > 0)
                {
                    float rowW = cardCount * cardW + (cardCount - 1) * gap;
                    float startX = px + (popupW - rowW) * 0.5f;
                    float startY = topHdr.yMax + Mathf.Round(6f * scale);
                    for (int i = 0; i < cardCount; i++)
                    {
                        Rect cr = new Rect(startX + i * (cardW + gap), startY, cardW, cardH);
                        DrawMinionPortraitCard(cr, snap.Minions[i], scale, s_screenMouse);
                    }
                }
                else
                {
                    s_mutedStyle.fontSize = Mathf.RoundToInt(11f * scale);
                    GUI.Label(new Rect(px + pad, topHdr.yMax + Mathf.Round(4f * scale), popupW - pad * 2f, Mathf.Round(22f * scale)),
                        ModEntry.Loc("Последний стол появится после первого боя с этим соперником.", "Last board will appear after your first combat against this opponent."), s_mutedStyle);
                }
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private static void DrawOpponentMemoryBadge(float scale)
        {
            BgLastCombatResult lc = BgGameTracker.LastCombat;
            if (lc == null) return;

            BgOpponentInfo opp = null;
            for (int i = 0; i < BgGameTracker.Players.Count; i++)
            {
                BgOpponentInfo p = BgGameTracker.Players[i];
                if (p.IsLocalPlayer) continue;
                if ((lc.OpponentPlayerId > 0 && p.PlayerId == lc.OpponentPlayerId) ||
                    (!string.IsNullOrEmpty(lc.OpponentHeroCardId) &&
                     string.Equals(p.HeroCardId, lc.OpponentHeroCardId, StringComparison.OrdinalIgnoreCase)))
                {
                    opp = p;
                    break;
                }
            }

            if (opp == null || !opp.HasTileScreenPos)
            {
                return;
            }

            string label = lc.Outcome > 0
                ? ("+" + lc.Damage.ToString(CultureInfo.InvariantCulture))
                : (lc.Outcome < 0
                    ? ("-" + lc.Damage.ToString(CultureInfo.InvariantCulture))
                    : "0");

            float bw = Mathf.Round(34f * scale);
            float bh = Mathf.Round(22f * scale);
            float bx = Mathf.Max(4f, opp.TileScreenX - Mathf.Round(66f * scale));
            float by = Mathf.Clamp(opp.TileScreenY - bh * 0.5f, 4f, Math.Max(4f, Screen.height - bh - 4f));

            Texture2D border = lc.Outcome > 0 ? s_memWinTex : (lc.Outcome < 0 ? s_memLossTex : s_memDrawTex);
            Color txtCol = lc.Outcome > 0
                ? new Color(0.32f, 0.90f, 0.56f, 1f)
                : (lc.Outcome < 0 ? new Color(0.95f, 0.38f, 0.42f, 1f) : new Color(0.76f, 0.74f, 0.70f, 1f));

            Rect outer = new Rect(bx, by, bw, bh);
            Rect inner = new Rect(bx + 1.5f, by + 1.5f, bw - 3f, bh - 3f);

            GUI.depth = -960;
            Color prev = GUI.color;
            try
            {
                GUI.color = new Color(1f, 1f, 1f, 0.95f);
                GUI.DrawTexture(outer, border, ScaleMode.StretchToFill, true);
                GUI.DrawTexture(inner, s_panelBg, ScaleMode.StretchToFill, true);

                s_badgeStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                s_badgeStyle.fontStyle = FontStyle.Bold;
                s_badgeStyle.normal.textColor = txtCol;
                GUI.Label(outer, label, s_badgeStyle);
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private static void DrawMinionPortraitCard(Rect rect, BgOpponentMinion mn, float scale, Vector2 mouse)
        {
            if (mn == null) return;

            bool hasShield = !string.IsNullOrEmpty(mn.Keywords) &&
                (mn.Keywords.IndexOf("Щит", StringComparison.Ordinal) >= 0 || mn.Keywords.IndexOf("Shield", StringComparison.Ordinal) >= 0);
            Texture2D borderTex = mn.Golden ? s_goldBorderTex : (hasShield ? s_shieldBorderTex : s_slateBorderTex);

            GUI.DrawTexture(rect, borderTex, ScaleMode.StretchToFill, true);
            Rect inner = new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width - 3f, rect.height - 3f);
            GUI.DrawTexture(inner, s_cardBg, ScaleMode.StretchToFill, true);

            float artH = Mathf.Round(inner.height * 0.56f);
            Rect artRect = new Rect(inner.x + 2f, inner.y + 2f, inner.width - 4f, artH);
            Texture portrait = BgPortraitCache.GetTexture(mn.CardId);
            if (portrait != null)
            {
                GUI.DrawTexture(artRect, portrait, ScaleMode.ScaleAndCrop, true);
            }
            else
            {
                GUI.DrawTexture(artRect, s_headerBg, ScaleMode.StretchToFill, true);
            }

            // Stats pills over bottom corners of portrait
            float pillW = Mathf.Round(Math.Max(22f, inner.width * 0.34f));
            float pillH = Mathf.Round(16f * scale);
            float pillY = artRect.yMax - pillH + 1f;

            Rect atkRect = new Rect(artRect.x, pillY, pillW, pillH);
            Rect hpRect = new Rect(artRect.xMax - pillW, pillY, pillW, pillH);
            GUI.DrawTexture(atkRect, s_atkBgTex, ScaleMode.StretchToFill, true);
            GUI.DrawTexture(hpRect, s_hpBgTex, ScaleMode.StretchToFill, true);

            s_badgeStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_badgeStyle.fontStyle = FontStyle.Bold;
            s_badgeStyle.normal.textColor = Color.white;
            GUI.Label(atkRect, mn.Atk.ToString(CultureInfo.InvariantCulture), s_badgeStyle);
            GUI.Label(hpRect, mn.Hp.ToString(CultureInfo.InvariantCulture), s_badgeStyle);

            // Keywords badge or golden tag + name below art
            float textY = artRect.yMax + Mathf.Round(2f * scale);
            float textH = inner.yMax - textY - 2f;
            string nameLine = (mn.Golden ? ModEntry.Loc("[З] ", "[G] ") : "") + mn.NameRu;
            if (!string.IsNullOrEmpty(mn.Keywords))
            {
                nameLine += "\n" + mn.Keywords;
            }
            s_mutedStyle.fontSize = Mathf.RoundToInt(9.5f * scale);
            s_mutedStyle.normal.textColor = mn.Golden ? new Color(0.98f, 0.86f, 0.48f, 1f) : new Color(0.90f, 0.93f, 0.98f, 1f);
            GUI.Label(new Rect(inner.x + 3f, textY, inner.width - 6f, textH), nameLine, s_mutedStyle);
            s_mutedStyle.normal.textColor = new Color(0.62f, 0.69f, 0.82f, 1f);

            if (rect.Contains(mouse))
            {
                s_hoverTooltip = (mn.Golden ? ModEntry.Loc("[Золотая] ", "[Golden] ") : "") + mn.NameRu + " — " + mn.Atk.ToString(CultureInfo.InvariantCulture) + "/" + mn.Hp.ToString(CultureInfo.InvariantCulture) +
                    (!string.IsNullOrEmpty(mn.Keywords) ? (ModEntry.Loc("\nСвойства: ", "\nKeywords: ") + mn.Keywords) : "");
            }
        }

        private static void DrawFloatingTooltip(Vector2 mouse, string text, float scale)
        {
            if (string.IsNullOrEmpty(text)) return;

            GUI.depth = -995;
            Color prev = GUI.color;
            try
            {
                float maxW = Mathf.Round(300f * scale);
                float pad = Mathf.Round(8f * scale);
                s_bodyStyle.fontSize = Mathf.RoundToInt(11f * scale);
                s_bodyStyle.normal.textColor = new Color(0.95f, 0.97f, 1f, 1f);

                GUIContent content = new GUIContent(text);
                Vector2 sz = s_bodyStyle.CalcSize(content);
                float boxW = Mathf.Min(maxW, sz.x + pad * 2f);
                float textH = s_bodyStyle.CalcHeight(content, boxW - pad * 2f);
                float boxH = textH + pad * 2f;

                float x = mouse.x + Mathf.Round(14f * scale);
                float y = mouse.y + Mathf.Round(18f * scale);
                if (x + boxW > Screen.width - 6f) x = Math.Max(6f, mouse.x - boxW - 10f);
                if (y + boxH > Screen.height - 6f) y = Math.Max(6f, mouse.y - boxH - 10f);

                Rect bg = new Rect(x, y, boxW, boxH);
                GUI.color = Color.white;
                GUI.DrawTexture(bg, s_goldBorderTex, ScaleMode.StretchToFill, true);
                GUI.DrawTexture(new Rect(bg.x + 1f, bg.y + 1f, bg.width - 2f, bg.height - 2f), s_tooltipBg, ScaleMode.StretchToFill, true);
                GUI.Label(new Rect(bg.x + pad, bg.y + pad, bg.width - pad * 2f, textH + 2f), text, s_bodyStyle);
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private static float RenderHistory(float width, float scale, bool measureOnly)
        {
            List<BgMatchRecord> matches = BgDataStore.History != null && BgDataStore.History.Matches != null
                ? BgDataStore.History.Matches
                : new List<BgMatchRecord>();

            float y = 0f;
            float pad = Mathf.Round(8f * scale);
            s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);

            if (matches.Count == 0)
            {
                if (!measureOnly)
                {
                    GUI.Label(new Rect(0, 8, width, 30), ModEntry.Loc("Завершённые матчи БГ будут сохраняться здесь автоматически.", "Completed BG matches will appear here automatically."), s_mutedStyle);
                }
                return 36f;
            }

            int sumPlace = 0;
            int counted = 0;
            int top4 = 0;
            int top1 = 0;
            for (int i = 0; i < matches.Count; i++)
            {
                if (matches[i].Placement > 0)
                {
                    sumPlace += matches[i].Placement;
                    counted++;
                    if (matches[i].Placement <= 4) top4++;
                    if (matches[i].Placement == 1) top1++;
                }
            }

            string summary = counted > 0
                ? string.Format(CultureInfo.InvariantCulture,
                    ModEntry.Loc("Матчей: {0} · Ср. место: {1:0.00} · Топ-4: {2}% · 1-е: {3}%", "Matches: {0} · Avg: {1:0.00} · Top-4: {2}% · 1st: {3}%"),
                    matches.Count, (float)sumPlace / counted, (top4 * 100) / counted, (top1 * 100) / counted)
                : (ModEntry.Loc("Записано матчей: ", "Matches recorded: ") + matches.Count.ToString(CultureInfo.InvariantCulture));

            float sumH = Mathf.Round(28f * scale);
            if (!measureOnly)
            {
                GUI.DrawTexture(new Rect(0, y, width, sumH), s_cardHighlightBg, ScaleMode.StretchToFill, true);
                s_sectionStyle.normal.textColor = new Color(0.96f, 0.84f, 0.51f, 1f);
                GUI.Label(new Rect(pad, y + 5f, width - pad * 2f, sumH - 8f), summary, s_sectionStyle);
            }
            y += sumH + Mathf.Round(6f * scale);

            for (int i = 0; i < Math.Min(25, matches.Count); i++)
            {
                BgMatchRecord r = matches[i];
                string hLine = (r.Placement > 0 ? ("#" + r.Placement.ToString(CultureInfo.InvariantCulture) + " ") : "") + r.HeroName + " · " + r.Turns.ToString(CultureInfo.InvariantCulture) + ModEntry.Loc(" х. (", "t (") + r.DateUtc + ")";
                string bLine = (r.FinalBoard != null && r.FinalBoard.Count > 0) ? string.Join(", ", r.FinalBoard.ToArray()) : string.Empty;
                float h1 = s_bodyStyle.CalcHeight(new GUIContent(hLine), width - pad * 2f);
                float h2 = bLine.Length > 0 ? s_mutedStyle.CalcHeight(new GUIContent(bLine), width - pad * 2f) : 0f;
                float cardH = pad * 2f + h1 + h2 + 4f;
                if (!measureOnly)
                {
                    GUI.DrawTexture(new Rect(0, y, width, cardH), s_cardBg, ScaleMode.StretchToFill, true);
                    GUI.Label(new Rect(pad, y + pad, width - pad * 2f, h1), hLine, s_bodyStyle);
                    if (h2 > 0f)
                    {
                        GUI.Label(new Rect(pad, y + pad + h1 + 2f, width - pad * 2f, h2), bLine, s_mutedStyle);
                    }
                }
                y += cardH + Mathf.Round(4f * scale);
            }

            return y;
        }

        private static bool DrawMiniBtn(Rect r, string text, bool hovered, bool active, float scale)
        {
            Texture2D bg = active ? s_tabActive : (hovered ? s_cardHighlightBg : s_tabNormal);
            GUI.DrawTexture(r, bg, ScaleMode.StretchToFill, true);
            s_tabStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_tabStyle.normal.textColor = active
                ? new Color(0.98f, 0.88f, 0.56f, 1f)
                : (hovered ? Color.white : new Color(0.78f, 0.83f, 0.92f, 1f));
            GUI.Label(r, text, s_tabStyle);

            if (Event.current != null && Event.current.type == EventType.MouseUp && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
            {
                Event.current.Use();
                return true;
            }
            return false;
        }

        private static Color TierColor(string tier)
        {
            if (tier == "S") return new Color(0.98f, 0.82f, 0.35f, 1f);
            if (tier == "A") return new Color(0.35f, 0.85f, 0.55f, 1f);
            if (tier == "B") return new Color(0.45f, 0.76f, 0.98f, 1f);
            return new Color(0.75f, 0.79f, 0.86f, 1f);
        }

        private static void EnsureAssets()
        {
            if (s_cyrillicFont == null && Time.realtimeSinceStartup >= s_nextFontSearchTime)
            {
                s_nextFontSearchTime = Time.realtimeSinceStartup + 1.0f;
                s_cyrillicFont = FindCyrillicFont();
            }

            if (s_panelBg == null)
            {
                s_panelBg = MakeSolidTex(new Color(0.085f, 0.075f, 0.065f, 0.96f));
                s_headerBg = MakeSolidTex(new Color(0.115f, 0.100f, 0.085f, 1f));
                s_cardBg = MakeSolidTex(new Color(0.130f, 0.115f, 0.098f, 0.96f));
                s_cardHighlightBg = MakeSolidTex(new Color(0.185f, 0.160f, 0.130f, 0.98f));
                s_tabNormal = MakeSolidTex(new Color(0.145f, 0.125f, 0.105f, 1f));
                s_tabActive = MakeSolidTex(new Color(0.250f, 0.195f, 0.105f, 1f));
                s_goldBorderTex = MakeSolidTex(new Color(0.90f, 0.66f, 0.23f, 0.90f));
                s_shieldBorderTex = MakeSolidTex(new Color(0.15f, 0.72f, 0.68f, 0.92f));
                s_slateBorderTex = MakeSolidTex(new Color(0.28f, 0.24f, 0.20f, 0.90f));
                s_atkBgTex = MakeSolidTex(new Color(0.72f, 0.45f, 0.09f, 0.95f));
                s_hpBgTex = MakeSolidTex(new Color(0.66f, 0.15f, 0.17f, 0.95f));
                s_tooltipBg = MakeSolidTex(new Color(0.075f, 0.065f, 0.055f, 0.98f));
                s_memWinTex = MakeSolidTex(new Color(0.24f, 0.78f, 0.49f, 0.96f));
                s_memLossTex = MakeSolidTex(new Color(0.88f, 0.34f, 0.39f, 0.96f));
                s_memDrawTex = MakeSolidTex(new Color(0.46f, 0.43f, 0.39f, 0.92f));
            }

            if (s_titleStyle == null)
            {
                s_titleStyle = new GUIStyle();
                s_titleStyle.alignment = TextAnchor.MiddleLeft;
                s_titleStyle.fontStyle = FontStyle.Bold;

                s_sectionStyle = new GUIStyle();
                s_sectionStyle.wordWrap = true;
                s_sectionStyle.fontStyle = FontStyle.Bold;

                s_bodyStyle = new GUIStyle();
                s_bodyStyle.wordWrap = true;
                s_bodyStyle.normal.textColor = new Color(0.95f, 0.93f, 0.88f, 1f);

                s_mutedStyle = new GUIStyle();
                s_mutedStyle.wordWrap = true;
                s_mutedStyle.normal.textColor = new Color(0.68f, 0.63f, 0.56f, 1f);

                s_tabStyle = new GUIStyle();
                s_tabStyle.alignment = TextAnchor.MiddleCenter;
                s_tabStyle.fontStyle = FontStyle.Bold;

                s_badgeStyle = new GUIStyle();
                s_badgeStyle.alignment = TextAnchor.MiddleCenter;
            }
        }

        private static Font FindCyrillicFont()
        {
            try
            {
                if (GUI.skin != null && GUI.skin.font != null && GUI.skin.font.HasCharacter('Я'))
                {
                    return GUI.skin.font;
                }

                Font[] fonts = Resources.FindObjectsOfTypeAll<Font>();
                Font fallback = null;
                for (int i = 0; i < fonts.Length; i++)
                {
                    Font f = fonts[i];
                    if (f == null || !f.HasCharacter('Я')) continue;
                    if (f.dynamic && f.HasCharacter('A')) return f;
                    if (fallback == null) fallback = f;
                }
                return fallback;
            }
            catch
            {
                return null;
            }
        }

        private static Texture2D MakeSolidTex(Color c)
        {
            Texture2D tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.SetPixel(0, 0, c);
            tex.Apply();
            return tex;
        }
    }

    internal sealed class BgMiniJson
    {
        private readonly string _s;
        private int _pos;

        private BgMiniJson(string s)
        {
            _s = s ?? string.Empty;
        }

        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            return new BgMiniJson(json).ParseValue();
        }

        public static string GetStr(Dictionary<string, object> dict, string key)
        {
            object val;
            if (dict == null || !dict.TryGetValue(key, out val) || val == null) return string.Empty;
            return val as string ?? Convert.ToString(val, CultureInfo.InvariantCulture);
        }

        public static int GetInt(Dictionary<string, object> dict, string key, int def)
        {
            object val;
            if (dict == null || !dict.TryGetValue(key, out val) || val == null) return def;
            return AsInt(val, def);
        }

        public static bool GetBool(Dictionary<string, object> dict, string key)
        {
            object val;
            if (dict == null || !dict.TryGetValue(key, out val) || val == null) return false;
            if (val is bool) return (bool)val;
            if (val is int) return (int)val != 0;
            if (val is long) return (long)val != 0L;
            if (val is double) return Math.Abs((double)val) > 0.0001;
            string s = val as string;
            return s != null && (string.Equals(s, "true", StringComparison.OrdinalIgnoreCase) || s == "1");
        }

        public static float GetFloat(Dictionary<string, object> dict, string key, float def)
        {
            object val;
            if (dict == null || !dict.TryGetValue(key, out val) || val == null) return def;
            if (val is double) return (float)(double)val;
            if (val is float) return (float)val;
            if (val is int) return (int)val;
            if (val is long) return (long)val;
            float parsed;
            if (float.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return def;
        }

        public static List<object> GetList(Dictionary<string, object> dict, string key)
        {
            object val;
            if (dict == null || !dict.TryGetValue(key, out val)) return null;
            return val as List<object>;
        }

        public static int AsInt(object val, int def)
        {
            if (val == null) return def;
            if (val is int) return (int)val;
            if (val is long) return (int)(long)val;
            if (val is double) return (int)(double)val;
            int parsed;
            if (int.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }
            return def;
        }

        public static string Quote(string s)
        {
            if (s == null) return "\"\"";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\b') sb.Append("\\b");
                else if (c == '\f') sb.Append("\\f");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 0x20)
                {
                    sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    sb.Append(c);
                }
            }
            sb.Append('"');
            return sb.ToString();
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
            if (MatchWord("true")) return true;
            if (MatchWord("false")) return false;
            if (MatchWord("null")) return null;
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
