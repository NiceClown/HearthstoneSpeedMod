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

        public static string ResolveCardId(int dbfId)
        {
            if (dbfId <= 0) return null;
            BgCardRef cr;
            if (CardRefsByDbfId.TryGetValue(dbfId, out cr) && !string.IsNullOrEmpty(cr.CardId))
            {
                return cr.CardId;
            }
            return null;
        }

        public static BgCardRef ResolveCardRef(int dbfId)
        {
            if (dbfId <= 0) return null;
            BgCardRef cr;
            if (CardRefsByDbfId.TryGetValue(dbfId, out cr))
            {
                return cr;
            }
            return null;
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
        private const int MaxEntries = 256;
        private const int MaxLoadsPerFrame = 4;
        private static readonly Dictionary<string, Texture> s_textures = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> s_lruOrder = new List<string>();
        private static readonly List<IDisposable> s_ownedDisposables = new List<IDisposable>();
        private static int s_loadsThisFrame;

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
        private static MethodInfo s_cardDefGetPortraitMat;
        private static MethodInfo s_cardDefGetLeaderboardMat;
        private static MethodInfo s_cardDefGetBuddyMat;
        private static MethodInfo s_cardDefGetQuestRewardMat;
        private static MethodInfo s_cardDefGetBgSpellMat;
        private static object s_tagPremiumNormal;
        private static PropertyInfo s_texHandleAssetProp;
        private static PropertyInfo s_matHandleAssetProp;

        public static void BeginFrame()
        {
            s_loadsThisFrame = 0;
        }

        public static void Clear()
        {
            s_textures.Clear();
            s_lruOrder.Clear();
            s_loadsThisFrame = 0;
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
            if (s_textures.TryGetValue(cardId, out existing))
            {
                // Permanently-null cached miss: do not retry DefLoader 60x/sec
                if (object.ReferenceEquals(existing, null))
                {
                    return null;
                }
                // Live Unity Texture hit (free and unlimited)
                if (existing != null)
                {
                    return existing;
                }
                // Native Unity Texture was destroyed; evict stale entry so it can reload within budget
                s_textures.Remove(cardId);
                s_lruOrder.Remove(cardId);
            }

            // Only spend DefLoader budget during Repaint (or outside OnGUI events)
            Event ev = Event.current;
            if (ev != null && ev.type != EventType.Repaint)
            {
                return null;
            }

            if (s_loadsThisFrame >= MaxLoadsPerFrame)
            {
                return null;
            }

            EnsureReflection();
            if (s_defLoaderGet == null || s_defLoaderGetCardDefStr == null || s_dispGetCardDef == null)
            {
                return null;
            }
            if (s_cardDefGetPortrait4 == null && s_cardDefGetPortrait3 == null && s_cardDefGetPortraitMat == null)
            {
                return null;
            }

            s_loadsThisFrame++;

            try
            {
                object loader = s_defLoaderGet.Invoke(null, null);
                if (loader == null) return null;

                object dispDef = s_defLoaderGetCardDefStr.Invoke(loader, new object[] { cardId });
                if (dispDef == null)
                {
                    StoreTexture(cardId, null);
                    return null;
                }

                if (dispDef is IDisposable) TrackDisposable((IDisposable)dispDef);
                object cardDef = s_dispGetCardDef.Invoke(dispDef, null);
                if (cardDef == null)
                {
                    StoreTexture(cardId, null);
                    return null;
                }

                Texture tex = null;

                // 1. Primary path: CardDef.GetPortraitTexture(TAG_PREMIUM, int, bool, bool) (or 3-param fallback)
                if (s_cardDefGetPortrait4 != null || s_cardDefGetPortrait3 != null)
                {
                    object texHandle = null;
                    try
                    {
                        texHandle = s_cardDefGetPortrait4 != null
                            ? s_cardDefGetPortrait4.Invoke(cardDef, new object[] { s_tagPremiumNormal, 0, true, false })
                            : s_cardDefGetPortrait3.Invoke(cardDef, new object[] { s_tagPremiumNormal, false, false });
                    }
                    catch
                    {
                        texHandle = null;
                    }

                    if (texHandle != null)
                    {
                        if (texHandle is IDisposable) TrackDisposable((IDisposable)texHandle);
                        if (s_texHandleAssetProp == null)
                        {
                            s_texHandleAssetProp = texHandle.GetType().GetProperty("Asset", BindingFlags.Public | BindingFlags.Instance);
                        }
                        tex = s_texHandleAssetProp != null ? (s_texHandleAssetProp.GetValue(texHandle, null) as Texture) : null;
                    }
                }

                // 2. Fallback path: CardDef.GetPortraitMaterial(TAG_PREMIUM, int) -> AssetHandle<Material>.Asset -> Material.mainTexture
                if (tex == null && s_cardDefGetPortraitMat != null)
                {
                    tex = TryExtractMaterialFromMethod(cardDef, s_cardDefGetPortraitMat, new object[] { s_tagPremiumNormal, 0 });
                }

                // 3. BG-specific material fallbacks for heroes, buddies, quest rewards & tavern spells
                if (tex == null && s_cardDefGetLeaderboardMat != null)
                {
                    tex = TryExtractMaterialFromMethod(cardDef, s_cardDefGetLeaderboardMat, null);
                }
                if (tex == null && s_cardDefGetBuddyMat != null)
                {
                    tex = TryExtractMaterialFromMethod(cardDef, s_cardDefGetBuddyMat, null);
                }
                if (tex == null && s_cardDefGetQuestRewardMat != null)
                {
                    tex = TryExtractMaterialFromMethod(cardDef, s_cardDefGetQuestRewardMat, null);
                }
                if (tex == null && s_cardDefGetBgSpellMat != null)
                {
                    tex = TryExtractMaterialFromMethod(cardDef, s_cardDefGetBgSpellMat, null);
                }

                StoreTexture(cardId, tex);
                return tex;
            }
            catch
            {
                StoreTexture(cardId, null);
                return null;
            }
        }

        private static Texture TryExtractMaterialFromMethod(object cardDef, MethodInfo method, object[] args)
        {
            try
            {
                object matHandle = method.Invoke(cardDef, args);
                if (matHandle == null) return null;
                if (matHandle is IDisposable) TrackDisposable((IDisposable)matHandle);
                if (s_matHandleAssetProp == null)
                {
                    s_matHandleAssetProp = matHandle.GetType().GetProperty("Asset", BindingFlags.Public | BindingFlags.Instance);
                }
                Material mat = s_matHandleAssetProp != null ? (s_matHandleAssetProp.GetValue(matHandle, null) as Material) : null;
                return mat != null ? mat.mainTexture : null;
            }
            catch
            {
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
            if (s_ownedDisposables.Count > MaxEntries * 3)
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
                    if (m.Name == "GetPortraitTexture")
                    {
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
                    else if (m.Name == "GetPortraitMaterial")
                    {
                        ParameterInfo[] ps = m.GetParameters();
                        if (ps.Length == 2 && ps[1].ParameterType == typeof(int))
                        {
                            s_cardDefGetPortraitMat = m;
                            if (s_tagPremiumNormal == null)
                            {
                                s_tagPremiumNormal = ps[0].ParameterType.IsEnum ? Enum.ToObject(ps[0].ParameterType, 0) : (object)0;
                            }
                        }
                    }
                }

                s_cardDefGetLeaderboardMat = cdef.GetMethod("GetLeaderboardTileFullPortrait", Type.EmptyTypes);
                s_cardDefGetBuddyMat = cdef.GetMethod("GetBattlegroundHeroBuddyMaterial", Type.EmptyTypes);
                s_cardDefGetQuestRewardMat = cdef.GetMethod("GetBattlegroundsQuestRewardPortraitMaterial", Type.EmptyTypes);
                s_cardDefGetBgSpellMat = cdef.GetMethod("GetBattlegroundSpellOnBoardMaterial", Type.EmptyTypes);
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
        private static int s_compsTierFilter; // 0=All, 1=T1, 2=T2, 3=T3
        private static int s_selectedCompId = -1;

        private static string s_uniqueKind = "All"; // All, T7, Buddy, Prize, Quest, S15
        private static bool s_buddiesOnlyLobby = true;

        private static int s_seasonSubTab;  // 0=Timewarped, 1=Heroes/Anomaly
        private static string s_timewarpTierFilter = "all"; // all, minor, major
        private static string s_timewarpTypeFilter = "all"; // all, minion, spell, hp, s15
        private static bool s_timewarpOnlyLobby = true;
        private static string s_heroTierFilter = "all"; // all, S, A, B, CD

        private static int s_selectedPlayerId = -1;
        private static int s_portraitBudgetFrame = -1;

        private static BgDatabase s_sortedHeroesDb;
        private static int s_sortedHeroesRaceHash = -1;
        private static readonly List<BgHeroEntry> s_sortedHeroes = new List<BgHeroEntry>();

        private static Vector2 s_scroll;
        private static bool s_bodyScrollDragging;
        private static float s_bodyScrollDragOffsetY;

        private static bool s_dragging;
        private static Vector2 s_dragOffset;
        private static Vector2 s_screenMouse;

        // Sticky-hover & scrollable floating tooltip state
        private static string s_hoverTooltip;
        private static Rect s_hoverTriggerRect;
        private static string s_activeTooltipText;
        private static Rect s_activeTooltipRect;
        private static Rect s_activeTriggerRect;
        private static bool s_activeTooltipScrollable;
        private static bool s_tooltipAnchored;
        private static float s_tooltipScrollY;
        private static float s_tooltipMaxScroll;
        private static bool s_tooltipScrollDragging;
        private static float s_tooltipScrollDragOffsetY;
        private static bool s_pointerOnStickyTooltip;

        private static Font s_cyrillicFont;
        private static float s_nextFontSearchTime;

        private static GUIContent s_emptyContent;
        private static GUIContent s_measureContent;
        private static bool s_assetsReady;

        // Apple Sequoia frosted-glass 9-slice surfaces (no chunky gold rims)
        private static GUIStyle s_panelBoxStyle;
        private static GUIStyle s_cardBoxStyle;
        private static GUIStyle s_cardHoverBoxStyle;
        private static GUIStyle s_cardActiveBoxStyle;
        private static GUIStyle s_calloutWarmBoxStyle;
        private static GUIStyle s_tabNormalStyle;
        private static GUIStyle s_tabHoverStyle;
        private static GUIStyle s_tabActiveStyle;
        private static GUIStyle s_closeNormalStyle;
        private static GUIStyle s_closeHoverStyle;
        private static GUIStyle s_metaPillStyle;
        private static GUIStyle s_tierSStyle;
        private static GUIStyle s_tierAStyle;
        private static GUIStyle s_tierBStyle;
        private static GUIStyle s_tierCStyle;
        private static GUIStyle s_minionNormalStyle;
        private static GUIStyle s_minionShieldStyle;
        private static GUIStyle s_minionGoldenStyle;
        private static GUIStyle s_atkPillStyle;
        private static GUIStyle s_hpPillStyle;
        private static GUIStyle s_tooltipBoxStyle;
        private static GUIStyle s_memWinStyle;
        private static GUIStyle s_memLossStyle;
        private static GUIStyle s_memDrawStyle;
        private static GUIStyle s_scrollTrackStyle;
        private static GUIStyle s_scrollThumbStyle;
        private static GUIStyle s_scrollThumbHoverStyle;

        private static Texture2D s_hairlineTex;
        private static Texture2D s_dotTex;
        private static Texture2D s_portraitFallbackTex;
        private static Texture2D s_portraitPlaceholderTex;
        private static Texture2D s_portraitBorderTex;

        private static GUIStyle s_titleStyle;
        private static GUIStyle s_sectionStyle;
        private static GUIStyle s_bodyStyle;
        private static GUIStyle s_mutedStyle;
        private static GUIStyle s_tabStyle;
        private static GUIStyle s_badgeStyle;
        private static GUIStyle s_microStyle;

        // Shared Apple dark frosted-glass palette
        private static readonly Color ColTextPrimary = new Color(0.961f, 0.961f, 0.969f, 1f);    // #F5F5F7
        private static readonly Color ColTextBody = new Color(0.875f, 0.875f, 0.900f, 1f);       // #DFDFE6
        private static readonly Color ColTextMuted = new Color(0.596f, 0.596f, 0.620f, 1f);      // #98989E
        private static readonly Color ColTextDim = new Color(0.455f, 0.455f, 0.482f, 1f);        // #74747B
        private static readonly Color ColChampagne = new Color(0.847f, 0.694f, 0.408f, 1f);      // #D8B168
        private static readonly Color ColChampagneBright = new Color(0.918f, 0.788f, 0.525f, 1f);// #EAC986
        private static readonly Color ColTeal = new Color(0.173f, 0.710f, 0.675f, 1f);           // #2CB5AC
        private static readonly Color ColTealBright = new Color(0.365f, 0.875f, 0.835f, 1f);     // #5DDFD5
        private static readonly Color ColSlateBlue = new Color(0.545f, 0.722f, 0.933f, 1f);      // #8BB8EE
        private static readonly Color ColGreen = new Color(0.300f, 0.851f, 0.541f, 1f);          // #4CD98A
        private static readonly Color ColCoral = new Color(0.961f, 0.424f, 0.400f, 1f);          // #F56C66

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
            if (!IsOpen)
            {
                s_bodyScrollDragging = false;
                ClearTooltipState();
            }
        }

        // =====================================================================
        // Pure tooltip & scrollbar layout math (unit-testable via reflection)
        // =====================================================================

        internal static float ComputeTooltipMaxViewportHeight(float screenHeight, float scale)
        {
            float s = scale > 0.1f ? scale : 1f;
            float sh = screenHeight > 0f ? screenHeight : 1080f;
            float desired = Mathf.Clamp(sh * 0.44f, 180f * s, 340f * s);
            float ceiling = Mathf.Max(80f * s, sh - 36f * s);
            return Mathf.Min(desired, ceiling);
        }

        internal static float ComputeMaxScroll(float contentHeight, float viewportHeight)
        {
            if (contentHeight <= viewportHeight + 0.5f)
            {
                return 0f;
            }
            return contentHeight - viewportHeight;
        }

        internal static float ClampScroll(float scrollY, float maxScroll)
        {
            if (maxScroll <= 0f)
            {
                return 0f;
            }
            if (scrollY < 0f) return 0f;
            if (scrollY > maxScroll) return maxScroll;
            return scrollY;
        }

        internal static float ApplyScrollWheelDelta(float currentScrollY, float wheelDeltaY, float maxScroll, float scale)
        {
            if (maxScroll <= 0f)
            {
                return 0f;
            }
            float s = scale > 0.1f ? scale : 1f;
            float step = wheelDeltaY * 14f * s;
            return ClampScroll(currentScrollY + step, maxScroll);
        }

        internal static void ComputeScrollbarThumb(float trackY, float trackH, float scrollY, float viewH, float contentH, float minThumbH, out float thumbY, out float thumbH)
        {
            if (trackH <= 1f || contentH <= viewH + 0.5f)
            {
                thumbY = trackY;
                thumbH = Math.Max(0f, trackH);
                return;
            }
            float ratio = Mathf.Clamp01(viewH / contentH);
            float clampedMin = Math.Min(trackH, Math.Max(14f, minThumbH));
            thumbH = Mathf.Clamp(trackH * ratio, clampedMin, trackH);
            float maxScroll = contentH - viewH;
            float t = maxScroll > 0.001f ? Mathf.Clamp01(scrollY / maxScroll) : 0f;
            thumbY = trackY + (trackH - thumbH) * t;
        }

        internal static Rect PlaceTooltipRect(Vector2 anchorMouse, Rect triggerRect, float boxW, float boxH, float screenW, float screenH, float scale, bool scrollable)
        {
            float s = scale > 0.1f ? scale : 1f;
            float sw = screenW > 0f ? screenW : 1920f;
            float sh = screenH > 0f ? screenH : 1080f;
            float margin = Mathf.Round(8f * s);
            float offsetX = scrollable ? Mathf.Round(8f * s) : Mathf.Round(14f * s);
            float offsetY = scrollable ? Mathf.Round(6f * s) : Mathf.Round(16f * s);

            float x = anchorMouse.x + offsetX;
            float y = anchorMouse.y + offsetY;

            if (x + boxW > sw - margin)
            {
                float leftCandidate = anchorMouse.x - boxW - offsetX;
                if (leftCandidate >= margin)
                {
                    x = leftCandidate;
                }
                else
                {
                    x = Math.Max(margin, sw - boxW - margin);
                }
            }
            if (y + boxH > sh - margin)
            {
                float upCandidate = anchorMouse.y - boxH - offsetY;
                if (upCandidate >= margin)
                {
                    y = upCandidate;
                }
                else
                {
                    y = Math.Max(margin, sh - boxH - margin);
                }
            }

            x = Mathf.Clamp(x, margin, Math.Max(margin, sw - boxW - margin));
            y = Mathf.Clamp(y, margin, Math.Max(margin, sh - boxH - margin));
            return new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(boxW), Mathf.Round(boxH));
        }

        internal static bool ShouldKeepStickyTooltip(Vector2 mouse, Rect tooltipRect, Rect triggerRect, float scale)
        {
            float s = scale > 0.1f ? scale : 1f;
            if (tooltipRect.width <= 0f || tooltipRect.height <= 0f)
            {
                return false;
            }
            if (tooltipRect.Contains(mouse))
            {
                return true;
            }

            float pad = Mathf.Round(12f * s);
            Rect inflated = new Rect(tooltipRect.x - pad, tooltipRect.y - pad, tooltipRect.width + pad * 2f, tooltipRect.height + pad * 2f);
            if (inflated.Contains(mouse))
            {
                return true;
            }

            if (triggerRect.width > 0f && triggerRect.height > 0f)
            {
                if (triggerRect.Contains(mouse))
                {
                    return true;
                }
                Vector2 tipCenter = new Vector2(tooltipRect.x + tooltipRect.width * 0.5f, tooltipRect.y + tooltipRect.height * 0.5f);
                Vector2 trigCenter = new Vector2(triggerRect.x + triggerRect.width * 0.5f, triggerRect.y + triggerRect.height * 0.5f);
                Vector2 pA = ClosestPointOnRect(triggerRect, tipCenter);
                Vector2 pB = ClosestPointOnRect(tooltipRect, trigCenter);
                float corridorDist = DistancePointToSegment(mouse, pA, pB);
                if (corridorDist <= 22f * s)
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector2 ClosestPointOnRect(Rect r, Vector2 p)
        {
            float cx = Mathf.Clamp(p.x, r.x, r.x + r.width);
            float cy = Mathf.Clamp(p.y, r.y, r.y + r.height);
            return new Vector2(cx, cy);
        }

        private static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            float abx = b.x - a.x;
            float aby = b.y - a.y;
            float lenSq = abx * abx + aby * aby;
            if (lenSq <= 0.0001f)
            {
                float dx0 = p.x - a.x;
                float dy0 = p.y - a.y;
                return Mathf.Sqrt(dx0 * dx0 + dy0 * dy0);
            }
            float t = Mathf.Clamp01(((p.x - a.x) * abx + (p.y - a.y) * aby) / lenSq);
            float projX = a.x + abx * t;
            float projY = a.y + aby * t;
            float dx = p.x - projX;
            float dy = p.y - projY;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static void ClearTooltipState()
        {
            s_activeTooltipText = null;
            s_activeTooltipRect = new Rect(0f, 0f, 0f, 0f);
            s_activeTriggerRect = new Rect(0f, 0f, 0f, 0f);
            s_activeTooltipScrollable = false;
            s_tooltipAnchored = false;
            s_tooltipScrollY = 0f;
            s_tooltipMaxScroll = 0f;
            s_tooltipScrollDragging = false;
        }

        private static void SetHoverTooltip(string text, Rect screenTriggerRect)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            if (s_pointerOnStickyTooltip || s_tooltipScrollDragging)
            {
                return;
            }
            s_hoverTooltip = text;
            s_hoverTriggerRect = screenTriggerRect;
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
            int frameCount = Time.frameCount;
            if (frameCount != s_portraitBudgetFrame)
            {
                s_portraitBudgetFrame = frameCount;
                BgPortraitCache.BeginFrame();
            }

            s_hoverTooltip = null;
            s_hoverTriggerRect = new Rect(0f, 0f, 0f, 0f);

            Event ev = Event.current;
            s_screenMouse = ev != null ? ev.mousePosition : Vector2.zero;

            s_pointerOnStickyTooltip = !string.IsNullOrEmpty(s_activeTooltipText) &&
                s_activeTooltipScrollable &&
                s_activeTooltipRect.Contains(s_screenMouse);

            // Intercept ScrollWheel / scrollbar drag on an active scrollable tooltip BEFORE
            // any panel scroll view or game input underneath can consume the event.
            if (ev != null && !string.IsNullOrEmpty(s_activeTooltipText) && s_activeTooltipScrollable)
            {
                if (ev.type == EventType.ScrollWheel && s_activeTooltipRect.Contains(s_screenMouse))
                {
                    s_tooltipScrollY = ApplyScrollWheelDelta(s_tooltipScrollY, ev.delta.y, s_tooltipMaxScroll, scale);
                    ev.Use();
                }
                else if (ev.type == EventType.MouseUp && ev.button == 0 && s_tooltipScrollDragging)
                {
                    s_tooltipScrollDragging = false;
                    ev.Use();
                }
                else if (ev.type == EventType.MouseDrag && s_tooltipScrollDragging)
                {
                    UpdateTooltipScrollFromDrag(s_screenMouse.y, scale);
                    ev.Use();
                }
                else if (ev.type == EventType.MouseDown && ev.button == 0 && s_activeTooltipRect.Contains(s_screenMouse))
                {
                    Rect trackRect = GetTooltipTrackRect(s_activeTooltipRect, scale);
                    Rect hitTrack = new Rect(trackRect.x - 6f * scale, trackRect.y, trackRect.width + 12f * scale, trackRect.height);
                    if (hitTrack.Contains(s_screenMouse))
                    {
                        s_tooltipScrollDragging = true;
                        float thumbY;
                        float thumbH;
                        float viewH = Math.Max(20f, trackRect.height);
                        ComputeScrollbarThumb(trackRect.y, trackRect.height, s_tooltipScrollY, viewH, viewH + s_tooltipMaxScroll, 18f * scale, out thumbY, out thumbH);
                        if (s_screenMouse.y >= thumbY && s_screenMouse.y <= thumbY + thumbH)
                        {
                            s_tooltipScrollDragOffsetY = s_screenMouse.y - thumbY;
                        }
                        else
                        {
                            s_tooltipScrollDragOffsetY = thumbH * 0.5f;
                            UpdateTooltipScrollFromDrag(s_screenMouse.y, scale);
                        }
                    }
                    ev.Use();
                }
                else if (ev.type == EventType.MouseUp && ev.button == 0 && s_activeTooltipRect.Contains(s_screenMouse))
                {
                    ev.Use();
                }
            }

            // 1. Compact hero pick banner when choosing hero in BG
            if (BgGameTracker.InBgMatch && BgGameTracker.OfferedHeroCardIds.Count > 1 && !BgGameTracker.HeroBannerDismissed)
            {
                DrawHeroPickBanner(scale, settings);
            }

            // 2. Firestone / HDT-style board popup on hovering opponent tile in leaderboard
            if (settings.ShowHoverBoards && BgGameTracker.InBgMatch)
            {
                BgGameTracker.UpdateHoveredLeaderboardPlayer();
                if (BgGameTracker.HoveredPlayerId > 0)
                {
                    DrawLeaderboardHoverBoard(scale, settings);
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
                ResolveAndDrawTooltip(scale);
                return;
            }

            float panelW = Mathf.Round(430f * scale);
            float panelH = Mathf.Round(544f * scale);
            float maxX = Mathf.Max(8f, Screen.width - panelW - 8f);
            float maxY = Mathf.Max(8f, Screen.height - panelH - 8f);
            float px = Mathf.Clamp(settings.BgPanelX * Screen.width, 8f, maxX);
            float py = Mathf.Clamp(settings.BgPanelY * Screen.height, 8f, maxY);

            Rect panelRect = new Rect(px, py, panelW, panelH);
            float headerH = Mathf.Round(38f * scale);
            Rect headerRect = new Rect(px, py, panelW, headerH);
            float closeSz = Mathf.Round(24f * scale);
            Rect closeRect = new Rect(px + panelW - closeSz - Mathf.Round(10f * scale), py + Mathf.Round((headerH - closeSz) * 0.5f), closeSz, closeSz);

            Event e = Event.current;
            Vector2 mouse = e != null ? e.mousePosition : Vector2.zero;

            if (e != null)
            {
                if (e.type == EventType.MouseDown && e.button == 0)
                {
                    if (closeRect.Contains(mouse))
                    {
                        IsOpen = false;
                        ClearTooltipState();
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
                DrawSurface(panelRect, s_panelBoxStyle);

                // Subtle 1px bottom hairline divider under header
                float pad = Mathf.Round(12f * scale);
                GUI.color = new Color(1f, 1f, 1f, panelAlpha);
                GUI.DrawTexture(new Rect(px + pad, py + headerH, panelW - pad * 2f, 1f), s_hairlineTex);

                // Header accent dot + Apple clean title
                float dotSz = Mathf.Round(8f * scale);
                Color phaseDot = BgGameTracker.InBgMatch
                    ? (BgGameTracker.InCombat ? ColChampagne : ColTeal)
                    : ColTextDim;
                GUI.color = new Color(phaseDot.r, phaseDot.g, phaseDot.b, panelAlpha);
                GUI.DrawTexture(new Rect(px + pad, py + Mathf.Round((headerH - dotSz) * 0.5f), dotSz, dotSz), s_dotTex, ScaleMode.ScaleToFit, true);

                GUI.color = new Color(1f, 1f, 1f, panelAlpha);
                s_titleStyle.fontSize = Mathf.RoundToInt(13.5f * scale);
                s_titleStyle.normal.textColor = ColTextPrimary;
                string titleStr;
                if (BgGameTracker.InBgMatch)
                {
                    titleStr = ModEntry.Loc("BG Помощник · Ход ", "BG Assistant · Turn ") + BgGameTracker.Turn.ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    string seasonTitle = (BgDataStore.Db != null && !string.IsNullOrEmpty(BgDataStore.Db.SeasonLabel))
                        ? BgDataStore.Db.SeasonLabel
                        : ModEntry.Loc("Сезон 15", "Season 15");
                    titleStr = ModEntry.Loc("BG Помощник · ", "BG Assistant · ") + seasonTitle;
                }
                GUI.Label(new Rect(px + pad + dotSz + Mathf.Round(8f * scale), py, panelW - pad * 2f - closeSz - dotSz - Mathf.Round(16f * scale), headerH),
                    titleStr, s_titleStyle);

                // Quiet circular/rounded close button
                bool closeHover = !s_pointerOnStickyTooltip && closeRect.Contains(mouse);
                DrawSurface(closeRect, closeHover ? s_closeHoverStyle : s_closeNormalStyle);
                s_tabStyle.fontSize = Mathf.RoundToInt(13f * scale);
                s_tabStyle.fontStyle = FontStyle.Normal;
                s_tabStyle.normal.textColor = closeHover ? ColTextPrimary : ColTextMuted;
                GUI.Label(closeRect, "×", s_tabStyle);
                s_tabStyle.fontStyle = FontStyle.Bold;

                // Lobby summary strip
                float curY = py + headerH + Mathf.Round(7f * scale);
                float innerW = panelW - pad * 2f;

                s_mutedStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
                s_mutedStyle.normal.textColor = ColTextMuted;
                string lobbyText = BuildLobbySummaryLine();
                GUI.Label(new Rect(px + pad, curY, innerW, Mathf.Round(16f * scale)), lobbyText, s_mutedStyle);
                curY += Mathf.Round(19f * scale);

                // Active Anomaly compact banner with rounded in-game portrait (shown only when an anomaly is active)
                if (!string.IsNullOrEmpty(BgGameTracker.AnomalyCardId))
                {
                    BgAnomalyEntry headerAnom = null;
                    if (BgDataStore.Db != null)
                    {
                        BgDataStore.AnomaliesByCardId.TryGetValue(BgGameTracker.AnomalyCardId, out headerAnom);
                    }
                    string anomName = headerAnom != null && !string.IsNullOrEmpty(headerAnom.NameRu)
                        ? headerAnom.NameRu
                        : BgDataStore.ResolveCardNameById(BgGameTracker.AnomalyCardId, BgGameTracker.AnomalyCardId);
                    float anomRowH = Mathf.Round(26f * scale);
                    float anomArtSz = Mathf.Round(20f * scale);
                    Rect anomBox = new Rect(px + pad, curY, innerW, anomRowH);
                    bool anomHover = !s_pointerOnStickyTooltip && anomBox.Contains(mouse);
                    DrawSurface(anomBox, anomHover ? s_cardHoverBoxStyle : s_cardActiveBoxStyle);

                    Rect anomPr = new Rect(anomBox.x + Mathf.Round(4f * scale), anomBox.y + Mathf.Round((anomRowH - anomArtSz) * 0.5f), anomArtSz, anomArtSz);
                    DrawPortraitForCard(anomPr, BgGameTracker.AnomalyCardId, Mathf.Round(5f * scale), panelAlpha);

                    s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);
                    s_mutedStyle.normal.textColor = ColTealBright;
                    GUI.Label(new Rect(anomPr.xMax + Mathf.Round(6f * scale), anomBox.y + Mathf.Round(4f * scale), Math.Max(30f, anomBox.width - anomArtSz - Mathf.Round(16f * scale)), anomRowH - Mathf.Round(6f * scale)),
                        ModEntry.Loc("Аномалия: ", "Anomaly: ") + anomName, s_mutedStyle);
                    s_mutedStyle.normal.textColor = ColTextMuted;

                    if (anomHover && headerAnom != null)
                    {
                        string anomTip = ModEntry.Loc("Аномалия · ", "Anomaly · ") + headerAnom.NameRu +
                            (!string.IsNullOrEmpty(headerAnom.TextRu) ? ("\n\n" + headerAnom.TextRu) : "") +
                            (!string.IsNullOrEmpty(headerAnom.Tip) ? (ModEntry.Loc("\n\nСовет: ", "\n\nTip: ") + headerAnom.Tip) : "");
                        SetHoverTooltip(anomTip, anomBox);
                    }
                    curY += anomRowH + Mathf.Round(5f * scale);
                }
                else
                {
                    curY += Mathf.Round(2f * scale);
                }

                // 5 Main Apple pill tabs
                string[] tabNames = new string[] {
                    ModEntry.Loc("Компы", "Comps"),
                    ModEntry.Loc("Уникал.", "Unique"),
                    ModEntry.Loc("Сезон", "Season"),
                    ModEntry.Loc("Столы", "Boards"),
                    ModEntry.Loc("История", "History")
                };
                string[] tabTips = new string[] {
                    ModEntry.Loc("Топ компы меты, ключевые карты и гайды сборки (HSReplay + Firestone)", "Meta comps, core minions and build guides (HSReplay + Firestone)"),
                    ModEntry.Loc("Механики S15 (Стойкость, Цель, Воззвание) и карты вне Бестиария: Тир 7, Компаньоны, Призы, Квесты", "S15 keywords (Resilient, Mission, Invocation) & non-Bestiary cards: Tier 7, Buddies, Prizes, Quests"),
                    ModEntry.Loc("Сезон 15: Хрономальная таверна (Х6 Малая и Х9 Ключевая), тир-лист героев и аномалия", "Season 15: Timewarped Tavern (T6 Minor & T9 Major), Hero Tier List & Anomaly"),
                    ModEntry.Loc("Соперники лобби и визуальные столы (также при наведении на портрет слева)", "Lobby opponents & visual boards (also shown on leaderboard hover)"),
                    ModEntry.Loc("Личная история и статистика матчей Battlegrounds", "Personal Battlegrounds match history & stats")
                };
                float gap = Mathf.Round(5f * scale);
                float tabW = (innerW - gap * 4f) / 5f;
                float tabH = Mathf.Round(25f * scale);
                for (int i = 0; i < 5; i++)
                {
                    Rect tr = new Rect(px + pad + i * (tabW + gap), curY, tabW, tabH);
                    bool hovered = !s_pointerOnStickyTooltip && tr.Contains(mouse);
                    if (hovered) SetHoverTooltip(tabTips[i], tr);
                    if (DrawMiniBtn(tr, tabNames[i], hovered, s_mainTab == i, scale))
                    {
                        s_mainTab = i;
                        s_selectedCompId = -1;
                        s_scroll = Vector2.zero;
                        s_bodyScrollDragging = false;
                        ClearTooltipState();
                    }
                }
                curY += tabH + Mathf.Round(9f * scale);

                // Body scroll area
                Rect viewRect = new Rect(px + pad, curY, innerW, panelRect.yMax - curY - pad);

                if (BgDataStore.Db == null && s_mainTab < 3)
                {
                    s_bodyStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                    s_bodyStyle.normal.textColor = ColTextMuted;
                    GUI.Label(viewRect,
                        ModEntry.Loc(
                            "База БГ ещё не загружена.\nОткройте SpeedModLauncher и нажмите «Обновить базу БГ».",
                            "BG database is not loaded yet.\nOpen SpeedModLauncher and click \"Update BG DB\"."), s_bodyStyle);
                }
                else
                {
                    DrawScrollableBody(viewRect, scale, mouse);
                }

                // Consume clicks & scroll wheel inside panel so they do not bleed into game controls underneath.
                if (e != null && panelRect.Contains(mouse) &&
                    (e.type == EventType.MouseDown || e.type == EventType.MouseUp || e.type == EventType.ScrollWheel))
                {
                    e.Use();
                }

                ResolveAndDrawTooltip(scale);
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private static void DrawHeroPickBanner(float scale, SpeedModSettings settings)
        {
            if (BgDataStore.Db == null) return;

            int count = Math.Min(4, BgGameTracker.OfferedHeroCardIds.Count);
            float pad = Mathf.Round(10f * scale);
            float cardW = Mathf.Round(216f * scale);
            float cardH = Mathf.Round(86f * scale);
            float gap = Mathf.Round(8f * scale);
            float hdrH = Mathf.Round(26f * scale);
            float bannerW = count * cardW + (count - 1) * gap + pad * 2f;
            float bannerH = hdrH + cardH + pad + Mathf.Round(8f * scale);
            float bx = Mathf.Clamp((Screen.width - bannerW) * 0.5f, 8f, Math.Max(8f, Screen.width - bannerW - 8f));
            float by = Mathf.Round(8f * scale);

            Rect bannerRect = new Rect(bx, by, bannerW, bannerH);
            float closeSz = Mathf.Round(20f * scale);
            Rect dismissRect = new Rect(bannerRect.xMax - closeSz - Mathf.Round(8f * scale), by + Mathf.Round((hdrH - closeSz) * 0.5f), closeSz, closeSz);
            Vector2 mouse = Event.current != null ? Event.current.mousePosition : Vector2.zero;

            GUI.depth = -940;
            Color prev = GUI.color;
            try
            {
                float alpha = settings != null ? Mathf.Clamp(settings.OverlayOpacity, 0.45f, 1.0f) : 0.94f;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                DrawSurface(bannerRect, s_panelBoxStyle);

                // Subtle header strip + hairline
                s_titleStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                s_titleStyle.normal.textColor = ColTextPrimary;
                string hdrText = ModEntry.Loc("Выбор героя", "Hero Picker");
                if (BgGameTracker.LobbyRaces.Count > 0)
                {
                    StringBuilder rsb = new StringBuilder(hdrText);
                    rsb.Append(" · ");
                    for (int r = 0; r < BgGameTracker.LobbyRaces.Count; r++)
                    {
                        if (r > 0) rsb.Append(", ");
                        rsb.Append(BgDataStore.GetRaceShortRu(BgGameTracker.LobbyRaces[r]));
                    }
                    hdrText = rsb.ToString();
                }
                GUI.Label(new Rect(bx + pad, by, bannerW - pad * 2f - closeSz - 8f, hdrH), hdrText, s_titleStyle);
                GUI.DrawTexture(new Rect(bx + pad, by + hdrH, bannerW - pad * 2f, 1f), s_hairlineTex);

                bool dismissHover = !s_pointerOnStickyTooltip && dismissRect.Contains(mouse);
                DrawSurface(dismissRect, dismissHover ? s_closeHoverStyle : s_closeNormalStyle);
                s_tabStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                s_tabStyle.normal.textColor = dismissHover ? ColTextPrimary : ColTextMuted;
                GUI.Label(dismissRect, "×", s_tabStyle);
                if (Event.current != null && Event.current.type == EventType.MouseUp && Event.current.button == 0 && dismissRect.Contains(mouse))
                {
                    BgGameTracker.HeroBannerDismissed = true;
                    Event.current.Use();
                    return;
                }

                float curX = bx + pad;
                float cardY = by + hdrH + Mathf.Round(7f * scale);
                for (int i = 0; i < count; i++)
                {
                    string cid = BgGameTracker.OfferedHeroCardIds[i];
                    BgHeroEntry h = BgDataStore.FindHero(cid);
                    bool locked = BgGameTracker.OfferedHeroLockedCardIds.Contains(cid);

                    Rect cr = new Rect(curX, cardY, cardW, cardH);
                    bool cardHover = !s_pointerOnStickyTooltip && cr.Contains(mouse);
                    Color oldCol = GUI.color;
                    if (locked)
                    {
                        GUI.color = new Color(oldCol.r, oldCol.g, oldCol.b, oldCol.a * 0.62f);
                    }
                    DrawSurface(cr, cardHover ? s_cardHoverBoxStyle : s_cardBoxStyle);

                    float cPad = Mathf.Round(8f * scale);
                    float artSz = Mathf.Round(56f * scale);
                    Rect pr = new Rect(cr.x + cPad, cr.y + Mathf.Round((cr.height - artSz) * 0.5f), artSz, artSz);
                    DrawPortraitForCard(pr, cid, Mathf.Round(8f * scale), GUI.color.a);
                    float textX = pr.xMax + Mathf.Round(8f * scale);
                    float textW = cr.xMax - textX - cPad;

                    if (h != null)
                    {
                        float adj = BgDataStore.ComputeAdjustedPlacement(h, BgGameTracker.LobbyRaces);
                        string tierStr = !string.IsNullOrEmpty(h.Tier) ? h.Tier : "?";

                        float badgeW = Mathf.Round(24f * scale);
                        float badgeH = Mathf.Round(18f * scale);
                        Rect badgeRect = new Rect(cr.xMax - cPad - badgeW, cr.y + cPad, badgeW, badgeH);
                        DrawTierPill(badgeRect, tierStr, scale);

                        s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                        s_sectionStyle.normal.textColor = ColTextPrimary;
                        string heroTitle = h.NameRu + (locked ? ModEntry.Loc(" [БП]", " [Locked]") : "");
                        GUI.Label(new Rect(textX, cr.y + cPad - 1f, Math.Max(20f, textW - badgeW - 4f), Mathf.Round(20f * scale)), heroTitle, s_sectionStyle);

                        float statY = cr.y + cPad + Mathf.Round(20f * scale);
                        s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
                        s_bodyStyle.normal.textColor = ColChampagneBright;
                        string avgTxt = adj > 0f
                            ? (ModEntry.Loc("Ср. ", "Avg ") + adj.ToString("0.00", CultureInfo.InvariantCulture))
                            : ModEntry.Loc("Нет статы", "No stats");
                        if (h.PickRate > 0f)
                        {
                            avgTxt = avgTxt + ModEntry.Loc(" · Пик ", " · Pick ") + (h.PickRate * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
                        }
                        GUI.Label(new Rect(textX, statY, textW, Mathf.Round(16f * scale)), avgTxt, s_bodyStyle);

                        // Recessed curve pill
                        string curveTxt = !string.IsNullOrEmpty(h.CurveName)
                            ? h.CurveName
                            : (!string.IsNullOrEmpty(h.Tip) ? h.Tip : ModEntry.Loc("Стандарт", "Standard"));
                        Rect curveRect = new Rect(textX, cr.yMax - cPad - Mathf.Round(20f * scale), textW, Mathf.Round(20f * scale));
                        DrawSurface(curveRect, s_metaPillStyle);
                        s_microStyle.fontSize = Mathf.RoundToInt(9.5f * scale);
                        s_microStyle.alignment = TextAnchor.MiddleCenter;
                        s_microStyle.normal.textColor = ColTextBody;
                        GUI.Label(new Rect(curveRect.x + 4f, curveRect.y, curveRect.width - 8f, curveRect.height), curveTxt, s_microStyle);

                        if (cardHover)
                        {
                            SetHoverTooltip(BuildHeroTooltip(h, adj, locked), cr);
                        }
                    }
                    else
                    {
                        string fb;
                        BgGameTracker.OfferedHeroFallbackNames.TryGetValue(cid, out fb);
                        s_bodyStyle.fontSize = Mathf.RoundToInt(11f * scale);
                        s_bodyStyle.normal.textColor = ColTextPrimary;
                        GUI.Label(new Rect(textX, cr.y + cPad, textW, cr.height - cPad * 2f),
                            (!string.IsNullOrEmpty(fb) ? fb : cid) + (locked ? ModEntry.Loc(" [БП]", " [Locked]") : ""), s_bodyStyle);
                    }

                    if (locked)
                    {
                        GUI.color = oldCol;
                    }

                    curX += cardW + gap;
                }

                if (Event.current != null && (Event.current.type == EventType.MouseDown || Event.current.type == EventType.MouseUp) && bannerRect.Contains(mouse))
                {
                    Event.current.Use();
                }
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private static string BuildHeroTooltip(BgHeroEntry h, float adj, bool locked)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[").Append(!string.IsNullOrEmpty(h.Tier) ? h.Tier : "?").Append("] ").Append(h.NameRu);
            if (locked) sb.Append(ModEntry.Loc(" (Боевой пропуск)", " (Battle Pass)"));
            if (h.Armor > 0) sb.Append(ModEntry.Loc(" · Броня ", " · Armor ")).Append(h.Armor.ToString(CultureInfo.InvariantCulture));
            if (h.AvgPlacement > 0f)
            {
                sb.Append("\n").Append(ModEntry.Loc("Базовое ср. место: ", "Base Avg Place: "))
                  .Append(h.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture));
                if (adj > 0f && Math.Abs(adj - h.AvgPlacement) > 0.01f)
                {
                    sb.Append(ModEntry.Loc(" · В этом лобби: ", " · Lobby Adj: "))
                      .Append(adj.ToString("0.00", CultureInfo.InvariantCulture));
                }
            }
            if (h.PickRate > 0f)
            {
                sb.Append(ModEntry.Loc(" · Пик: ", " · Pick: "))
                  .Append((h.PickRate * 100f).ToString("0.0", CultureInfo.InvariantCulture)).Append("%");
            }
            if (!string.IsNullOrEmpty(h.CurveName))
            {
                sb.Append("\n").Append(ModEntry.Loc("Кривая: ", "Curve: ")).Append(h.CurveName);
            }
            if (h.BuddyDbfId > 0)
            {
                sb.Append("\n").Append(ModEntry.Loc("Компаньон: ", "Buddy: ")).Append(BgDataStore.ResolveCardName(h.BuddyDbfId));
            }
            if (!string.IsNullOrEmpty(h.Tip))
            {
                sb.Append("\n\n").Append(h.Tip);
            }
            if (h.TribeImpacts != null && h.TribeImpacts.Count > 0 && BgGameTracker.LobbyRaces.Count > 0)
            {
                StringBuilder tsb = new StringBuilder();
                for (int i = 0; i < h.TribeImpacts.Count; i++)
                {
                    BgTribeImpact ti = h.TribeImpacts[i];
                    if (BgGameTracker.LobbyRaces.Contains(ti.Tribe) && Math.Abs(ti.Impact) >= 0.04f)
                    {
                        if (tsb.Length > 0) tsb.Append(", ");
                        tsb.Append(BgDataStore.GetRaceShortRu(ti.Tribe)).Append(" ");
                        if (ti.Impact > 0f) tsb.Append("+");
                        tsb.Append(ti.Impact.ToString("0.00", CultureInfo.InvariantCulture));
                    }
                }
                if (tsb.Length > 0)
                {
                    sb.Append("\n\n").Append(ModEntry.Loc("Влияние рас лобби: ", "Lobby tribe impact: ")).Append(tsb.ToString());
                }
            }
            return sb.ToString();
        }

        private static string BuildLobbySummaryLine()
        {
            string phase = BgGameTracker.InBgMatch
                ? (ModEntry.Loc("Ход ", "Turn ") + BgGameTracker.Turn.ToString(CultureInfo.InvariantCulture) +
                   (BgGameTracker.InCombat ? ModEntry.Loc(" · Бой", " · Combat") : ModEntry.Loc(" · Таверна", " · Shop")))
                : ModEntry.Loc("Вне матча", "Out of match");

            if (BgGameTracker.LobbyRaces.Count == 0)
            {
                return phase + ModEntry.Loc(" · Справочник активен", " · Reference active");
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
            // Handle sub-filter bars above scroll view cleanly per tab
            float subOffset = 0f;
            if (s_mainTab == 0)
            {
                if (s_selectedCompId >= 0)
                {
                    BgCompEntry selComp = FindCompById(s_selectedCompId);
                    if (selComp == null)
                    {
                        s_selectedCompId = -1;
                    }
                    else
                    {
                        float barH = Mathf.Round(24f * scale);
                        float backW = Mathf.Round(76f * scale);
                        Rect backRect = new Rect(viewRect.x, viewRect.y, backW, barH);
                        bool backHover = !s_pointerOnStickyTooltip && backRect.Contains(mouse);
                        bool clickedBack = DrawMiniBtn(backRect, ModEntry.Loc("‹ Назад", "‹ Back"), backHover, false, scale);

                        float badgeW = Mathf.Round(26f * scale);
                        float badgeH = Mathf.Round(18f * scale);
                        DrawTierPill(new Rect(viewRect.xMax - badgeW, viewRect.y + Mathf.Round((barH - badgeH) * 0.5f), badgeW, badgeH), CompTierLabel(selComp.Tier), scale);

                        s_titleStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                        s_titleStyle.normal.textColor = ColTextPrimary;
                        float titleX = backRect.xMax + Mathf.Round(8f * scale);
                        float titleW = Math.Max(30f, viewRect.xMax - badgeW - Mathf.Round(6f * scale) - titleX);
                        GUI.Label(new Rect(titleX, viewRect.y, titleW, barH), selComp.Name, s_titleStyle);

                        subOffset = barH + Mathf.Round(7f * scale);
                        if (clickedBack)
                        {
                            s_selectedCompId = -1;
                            s_scroll = Vector2.zero;
                            s_bodyScrollDragging = false;
                            ClearTooltipState();
                        }
                    }
                }
                else
                {
                    subOffset = DrawCompsSubFilters(viewRect, scale, mouse);
                }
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
            float sbReserve = Mathf.Round(10f * scale);
            float contentW = Math.Max(40f, scrollViewRect.width - sbReserve);

            // Pass 1: measure total content height
            float totalH = MeasureAndDrawContent(contentW, scale, new Vector2(-9999f, -9999f), 0f, scrollViewRect, true);
            float maxScroll = ComputeMaxScroll(totalH, scrollViewRect.height);
            s_scroll.y = ClampScroll(s_scroll.y, maxScroll);

            // Handle mouse wheel & custom thin Apple scrollbar dragging cleanly
            Event e = Event.current;
            float thumbW = Mathf.Max(3f, Mathf.Round(4f * scale));
            Rect trackRect = new Rect(scrollViewRect.xMax - thumbW - Mathf.Round(1f * scale), scrollViewRect.y + Mathf.Round(2f * scale),
                thumbW, Math.Max(16f, scrollViewRect.height - Mathf.Round(4f * scale)));
            Rect hitTrackRect = new Rect(trackRect.x - Mathf.Round(6f * scale), trackRect.y, trackRect.width + Mathf.Round(8f * scale), trackRect.height);

            if (e != null && maxScroll > 0.5f)
            {
                if (e.type == EventType.ScrollWheel && !s_pointerOnStickyTooltip && scrollViewRect.Contains(mouse))
                {
                    s_scroll.y = ApplyScrollWheelDelta(s_scroll.y, e.delta.y, maxScroll, scale);
                    e.Use();
                }
                else if (e.type == EventType.MouseDown && e.button == 0 && !s_pointerOnStickyTooltip && hitTrackRect.Contains(mouse))
                {
                    float thumbY;
                    float thumbH;
                    ComputeScrollbarThumb(trackRect.y, trackRect.height, s_scroll.y, scrollViewRect.height, totalH, 24f * scale, out thumbY, out thumbH);
                    s_bodyScrollDragging = true;
                    if (mouse.y >= thumbY && mouse.y <= thumbY + thumbH)
                    {
                        s_bodyScrollDragOffsetY = mouse.y - thumbY;
                    }
                    else
                    {
                        s_bodyScrollDragOffsetY = thumbH * 0.5f;
                        float travel = Math.Max(1f, trackRect.height - thumbH);
                        float frac = Mathf.Clamp01((mouse.y - s_bodyScrollDragOffsetY - trackRect.y) / travel);
                        s_scroll.y = frac * maxScroll;
                    }
                    e.Use();
                }
                else if (e.type == EventType.MouseDrag && s_bodyScrollDragging)
                {
                    float thumbY;
                    float thumbH;
                    ComputeScrollbarThumb(trackRect.y, trackRect.height, s_scroll.y, scrollViewRect.height, totalH, 24f * scale, out thumbY, out thumbH);
                    float travel = Math.Max(1f, trackRect.height - thumbH);
                    float frac = Mathf.Clamp01((mouse.y - s_bodyScrollDragOffsetY - trackRect.y) / travel);
                    s_scroll.y = frac * maxScroll;
                    e.Use();
                }
                else if (e.type == EventType.MouseUp && e.button == 0 && s_bodyScrollDragging)
                {
                    s_bodyScrollDragging = false;
                    e.Use();
                }
            }
            else if (e != null && e.type == EventType.MouseUp && s_bodyScrollDragging)
            {
                s_bodyScrollDragging = false;
            }

            // Pass 2: clipped viewport render
            GUI.BeginGroup(scrollViewRect, s_emptyContent, GUIStyle.none);
            try
            {
                bool insideViewport = !s_pointerOnStickyTooltip && !s_bodyScrollDragging && scrollViewRect.Contains(mouse);
                Vector2 localMouse = insideViewport
                    ? new Vector2(mouse.x - scrollViewRect.x, mouse.y - scrollViewRect.y)
                    : new Vector2(-9999f, -9999f);
                MeasureAndDrawContent(contentW, scale, localMouse, -s_scroll.y, scrollViewRect, false);
            }
            finally
            {
                GUI.EndGroup();
            }

            // Sleek Apple overlay scrollbar thumb
            if (maxScroll > 0.5f)
            {
                bool sbHover = !s_pointerOnStickyTooltip && hitTrackRect.Contains(mouse);
                DrawThinScrollbar(trackRect, s_scroll.y, scrollViewRect.height, totalH, sbHover, s_bodyScrollDragging, 24f * scale);
            }
        }

        private static void ResetScrollOnFilterChange()
        {
            s_scroll = Vector2.zero;
            s_bodyScrollDragging = false;
            ClearTooltipState();
        }

        internal static bool MatchesRaces(List<int> races, List<int> lobbyRaces)
        {
            if (lobbyRaces == null || lobbyRaces.Count == 0 || races == null || races.Count == 0)
            {
                return true;
            }
            for (int i = 0; i < races.Count; i++)
            {
                if (races[i] == 0 || races[i] == 26 || lobbyRaces.Contains(races[i]))
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool MatchesCompFilter(BgCompEntry c, int tierFilter, bool onlyLobby, List<int> lobbyRaces)
        {
            if (c == null) return false;
            if (tierFilter > 0)
            {
                if (tierFilter == 1 && c.Tier > 1) return false;
                if (tierFilter == 2 && c.Tier != 2) return false;
                if (tierFilter == 3 && c.Tier < 3) return false;
            }
            if (onlyLobby && lobbyRaces != null && lobbyRaces.Count > 0 &&
                c.PrimaryTribe > 0 && c.PrimaryTribe != 26 && !lobbyRaces.Contains(c.PrimaryTribe))
            {
                return false;
            }
            return true;
        }

        internal static bool MatchesUniqueFilter(BgUniqueCardEntry u, string kindFilter, bool buddiesOnlyLobby, List<int> lobbyRaces, List<string> lobbyHeroCardIds)
        {
            if (u == null) return false;
            if (string.IsNullOrEmpty(kindFilter) || string.Equals(kindFilter, "All", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (!string.Equals(u.Kind, kindFilter, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if ((string.Equals(kindFilter, "T7", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(kindFilter, "S15", StringComparison.OrdinalIgnoreCase)) &&
                lobbyRaces != null && lobbyRaces.Count > 0 && u.Races != null && u.Races.Count > 0)
            {
                if (!MatchesRaces(u.Races, lobbyRaces)) return false;
            }
            if (string.Equals(kindFilter, "Buddy", StringComparison.OrdinalIgnoreCase) &&
                buddiesOnlyLobby && lobbyHeroCardIds != null && lobbyHeroCardIds.Count > 0)
            {
                if (string.IsNullOrEmpty(u.OwnerHeroCardId) || !lobbyHeroCardIds.Contains(u.OwnerHeroCardId))
                {
                    return false;
                }
            }
            return true;
        }

        internal static bool MatchesTimewarpEntry(BgTimewarpEntry tw, string tierFilter, string typeFilter, bool onlyLobby, List<int> lobbyRaces)
        {
            if (tw == null) return false;
            if (!string.IsNullOrEmpty(tierFilter) && !string.Equals(tierFilter, "all", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(tierFilter, "minor", StringComparison.OrdinalIgnoreCase))
                {
                    if (!(tw.Turn <= 6 || string.Equals(tw.WarpTier, "Minor", StringComparison.OrdinalIgnoreCase)))
                    {
                        return false;
                    }
                }
                else if (string.Equals(tierFilter, "major", StringComparison.OrdinalIgnoreCase))
                {
                    if (!(tw.Turn >= 9 || string.Equals(tw.WarpTier, "Major", StringComparison.OrdinalIgnoreCase)))
                    {
                        return false;
                    }
                }
            }

            if (!string.IsNullOrEmpty(typeFilter) && !string.Equals(typeFilter, "all", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(typeFilter, "minion", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.Equals(tw.CardKind, "Minion", StringComparison.OrdinalIgnoreCase)) return false;
                }
                else if (string.Equals(typeFilter, "spell", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.Equals(tw.CardKind, "Spell", StringComparison.OrdinalIgnoreCase)) return false;
                }
                else if (string.Equals(typeFilter, "hp", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.Equals(tw.CardKind, "HeroPower", StringComparison.OrdinalIgnoreCase)) return false;
                }
                else if (string.Equals(typeFilter, "s15", StringComparison.OrdinalIgnoreCase))
                {
                    if (!tw.IsNewS15) return false;
                }
            }

            if (onlyLobby && lobbyRaces != null && lobbyRaces.Count > 0)
            {
                if (!MatchesRaces(tw.Races, lobbyRaces)) return false;
            }
            return true;
        }

        internal static bool MatchesHeroTierFilter(BgHeroEntry h, string tierFilter)
        {
            if (h == null) return false;
            if (string.IsNullOrEmpty(tierFilter) || string.Equals(tierFilter, "all", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            string t = !string.IsNullOrEmpty(h.Tier) ? h.Tier.Trim() : string.Empty;
            if (string.Equals(tierFilter, "CD", StringComparison.OrdinalIgnoreCase))
            {
                return string.Equals(t, "C", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(t, "D", StringComparison.OrdinalIgnoreCase) ||
                       string.IsNullOrEmpty(t);
            }
            return string.Equals(t, tierFilter, StringComparison.OrdinalIgnoreCase);
        }

        private static void CountFilteredComps(out int shown, out int total)
        {
            shown = 0;
            total = 0;
            if (BgDataStore.Db == null || BgDataStore.Db.Comps == null) return;
            List<BgCompEntry> comps = BgDataStore.Db.Comps;
            total = comps.Count;
            for (int i = 0; i < comps.Count; i++)
            {
                if (MatchesCompFilter(comps[i], s_compsTierFilter, s_compsOnlyLobby, BgGameTracker.LobbyRaces))
                {
                    shown++;
                }
            }
        }

        private static void CountFilteredUnique(out int shown, out int total)
        {
            shown = 0;
            total = 0;
            if (BgDataStore.Db == null || BgDataStore.Db.UniqueCards == null) return;
            List<BgUniqueCardEntry> all = BgDataStore.Db.UniqueCards;
            total = all.Count;
            for (int i = 0; i < all.Count; i++)
            {
                if (MatchesUniqueFilter(all[i], s_uniqueKind, s_buddiesOnlyLobby, BgGameTracker.LobbyRaces, BgGameTracker.LobbyHeroCardIds))
                {
                    shown++;
                }
            }
        }

        private static void CountFilteredTimewarped(out int shown, out int total)
        {
            shown = 0;
            total = 0;
            if (BgDataStore.Db == null || BgDataStore.Db.Timewarped == null) return;
            List<BgTimewarpEntry> list = BgDataStore.Db.Timewarped;
            total = list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                BgTimewarpEntry tw = list[i];
                if (BgGameTracker.ActiveTimewarpCardIds.Contains(tw.CardId) ||
                    MatchesTimewarpEntry(tw, s_timewarpTierFilter, s_timewarpTypeFilter, s_timewarpOnlyLobby, BgGameTracker.LobbyRaces))
                {
                    shown++;
                }
            }
        }

        private static void CountFilteredHeroes(out int shown, out int total)
        {
            shown = 0;
            total = 0;
            List<BgHeroEntry> heroes = GetSortedHeroes();
            total = heroes.Count;
            for (int i = 0; i < heroes.Count; i++)
            {
                if (MatchesHeroTierFilter(heroes[i], s_heroTierFilter))
                {
                    shown++;
                }
            }
        }

        private static void DrawFilterCountLabel(Rect r, int shown, int total, float scale)
        {
            if (r.width < 18f || total <= 0) return;
            string txt = (shown == total)
                ? total.ToString(CultureInfo.InvariantCulture)
                : (shown.ToString(CultureInfo.InvariantCulture) + " / " + total.ToString(CultureInfo.InvariantCulture));
            TextAnchor prevAlign = s_mutedStyle.alignment;
            bool prevWrap = s_mutedStyle.wordWrap;
            s_mutedStyle.alignment = TextAnchor.MiddleRight;
            s_mutedStyle.wordWrap = false;
            s_mutedStyle.fontSize = Mathf.RoundToInt(9.5f * scale);
            s_mutedStyle.normal.textColor = ColTextMuted;
            GUI.Label(r, txt, s_mutedStyle);
            s_mutedStyle.alignment = prevAlign;
            s_mutedStyle.wordWrap = prevWrap;
        }

        private static float DrawCompsSubFilters(Rect viewRect, float scale, Vector2 mouse)
        {
            float gap = Mathf.Round(4f * scale);
            float btnH = Mathf.Round(22f * scale);
            float x = viewRect.x;

            string[] tierLabels = new string[] {
                ModEntry.Loc("Все", "All"),
                "T1",
                "T2",
                "T3"
            };
            string[] tierTips = new string[] {
                ModEntry.Loc("Показать все тиры компов", "Show all comp tiers"),
                ModEntry.Loc("Тир 1 — сильнейшие компы меты (S)", "Tier 1 — top meta comps (S)"),
                ModEntry.Loc("Тир 2 — стабильные компы (A)", "Tier 2 — solid meta comps (A)"),
                ModEntry.Loc("Тир 3 — ситуативные компы (B/C)", "Tier 3 — situational comps (B/C)")
            };

            for (int i = 0; i < 4; i++)
            {
                float w = (i == 0) ? Mathf.Round(48f * scale) : Mathf.Round(36f * scale);
                Rect r = new Rect(x, viewRect.y, w, btnH);
                bool hover = !s_pointerOnStickyTooltip && r.Contains(mouse);
                if (hover) SetHoverTooltip(tierTips[i], r);
                if (DrawFilterChip(r, tierLabels[i], hover, s_compsTierFilter == i, scale))
                {
                    s_compsTierFilter = i;
                    ResetScrollOnFilterChange();
                }
                x += w + gap;
            }

            if (BgGameTracker.LobbyRaces.Count > 0)
            {
                x += Mathf.Round(2f * scale);
                float lobbyW = Mathf.Round(64f * scale);
                Rect lRect = new Rect(x, viewRect.y, lobbyW, btnH);
                bool lHover = !s_pointerOnStickyTooltip && lRect.Contains(mouse);
                if (lHover)
                {
                    SetHoverTooltip(
                        s_compsOnlyLobby
                            ? ModEntry.Loc("Фильтр по расам лобби активен (клик — показать все расы)", "Lobby tribes filter active (click to show all tribes)")
                            : ModEntry.Loc("Показаны все расы (клик — оставить только расы лобби)", "Showing all tribes (click to filter to lobby tribes)"),
                        lRect);
                }
                if (DrawFilterChip(lRect, ModEntry.Loc("Лобби", "Lobby"), lHover, s_compsOnlyLobby, scale))
                {
                    s_compsOnlyLobby = !s_compsOnlyLobby;
                    ResetScrollOnFilterChange();
                }
                x += lobbyW + gap;
            }

            int shown;
            int total;
            CountFilteredComps(out shown, out total);
            float countW = viewRect.xMax - x;
            if (countW >= Mathf.Round(24f * scale))
            {
                DrawFilterCountLabel(new Rect(x, viewRect.y, countW, btnH), shown, total, scale);
            }

            return btnH + Mathf.Round(7f * scale);
        }

        private static float DrawUniqueSubFilters(Rect viewRect, float scale, Vector2 mouse)
        {
            string[] kinds = new string[] { "All", "T7", "Buddy", "Prize", "Quest", "S15" };
            string[] labels = new string[] {
                ModEntry.Loc("Все", "All"),
                "T7",
                ModEntry.Loc("Бадди", "Buddy"),
                ModEntry.Loc("Призы", "Prize"),
                ModEntry.Loc("Квесты", "Quest"),
                "S15"
            };
            string[] tips = new string[] {
                ModEntry.Loc("Все уникальные карты: T7, Бадди, Призы, Квесты и механики S15", "All unique cards: T7, Buddies, Prizes, Quests & S15 keywords"),
                ModEntry.Loc("Существа 7-го тира таверны", "Tier 7 tavern minions"),
                ModEntry.Loc("Компаньоны (Бадди) героев", "Hero Buddies"),
                ModEntry.Loc("Призы Ярмарки Новолуния", "Darkmoon Prizes"),
                ModEntry.Loc("Награды за квесты", "Quest Rewards"),
                ModEntry.Loc("Карты пула с механиками S15: Стойкость, Цель и Воззвание", "Pool cards with Season 15 keywords: Resilient, Mission & Invocation")
            };
            float gap = Mathf.Round(4f * scale);
            float btnW = (viewRect.width - gap * 5f) / 6f;
            float btnH = Mathf.Round(22f * scale);

            for (int i = 0; i < kinds.Length; i++)
            {
                Rect r = new Rect(viewRect.x + i * (btnW + gap), viewRect.y, btnW, btnH);
                bool hover = !s_pointerOnStickyTooltip && r.Contains(mouse);
                if (hover) SetHoverTooltip(tips[i], r);
                if (DrawFilterChip(r, labels[i], hover, string.Equals(s_uniqueKind, kinds[i], StringComparison.OrdinalIgnoreCase), scale))
                {
                    s_uniqueKind = kinds[i];
                    ResetScrollOnFilterChange();
                }
            }

            float extra = 0f;
            if (string.Equals(s_uniqueKind, "Buddy", StringComparison.OrdinalIgnoreCase) && BgGameTracker.LobbyHeroCardIds.Count > 0)
            {
                float rowY = viewRect.y + btnH + gap;
                float rowH = Mathf.Round(20f * scale);
                float bW = Mathf.Round(152f * scale);
                Rect br = new Rect(viewRect.x, rowY, bW, rowH);
                bool bHover = !s_pointerOnStickyTooltip && br.Contains(mouse);
                if (DrawFilterChip(br, s_buddiesOnlyLobby ? ModEntry.Loc("Лобби · герои матча", "Lobby · match heroes") : ModEntry.Loc("Все бадди", "All buddies"),
                    bHover, s_buddiesOnlyLobby, scale))
                {
                    s_buddiesOnlyLobby = !s_buddiesOnlyLobby;
                    ResetScrollOnFilterChange();
                }
                int shown;
                int total;
                CountFilteredUnique(out shown, out total);
                DrawFilterCountLabel(new Rect(br.xMax + gap, rowY, Math.Max(0f, viewRect.xMax - br.xMax - gap), rowH), shown, total, scale);
                extra = rowH + gap;
            }
            return btnH + Mathf.Round(7f * scale) + extra;
        }

        private static float DrawSeasonSubFilters(Rect viewRect, float scale, Vector2 mouse)
        {
            string[] labels = new string[] {
                ModEntry.Loc("Хрономалия (Х6/Х9)", "Timewarped (T6/T9)"),
                ModEntry.Loc("Герои / Аномалия", "Heroes / Anomaly")
            };
            float gap = Mathf.Round(5f * scale);
            float btnW = (viewRect.width - gap) / 2f;
            float btnH = Mathf.Round(22f * scale);

            for (int i = 0; i < 2; i++)
            {
                Rect r = new Rect(viewRect.x + i * (btnW + gap), viewRect.y, btnW, btnH);
                bool hover = !s_pointerOnStickyTooltip && r.Contains(mouse);
                if (DrawMiniBtn(r, labels[i], hover, s_seasonSubTab == i, scale))
                {
                    s_seasonSubTab = i;
                    ResetScrollOnFilterChange();
                }
            }

            float extra = 0f;
            float fGap = Mathf.Round(4f * scale);
            if (s_seasonSubTab == 0)
            {
                // Row 1: Tier chips (All | Minor | Major) + optional Lobby toggle + count
                float row1Y = viewRect.y + btnH + fGap;
                float ch1 = Mathf.Round(21f * scale);
                float x = viewRect.x;

                string[] tierKeys = new string[] { "all", "minor", "major" };
                string[] tierLabels = new string[] {
                    ModEntry.Loc("Все", "All"),
                    ModEntry.Loc("Малая", "Minor"),
                    ModEntry.Loc("Крупная", "Major")
                };
                string[] tierTips = new string[] {
                    ModEntry.Loc("Все карты Хрономалии (Малая Х6 + Крупная Х9)", "All Timewarped cards (Minor T6 + Major T9)"),
                    ModEntry.Loc("Малая хрономалия (ход 6): 1–2 Хронума", "Minor Timewarp (Turn 6): 1–2 Chronum"),
                    ModEntry.Loc("Крупная хрономалия (ход 9): сильные лейт-карты", "Major Timewarp (Turn 9): high-impact late-game cards")
                };

                for (int i = 0; i < 3; i++)
                {
                    float w = (i == 0) ? Mathf.Round(48f * scale) : ((i == 1) ? Mathf.Round(66f * scale) : Mathf.Round(76f * scale));
                    Rect cr = new Rect(x, row1Y, w, ch1);
                    bool hover = !s_pointerOnStickyTooltip && cr.Contains(mouse);
                    if (hover) SetHoverTooltip(tierTips[i], cr);
                    if (DrawFilterChip(cr, tierLabels[i], hover, string.Equals(s_timewarpTierFilter, tierKeys[i], StringComparison.OrdinalIgnoreCase), scale))
                    {
                        s_timewarpTierFilter = tierKeys[i];
                        ResetScrollOnFilterChange();
                    }
                    x += w + fGap;
                }

                if (BgGameTracker.LobbyRaces.Count > 0)
                {
                    x += Mathf.Round(2f * scale);
                    float lobbyW = Mathf.Round(62f * scale);
                    Rect lr = new Rect(x, row1Y, lobbyW, ch1);
                    bool lHover = !s_pointerOnStickyTooltip && lr.Contains(mouse);
                    if (lHover)
                    {
                        SetHoverTooltip(
                            s_timewarpOnlyLobby
                                ? ModEntry.Loc("Показаны карты рас лобби + нейтральные (клик — показать все)", "Showing lobby-tribe + neutral cards (click for all)")
                                : ModEntry.Loc("Показаны все расы (клик — оставить расы лобби + нейтральные)", "Showing all tribes (click for lobby + neutral)"),
                            lr);
                    }
                    if (DrawFilterChip(lr, ModEntry.Loc("Лобби", "Lobby"), lHover, s_timewarpOnlyLobby, scale))
                    {
                        s_timewarpOnlyLobby = !s_timewarpOnlyLobby;
                        ResetScrollOnFilterChange();
                    }
                    x += lobbyW + fGap;
                }

                int shown;
                int total;
                CountFilteredTimewarped(out shown, out total);
                float countW = viewRect.xMax - x;
                if (countW >= Mathf.Round(24f * scale))
                {
                    DrawFilterCountLabel(new Rect(x, row1Y, countW, ch1), shown, total, scale);
                }

                // Row 2: Ultra-compact Type chips (All | Minion | Spell | HP | S15)
                float row2Y = row1Y + ch1 + fGap;
                float ch2 = Mathf.Round(19f * scale);
                string[] typeKeys = new string[] { "all", "minion", "spell", "hp", "s15" };
                string[] typeLabels = new string[] {
                    ModEntry.Loc("Все", "All"),
                    ModEntry.Loc("Сущ.", "Minion"),
                    ModEntry.Loc("Закл.", "Spell"),
                    ModEntry.Loc("Сила", "HP"),
                    "S15"
                };
                string[] typeTips = new string[] {
                    ModEntry.Loc("Все типы карт Хрономалии", "All Timewarped card types"),
                    ModEntry.Loc("Только существа Хрономалии", "Timewarped minions only"),
                    ModEntry.Loc("Только заклинания Хрономалии", "Timewarped tavern spells only"),
                    ModEntry.Loc("Заклинания «Сила ...», дающие 2-ю силу героя", "\"Power of ...\" spells granting a 2nd Hero Power"),
                    ModEntry.Loc("Новые карты Хрономалии сезона 15 (патч 37.2)", "Brand-new Season 15 (Patch 37.2) Timewarped cards")
                };
                float twW = (viewRect.width - fGap * 4f) / 5f;
                for (int i = 0; i < 5; i++)
                {
                    Rect tr = new Rect(viewRect.x + i * (twW + fGap), row2Y, twW, ch2);
                    bool hover = !s_pointerOnStickyTooltip && tr.Contains(mouse);
                    if (hover) SetHoverTooltip(typeTips[i], tr);
                    if (DrawFilterChip(tr, typeLabels[i], hover, string.Equals(s_timewarpTypeFilter, typeKeys[i], StringComparison.OrdinalIgnoreCase), scale))
                    {
                        s_timewarpTypeFilter = typeKeys[i];
                        ResetScrollOnFilterChange();
                    }
                }

                extra = ch1 + fGap + ch2 + fGap;
            }
            else
            {
                // Heroes Tier filter row: All | S | A | B | C/D + count
                float rowY = viewRect.y + btnH + fGap;
                float ch = Mathf.Round(21f * scale);
                float x = viewRect.x;

                string[] hKeys = new string[] { "all", "S", "A", "B", "CD" };
                string[] hLabels = new string[] {
                    ModEntry.Loc("Все", "All"),
                    "S",
                    "A",
                    "B",
                    "C/D"
                };
                string[] hTips = new string[] {
                    ModEntry.Loc("Показать все тиры героев", "Show all hero tiers"),
                    ModEntry.Loc("Тир S — лучшие герои меты", "Tier S — top meta heroes"),
                    ModEntry.Loc("Тир A — сильные герои", "Tier A — strong heroes"),
                    ModEntry.Loc("Тир B — средние герои", "Tier B — average heroes"),
                    ModEntry.Loc("Тир C/D — слабые и ситуативные герои", "Tier C/D — lower-tier & situational heroes")
                };

                for (int i = 0; i < 5; i++)
                {
                    float w = (i == 0) ? Mathf.Round(50f * scale) : ((i == 4) ? Mathf.Round(48f * scale) : Mathf.Round(38f * scale));
                    Rect hr = new Rect(x, rowY, w, ch);
                    bool hover = !s_pointerOnStickyTooltip && hr.Contains(mouse);
                    if (hover) SetHoverTooltip(hTips[i], hr);
                    if (DrawFilterChip(hr, hLabels[i], hover, string.Equals(s_heroTierFilter, hKeys[i], StringComparison.OrdinalIgnoreCase), scale))
                    {
                        s_heroTierFilter = hKeys[i];
                        ResetScrollOnFilterChange();
                    }
                    x += w + fGap;
                }

                int shown;
                int total;
                CountFilteredHeroes(out shown, out total);
                float countW = viewRect.xMax - x;
                if (countW >= Mathf.Round(24f * scale))
                {
                    DrawFilterCountLabel(new Rect(x, rowY, countW, ch), shown, total, scale);
                }

                extra = ch + fGap;
            }
            return btnH + Mathf.Round(7f * scale) + extra;
        }

        private static float MeasureAndDrawContent(float width, float scale, Vector2 localMouse, float startY, Rect viewportScreenRect, bool measureOnly)
        {
            if (s_mainTab == 0) return RenderComps(width, scale, localMouse, startY, viewportScreenRect, measureOnly);
            if (s_mainTab == 1) return RenderUniqueCards(width, scale, localMouse, startY, viewportScreenRect, measureOnly);
            if (s_mainTab == 2) return RenderSeason(width, scale, localMouse, startY, viewportScreenRect, measureOnly);
            if (s_mainTab == 3) return RenderBoards(width, scale, localMouse, startY, viewportScreenRect, measureOnly);
            return RenderHistory(width, scale, startY, viewportScreenRect, measureOnly);
        }

        private static Rect LocalToScreenRect(Rect localRect, Rect viewportScreenRect)
        {
            return new Rect(viewportScreenRect.x + localRect.x, viewportScreenRect.y + localRect.y, localRect.width, localRect.height);
        }

        private static string CompTierLabel(int tier)
        {
            if (tier <= 1) return "S";
            if (tier == 2) return "A";
            if (tier == 3) return "B";
            return "C";
        }

        private static string BuildCompTooltip(BgCompEntry c, string coreLine)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[").Append(CompTierLabel(c.Tier)).Append("] ").Append(c.Name);
            if (c.PrimaryTribe > 0) sb.Append(" · ").Append(BgDataStore.GetRaceNameRu(c.PrimaryTribe));
            if (c.AvgPlacement > 0f)
            {
                sb.Append(ModEntry.Loc(" · Ср. место ", " · Avg Place ")).Append(c.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (!string.IsNullOrEmpty(c.Summary))
            {
                sb.Append("\n\n").Append(c.Summary);
            }
            if (!string.IsNullOrEmpty(coreLine))
            {
                sb.Append("\n\n").Append(coreLine);
            }
            if (c.AddonDbfIds != null && c.AddonDbfIds.Count > 0)
            {
                sb.Append("\n").Append(ModEntry.Loc("Дополнения: ", "Add-ons: "));
                for (int k = 0; k < c.AddonDbfIds.Count; k++)
                {
                    if (k > 0) sb.Append(", ");
                    sb.Append(BgDataStore.ResolveCardName(c.AddonDbfIds[k]));
                }
            }
            if (!string.IsNullOrEmpty(c.WhenToCommit))
            {
                sb.Append("\n\n").Append(ModEntry.Loc("Когда собирать:\n", "When to commit:\n")).Append(c.WhenToCommit);
            }
            if (!string.IsNullOrEmpty(c.HowToPlay))
            {
                sb.Append("\n\n").Append(ModEntry.Loc("Как играть:\n", "How to play:\n")).Append(c.HowToPlay);
            }
            return sb.ToString();
        }

        private static float MeasureHeight(GUIStyle style, string text, float width)
        {
            if (style == null || string.IsNullOrEmpty(text) || width < 1f) return 0f;
            if (s_measureContent == null) s_measureContent = new GUIContent();
            s_measureContent.text = text;
            return style.CalcHeight(s_measureContent, width);
        }

        private static bool IsRowInViewport(float y, float itemH, float viewH, float scale)
        {
            float margin = 60f * scale;
            return y + itemH >= -margin && y <= viewH + margin;
        }

        private static bool IsCardOwned(string cardId)
        {
            if (string.IsNullOrEmpty(cardId) || !BgGameTracker.InBgMatch || BgGameTracker.OwnedCardIds.Count == 0)
            {
                return false;
            }
            string goldenId = cardId + "_G";
            for (int i = 0; i < BgGameTracker.OwnedCardIds.Count; i++)
            {
                string owned = BgGameTracker.OwnedCardIds[i];
                if (string.Equals(owned, cardId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(owned, goldenId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static string GetCompLeadCardId(BgCompEntry c)
        {
            if (c == null) return null;
            if (c.CoreDbfIds != null)
            {
                for (int i = 0; i < c.CoreDbfIds.Count; i++)
                {
                    string cid = BgDataStore.ResolveCardId(c.CoreDbfIds[i]);
                    if (!string.IsNullOrEmpty(cid)) return cid;
                }
            }
            if (c.AddonDbfIds != null)
            {
                for (int i = 0; i < c.AddonDbfIds.Count; i++)
                {
                    string cid = BgDataStore.ResolveCardId(c.AddonDbfIds[i]);
                    if (!string.IsNullOrEmpty(cid)) return cid;
                }
            }
            return null;
        }

        private static BgCompEntry FindCompById(int compId)
        {
            if (BgDataStore.Db == null || BgDataStore.Db.Comps == null) return null;
            List<BgCompEntry> comps = BgDataStore.Db.Comps;
            for (int i = 0; i < comps.Count; i++)
            {
                if (comps[i].Id == compId) return comps[i];
            }
            return null;
        }

        private static string BuildCompCardTooltip(int dbfId, string cardId, string cardName, bool owned, bool isCore)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(cardName);
            BgCardRef cr = BgDataStore.ResolveCardRef(dbfId);
            if (cr != null && cr.Tier > 0)
            {
                sb.Append(" · T").Append(cr.Tier.ToString(CultureInfo.InvariantCulture));
            }
            sb.Append(isCore ? ModEntry.Loc(" · Ядро", " · Core") : ModEntry.Loc(" · Дополнение", " · Add-on"));
            if (owned)
            {
                sb.Append(ModEntry.Loc(" · ✓ На столе/в руке", " · ✓ Owned"));
            }
            if (cr != null && cr.AvgPlacement > 0f)
            {
                sb.Append("\n").Append(ModEntry.Loc("Ср. место: ", "Avg Place: "))
                  .Append(cr.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture));
            }
            string desc = FindCardDescription(cardId);
            if (!string.IsNullOrEmpty(desc))
            {
                sb.Append("\n\n").Append(desc);
            }
            return sb.ToString();
        }

        private static float RenderComps(float width, float scale, Vector2 mouse, float startY, Rect viewportScreenRect, bool measureOnly)
        {
            if (s_selectedCompId >= 0)
            {
                BgCompEntry sel = FindCompById(s_selectedCompId);
                if (sel != null)
                {
                    return RenderCompDetail(sel, width, scale, mouse, startY, viewportScreenRect, measureOnly);
                }
                s_selectedCompId = -1;
            }

            List<BgCompEntry> comps = BgDataStore.Db.Comps;
            float y = startY;
            float pad = Mathf.Round(10f * scale);
            float artSz = Mathf.Round(48f * scale);
            float artGap = Mathf.Round(10f * scale);
            float badgeW = Mathf.Round(28f * scale);
            float badgeH = Mathf.Round(19f * scale);
            float viewH = viewportScreenRect.height;

            s_sectionStyle.fontSize = Mathf.RoundToInt(12f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);

            for (int i = 0; i < comps.Count; i++)
            {
                BgCompEntry c = comps[i];
                if (!MatchesCompFilter(c, s_compsTierFilter, s_compsOnlyLobby, BgGameTracker.LobbyRaces))
                {
                    continue;
                }

                string tierLbl = CompTierLabel(c.Tier);
                string metaLine = (c.PrimaryTribe > 0 ? BgDataStore.GetRaceNameRu(c.PrimaryTribe) : ModEntry.Loc("Смешанный", "Menagerie")) +
                    (c.AvgPlacement > 0f ? (ModEntry.Loc(" · Ср. ", " · Avg ") + c.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture)) : "");

                StringBuilder coreSb = new StringBuilder(ModEntry.Loc("Ядро: ", "Core: "));
                for (int k = 0; k < c.CoreDbfIds.Count; k++)
                {
                    if (k > 0) coreSb.Append(", ");
                    coreSb.Append(BgDataStore.ResolveCardName(c.CoreDbfIds[k]));
                }
                string coreLine = coreSb.ToString();

                float rightX = pad + artSz + artGap;
                float rightW = Math.Max(40f, width - rightX - pad);
                float titleW = Math.Max(40f, rightW - badgeW - Mathf.Round(6f * scale));

                float titleH = MeasureHeight(s_sectionStyle, c.Name, titleW);
                float metaH = MeasureHeight(s_mutedStyle, metaLine, rightW);
                float coreH = MeasureHeight(s_bodyStyle, coreLine, rightW);
                float rightBlockH = Math.Max(titleH, badgeH) + Mathf.Round(2f * scale) + metaH + Mathf.Round(3f * scale) + coreH;
                float cardH = pad * 2f + Math.Max(artSz, rightBlockH);

                if (!measureOnly && IsRowInViewport(y, cardH, viewH, scale))
                {
                    Rect box = new Rect(0f, y, width, cardH);
                    bool hover = box.Contains(mouse);
                    DrawSurface(box, hover ? s_cardHoverBoxStyle : s_cardBoxStyle);

                    // Rounded key-card portrait on the left (matching Apple concept)
                    string leadCardId = GetCompLeadCardId(c);
                    Rect artRect = new Rect(pad, y + Mathf.Round((cardH - artSz) * 0.5f), artSz, artSz);
                    DrawPortraitForCard(artRect, leadCardId, Mathf.Round(8f * scale), GUI.color.a);

                    s_sectionStyle.normal.textColor = ColTextPrimary;
                    GUI.Label(new Rect(rightX, y + pad, titleW, titleH), c.Name, s_sectionStyle);
                    DrawTierPill(new Rect(width - pad - badgeW, y + pad, badgeW, badgeH), tierLbl, scale);

                    float lineY = y + pad + Math.Max(titleH, badgeH) + Mathf.Round(2f * scale);
                    s_mutedStyle.normal.textColor = c.Tier <= 1 ? ColChampagne : ColTextMuted;
                    GUI.Label(new Rect(rightX, lineY, rightW, metaH), metaLine, s_mutedStyle);
                    lineY += metaH + Mathf.Round(3f * scale);

                    s_bodyStyle.normal.textColor = ColTextBody;
                    GUI.Label(new Rect(rightX, lineY, rightW, coreH), coreLine, s_bodyStyle);

                    if (hover)
                    {
                        SetHoverTooltip(BuildCompTooltip(c, coreLine), LocalToScreenRect(box, viewportScreenRect));
                    }

                    if (Event.current != null && Event.current.type == EventType.MouseUp && Event.current.button == 0 && hover)
                    {
                        s_selectedCompId = c.Id;
                        s_scroll = Vector2.zero;
                        s_bodyScrollDragging = false;
                        ClearTooltipState();
                        Event.current.Use();
                    }
                }

                y += cardH + Mathf.Round(7f * scale);
            }

            if (y == startY)
            {
                if (!measureOnly)
                {
                    s_mutedStyle.normal.textColor = ColTextMuted;
                    GUI.Label(new Rect(0f, startY + 8f, width, 30f), ModEntry.Loc("Нет компов под текущий фильтр.", "No comps match this filter."), s_mutedStyle);
                }
                y += 38f;
            }
            return y - startY;
        }

        private static float RenderCompDetail(BgCompEntry c, float width, float scale, Vector2 mouse, float startY, Rect viewportScreenRect, bool measureOnly)
        {
            float y = startY;
            float pad = Mathf.Round(10f * scale);
            float viewH = viewportScreenRect.height;

            s_sectionStyle.fontSize = Mathf.RoundToInt(12f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);

            // 1. Comp Hero Summary Card
            int ownedCore = 0;
            int totalCore = c.CoreDbfIds != null ? c.CoreDbfIds.Count : 0;
            if (BgGameTracker.InBgMatch && c.CoreDbfIds != null)
            {
                for (int k = 0; k < c.CoreDbfIds.Count; k++)
                {
                    if (IsCardOwned(BgDataStore.ResolveCardId(c.CoreDbfIds[k]))) ownedCore++;
                }
            }

            string tribeStr = c.PrimaryTribe > 0 ? BgDataStore.GetRaceNameRu(c.PrimaryTribe) : ModEntry.Loc("Смешанный", "Menagerie");
            StringBuilder metaSb = new StringBuilder();
            metaSb.Append(tribeStr);
            if (c.AvgPlacement > 0f)
            {
                metaSb.Append(ModEntry.Loc(" · Ср. место ", " · Avg Place "))
                      .Append(c.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (BgGameTracker.InBgMatch && totalCore > 0)
            {
                metaSb.Append(ModEntry.Loc(" · Ядро: ", " · Owned: "))
                      .Append(ownedCore.ToString(CultureInfo.InvariantCulture))
                      .Append("/")
                      .Append(totalCore.ToString(CultureInfo.InvariantCulture));
            }
            string metaLine = metaSb.ToString();

            float leadSz = Mathf.Round(54f * scale);
            float leadGap = Mathf.Round(10f * scale);
            float hRightX = pad + leadSz + leadGap;
            float hRightW = Math.Max(40f, width - hRightX - pad);
            float fullInnerW = Math.Max(40f, width - pad * 2f);

            float titleH = MeasureHeight(s_sectionStyle, c.Name, hRightW);
            float metaH = MeasureHeight(s_mutedStyle, metaLine, hRightW);
            float sumH = !string.IsNullOrEmpty(c.Summary) ? MeasureHeight(s_bodyStyle, c.Summary, fullInnerW) : 0f;
            float topBlockH = Math.Max(leadSz, titleH + Mathf.Round(3f * scale) + metaH);
            float hdrCardH = pad * 2f + topBlockH + (sumH > 0f ? (Mathf.Round(7f * scale) + sumH) : 0f);

            if (!measureOnly && IsRowInViewport(y, hdrCardH, viewH, scale))
            {
                DrawSurface(new Rect(0f, y, width, hdrCardH), s_cardBoxStyle);
                Rect leadRect = new Rect(pad, y + pad, leadSz, leadSz);
                DrawPortraitForCard(leadRect, GetCompLeadCardId(c), Mathf.Round(9f * scale), GUI.color.a);

                s_sectionStyle.normal.textColor = ColTextPrimary;
                GUI.Label(new Rect(hRightX, y + pad, hRightW, titleH), c.Name, s_sectionStyle);

                s_mutedStyle.normal.textColor = ownedCore > 0 ? ColTealBright : (c.Tier <= 1 ? ColChampagneBright : ColTextMuted);
                GUI.Label(new Rect(hRightX, y + pad + titleH + Mathf.Round(3f * scale), hRightW, metaH), metaLine, s_mutedStyle);

                if (sumH > 0f)
                {
                    s_bodyStyle.normal.textColor = ColTextBody;
                    GUI.Label(new Rect(pad, y + pad + topBlockH + Mathf.Round(7f * scale), fullInnerW, sumH), c.Summary, s_bodyStyle);
                }
            }
            y += hdrCardH + Mathf.Round(8f * scale);

            // 2. Core Cards Visual Portrait Grid
            if (c.CoreDbfIds != null && c.CoreDbfIds.Count > 0)
            {
                y += RenderCompCardGrid(
                    ModEntry.Loc("Ядро сборки", "Core Cards"),
                    c.CoreDbfIds, true, width, scale, mouse, y, viewportScreenRect, measureOnly);
                y += Mathf.Round(8f * scale);
            }

            // 3. Addon Cards Visual Portrait Grid
            if (c.AddonDbfIds != null && c.AddonDbfIds.Count > 0)
            {
                y += RenderCompCardGrid(
                    ModEntry.Loc("Дополнения и саппорты", "Add-ons & Supports"),
                    c.AddonDbfIds, false, width, scale, mouse, y, viewportScreenRect, measureOnly);
                y += Mathf.Round(8f * scale);
            }

            // 4. Build Guide Card (WhenToCommit + HowToPlay)
            bool hasWhen = !string.IsNullOrEmpty(c.WhenToCommit);
            bool hasHow = !string.IsNullOrEmpty(c.HowToPlay);
            if (hasWhen || hasHow)
            {
                string guideHdr = ModEntry.Loc("Гайд по сборке", "Build Guide");
                string whenLbl = ModEntry.Loc("Когда собирать", "When to commit");
                string howLbl = ModEntry.Loc("Как играть", "How to play");
                float bulletIndent = Mathf.Round(11f * scale);
                float gHdrH = Mathf.Round(18f * scale);
                float lblH = Mathf.Round(15f * scale);
                float whenBodyH = hasWhen ? MeasureHeight(s_bodyStyle, c.WhenToCommit, fullInnerW - bulletIndent) : 0f;
                float howBodyH = hasHow ? MeasureHeight(s_bodyStyle, c.HowToPlay, fullInnerW - bulletIndent) : 0f;

                float guideH = pad * 2f + gHdrH + Mathf.Round(6f * scale);
                if (hasWhen) guideH += lblH + Mathf.Round(2f * scale) + whenBodyH;
                if (hasWhen && hasHow) guideH += Mathf.Round(12f * scale);
                if (hasHow) guideH += lblH + Mathf.Round(2f * scale) + howBodyH;

                if (!measureOnly && IsRowInViewport(y, guideH, viewH, scale))
                {
                    DrawSurface(new Rect(0f, y, width, guideH), s_cardBoxStyle);
                    float cy = y + pad;
                    s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                    s_sectionStyle.normal.textColor = ColChampagneBright;
                    GUI.Label(new Rect(pad, cy, fullInnerW, gHdrH), guideHdr, s_sectionStyle);
                    cy += gHdrH + Mathf.Round(3f * scale);
                    GUI.DrawTexture(new Rect(pad, cy, fullInnerW, 1f), s_hairlineTex);
                    cy += Mathf.Round(5f * scale);

                    float dotSz = Mathf.Round(5f * scale);
                    if (hasWhen)
                    {
                        Color prevC = GUI.color;
                        GUI.color = new Color(ColTeal.r, ColTeal.g, ColTeal.b, prevC.a);
                        GUI.DrawTexture(new Rect(pad, cy + Mathf.Round(5f * scale), dotSz, dotSz), s_dotTex, ScaleMode.ScaleToFit, true);
                        GUI.color = prevC;
                        s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);
                        s_mutedStyle.normal.textColor = ColTealBright;
                        GUI.Label(new Rect(pad + bulletIndent, cy, fullInnerW - bulletIndent, lblH), whenLbl, s_mutedStyle);
                        cy += lblH + Mathf.Round(2f * scale);

                        s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
                        s_bodyStyle.normal.textColor = ColTextBody;
                        GUI.Label(new Rect(pad + bulletIndent, cy, fullInnerW - bulletIndent, whenBodyH), c.WhenToCommit, s_bodyStyle);
                        cy += whenBodyH;
                    }
                    if (hasWhen && hasHow)
                    {
                        cy += Mathf.Round(6f * scale);
                        GUI.DrawTexture(new Rect(pad, cy, fullInnerW, 1f), s_hairlineTex);
                        cy += Mathf.Round(6f * scale);
                    }
                    if (hasHow)
                    {
                        Color prevC = GUI.color;
                        GUI.color = new Color(ColChampagne.r, ColChampagne.g, ColChampagne.b, prevC.a);
                        GUI.DrawTexture(new Rect(pad, cy + Mathf.Round(5f * scale), dotSz, dotSz), s_dotTex, ScaleMode.ScaleToFit, true);
                        GUI.color = prevC;
                        s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);
                        s_mutedStyle.normal.textColor = ColChampagneBright;
                        GUI.Label(new Rect(pad + bulletIndent, cy, fullInnerW - bulletIndent, lblH), howLbl, s_mutedStyle);
                        cy += lblH + Mathf.Round(2f * scale);

                        s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
                        s_bodyStyle.normal.textColor = ColTextBody;
                        GUI.Label(new Rect(pad + bulletIndent, cy, fullInnerW - bulletIndent, howBodyH), c.HowToPlay, s_bodyStyle);
                    }
                }
                y += guideH + Mathf.Round(6f * scale);
            }

            return y - startY;
        }

        private static float RenderCompCardGrid(
            string sectionTitle,
            List<int> dbfIds,
            bool isCore,
            float width,
            float scale,
            Vector2 mouse,
            float startY,
            Rect viewportScreenRect,
            bool measureOnly)
        {
            float y = startY;
            float viewH = viewportScreenRect.height;
            float hdrH = Mathf.Round(18f * scale);

            if (!measureOnly && IsRowInViewport(y, hdrH, viewH, scale))
            {
                s_sectionStyle.fontSize = Mathf.RoundToInt(11f * scale);
                s_sectionStyle.normal.textColor = isCore ? ColTealBright : ColTextPrimary;
                GUI.Label(new Rect(Mathf.Round(2f * scale), y, width - Mathf.Round(4f * scale), hdrH),
                    sectionTitle + " (" + dbfIds.Count.ToString(CultureInfo.InvariantCulture) + ")", s_sectionStyle);
            }
            y += hdrH + Mathf.Round(5f * scale);

            int cols = 4;
            float gap = Mathf.Round(6f * scale);
            float tileW = Mathf.Floor((width - gap * (cols - 1)) / cols);
            float tileInset = Mathf.Round(5f * scale);
            float artSz = Math.Max(Mathf.Round(36f * scale), tileW - tileInset * 2f);
            float nameH = Mathf.Round(28f * scale);
            float tileH = tileInset + artSz + Mathf.Round(4f * scale) + nameH + tileInset;
            int rows = (dbfIds.Count + cols - 1) / cols;

            for (int r = 0; r < rows; r++)
            {
                float rowY = y + r * (tileH + gap);
                if (!measureOnly && IsRowInViewport(rowY, tileH, viewH, scale))
                {
                    for (int col = 0; col < cols; col++)
                    {
                        int idx = r * cols + col;
                        if (idx >= dbfIds.Count) break;

                        int dbfId = dbfIds[idx];
                        string cardId = BgDataStore.ResolveCardId(dbfId);
                        string cardName = BgDataStore.ResolveCardName(dbfId);
                        bool owned = IsCardOwned(cardId);

                        Rect tile = new Rect(col * (tileW + gap), rowY, tileW, tileH);
                        bool hover = tile.Contains(mouse);
                        GUIStyle tileStyle = owned
                            ? s_cardActiveBoxStyle
                            : (hover ? s_cardHoverBoxStyle : s_cardBoxStyle);
                        DrawSurface(tile, tileStyle);

                        Rect artRect = new Rect(tile.x + tileInset, tile.y + tileInset, artSz, artSz);
                        DrawPortraitForCard(artRect, cardId, Mathf.Round(8f * scale), GUI.color.a);

                        if (owned)
                        {
                            float chkSz = Mathf.Round(16f * scale);
                            Rect chkRect = new Rect(artRect.xMax - chkSz - Mathf.Round(2f * scale), artRect.y + Mathf.Round(2f * scale), chkSz, chkSz);
                            DrawSurface(chkRect, s_tierAStyle);
                            s_badgeStyle.fontSize = Mathf.RoundToInt(9.5f * scale);
                            s_badgeStyle.fontStyle = FontStyle.Bold;
                            s_badgeStyle.normal.textColor = ColTealBright;
                            GUI.Label(chkRect, "✓", s_badgeStyle);
                        }

                        TextClipping prevClip = s_mutedStyle.clipping;
                        s_mutedStyle.clipping = TextClipping.Clip;
                        s_mutedStyle.fontSize = Mathf.RoundToInt(8.8f * scale);
                        s_mutedStyle.normal.textColor = owned ? ColTealBright : ColTextPrimary;
                        GUI.Label(new Rect(tile.x + Mathf.Round(4f * scale), artRect.yMax + Mathf.Round(3f * scale), tile.width - Mathf.Round(8f * scale), nameH), cardName, s_mutedStyle);
                        s_mutedStyle.clipping = prevClip;

                        if (hover)
                        {
                            string tip = BuildCompCardTooltip(dbfId, cardId, cardName, owned, isCore);
                            SetHoverTooltip(tip, LocalToScreenRect(tile, viewportScreenRect));
                        }
                    }
                }
            }

            float gridH = rows > 0 ? (rows * tileH + (rows - 1) * gap) : 0f;
            return (y - startY) + gridH;
        }

        private static float RenderUniqueCards(float width, float scale, Vector2 mouse, float startY, Rect viewportScreenRect, bool measureOnly)
        {
            List<BgUniqueCardEntry> all = BgDataStore.Db.UniqueCards;
            float y = startY;
            float pad = Mathf.Round(10f * scale);
            float viewH = viewportScreenRect.height;

            s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(9.5f * scale);

            int shownCount;
            int totalCount;
            CountFilteredUnique(out shownCount, out totalCount);
            float hdrH = Mathf.Round(16f * scale);
            if (!measureOnly && IsRowInViewport(y, hdrH, viewH, scale))
            {
                string kindTitle;
                if (string.Equals(s_uniqueKind, "All", StringComparison.OrdinalIgnoreCase)) kindTitle = ModEntry.Loc("Все категории", "All categories");
                else if (string.Equals(s_uniqueKind, "T7", StringComparison.OrdinalIgnoreCase)) kindTitle = ModEntry.Loc("Тир 7", "Tier 7");
                else if (string.Equals(s_uniqueKind, "Buddy", StringComparison.OrdinalIgnoreCase)) kindTitle = ModEntry.Loc("Бадди", "Buddies");
                else if (string.Equals(s_uniqueKind, "Prize", StringComparison.OrdinalIgnoreCase)) kindTitle = ModEntry.Loc("Призы Новолуния", "Darkmoon Prizes");
                else if (string.Equals(s_uniqueKind, "Quest", StringComparison.OrdinalIgnoreCase)) kindTitle = ModEntry.Loc("Награды за квесты", "Quest Rewards");
                else kindTitle = ModEntry.Loc("Механики S15", "S15 Keywords");

                StringBuilder hsb = new StringBuilder();
                hsb.Append(kindTitle).Append(" · ").Append(shownCount.ToString(CultureInfo.InvariantCulture));
                if (shownCount != totalCount)
                {
                    hsb.Append(" / ").Append(totalCount.ToString(CultureInfo.InvariantCulture));
                }
                s_mutedStyle.normal.textColor = ColTextMuted;
                GUI.Label(new Rect(Mathf.Round(2f * scale), y, width - Mathf.Round(4f * scale), hdrH), hsb.ToString(), s_mutedStyle);
            }
            y += hdrH + Mathf.Round(4f * scale);

            int rendered = 0;
            for (int i = 0; i < all.Count; i++)
            {
                BgUniqueCardEntry u = all[i];
                if (!MatchesUniqueFilter(u, s_uniqueKind, s_buddiesOnlyLobby, BgGameTracker.LobbyRaces, BgGameTracker.LobbyHeroCardIds))
                {
                    continue;
                }
                rendered++;

                string pillLbl = u.Tier > 0 ? ("T" + u.Tier.ToString(CultureInfo.InvariantCulture)) : u.Kind;
                string meta = string.Empty;
                if (u.Kind == "S15")
                {
                    string kw = BgDataStore.FormatKeywords(u.Keywords);
                    string rStr = BgDataStore.FormatRacesShort(u.Races);
                    meta = ((u.Atk > 0 || u.Hp > 0) ? (u.Atk.ToString(CultureInfo.InvariantCulture) + "/" + u.Hp.ToString(CultureInfo.InvariantCulture)) : "S15") +
                        (!string.IsNullOrEmpty(kw) ? (" · " + kw) : "") +
                        (!string.IsNullOrEmpty(rStr) ? (" · " + rStr) : "");
                }
                else if (u.Kind == "T7")
                {
                    string rStr = u.Races != null && u.Races.Count > 0 ? BgDataStore.GetRaceShortRu(u.Races[0]) : ModEntry.Loc("Нейтр", "Neut");
                    meta = u.Atk.ToString(CultureInfo.InvariantCulture) + "/" + u.Hp.ToString(CultureInfo.InvariantCulture) + " · " + rStr;
                }
                else if (u.Kind == "Buddy")
                {
                    meta = u.Atk.ToString(CultureInfo.InvariantCulture) + "/" + u.Hp.ToString(CultureInfo.InvariantCulture) +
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
                    meta = meta + ModEntry.Loc(" · Ср. ", " · Avg ") + u.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture);
                }

                float artSz = Mathf.Round(36f * scale);
                float artGap = Mathf.Round(9f * scale);
                float rightX = pad + artSz + artGap;
                float rightW = Math.Max(40f, width - rightX - pad);
                float pillW = Mathf.Round(36f * scale);
                float pillH = Mathf.Round(18f * scale);
                float titleW = Math.Max(40f, rightW - pillW - Mathf.Round(6f * scale));

                float h1 = MeasureHeight(s_sectionStyle, u.NameRu, titleW);
                float hMeta = meta.Length > 0 ? MeasureHeight(s_mutedStyle, meta, rightW) : 0f;
                float h2 = !string.IsNullOrEmpty(u.TextRu) ? MeasureHeight(s_bodyStyle, u.TextRu, rightW) : 0f;
                float contentH = Math.Max(h1, pillH) + (hMeta > 0f ? (Mathf.Round(2f * scale) + hMeta) : 0f) + (h2 > 0f ? (Mathf.Round(2f * scale) + h2) : 0f);
                float cardH = pad * 2f + Math.Max(artSz, contentH) + Mathf.Round(2f * scale);

                if (!measureOnly && IsRowInViewport(y, cardH, viewH, scale))
                {
                    Rect box = new Rect(0f, y, width, cardH);
                    bool hover = box.Contains(mouse);
                    DrawSurface(box, hover ? s_cardHoverBoxStyle : s_cardBoxStyle);

                    Rect artRect = new Rect(pad, y + pad, artSz, artSz);
                    DrawPortraitForCard(artRect, u.CardId, Mathf.Round(7f * scale), GUI.color.a);

                    s_sectionStyle.normal.textColor = ColTextPrimary;
                    GUI.Label(new Rect(rightX, y + pad, titleW, h1), u.NameRu, s_sectionStyle);

                    Rect pr = new Rect(width - pad - pillW, y + pad, pillW, pillH);
                    DrawSurface(pr, s_metaPillStyle);
                    s_microStyle.fontSize = Mathf.RoundToInt(9.5f * scale);
                    s_microStyle.alignment = TextAnchor.MiddleCenter;
                    s_microStyle.normal.textColor = ColChampagneBright;
                    GUI.Label(pr, pillLbl, s_microStyle);

                    float cy = y + pad + Math.Max(h1, pillH) + Mathf.Round(2f * scale);
                    if (hMeta > 0f)
                    {
                        s_mutedStyle.normal.textColor = ColTextMuted;
                        GUI.Label(new Rect(rightX, cy, rightW, hMeta), meta, s_mutedStyle);
                        cy += hMeta + Mathf.Round(2f * scale);
                    }
                    if (h2 > 0f)
                    {
                        s_bodyStyle.normal.textColor = ColTextBody;
                        GUI.Label(new Rect(rightX, cy, rightW, h2), u.TextRu, s_bodyStyle);
                    }

                    if (hover && !string.IsNullOrEmpty(u.TextRu))
                    {
                        string tip = u.NameRu + " [" + pillLbl + "]\n" + meta + "\n\n" + u.TextRu;
                        SetHoverTooltip(tip, LocalToScreenRect(box, viewportScreenRect));
                    }
                }

                y += cardH + Mathf.Round(6f * scale);
            }

            if (rendered == 0)
            {
                if (!measureOnly)
                {
                    s_mutedStyle.normal.textColor = ColTextMuted;
                    GUI.Label(new Rect(0f, y + 4f, width, 30f), ModEntry.Loc("Нет карт в этом фильтре.", "No cards match this filter."), s_mutedStyle);
                }
                y += 34f;
            }
            return y - startY;
        }

        private static float RenderSeason(float width, float scale, Vector2 mouse, float startY, Rect viewportScreenRect, bool measureOnly)
        {
            if (s_seasonSubTab == 0) return RenderTimewarped(width, scale, mouse, startY, viewportScreenRect, measureOnly);
            return RenderHeroAndAnomaly(width, scale, mouse, startY, viewportScreenRect, measureOnly);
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
                return ModEntry.Loc("Хрономальная таверна · Ход ", "Timewarped Tavern · Turn ") + turn.ToString(CultureInfo.InvariantCulture) +
                    ModEntry.Loc(" -> Малая на Х6", " -> Minor on T6");
            }
            if (turn == 6)
            {
                return ModEntry.Loc("МАЛАЯ ХРОНОМАЛИЯ · Ход 6 (сейчас!)", "MINOR TIMEWARP · Turn 6 (Now!)");
            }
            if (turn < 9)
            {
                return ModEntry.Loc("Хрономальная таверна · Ход ", "Timewarped Tavern · Turn ") + turn.ToString(CultureInfo.InvariantCulture) +
                    ModEntry.Loc(" -> Ключевая на Х9", " -> Major on T9");
            }
            if (turn == 9)
            {
                return ModEntry.Loc("КЛЮЧЕВАЯ ХРОНОМАЛИЯ · Ход 9 (сейчас!)", "MAJOR TIMEWARP · Turn 9 (Now!)");
            }
            return ModEntry.Loc("Хрономальная таверна · Ход ", "Timewarped Tavern · Turn ") + turn.ToString(CultureInfo.InvariantCulture) +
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
            return MatchesTimewarpEntry(tw, s_timewarpTierFilter, s_timewarpTypeFilter, s_timewarpOnlyLobby, BgGameTracker.LobbyRaces);
        }

        private static float RenderTimewarped(float width, float scale, Vector2 mouse, float startY, Rect viewportScreenRect, bool measureOnly)
        {
            List<BgTimewarpEntry> list = BgDataStore.Db.Timewarped;
            float y = startY;
            float pad = Mathf.Round(10f * scale);
            float viewH = viewportScreenRect.height;

            s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(9.5f * scale);

            // Live Season 15 Timewarped Tavern turn helper banner
            string bannerTitle = GetTimewarpBannerTitle();
            string bannerBody = GetTimewarpBannerBody();
            float textW = Math.Max(40f, width - pad * 2f);
            float bh1 = MeasureHeight(s_sectionStyle, bannerTitle, textW);
            float bh2 = MeasureHeight(s_bodyStyle, bannerBody, textW);
            float bCardH = pad * 2f + bh1 + bh2 + Mathf.Round(4f * scale);
            if (!measureOnly && IsRowInViewport(y, bCardH, viewH, scale))
            {
                DrawSurface(new Rect(0f, y, width, bCardH), s_calloutWarmBoxStyle);
                s_sectionStyle.normal.textColor = ColChampagneBright;
                GUI.Label(new Rect(pad, y + pad, textW, bh1), bannerTitle, s_sectionStyle);
                s_bodyStyle.normal.textColor = ColTextBody;
                GUI.Label(new Rect(pad, y + pad + bh1 + Mathf.Round(2f * scale), textW, bh2), bannerBody, s_bodyStyle);
            }
            y += bCardH + Mathf.Round(7f * scale);

            int shown = 0;
            int nonActiveShown = 0;
            bool truncated = false;
            const int MaxNonActiveShown = 300;
            float artSz = Mathf.Round(36f * scale);
            float artGap = Mathf.Round(9f * scale);
            float rightX = pad + artSz + artGap;
            float rightW = Math.Max(40f, width - rightX - pad);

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
                        if (!MatchesTimewarpFilter(tw))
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
                    string titleLine = (isActive ? ModEntry.Loc("● ", "● ") : "") + tw.NameRu + (tw.IsNewS15 ? " · S15" : "");

                    string races = BgDataStore.FormatRacesShort(tw.Races);
                    string kw = BgDataStore.FormatKeywords(tw.Keywords);
                    StringBuilder metaSb = new StringBuilder();
                    metaSb.Append(BgDataStore.FormatCardKind(tw.CardKind));
                    if (tw.Atk > 0 || tw.Hp > 0) metaSb.Append(" · ").Append(tw.Atk.ToString(CultureInfo.InvariantCulture)).Append("/").Append(tw.Hp.ToString(CultureInfo.InvariantCulture));
                    if (!string.IsNullOrEmpty(races)) metaSb.Append(" · ").Append(races);
                    if (!string.IsNullOrEmpty(kw)) metaSb.Append(" · ").Append(kw);
                    if (tw.AvgPlacement > 0f) metaSb.Append(ModEntry.Loc(" · Ср. ", " · Avg ")).Append(tw.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture));
                    if (tw.DataPoints > 0) metaSb.Append(ModEntry.Loc(" · Игр: ", " · Games: ")).Append(tw.DataPoints.ToString(CultureInfo.InvariantCulture));
                    string metaLine = metaSb.ToString();

                    float pillW = Mathf.Round(66f * scale);
                    float pillH = Mathf.Round(18f * scale);
                    float titleW = Math.Max(40f, rightW - pillW - Mathf.Round(6f * scale));

                    float h1 = MeasureHeight(s_sectionStyle, titleLine, titleW);
                    float h2 = !string.IsNullOrEmpty(tw.TextRu) ? MeasureHeight(s_bodyStyle, tw.TextRu, rightW) : 0f;
                    float h3 = metaLine.Length > 0 ? MeasureHeight(s_mutedStyle, metaLine, rightW) : 0f;
                    float contentH = Math.Max(h1, pillH) + (h2 > 0f ? (Mathf.Round(3f * scale) + h2) : 0f) + (h3 > 0f ? (Mathf.Round(3f * scale) + h3) : 0f);
                    float cardH = pad * 2f + Math.Max(artSz, contentH) + Mathf.Round(2f * scale);

                    if (!measureOnly && IsRowInViewport(y, cardH, viewH, scale))
                    {
                        Rect box = new Rect(0f, y, width, cardH);
                        bool hover = box.Contains(mouse);
                        DrawSurface(box, isActive ? s_cardActiveBoxStyle : (hover ? s_cardHoverBoxStyle : s_cardBoxStyle));

                        Rect artRect = new Rect(pad, y + pad, artSz, artSz);
                        DrawPortraitForCard(artRect, tw.CardId, Mathf.Round(7f * scale), GUI.color.a);

                        s_sectionStyle.normal.textColor = isActive ? ColTealBright : (tw.IsNewS15 ? ColSlateBlue : ColTextPrimary);
                        GUI.Label(new Rect(rightX, y + pad, titleW, h1), titleLine, s_sectionStyle);

                        Rect pr = new Rect(width - pad - pillW, y + pad, pillW, pillH);
                        DrawSurface(pr, isActive ? s_tierAStyle : s_metaPillStyle);
                        s_microStyle.fontSize = Mathf.RoundToInt(9f * scale);
                        s_microStyle.alignment = TextAnchor.MiddleCenter;
                        s_microStyle.normal.textColor = isActive ? ColTealBright : ColChampagneBright;
                        GUI.Label(pr, win, s_microStyle);

                        float cy = y + pad + Math.Max(h1, pillH) + Mathf.Round(3f * scale);
                        if (h2 > 0f)
                        {
                            s_bodyStyle.normal.textColor = ColTextBody;
                            GUI.Label(new Rect(rightX, cy, rightW, h2), tw.TextRu, s_bodyStyle);
                            cy += h2 + Mathf.Round(3f * scale);
                        }
                        if (h3 > 0f)
                        {
                            s_mutedStyle.normal.textColor = ColTextMuted;
                            GUI.Label(new Rect(rightX, cy, rightW, h3), metaLine, s_mutedStyle);
                        }

                        if (hover && !string.IsNullOrEmpty(tw.TextRu))
                        {
                            string tip = tw.NameRu + " [" + BgDataStore.FormatWarpTier(tw) + " · " + tw.Cost.ToString(CultureInfo.InvariantCulture) + ModEntry.Loc(" Хр]", " Chr]") +
                                "\n" + metaLine + "\n\n" + tw.TextRu;
                            SetHoverTooltip(tip, LocalToScreenRect(box, viewportScreenRect));
                        }
                    }

                    y += cardH + Mathf.Round(6f * scale);
                }
            }

            if (truncated)
            {
                string note = ModEntry.Loc("Показаны первые 300 карт (полный поиск — в Справочнике БГ лаунчера).", "Showing first 300 cards (use Launcher BG Reference for full search).");
                float nh = MeasureHeight(s_mutedStyle, note, textW) + 6f;
                if (!measureOnly && IsRowInViewport(y, nh, viewH, scale))
                {
                    s_mutedStyle.normal.textColor = ColTextMuted;
                    GUI.Label(new Rect(pad, y, textW, nh), note, s_mutedStyle);
                }
                y += nh;
            }

            if (shown == 0)
            {
                if (!measureOnly)
                {
                    s_mutedStyle.normal.textColor = ColTextMuted;
                    GUI.Label(new Rect(0f, y, width, 28f), ModEntry.Loc("Нет карт Хрономалии под выбранный фильтр. Обновите базу БГ в лаунчере.", "No Timewarped cards match this filter. Update BG DB in Launcher."), s_mutedStyle);
                }
                y += 30f;
            }
            return y - startY;
        }

        private static List<BgHeroEntry> GetSortedHeroes()
        {
            BgDatabase db = BgDataStore.Db;
            if (db == null || db.Heroes == null)
            {
                s_sortedHeroes.Clear();
                return s_sortedHeroes;
            }

            int raceHash = 17;
            for (int i = 0; i < BgGameTracker.LobbyRaces.Count; i++)
            {
                raceHash = raceHash * 31 + BgGameTracker.LobbyRaces[i];
            }

            if (object.ReferenceEquals(s_sortedHeroesDb, db) && s_sortedHeroesRaceHash == raceHash && s_sortedHeroes.Count == db.Heroes.Count)
            {
                return s_sortedHeroes;
            }

            s_sortedHeroesDb = db;
            s_sortedHeroesRaceHash = raceHash;
            s_sortedHeroes.Clear();
            s_sortedHeroes.AddRange(db.Heroes);
            s_sortedHeroes.Sort(CompareHeroesByLobbyPlacement);
            return s_sortedHeroes;
        }

        private static int CompareHeroesByLobbyPlacement(BgHeroEntry a, BgHeroEntry b)
        {
            float pa = a != null ? BgDataStore.ComputeAdjustedPlacement(a, BgGameTracker.LobbyRaces) : 0f;
            float pb = b != null ? BgDataStore.ComputeAdjustedPlacement(b, BgGameTracker.LobbyRaces) : 0f;
            if (pa <= 0f) pa = 99f;
            if (pb <= 0f) pb = 99f;
            int cmp = pa.CompareTo(pb);
            if (cmp != 0) return cmp;
            string na = a != null && a.NameRu != null ? a.NameRu : string.Empty;
            string nb = b != null && b.NameRu != null ? b.NameRu : string.Empty;
            return string.Compare(na, nb, StringComparison.OrdinalIgnoreCase);
        }

        private static float RenderHeroAndAnomaly(float width, float scale, Vector2 mouse, float startY, Rect viewportScreenRect, bool measureOnly)
        {
            float y = startY;
            float pad = Mathf.Round(10f * scale);
            float viewH = viewportScreenRect.height;
            s_sectionStyle.fontSize = Mathf.RoundToInt(12f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(9.5f * scale);

            BgHeroEntry hero = BgDataStore.FindHero(BgGameTracker.LocalHeroCardId);

            // 1. Active match hero card (with 42px portrait + optional Buddy mini-portrait)
            if (hero != null)
            {
                float adj = BgDataStore.ComputeAdjustedPlacement(hero, BgGameTracker.LobbyRaces);
                string tierStr = !string.IsNullOrEmpty(hero.Tier) ? hero.Tier : "?";
                string info = ModEntry.Loc("Баз. ср. место: ", "Base Avg: ") + hero.AvgPlacement.ToString("0.00", CultureInfo.InvariantCulture) +
                    ModEntry.Loc(" · В этом лобби: ", " · Lobby Adj: ") + adj.ToString("0.00", CultureInfo.InvariantCulture) +
                    (!string.IsNullOrEmpty(hero.CurveName) ? (ModEntry.Loc("\nКривая: ", "\nCurve: ") + hero.CurveName) : "") +
                    (!string.IsNullOrEmpty(hero.Tip) ? (ModEntry.Loc("\nСовет: ", "\nTip: ") + hero.Tip) : "");

                float heroArtSz = Mathf.Round(42f * scale);
                float artGap = Mathf.Round(10f * scale);
                float rightX = pad + heroArtSz + artGap;
                float rightW = Math.Max(40f, width - rightX - pad);
                float badgeW = Mathf.Round(28f * scale);
                float badgeH = Mathf.Round(19f * scale);
                float titleW = Math.Max(40f, rightW - badgeW - Mathf.Round(6f * scale));
                float h1 = MeasureHeight(s_sectionStyle, hero.NameRu, titleW);
                float h2 = MeasureHeight(s_bodyStyle, info, rightW);
                bool hasBuddy = hero.BuddyDbfId > 0;
                float buddyRowH = hasBuddy ? Mathf.Round(30f * scale) : 0f;
                float topH = Math.Max(heroArtSz, Math.Max(h1, badgeH) + Mathf.Round(4f * scale) + h2);
                float cardH = pad * 2f + topH + (hasBuddy ? (Mathf.Round(7f * scale) + buddyRowH) : 0f);

                if (!measureOnly && IsRowInViewport(y, cardH, viewH, scale))
                {
                    Rect box = new Rect(0f, y, width, cardH);
                    bool hover = box.Contains(mouse);
                    DrawSurface(box, hover ? s_cardHoverBoxStyle : s_cardActiveBoxStyle);

                    string localCid = !string.IsNullOrEmpty(BgGameTracker.LocalHeroCardId) ? BgGameTracker.LocalHeroCardId : hero.CardId;
                    Rect artRect = new Rect(pad, y + pad, heroArtSz, heroArtSz);
                    DrawPortraitForCard(artRect, localCid, Mathf.Round(8f * scale), GUI.color.a);

                    s_sectionStyle.normal.textColor = ColTextPrimary;
                    GUI.Label(new Rect(rightX, y + pad, titleW, h1), hero.NameRu, s_sectionStyle);
                    DrawTierPill(new Rect(width - pad - badgeW, y + pad, badgeW, badgeH), tierStr, scale);

                    s_bodyStyle.normal.textColor = ColTextBody;
                    GUI.Label(new Rect(rightX, y + pad + Math.Max(h1, badgeH) + Mathf.Round(4f * scale), rightW, h2), info, s_bodyStyle);

                    if (hasBuddy)
                    {
                        float by = y + pad + topH + Mathf.Round(4f * scale);
                        GUI.DrawTexture(new Rect(pad, by, width - pad * 2f, 1f), s_hairlineTex);
                        by += Mathf.Round(5f * scale);
                        float bSz = Mathf.Round(24f * scale);
                        string buddyCid = BgDataStore.ResolveCardId(hero.BuddyDbfId);
                        string buddyName = BgDataStore.ResolveCardName(hero.BuddyDbfId);
                        Rect bPr = new Rect(pad, by, bSz, bSz);
                        DrawPortraitForCard(bPr, buddyCid, Mathf.Round(6f * scale), GUI.color.a);
                        s_mutedStyle.normal.textColor = ColChampagneBright;
                        GUI.Label(new Rect(bPr.xMax + Mathf.Round(8f * scale), by + Mathf.Round(4f * scale), Math.Max(40f, width - pad - bPr.xMax - Mathf.Round(8f * scale)), bSz),
                            ModEntry.Loc("Компаньон: ", "Buddy: ") + buddyName, s_mutedStyle);
                    }

                    if (hover)
                    {
                        SetHoverTooltip(BuildHeroTooltip(hero, adj, false), LocalToScreenRect(box, viewportScreenRect));
                    }
                }
                y += cardH + Mathf.Round(8f * scale);
            }

            // 2. Active Anomaly card (with 38px rounded portrait on left)
            BgAnomalyEntry anom = null;
            if (!string.IsNullOrEmpty(BgGameTracker.AnomalyCardId))
            {
                BgDataStore.AnomaliesByCardId.TryGetValue(BgGameTracker.AnomalyCardId, out anom);
            }
            if (anom != null)
            {
                string atitle = ModEntry.Loc("Аномалия · ", "Anomaly · ") + anom.NameRu;
                string ainfo = anom.TextRu + (!string.IsNullOrEmpty(anom.Tip) ? (ModEntry.Loc("\n\nСовет: ", "\n\nTip: ") + anom.Tip) : "");
                float anomSz = Mathf.Round(38f * scale);
                float artGap = Mathf.Round(9f * scale);
                float rightX = pad + anomSz + artGap;
                float rightW = Math.Max(40f, width - rightX - pad);
                float h1 = MeasureHeight(s_sectionStyle, atitle, rightW);
                float h2 = MeasureHeight(s_bodyStyle, ainfo, rightW);
                float cardH = pad * 2f + Math.Max(anomSz, h1 + Mathf.Round(4f * scale) + h2);
                if (!measureOnly && IsRowInViewport(y, cardH, viewH, scale))
                {
                    Rect box = new Rect(0f, y, width, cardH);
                    bool hover = box.Contains(mouse);
                    DrawSurface(box, hover ? s_cardHoverBoxStyle : s_cardActiveBoxStyle);

                    string anomCid = !string.IsNullOrEmpty(anom.CardId) ? anom.CardId : BgGameTracker.AnomalyCardId;
                    Rect anomPr = new Rect(pad, y + pad, anomSz, anomSz);
                    DrawPortraitForCard(anomPr, anomCid, Mathf.Round(7f * scale), GUI.color.a);

                    s_sectionStyle.normal.textColor = ColTealBright;
                    GUI.Label(new Rect(rightX, y + pad, rightW, h1), atitle, s_sectionStyle);
                    s_bodyStyle.normal.textColor = ColTextBody;
                    GUI.Label(new Rect(rightX, y + pad + h1 + Mathf.Round(4f * scale), rightW, h2), ainfo, s_bodyStyle);
                    if (hover)
                    {
                        SetHoverTooltip(atitle + "\n\n" + ainfo, LocalToScreenRect(box, viewportScreenRect));
                    }
                }
                y += cardH + Mathf.Round(8f * scale);
            }

            // 3. Full BG Hero Tier List (all ~125 heroes with rounded hero portraits & viewport culling)
            List<BgHeroEntry> heroes = GetSortedHeroes();
            if (heroes.Count > 0)
            {
                int matchedHeroes;
                int totalHeroes;
                CountFilteredHeroes(out matchedHeroes, out totalHeroes);

                float secH = Mathf.Round(20f * scale);
                if (!measureOnly && IsRowInViewport(y, secH, viewH, scale))
                {
                    StringBuilder secSb = new StringBuilder();
                    secSb.Append(BgGameTracker.LobbyRaces.Count > 0
                        ? ModEntry.Loc("Тир-лист героев под лобби", "Lobby Hero Tier List")
                        : ModEntry.Loc("Тир-лист героев", "Hero Tier List"));
                    if (!string.Equals(s_heroTierFilter, "all", StringComparison.OrdinalIgnoreCase))
                    {
                        string tLbl = string.Equals(s_heroTierFilter, "CD", StringComparison.OrdinalIgnoreCase) ? "C/D" : s_heroTierFilter;
                        secSb.Append(" · ").Append(tLbl)
                             .Append(" (").Append(matchedHeroes.ToString(CultureInfo.InvariantCulture))
                             .Append("/").Append(totalHeroes.ToString(CultureInfo.InvariantCulture)).Append(")");
                    }
                    else
                    {
                        secSb.Append(" (").Append(totalHeroes.ToString(CultureInfo.InvariantCulture)).Append(")");
                    }
                    s_sectionStyle.fontSize = Mathf.RoundToInt(11f * scale);
                    s_sectionStyle.normal.textColor = ColChampagneBright;
                    GUI.Label(new Rect(Mathf.Round(2f * scale), y, width - Mathf.Round(4f * scale), secH), secSb.ToString(), s_sectionStyle);
                }
                y += secH + Mathf.Round(5f * scale);

                float rowArtSz = Mathf.Round(38f * scale);
                float rowPad = Mathf.Round(8f * scale);
                float rowH = rowPad * 2f + rowArtSz;
                float badgeW = Mathf.Round(26f * scale);
                float badgeH = Mathf.Round(18f * scale);
                float rowRightX = rowPad + rowArtSz + Mathf.Round(9f * scale);
                float rowRightW = Math.Max(40f, width - rowRightX - rowPad);
                float rowTitleW = Math.Max(40f, rowRightW - badgeW - Mathf.Round(6f * scale));

                s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                s_mutedStyle.fontSize = Mathf.RoundToInt(9.5f * scale);

                int shownHeroes = 0;
                for (int i = 0; i < heroes.Count; i++)
                {
                    BgHeroEntry h = heroes[i];
                    if (!MatchesHeroTierFilter(h, s_heroTierFilter))
                    {
                        continue;
                    }
                    shownHeroes++;
                    if (!measureOnly && IsRowInViewport(y, rowH, viewH, scale))
                    {
                        bool isLocalHero = hero != null && string.Equals(h.CardId, hero.CardId, StringComparison.OrdinalIgnoreCase);
                        Rect box = new Rect(0f, y, width, rowH);
                        bool hover = box.Contains(mouse);
                        DrawSurface(box, isLocalHero ? s_cardActiveBoxStyle : (hover ? s_cardHoverBoxStyle : s_cardBoxStyle));

                        Rect pr = new Rect(rowPad, y + rowPad, rowArtSz, rowArtSz);
                        DrawPortraitForCard(pr, h.CardId, Mathf.Round(7f * scale), GUI.color.a);

                        string tStr = !string.IsNullOrEmpty(h.Tier) ? h.Tier : "?";
                        DrawTierPill(new Rect(width - rowPad - badgeW, y + rowPad, badgeW, badgeH), tStr, scale);

                        bool prevSecWrap = s_sectionStyle.wordWrap;
                        TextClipping prevSecClip = s_sectionStyle.clipping;
                        s_sectionStyle.wordWrap = false;
                        s_sectionStyle.clipping = TextClipping.Clip;
                        s_sectionStyle.normal.textColor = isLocalHero ? ColTealBright : ColTextPrimary;
                        GUI.Label(new Rect(rowRightX, y + rowPad - 1f, rowTitleW, Mathf.Round(18f * scale)), h.NameRu, s_sectionStyle);
                        s_sectionStyle.wordWrap = prevSecWrap;
                        s_sectionStyle.clipping = prevSecClip;

                        float adj = BgDataStore.ComputeAdjustedPlacement(h, BgGameTracker.LobbyRaces);
                        StringBuilder statSb = new StringBuilder();
                        if (adj > 0f)
                        {
                            statSb.Append(ModEntry.Loc("Ср. ", "Avg ")).Append(adj.ToString("0.00", CultureInfo.InvariantCulture));
                        }
                        if (h.PickRate > 0f)
                        {
                            if (statSb.Length > 0) statSb.Append(" · ");
                            statSb.Append(ModEntry.Loc("Пик ", "Pick "))
                                  .Append((h.PickRate * 100f).ToString("0", CultureInfo.InvariantCulture))
                                  .Append("%");
                        }
                        if (h.Armor > 0)
                        {
                            if (statSb.Length > 0) statSb.Append(" · ");
                            statSb.Append(ModEntry.Loc("Бр. ", "Arm ")).Append(h.Armor.ToString(CultureInfo.InvariantCulture));
                        }
                        if (!string.IsNullOrEmpty(h.CurveName))
                        {
                            if (statSb.Length > 0) statSb.Append(" · ");
                            statSb.Append(h.CurveName);
                        }

                        bool prevMutWrap = s_mutedStyle.wordWrap;
                        TextClipping prevMutClip = s_mutedStyle.clipping;
                        s_mutedStyle.wordWrap = false;
                        s_mutedStyle.clipping = TextClipping.Clip;
                        s_mutedStyle.normal.textColor = adj > 0f && adj <= 4.10f ? ColChampagneBright : ColTextMuted;
                        GUI.Label(new Rect(rowRightX, y + rowPad + Mathf.Round(20f * scale), rowRightW, Mathf.Round(18f * scale)), statSb.ToString(), s_mutedStyle);
                        s_mutedStyle.wordWrap = prevMutWrap;
                        s_mutedStyle.clipping = prevMutClip;

                        if (hover)
                        {
                            SetHoverTooltip(BuildHeroTooltip(h, adj, false), LocalToScreenRect(box, viewportScreenRect));
                        }
                    }

                    y += rowH + Mathf.Round(5f * scale);
                }

                if (shownHeroes == 0)
                {
                    if (!measureOnly)
                    {
                        s_mutedStyle.normal.textColor = ColTextMuted;
                        GUI.Label(new Rect(0f, y, width, 24f), ModEntry.Loc("Нет героев в этом тире.", "No heroes match this tier."), s_mutedStyle);
                    }
                    y += 28f;
                }
            }
            else if (hero == null && anom == null)
            {
                if (!measureOnly)
                {
                    s_mutedStyle.normal.textColor = ColTextMuted;
                    GUI.Label(new Rect(0f, y, width, 24f), ModEntry.Loc("Герой определится после начала матча.", "Hero info will appear after match starts."), s_mutedStyle);
                }
                y += 28f;
            }

            return y - startY;
        }

        private static float RenderBoards(float width, float scale, Vector2 mouse, float startY, Rect viewportScreenRect, bool measureOnly)
        {
            float y = startY;
            float pad = Mathf.Round(8f * scale);
            float viewH = viewportScreenRect.height;
            s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(9.5f * scale);

            if (BgGameTracker.Players.Count == 0)
            {
                if (!measureOnly)
                {
                    s_mutedStyle.normal.textColor = ColTextMuted;
                    GUI.Label(new Rect(0f, startY + 8f, width, 30f), ModEntry.Loc("Таблица соперников появится во время матча БГ.", "Lobby leaderboard will appear during a BG match."), s_mutedStyle);
                }
                return 36f;
            }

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

            float rowH = Mathf.Round(34f * scale);
            float heroArtSz = Mathf.Round(26f * scale);
            for (int i = 0; i < BgGameTracker.Players.Count; i++)
            {
                BgOpponentInfo p = BgGameTracker.Players[i];
                bool selected = (p.PlayerId == s_selectedPlayerId);
                bool hasSnap = BgGameTracker.OpponentBoards.ContainsKey(p.PlayerId);

                if (!measureOnly && IsRowInViewport(y, rowH, viewH, scale))
                {
                    Rect row = new Rect(0f, y, width, rowH);
                    bool hover = row.Contains(mouse);
                    DrawSurface(row, selected ? s_cardActiveBoxStyle : (hover ? s_cardHoverBoxStyle : s_cardBoxStyle));

                    Rect heroPr = new Rect(Mathf.Round(5f * scale), y + Mathf.Round((rowH - heroArtSz) * 0.5f), heroArtSz, heroArtSz);
                    DrawPortraitForCard(heroPr, p.HeroCardId, Mathf.Round(6f * scale), GUI.color.a);

                    string memTag = string.Empty;
                    if (BgGameTracker.LastCombat != null && !p.IsLocalPlayer &&
                        (p.PlayerId == BgGameTracker.LastCombat.OpponentPlayerId ||
                         (!string.IsNullOrEmpty(BgGameTracker.LastCombat.OpponentHeroCardId) &&
                          string.Equals(p.HeroCardId, BgGameTracker.LastCombat.OpponentHeroCardId, StringComparison.OrdinalIgnoreCase))))
                    {
                        if (BgGameTracker.LastCombat.Outcome > 0)
                        {
                            memTag = "  [+" + BgGameTracker.LastCombat.Damage.ToString(CultureInfo.InvariantCulture) + "]";
                        }
                        else if (BgGameTracker.LastCombat.Outcome < 0)
                        {
                            memTag = "  [-" + BgGameTracker.LastCombat.Damage.ToString(CultureInfo.InvariantCulture) + "]";
                        }
                        else
                        {
                            memTag = "  [0]";
                        }
                    }

                    string line = "#" + p.Place.ToString(CultureInfo.InvariantCulture) + " " + p.HeroNameRu +
                        " · T" + p.TechLevel.ToString(CultureInfo.InvariantCulture) +
                        " · " + p.Hp.ToString(CultureInfo.InvariantCulture) + "+" + p.Armor.ToString(CultureInfo.InvariantCulture) + " HP" +
                        (p.IsNextOpponent ? ModEntry.Loc(" · СЛЕД.", " · NEXT") : (p.IsLocalPlayer ? ModEntry.Loc(" · ВЫ", " · YOU") : "")) +
                        (hasSnap ? ModEntry.Loc(" · стол", " · board") : "") + memTag;

                    float textX = heroPr.xMax + Mathf.Round(8f * scale);
                    s_bodyStyle.normal.textColor = p.IsNextOpponent
                        ? ColChampagneBright
                        : (p.IsLocalPlayer ? ColTealBright : ColTextPrimary);
                    GUI.Label(new Rect(textX, y + Mathf.Round(8f * scale), Math.Max(40f, width - textX - pad), rowH - Mathf.Round(10f * scale)), line, s_bodyStyle);

                    if (Event.current != null && Event.current.type == EventType.MouseUp && Event.current.button == 0 && hover)
                    {
                        s_selectedPlayerId = p.PlayerId;
                        Event.current.Use();
                    }
                }
                y += rowH + Mathf.Round(4f * scale);
            }

            y += Mathf.Round(6f * scale);

            BgOpponentBoardSnapshot snap;
            if (s_selectedPlayerId > 0 && BgGameTracker.OpponentBoards.TryGetValue(s_selectedPlayerId, out snap))
            {
                BgOpponentInfo selOpp = null;
                for (int i = 0; i < BgGameTracker.Players.Count; i++)
                {
                    if (BgGameTracker.Players[i].PlayerId == s_selectedPlayerId)
                    {
                        selOpp = BgGameTracker.Players[i];
                        break;
                    }
                }
                string hdr = (selOpp != null && !string.IsNullOrEmpty(selOpp.HeroNameRu) ? (selOpp.HeroNameRu + " · ") : "") +
                    ModEntry.Loc("Стол · Ход ", "Board · Turn ") + snap.TurnSeen.ToString(CultureInfo.InvariantCulture);
                int cols = 4;
                float gap = Mathf.Round(6f * scale);
                float cW = Mathf.Floor((width - pad * 2f - gap * (cols - 1)) / cols);
                float cH = Mathf.Round(108f * scale);
                int rows = Math.Max(1, (snap.Minions.Count + cols - 1) / cols);
                float headerH = Mathf.Round(28f * scale);
                float cardH = pad * 2f + headerH + Mathf.Round(4f * scale) + rows * cH + (rows - 1) * gap;

                if (!measureOnly && IsRowInViewport(y, cardH, viewH, scale))
                {
                    DrawSurface(new Rect(0f, y, width, cardH), s_cardBoxStyle);
                    float hdrTextX = pad;
                    if (selOpp != null && !string.IsNullOrEmpty(selOpp.HeroCardId))
                    {
                        float hdrArtSz = Mathf.Round(24f * scale);
                        Rect hdrPr = new Rect(pad, y + pad, hdrArtSz, hdrArtSz);
                        DrawPortraitForCard(hdrPr, selOpp.HeroCardId, Mathf.Round(6f * scale), GUI.color.a);
                        hdrTextX = hdrPr.xMax + Mathf.Round(8f * scale);
                    }
                    s_sectionStyle.normal.textColor = ColChampagneBright;
                    GUI.Label(new Rect(hdrTextX, y + pad + Mathf.Round(3f * scale), Math.Max(40f, width - hdrTextX - pad), headerH), hdr, s_sectionStyle);

                    float baseY = y + pad + headerH + Mathf.Round(4f * scale);
                    for (int m = 0; m < snap.Minions.Count; m++)
                    {
                        int col = m % cols;
                        int rowIdx = m / cols;
                        float mrY = baseY + rowIdx * (cH + gap);
                        if (!IsRowInViewport(mrY, cH, viewH, scale)) continue;
                        Rect mr = new Rect(pad + col * (cW + gap), mrY, cW, cH);
                        DrawMinionPortraitCard(mr, snap.Minions[m], scale, mouse, viewportScreenRect);
                    }
                }
                y += cardH + Mathf.Round(6f * scale);
            }
            else
            {
                if (!measureOnly)
                {
                    s_mutedStyle.normal.textColor = ColTextMuted;
                    GUI.Label(new Rect(0f, y, width, 24f), ModEntry.Loc("Стол соперника сохранится после первого боя с ним.", "Opponent board will be saved after your first combat."), s_mutedStyle);
                }
                y += 28f;
            }

            s_bodyStyle.normal.textColor = ColTextBody;
            return y - startY;
        }

        private static void DrawLeaderboardHoverBoard(float scale, SpeedModSettings settings)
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
            float pad = Mathf.Round(12f * scale);
            float cardW = Mathf.Round(90f * scale);
            float cardH = Mathf.Round(114f * scale);
            float gap = Mathf.Round(7f * scale);
            float headerH = Mathf.Round(42f * scale);

            float contentW = cardCount > 0
                ? Math.Max(Mathf.Round(360f * scale), cardCount * cardW + (cardCount - 1) * gap)
                : Mathf.Round(360f * scale);
            float popupW = contentW + pad * 2f;
            float popupH = cardCount > 0
                ? (headerH + pad + cardH + pad)
                : (headerH + pad + Mathf.Round(24f * scale) + pad);

            float px = Mathf.Clamp((Screen.width - popupW) * 0.5f, 8f, Math.Max(8f, Screen.width - popupW - 8f));
            float py = Mathf.Round(10f * scale);

            Rect box = new Rect(px, py, popupW, popupH);

            GUI.depth = -965;
            Color prev = GUI.color;
            try
            {
                float alpha = settings != null ? Mathf.Clamp(settings.OverlayOpacity, 0.50f, 1.0f) : 0.96f;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                DrawSurface(box, s_panelBoxStyle);

                // Clean Apple header: rounded hero portrait on left + title & subtle metadata strip
                float heroArtSz = Mathf.Round(28f * scale);
                Rect heroPr = new Rect(px + pad, py + Mathf.Round((headerH - heroArtSz) * 0.5f), heroArtSz, heroArtSz);
                DrawPortraitForCard(heroPr, opp.HeroCardId, Mathf.Round(6f * scale), alpha);

                float hdrTextX = heroPr.xMax + Mathf.Round(9f * scale);
                float hdrTextW = Math.Max(80f, px + popupW - pad - hdrTextX);

                s_titleStyle.fontSize = Mathf.RoundToInt(12f * scale);
                s_titleStyle.normal.textColor = ColTextPrimary;
                GUI.Label(new Rect(hdrTextX, py + Mathf.Round(6f * scale), hdrTextW, Mathf.Round(16f * scale)),
                    ModEntry.Loc("Стол соперника", "Opponent Board"), s_titleStyle);

                string seenTxt = snap != null
                    ? (ModEntry.Loc("Ход ", "Turn ") + snap.TurnSeen.ToString(CultureInfo.InvariantCulture))
                    : ModEntry.Loc("Ещё не встречались", "Not fought yet");
                string metaLine = "#" + opp.Place.ToString(CultureInfo.InvariantCulture) + " " + opp.HeroNameRu +
                    " · T" + opp.TechLevel.ToString(CultureInfo.InvariantCulture) +
                    " · " + opp.Hp.ToString(CultureInfo.InvariantCulture) + "+" + opp.Armor.ToString(CultureInfo.InvariantCulture) + " HP · " + seenTxt;
                s_mutedStyle.fontSize = Mathf.RoundToInt(10f * scale);
                s_mutedStyle.normal.textColor = ColTextMuted;
                GUI.Label(new Rect(hdrTextX, py + Mathf.Round(22f * scale), hdrTextW, Mathf.Round(16f * scale)), metaLine, s_mutedStyle);

                GUI.DrawTexture(new Rect(px + pad, py + headerH + Mathf.Round(1f * scale), popupW - pad * 2f, 1f), s_hairlineTex);

                if (cardCount > 0)
                {
                    float rowW = cardCount * cardW + (cardCount - 1) * gap;
                    float startX = px + (popupW - rowW) * 0.5f;
                    float startY = py + headerH + Mathf.Round(10f * scale);
                    Rect screenZero = new Rect(0f, 0f, Screen.width, Screen.height);
                    for (int i = 0; i < cardCount; i++)
                    {
                        Rect cr = new Rect(startX + i * (cardW + gap), startY, cardW, cardH);
                        DrawMinionPortraitCard(cr, snap.Minions[i], scale, s_screenMouse, screenZero);
                    }
                }
                else
                {
                    s_mutedStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
                    s_mutedStyle.normal.textColor = ColTextMuted;
                    GUI.Label(new Rect(px + pad, py + headerH + Mathf.Round(10f * scale), popupW - pad * 2f, Mathf.Round(22f * scale)),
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

            float bw = Mathf.Round(42f * scale);
            float bh = Mathf.Round(30f * scale);
            float bx = Mathf.Max(4f, opp.TileScreenX - Mathf.Round(70f * scale));
            float by = Mathf.Clamp(opp.TileScreenY - bh * 0.5f, 4f, Math.Max(4f, Screen.height - bh - 4f));

            GUIStyle pillStyle = lc.Outcome > 0 ? s_memWinStyle : (lc.Outcome < 0 ? s_memLossStyle : s_memDrawStyle);
            Color txtCol = lc.Outcome > 0 ? ColGreen : (lc.Outcome < 0 ? ColCoral : ColTextMuted);

            Rect outer = new Rect(bx, by, bw, bh);

            GUI.depth = -960;
            Color prev = GUI.color;
            try
            {
                GUI.color = new Color(1f, 1f, 1f, 0.94f);
                DrawSurface(outer, pillStyle);

                s_badgeStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
                s_badgeStyle.fontStyle = FontStyle.Bold;
                s_badgeStyle.normal.textColor = txtCol;
                GUI.Label(new Rect(outer.x, outer.y + Mathf.Round(2f * scale), outer.width, Mathf.Round(15f * scale)), label, s_badgeStyle);

                s_microStyle.fontSize = Mathf.RoundToInt(8f * scale);
                s_microStyle.alignment = TextAnchor.MiddleCenter;
                s_microStyle.normal.textColor = ColTextMuted;
                string sub = lc.Turn > 0
                    ? (ModEntry.Loc("Х", "T") + lc.Turn.ToString(CultureInfo.InvariantCulture))
                    : ModEntry.Loc("Бой", "Mem");
                GUI.Label(new Rect(outer.x, outer.y + Mathf.Round(16f * scale), outer.width, Mathf.Round(11f * scale)), sub, s_microStyle);

                if (!s_pointerOnStickyTooltip && outer.Contains(s_screenMouse))
                {
                    string outcomeTxt = lc.Outcome > 0
                        ? ModEntry.Loc("Победа (+", "Win (+") + lc.Damage.ToString(CultureInfo.InvariantCulture) + ")"
                        : (lc.Outcome < 0
                            ? ModEntry.Loc("Поражение (-", "Loss (-") + lc.Damage.ToString(CultureInfo.InvariantCulture) + ")"
                            : ModEntry.Loc("Ничья (0)", "Draw (0)"));
                    string tip = ModEntry.Loc("Память соперника · ", "Opponent Memory · ") + opp.HeroNameRu +
                        "\n" + outcomeTxt +
                        (lc.Turn > 0 ? (ModEntry.Loc(" · Ход ", " · Turn ") + lc.Turn.ToString(CultureInfo.InvariantCulture)) : "");
                    SetHoverTooltip(tip, outer);
                }
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private static void DrawMinionPortraitCard(Rect rect, BgOpponentMinion mn, float scale, Vector2 mouse, Rect viewportScreenRect)
        {
            if (mn == null) return;

            bool hasShield = !string.IsNullOrEmpty(mn.Keywords) &&
                (mn.Keywords.IndexOf("Щит", StringComparison.Ordinal) >= 0 || mn.Keywords.IndexOf("Shield", StringComparison.Ordinal) >= 0);
            GUIStyle cardStyle = mn.Golden ? s_minionGoldenStyle : (hasShield ? s_minionShieldStyle : s_minionNormalStyle);

            DrawSurface(rect, cardStyle);

            float inset = Mathf.Round(4f * scale);
            float artH = Mathf.Round((rect.height - inset * 2f) * 0.58f);
            Rect artRect = new Rect(rect.x + inset, rect.y + inset, rect.width - inset * 2f, artH);
            Texture portrait = BgPortraitCache.GetTexture(mn.CardId);
            float cornerRad = Mathf.Round(6f * scale);
            DrawRoundedPortrait(artRect, portrait, cornerRad, GUI.color.a);

            // Sleek Apple rounded dark-frosted Atk / HP pills at bottom corners of portrait
            float pillW = Mathf.Round(Math.Max(22f * scale, artRect.width * 0.38f));
            float pillH = Mathf.Round(17f * scale);
            float pillY = artRect.yMax - pillH + Mathf.Round(2f * scale);

            Rect atkRect = new Rect(artRect.x - 1f, pillY, pillW, pillH);
            Rect hpRect = new Rect(artRect.xMax - pillW + 1f, pillY, pillW, pillH);
            DrawSurface(atkRect, s_atkPillStyle);
            DrawSurface(hpRect, s_hpPillStyle);

            s_badgeStyle.fontSize = Mathf.RoundToInt(10f * scale);
            s_badgeStyle.fontStyle = FontStyle.Bold;
            s_badgeStyle.normal.textColor = ColChampagneBright;
            GUI.Label(atkRect, mn.Atk.ToString(CultureInfo.InvariantCulture), s_badgeStyle);
            s_badgeStyle.normal.textColor = ColTextPrimary;
            GUI.Label(hpRect, mn.Hp.ToString(CultureInfo.InvariantCulture), s_badgeStyle);

            // Minion name + keywords underneath portrait
            float textY = artRect.yMax + Mathf.Round(4f * scale);
            float textH = Math.Max(12f, rect.yMax - textY - Mathf.Round(3f * scale));
            string nameLine = (mn.Golden ? ModEntry.Loc("★ ", "★ ") : "") + mn.NameRu;
            if (!string.IsNullOrEmpty(mn.Keywords))
            {
                nameLine = nameLine + "\n" + mn.Keywords;
            }
            s_mutedStyle.fontSize = Mathf.RoundToInt(9f * scale);
            s_mutedStyle.normal.textColor = mn.Golden ? ColChampagneBright : ColTextPrimary;
            GUI.Label(new Rect(rect.x + inset, textY, rect.width - inset * 2f, textH), nameLine, s_mutedStyle);
            s_mutedStyle.normal.textColor = ColTextMuted;

            if (!s_pointerOnStickyTooltip && rect.Contains(mouse))
            {
                StringBuilder tipSb = new StringBuilder();
                if (mn.Golden) tipSb.Append(ModEntry.Loc("[Золотая] ", "[Golden] "));
                tipSb.Append(mn.NameRu).Append(" — ")
                     .Append(mn.Atk.ToString(CultureInfo.InvariantCulture)).Append("/")
                     .Append(mn.Hp.ToString(CultureInfo.InvariantCulture));
                if (!string.IsNullOrEmpty(mn.Keywords))
                {
                    tipSb.Append(ModEntry.Loc("\nСвойства: ", "\nKeywords: ")).Append(mn.Keywords);
                }
                string extraDesc = FindCardDescription(mn.CardId);
                if (!string.IsNullOrEmpty(extraDesc))
                {
                    tipSb.Append("\n\n").Append(extraDesc);
                }
                SetHoverTooltip(tipSb.ToString(), LocalToScreenRect(rect, viewportScreenRect));
            }
        }

        private static string FindCardDescription(string cardId)
        {
            if (string.IsNullOrEmpty(cardId) || BgDataStore.Db == null) return null;
            BgTimewarpEntry tw;
            if (BgDataStore.TimewarpedByCardId.TryGetValue(cardId, out tw) && !string.IsNullOrEmpty(tw.TextRu))
            {
                return tw.TextRu;
            }
            List<BgUniqueCardEntry> uniq = BgDataStore.Db.UniqueCards;
            if (uniq != null)
            {
                for (int i = 0; i < uniq.Count; i++)
                {
                    if (string.Equals(uniq[i].CardId, cardId, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(uniq[i].TextRu))
                    {
                        return uniq[i].TextRu;
                    }
                }
            }
            return null;
        }

        private static void DrawPortraitForCard(Rect rect, string cardId, float cornerRadius, float alpha)
        {
            Texture portrait = !string.IsNullOrEmpty(cardId) ? BgPortraitCache.GetTexture(cardId) : null;
            DrawRoundedPortrait(rect, portrait, cornerRadius, alpha);
        }

        private static void DrawRoundedPortrait(Rect rect, Texture portrait, float cornerRadius, float alpha)
        {
            if (rect.width < 1f || rect.height < 1f) return;
            float rad = Math.Min(cornerRadius, Math.Min(rect.width, rect.height) * 0.45f);
            if (portrait != null)
            {
                if (s_portraitFallbackTex != null)
                {
                    GUI.DrawTexture(rect, s_portraitFallbackTex, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, alpha), 0f, rad);
                }
                GUI.DrawTexture(rect, portrait, ScaleMode.ScaleAndCrop, true, 0f, new Color(1f, 1f, 1f, alpha), 0f, rad);
                if (s_portraitBorderTex != null)
                {
                    GUI.DrawTexture(rect, s_portraitBorderTex, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, alpha), 1f, rad);
                }
            }
            else
            {
                if (s_portraitPlaceholderTex != null)
                {
                    GUI.DrawTexture(rect, s_portraitPlaceholderTex, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, alpha), 0f, rad);
                }
                if (s_portraitBorderTex != null)
                {
                    GUI.DrawTexture(rect, s_portraitBorderTex, ScaleMode.StretchToFill, true, 0f, new Color(1f, 1f, 1f, alpha * 0.72f), 1f, rad);
                }
            }
        }

        private static void DrawTierPill(Rect rect, string tier, float scale)
        {
            GUIStyle st;
            Color txt;
            if (tier == "S" || tier == "T1")
            {
                st = s_tierSStyle;
                txt = ColChampagneBright;
            }
            else if (tier == "A" || tier == "T2")
            {
                st = s_tierAStyle;
                txt = ColTealBright;
            }
            else if (tier == "B" || tier == "T3")
            {
                st = s_tierBStyle;
                txt = ColSlateBlue;
            }
            else
            {
                st = s_tierCStyle;
                txt = ColTextMuted;
            }
            DrawSurface(rect, st);
            s_badgeStyle.fontSize = Mathf.RoundToInt(10f * scale);
            s_badgeStyle.fontStyle = FontStyle.Bold;
            s_badgeStyle.normal.textColor = txt;
            GUI.Label(rect, tier, s_badgeStyle);
        }

        private static void DrawThinScrollbar(Rect trackRect, float scrollY, float viewH, float contentH, bool hovered, bool dragging, float minThumbH)
        {
            if (contentH <= viewH + 0.5f || trackRect.height <= 4f)
            {
                return;
            }
            DrawSurface(trackRect, s_scrollTrackStyle);
            float thumbY;
            float thumbH;
            ComputeScrollbarThumb(trackRect.y, trackRect.height, scrollY, viewH, contentH, minThumbH, out thumbY, out thumbH);
            Rect thumbRect = new Rect(trackRect.x, Mathf.Round(thumbY), trackRect.width, Mathf.Round(thumbH));
            DrawSurface(thumbRect, (hovered || dragging) ? s_scrollThumbHoverStyle : s_scrollThumbStyle);
        }

        private static Rect GetTooltipTrackRect(Rect tooltipBox, float scale)
        {
            float pad = Mathf.Round(9f * scale);
            float footerH = Mathf.Round(18f * scale);
            float thumbW = Mathf.Max(3f, Mathf.Round(3.5f * scale));
            return new Rect(
                tooltipBox.xMax - thumbW - Mathf.Round(4f * scale),
                tooltipBox.y + pad,
                thumbW,
                Math.Max(16f, tooltipBox.height - pad * 2f - footerH));
        }

        private static void UpdateTooltipScrollFromDrag(float mouseY, float scale)
        {
            if (!s_activeTooltipScrollable || s_tooltipMaxScroll <= 0.5f) return;
            Rect trackRect = GetTooltipTrackRect(s_activeTooltipRect, scale);
            float viewH = Math.Max(20f, trackRect.height);
            float thumbY;
            float thumbH;
            ComputeScrollbarThumb(trackRect.y, trackRect.height, s_tooltipScrollY, viewH, viewH + s_tooltipMaxScroll, 18f * scale, out thumbY, out thumbH);
            float travel = Math.Max(1f, trackRect.height - thumbH);
            float frac = Mathf.Clamp01((mouseY - s_tooltipScrollDragOffsetY - trackRect.y) / travel);
            s_tooltipScrollY = ClampScroll(frac * s_tooltipMaxScroll, s_tooltipMaxScroll);
        }

        private static void ResolveAndDrawTooltip(float scale)
        {
            if (s_pointerOnStickyTooltip || s_tooltipScrollDragging)
            {
                // Keep active sticky scrollable tooltip pinned while hovered or dragged
            }
            else if (!string.IsNullOrEmpty(s_hoverTooltip))
            {
                if (!string.Equals(s_hoverTooltip, s_activeTooltipText, StringComparison.Ordinal))
                {
                    s_activeTooltipText = s_hoverTooltip;
                    s_activeTriggerRect = s_hoverTriggerRect;
                    s_tooltipScrollY = 0f;
                    s_tooltipMaxScroll = 0f;
                    s_activeTooltipScrollable = false;
                    s_tooltipAnchored = false;
                }
                else
                {
                    s_activeTriggerRect = s_hoverTriggerRect;
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(s_activeTooltipText) &&
                    s_activeTooltipScrollable &&
                    ShouldKeepStickyTooltip(s_screenMouse, s_activeTooltipRect, s_activeTriggerRect, scale))
                {
                    // Cursor is bridging toward or inside the scrollable tooltip: keep alive
                }
                else
                {
                    ClearTooltipState();
                }
            }

            if (!string.IsNullOrEmpty(s_activeTooltipText))
            {
                DrawFloatingTooltip(s_screenMouse, s_activeTooltipText, scale);
            }
        }

        private static void DrawFloatingTooltip(Vector2 mouse, string text, float scale)
        {
            if (string.IsNullOrEmpty(text)) return;

            GUI.depth = -995;
            Color prev = GUI.color;
            try
            {
                float maxW = Mathf.Round(330f * scale);
                float pad = Mathf.Round(10f * scale);
                float sbReserve = Mathf.Round(10f * scale);
                float footerH = Mathf.Round(18f * scale);
                float maxViewportH = ComputeTooltipMaxViewportHeight(Screen.height, scale);

                s_bodyStyle.fontSize = Mathf.RoundToInt(11f * scale);
                s_bodyStyle.normal.textColor = ColTextPrimary;

                GUIContent content = new GUIContent(text);
                Vector2 sz = s_bodyStyle.CalcSize(content);
                float boxW = Mathf.Clamp(sz.x + pad * 2f + 2f, Mathf.Round(110f * scale), maxW);
                float textW = Math.Max(40f, boxW - pad * 2f);
                float contentH = s_bodyStyle.CalcHeight(content, textW);

                bool scrollable = contentH > maxViewportH + 0.5f;
                if (scrollable)
                {
                    // Reserve width for sleek right-side scrollbar and re-measure wrapped text height
                    boxW = Mathf.Clamp(Math.Max(boxW, Mathf.Round(270f * scale)), Mathf.Round(220f * scale), maxW);
                    textW = Math.Max(40f, boxW - pad * 2f - sbReserve);
                    contentH = s_bodyStyle.CalcHeight(content, textW);
                    scrollable = contentH > maxViewportH + 0.5f;
                }

                float viewportH = scrollable ? maxViewportH : contentH;
                float boxH = viewportH + pad * 2f + (scrollable ? footerH : 0f);
                float maxScroll = ComputeMaxScroll(contentH, viewportH);

                s_activeTooltipScrollable = scrollable;
                s_tooltipMaxScroll = maxScroll;
                s_tooltipScrollY = ClampScroll(s_tooltipScrollY, maxScroll);

                Rect bg;
                if (scrollable && s_tooltipAnchored && s_activeTooltipRect.width > 0f && s_activeTooltipRect.height > 0f)
                {
                    // Keep scrollable tooltip stationary once anchored so the user can move into it smoothly
                    float clampedX = Mathf.Clamp(s_activeTooltipRect.x, 8f, Math.Max(8f, Screen.width - boxW - 8f));
                    float clampedY = Mathf.Clamp(s_activeTooltipRect.y, 8f, Math.Max(8f, Screen.height - boxH - 8f));
                    bg = new Rect(Mathf.Round(clampedX), Mathf.Round(clampedY), Mathf.Round(boxW), Mathf.Round(boxH));
                }
                else
                {
                    bg = PlaceTooltipRect(mouse, s_activeTriggerRect, boxW, boxH, Screen.width, Screen.height, scale, scrollable);
                    if (scrollable)
                    {
                        s_tooltipAnchored = true;
                    }
                }
                s_activeTooltipRect = bg;

                GUI.color = Color.white;
                DrawSurface(bg, s_tooltipBoxStyle);

                Rect clipRect = new Rect(bg.x + pad, bg.y + pad, textW, Math.Max(12f, viewportH));
                GUI.BeginGroup(clipRect, s_emptyContent, GUIStyle.none);
                try
                {
                    GUI.Label(new Rect(0f, -s_tooltipScrollY, textW, contentH + 4f), text, s_bodyStyle);
                }
                finally
                {
                    GUI.EndGroup();
                }

                if (scrollable)
                {
                    Rect trackRect = GetTooltipTrackRect(bg, scale);
                    Rect hitTrack = new Rect(trackRect.x - 6f * scale, trackRect.y, trackRect.width + 12f * scale, trackRect.height);
                    bool sbHover = hitTrack.Contains(mouse);
                    DrawThinScrollbar(trackRect, s_tooltipScrollY, viewportH, contentH, sbHover, s_tooltipScrollDragging, 18f * scale);

                    // Subtle bottom hairline + scroll hint footer
                    float footY = bg.yMax - footerH - Mathf.Round(2f * scale);
                    GUI.DrawTexture(new Rect(bg.x + pad, footY, bg.width - pad * 2f, 1f), s_hairlineTex);

                    bool hasMoreBelow = s_tooltipScrollY < maxScroll - 1f;
                    bool hasMoreAbove = s_tooltipScrollY > 1f;
                    string hint;
                    if (hasMoreBelow && !hasMoreAbove)
                    {
                        hint = ModEntry.Loc("▾ Наведите и прокрутите колёсиком", "▾ Hover & scroll for more");
                    }
                    else if (hasMoreBelow && hasMoreAbove)
                    {
                        hint = ModEntry.Loc("↕ Прокрутка колёсиком", "↕ Scroll wheel");
                    }
                    else
                    {
                        hint = ModEntry.Loc("▴ Конец подсказки", "▴ End of tooltip");
                    }

                    s_microStyle.fontSize = Mathf.RoundToInt(9f * scale);
                    s_microStyle.alignment = TextAnchor.MiddleCenter;
                    s_microStyle.normal.textColor = hasMoreBelow ? ColTealBright : ColTextMuted;
                    GUI.Label(new Rect(bg.x + pad, footY + 2f, bg.width - pad * 2f, footerH - 2f), hint, s_microStyle);
                }
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private static float RenderHistory(float width, float scale, float startY, Rect viewportScreenRect, bool measureOnly)
        {
            List<BgMatchRecord> matches = BgDataStore.History != null && BgDataStore.History.Matches != null
                ? BgDataStore.History.Matches
                : new List<BgMatchRecord>();

            float y = startY;
            float pad = Mathf.Round(10f * scale);
            float viewH = viewportScreenRect.height;
            float textW = Math.Max(40f, width - pad * 2f);
            s_sectionStyle.fontSize = Mathf.RoundToInt(11.5f * scale);
            s_bodyStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_mutedStyle.fontSize = Mathf.RoundToInt(9.5f * scale);

            if (matches.Count == 0)
            {
                if (!measureOnly)
                {
                    s_mutedStyle.normal.textColor = ColTextMuted;
                    GUI.Label(new Rect(0f, startY + 8f, width, 30f), ModEntry.Loc("Завершённые матчи БГ будут сохраняться здесь автоматически.", "Completed BG matches will appear here automatically."), s_mutedStyle);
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

            float sumH = Mathf.Round(30f * scale);
            if (!measureOnly && IsRowInViewport(y, sumH, viewH, scale))
            {
                DrawSurface(new Rect(0f, y, width, sumH), s_calloutWarmBoxStyle);
                s_sectionStyle.normal.textColor = ColChampagneBright;
                GUI.Label(new Rect(pad, y + Mathf.Round(6f * scale), textW, sumH - Mathf.Round(10f * scale)), summary, s_sectionStyle);
            }
            y += sumH + Mathf.Round(7f * scale);

            float artSz = Mathf.Round(34f * scale);
            float artGap = Mathf.Round(9f * scale);
            float rightX = pad + artSz + artGap;
            float rightW = Math.Max(40f, width - rightX - pad);
            float pillW = Mathf.Round(28f * scale);
            float pillH = Mathf.Round(18f * scale);
            float titleW = Math.Max(40f, rightW - pillW - Mathf.Round(7f * scale));

            for (int i = 0; i < matches.Count; i++)
            {
                BgMatchRecord r = matches[i];
                string placeTag = r.Placement > 0 ? ("#" + r.Placement.ToString(CultureInfo.InvariantCulture)) : "—";
                string hLine = r.HeroName + " · " + r.Turns.ToString(CultureInfo.InvariantCulture) + ModEntry.Loc(" х. · ", "t · ") + r.DateUtc;
                string bLine = (r.FinalBoard != null && r.FinalBoard.Count > 0) ? string.Join(", ", r.FinalBoard.ToArray()) : string.Empty;
                float h1 = MeasureHeight(s_bodyStyle, hLine, titleW);
                float h2 = bLine.Length > 0 ? MeasureHeight(s_mutedStyle, bLine, rightW) : 0f;
                float contentH = Math.Max(h1, pillH) + (h2 > 0f ? (Mathf.Round(3f * scale) + h2) : 0f);
                float cardH = pad * 2f + Math.Max(artSz, contentH) + Mathf.Round(2f * scale);
                if (!measureOnly && IsRowInViewport(y, cardH, viewH, scale))
                {
                    DrawSurface(new Rect(0f, y, width, cardH), s_cardBoxStyle);

                    Rect heroPr = new Rect(pad, y + pad, artSz, artSz);
                    DrawPortraitForCard(heroPr, r.HeroCardId, Mathf.Round(7f * scale), GUI.color.a);

                    Rect pr = new Rect(rightX, y + pad, pillW, pillH);
                    GUIStyle pStyle = r.Placement == 1 ? s_tierSStyle : (r.Placement > 0 && r.Placement <= 4 ? s_tierAStyle : s_tierCStyle);
                    Color pCol = r.Placement == 1 ? ColChampagneBright : (r.Placement > 0 && r.Placement <= 4 ? ColTealBright : ColTextMuted);
                    DrawSurface(pr, pStyle);
                    s_badgeStyle.fontSize = Mathf.RoundToInt(9.5f * scale);
                    s_badgeStyle.fontStyle = FontStyle.Bold;
                    s_badgeStyle.normal.textColor = pCol;
                    GUI.Label(pr, placeTag, s_badgeStyle);

                    s_bodyStyle.normal.textColor = ColTextPrimary;
                    GUI.Label(new Rect(rightX + pillW + Mathf.Round(7f * scale), y + pad, titleW, h1), hLine, s_bodyStyle);
                    if (h2 > 0f)
                    {
                        s_mutedStyle.normal.textColor = ColTextMuted;
                        GUI.Label(new Rect(rightX, y + pad + Math.Max(h1, pillH) + Mathf.Round(3f * scale), rightW, h2), bLine, s_mutedStyle);
                    }
                }
                y += cardH + Mathf.Round(5f * scale);
            }

            return y - startY;
        }

        private static bool DrawMiniBtn(Rect r, string text, bool hovered, bool active, float scale)
        {
            GUIStyle st = active ? s_tabActiveStyle : (hovered ? s_tabHoverStyle : s_tabNormalStyle);
            DrawSurface(r, st);
            s_tabStyle.fontSize = Mathf.RoundToInt(10.5f * scale);
            s_tabStyle.normal.textColor = active
                ? ColTealBright
                : (hovered ? ColTextPrimary : ColTextMuted);
            GUI.Label(r, text, s_tabStyle);

            if (!s_pointerOnStickyTooltip && Event.current != null && Event.current.type == EventType.MouseUp && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
            {
                Event.current.Use();
                return true;
            }
            return false;
        }

        private static bool DrawFilterChip(Rect r, string text, bool hovered, bool active, float scale)
        {
            GUIStyle st = active ? s_tabActiveStyle : (hovered ? s_tabHoverStyle : s_tabNormalStyle);
            DrawSurface(r, st);
            TextClipping prevClip = s_tabStyle.clipping;
            s_tabStyle.clipping = TextClipping.Clip;
            s_tabStyle.fontSize = Mathf.RoundToInt(9.8f * scale);
            s_tabStyle.normal.textColor = active
                ? ColTealBright
                : (hovered ? ColTextPrimary : ColTextMuted);
            GUI.Label(r, text, s_tabStyle);
            s_tabStyle.clipping = prevClip;

            if (!s_pointerOnStickyTooltip && Event.current != null && Event.current.type == EventType.MouseUp && Event.current.button == 0 && r.Contains(Event.current.mousePosition))
            {
                Event.current.Use();
                return true;
            }
            return false;
        }

        private static Color TierColor(string tier)
        {
            if (tier == "S") return ColChampagneBright;
            if (tier == "A") return ColTealBright;
            if (tier == "B") return ColSlateBlue;
            return ColTextMuted;
        }

        private static void DrawSurface(Rect r, GUIStyle style)
        {
            if (style == null || r.width < 1f || r.height < 1f) return;
            GUI.Box(r, s_emptyContent, style);
        }

        private static void EnsureAssets()
        {
            if (s_cyrillicFont == null && Time.realtimeSinceStartup >= s_nextFontSearchTime)
            {
                s_nextFontSearchTime = Time.realtimeSinceStartup + 1.0f;
                s_cyrillicFont = FindCyrillicFont();
            }

            if (s_emptyContent == null)
            {
                s_emptyContent = new GUIContent();
            }
            if (s_measureContent == null)
            {
                s_measureContent = new GUIContent();
            }

            if (!s_assetsReady)
            {
                s_assetsReady = true;

                Color warmSheen = new Color(0.92f, 0.80f, 0.58f, 1f);
                Color coolSheen = new Color(1f, 1f, 1f, 1f);

                // Main frosted obsidian panels (#141416, a~0.91, razor-thin 1px hairline + whisper-soft warm top sheen)
                s_panelBoxStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    64, 13f, 1.05f,
                    new Color(0.095f, 0.095f, 0.106f, 0.92f),
                    new Color(0.072f, 0.072f, 0.080f, 0.92f),
                    new Color(1f, 1f, 1f, 0.11f),
                    warmSheen, 0.24f), 16);

                // Elevated cards (#1C1C1F)
                s_cardBoxStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    48, 10f, 1.0f,
                    new Color(0.118f, 0.118f, 0.130f, 0.90f),
                    new Color(0.102f, 0.102f, 0.114f, 0.90f),
                    new Color(1f, 1f, 1f, 0.085f),
                    coolSheen, 0.07f), 13);

                s_cardHoverBoxStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    48, 10f, 1.0f,
                    new Color(0.148f, 0.148f, 0.162f, 0.93f),
                    new Color(0.125f, 0.125f, 0.138f, 0.93f),
                    new Color(1f, 1f, 1f, 0.15f),
                    coolSheen, 0.10f), 13);

                // Highlighted / expanded card with quiet chrono-teal hairline
                s_cardActiveBoxStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    48, 10f, 1.05f,
                    new Color(0.110f, 0.152f, 0.156f, 0.93f),
                    new Color(0.094f, 0.124f, 0.130f, 0.93f),
                    new Color(0.173f, 0.710f, 0.675f, 0.42f),
                    new Color(0.365f, 0.875f, 0.835f, 1f), 0.14f), 13);

                // Warm champagne callout card (Timewarp banner & History summary)
                s_calloutWarmBoxStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    48, 10f, 1.0f,
                    new Color(0.145f, 0.132f, 0.106f, 0.92f),
                    new Color(0.114f, 0.106f, 0.092f, 0.92f),
                    new Color(0.847f, 0.694f, 0.408f, 0.36f),
                    warmSheen, 0.16f), 13);

                // Pill tabs & buttons
                s_tabNormalStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    36, 10f, 1.0f,
                    new Color(0.114f, 0.114f, 0.126f, 0.88f),
                    new Color(0.098f, 0.098f, 0.110f, 0.88f),
                    new Color(1f, 1f, 1f, 0.095f),
                    coolSheen, 0.05f), 12);

                s_tabHoverStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    36, 10f, 1.0f,
                    new Color(0.160f, 0.160f, 0.176f, 0.93f),
                    new Color(0.132f, 0.132f, 0.146f, 0.93f),
                    new Color(1f, 1f, 1f, 0.19f),
                    coolSheen, 0.08f), 12);

                // Active serene chrono-teal tab pill (matching bg_helper_concept_apple.png)
                s_tabActiveStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    36, 10f, 1.05f,
                    new Color(0.105f, 0.305f, 0.295f, 0.86f),
                    new Color(0.075f, 0.220f, 0.215f, 0.86f),
                    new Color(0.220f, 0.800f, 0.760f, 0.80f),
                    new Color(0.48f, 0.95f, 0.90f, 1f), 0.16f), 12);

                s_closeNormalStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    28, 9f, 1.0f,
                    new Color(0.130f, 0.130f, 0.144f, 0.72f),
                    new Color(0.105f, 0.105f, 0.118f, 0.72f),
                    new Color(1f, 1f, 1f, 0.10f),
                    coolSheen, 0.04f), 10);

                s_closeHoverStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    28, 9f, 1.0f,
                    new Color(0.240f, 0.135f, 0.145f, 0.88f),
                    new Color(0.190f, 0.105f, 0.115f, 0.88f),
                    new Color(0.95f, 0.45f, 0.45f, 0.45f),
                    coolSheen, 0.06f), 10);

                // Recessed meta / curve pill
                s_metaPillStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    28, 8f, 1.0f,
                    new Color(0.088f, 0.088f, 0.098f, 0.88f),
                    new Color(0.082f, 0.082f, 0.092f, 0.88f),
                    new Color(1f, 1f, 1f, 0.10f),
                    coolSheen, 0f), 9);

                // Soft tinted Tier Pills (S champagne, A teal, B slate-blue, C/D muted)
                s_tierSStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    28, 8f, 1.0f,
                    new Color(0.245f, 0.200f, 0.115f, 0.84f),
                    new Color(0.185f, 0.150f, 0.090f, 0.84f),
                    new Color(0.847f, 0.694f, 0.408f, 0.78f),
                    warmSheen, 0.10f), 9);

                s_tierAStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    28, 8f, 1.0f,
                    new Color(0.095f, 0.235f, 0.225f, 0.84f),
                    new Color(0.072f, 0.180f, 0.175f, 0.84f),
                    new Color(0.173f, 0.710f, 0.675f, 0.78f),
                    coolSheen, 0.08f), 9);

                s_tierBStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    28, 8f, 1.0f,
                    new Color(0.110f, 0.165f, 0.245f, 0.84f),
                    new Color(0.085f, 0.130f, 0.195f, 0.84f),
                    new Color(0.420f, 0.600f, 0.840f, 0.72f),
                    coolSheen, 0.06f), 9);

                s_tierCStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    28, 8f, 1.0f,
                    new Color(0.145f, 0.145f, 0.160f, 0.84f),
                    new Color(0.118f, 0.118f, 0.132f, 0.84f),
                    new Color(1f, 1f, 1f, 0.18f),
                    coolSheen, 0f), 9);

                // Minion cards (quiet thin 1px hairlines — no thick gold blocks!)
                s_minionNormalStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    36, 8f, 1.0f,
                    new Color(0.116f, 0.116f, 0.128f, 0.92f),
                    new Color(0.095f, 0.095f, 0.106f, 0.92f),
                    new Color(1f, 1f, 1f, 0.11f),
                    coolSheen, 0.06f), 10);

                s_minionShieldStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    36, 8f, 1.05f,
                    new Color(0.106f, 0.140f, 0.144f, 0.93f),
                    new Color(0.090f, 0.114f, 0.120f, 0.93f),
                    new Color(0.173f, 0.710f, 0.675f, 0.72f),
                    new Color(0.365f, 0.875f, 0.835f, 1f), 0.12f), 10);

                s_minionGoldenStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    36, 8f, 1.05f,
                    new Color(0.148f, 0.132f, 0.102f, 0.94f),
                    new Color(0.116f, 0.104f, 0.086f, 0.94f),
                    new Color(0.847f, 0.694f, 0.408f, 0.76f),
                    warmSheen, 0.18f), 10);

                // Subtle dark-frosted minion Atk & HP pills
                s_atkPillStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    24, 8f, 1.0f,
                    new Color(0.155f, 0.128f, 0.092f, 0.92f),
                    new Color(0.110f, 0.092f, 0.068f, 0.92f),
                    new Color(0.847f, 0.694f, 0.408f, 0.72f),
                    warmSheen, 0.06f), 9);

                s_hpPillStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    24, 8f, 1.0f,
                    new Color(0.215f, 0.098f, 0.106f, 0.92f),
                    new Color(0.150f, 0.068f, 0.076f, 0.92f),
                    new Color(0.930f, 0.360f, 0.380f, 0.75f),
                    coolSheen, 0.05f), 9);

                // Floating tooltip frosted obsidian glass
                s_tooltipBoxStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    48, 10f, 1.05f,
                    new Color(0.090f, 0.090f, 0.102f, 0.96f),
                    new Color(0.066f, 0.066f, 0.076f, 0.96f),
                    new Color(1f, 1f, 1f, 0.15f),
                    warmSheen, 0.18f), 13);

                // Quiet frosted Opponent Memory pills
                s_memWinStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    32, 9f, 1.0f,
                    new Color(0.092f, 0.156f, 0.126f, 0.92f),
                    new Color(0.076f, 0.122f, 0.102f, 0.92f),
                    new Color(0.300f, 0.851f, 0.541f, 0.58f),
                    coolSheen, 0.08f), 11);

                s_memLossStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    32, 9f, 1.0f,
                    new Color(0.175f, 0.096f, 0.104f, 0.92f),
                    new Color(0.136f, 0.078f, 0.084f, 0.92f),
                    new Color(0.961f, 0.424f, 0.400f, 0.60f),
                    coolSheen, 0.08f), 11);

                s_memDrawStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    32, 9f, 1.0f,
                    new Color(0.112f, 0.112f, 0.124f, 0.90f),
                    new Color(0.092f, 0.092f, 0.104f, 0.90f),
                    new Color(1f, 1f, 1f, 0.18f),
                    coolSheen, 0.05f), 11);

                // Thin Apple scrollbar track & pill thumb
                s_scrollTrackStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    16, 4f, 0f,
                    new Color(1f, 1f, 1f, 0.04f),
                    new Color(1f, 1f, 1f, 0.04f),
                    new Color(0f, 0f, 0f, 0f),
                    coolSheen, 0f), 5);

                s_scrollThumbStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    16, 4f, 0f,
                    new Color(1f, 1f, 1f, 0.28f),
                    new Color(1f, 1f, 1f, 0.24f),
                    new Color(0f, 0f, 0f, 0f),
                    coolSheen, 0f), 5);

                s_scrollThumbHoverStyle = MakeNineSliceStyle(MakeRoundedGlassTex(
                    16, 4f, 0f,
                    new Color(1f, 1f, 1f, 0.48f),
                    new Color(1f, 1f, 1f, 0.42f),
                    new Color(0f, 0f, 0f, 0f),
                    coolSheen, 0f), 5);

                s_hairlineTex = MakeSolidTex(new Color(1f, 1f, 1f, 0.085f));
                s_portraitFallbackTex = MakeSolidTex(new Color(0.14f, 0.14f, 0.16f, 0.95f));
                s_portraitPlaceholderTex = MakeSolidTex(new Color(0.115f, 0.115f, 0.132f, 0.88f));
                s_portraitBorderTex = MakeSolidTex(new Color(1f, 1f, 1f, 0.24f));
                s_dotTex = MakeCircleTex(16);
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
                s_bodyStyle.normal.textColor = ColTextBody;

                s_mutedStyle = new GUIStyle();
                s_mutedStyle.wordWrap = true;
                s_mutedStyle.normal.textColor = ColTextMuted;

                s_tabStyle = new GUIStyle();
                s_tabStyle.alignment = TextAnchor.MiddleCenter;
                s_tabStyle.fontStyle = FontStyle.Bold;

                s_badgeStyle = new GUIStyle();
                s_badgeStyle.alignment = TextAnchor.MiddleCenter;

                s_microStyle = new GUIStyle();
                s_microStyle.alignment = TextAnchor.MiddleCenter;
                s_microStyle.fontStyle = FontStyle.Normal;
                s_microStyle.clipping = TextClipping.Clip;
            }
        }

        private static GUIStyle MakeNineSliceStyle(Texture2D tex, int slice)
        {
            GUIStyle st = new GUIStyle();
            st.normal.background = tex;
            RectOffset b = st.border;
            b.left = slice;
            b.right = slice;
            b.top = slice;
            b.bottom = slice;
            return st;
        }

        private static Texture2D MakeRoundedGlassTex(
            int size,
            float radius,
            float borderPx,
            Color fillTop,
            Color fillBottom,
            Color borderColor,
            Color topSheenColor,
            float topSheenStrength)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            float innerHalf = Math.Max(0.5f, half - radius - 0.5f);

            for (int y = 0; y < size; y++)
            {
                float py = y + 0.5f;
                float v = py / size; // Unity Texture2D: 0 = bottom, 1 = top
                float dy = Mathf.Abs(py - half) - innerHalf;
                Color baseFill = Color.Lerp(fillBottom, fillTop, v);

                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float dx = Mathf.Abs(px - half) - innerHalf;
                    float qx = Mathf.Max(dx, 0f);
                    float qy = Mathf.Max(dy, 0f);
                    float dist = Mathf.Sqrt(qx * qx + qy * qy) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;

                    float outerAlpha = Mathf.Clamp01(0.5f - dist);
                    if (outerAlpha <= 0f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color col = baseFill;

                    // Crisp 1px anti-aliased translucent hairline border
                    if (borderPx > 0.01f && borderColor.a > 0.001f)
                    {
                        float borderMask = Mathf.Clamp01(dist + borderPx + 0.5f) * borderColor.a;
                        float outA = borderMask + col.a * (1f - borderMask);
                        if (outA > 0.0001f)
                        {
                            col.r = (borderColor.r * borderMask + col.r * col.a * (1f - borderMask)) / outA;
                            col.g = (borderColor.g * borderMask + col.g * col.a * (1f - borderMask)) / outA;
                            col.b = (borderColor.b * borderMask + col.b * col.a * (1f - borderMask)) / outA;
                            col.a = outA;
                        }
                    }

                    // Whisper-soft top glass sheen along upper edge (center-weighted)
                    if (topSheenStrength > 0.001f && v > 0.70f)
                    {
                        float topProximity = Mathf.Clamp01((v - 0.70f) / 0.30f);
                        float edgeBand = Mathf.Clamp01(1f - Mathf.Abs(dist + 0.7f) * 0.42f);
                        float hx = (px / size) - 0.5f;
                        float centerWeight = Mathf.Exp(-hx * hx * 9.0f);
                        float sheen = topSheenStrength * topProximity * edgeBand * (0.35f + 0.65f * centerWeight);
                        col.r = Mathf.Clamp01(col.r + topSheenColor.r * sheen);
                        col.g = Mathf.Clamp01(col.g + topSheenColor.g * sheen);
                        col.b = Mathf.Clamp01(col.b + topSheenColor.b * sheen);
                        col.a = Mathf.Clamp01(col.a + sheen * 0.30f);
                    }

                    col.a *= outerAlpha;
                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        private static Texture2D MakeCircleTex(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color32[] pixels = new Color32[size * size];
            float c = size * 0.5f;
            float r = c - 1f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) - r;
                    float a = Mathf.Clamp01(0.5f - d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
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
