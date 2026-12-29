// Market: the price of a gear item on the official trade site (ported from POE2PriceCheck, 18 Dec).
// Reads the item text the game copied, finds the trade stat ids (Thai lines through th.pathofexile.com), searches
// once per item, groups the cheapest listings by currency. C# 5.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Poe2Triage.Market
{
    static class J
    {
        public static readonly JavaScriptSerializer Ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 256 };
        public static object Parse(string s) { return Ser.DeserializeObject(s); }
        public static string Str(object o) { return Ser.Serialize(o); }
        public static Dictionary<string, object> D(object o) { return o as Dictionary<string, object>; }
        public static object[] A(object o)
        {
            var a = o as object[]; if (a != null) return a;
            var l = o as System.Collections.ArrayList; return l != null ? l.ToArray() : new object[0];
        }
        public static object G(object o, string k) { var d = D(o); object v; return d != null && d.TryGetValue(k, out v) ? v : null; }
        public static string S(object o, string k) { var v = G(o, k); return v == null ? null : Convert.ToString(v, CultureInfo.InvariantCulture); }
        public static double N(object o, string k, double def)
        {
            var v = G(o, k); if (v == null) return def;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return def; }
        }
        public static Dictionary<string, object> O(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }
    }

    public class CurrencyCfg { public string Id, Short, Icon; }

    // the trade-site settings (in config.json of POE2Triage: TradeLeague, TradeStatus)
    public class TradeCfg
    {
        public string League = "Standard";      // owner 18 Dec: Standard by default
        public string Status = "securable";     // securable = instant buyout · online = anyone online
        public int ModFilterPercent = 85, MaxKeyMods = 4, CacheMinutes = 10;
        public List<CurrencyCfg> Currencies = new List<CurrencyCfg> {
            new CurrencyCfg { Id = "divine", Short = "Div", Icon = "divine" },
            new CurrencyCfg { Id = "chaos", Short = "Chaos", Icon = "chaos" },
            new CurrencyCfg { Id = "exalted", Short = "Ex", Icon = "exalted" } };
    }

    // ---------------- item text ----------------
    // The game copies in its own language. This player's game is Thai (language=th): labels are Thai
    // ("ชนิดไอเทม:", "ความหายาก: แรร์", "(อันดับ: 5)"), item names stay English, mod lines are Thai and match
    // th.pathofexile.com's stat texts (same ids as English).

    public class ModLine
    {
        public string Text, Norm, Kind, StatId, EnText;
        public double Value;
        public int Tier;
        public bool Need, Popular;
        public bool CanFilter { get { return Kind == "explicit" || Kind == "desecrated" || Kind == "fractured"; } }
    }

    public class Item
    {
        public string Class = "", Rarity = "", Name = "", Base = "", Raw = "", Group = "", Category = null;
        public int ItemLevel, Stack = 1, GemLevel;
        public bool Corrupted, Unidentified, IsStackable;
        public List<ModLine> Mods = new List<ModLine>();
        public string Title { get { return (Rarity == "Rare" || Rarity == "Unique") && Name.Length > 0 ? Name : Base; } }
        public List<ModLine> KeyMods(int max)
        {
            return Mods.Where(m => m.Need).Concat(Mods.Where(m => m.Popular)).Take(max).ToList();
        }
    }

    public class StatsDb
    {
        readonly Dictionary<string, Dictionary<string, string>> map = new Dictionary<string, Dictionary<string, string>>();
        readonly Dictionary<string, string> english = new Dictionary<string, string>();
        static readonly string[] LocalTags = { " (local)", " (ของไอเทม)" };

        public StatsDb(params object[] jsons)
        {
            bool first = true;
            foreach (var json in jsons)
            {
                if (json == null) continue;
                foreach (var g in J.A(J.G(json, "result")))
                {
                    var kind = J.S(g, "id") ?? "";
                    Dictionary<string, string> m;
                    if (!map.TryGetValue(kind, out m)) map[kind] = m = new Dictionary<string, string>();
                    foreach (var e in J.A(J.G(g, "entries")))
                    {
                        var text = J.S(e, "text"); var id = J.S(e, "id");
                        if (text == null || id == null) continue;
                        if (first && !english.ContainsKey(id)) english[id] = text.Replace(" (Local)", "");
                        foreach (var t in text.Split('\n'))
                        {
                            var k = t.Trim().ToLowerInvariant();
                            if (!m.ContainsKey(k)) m[k] = id;
                        }
                    }
                }
                first = false;
            }
        }

        public string English(string id) { string t; return id != null && english.TryGetValue(id, out t) ? t : null; }

        public string Find(string kind, string norm, bool local)
        {
            Dictionary<string, string> m;
            if (!map.TryGetValue(kind, out m)) return null;
            var k = norm.Trim().ToLowerInvariant(); string id;
            if (local) foreach (var t in LocalTags) if (m.TryGetValue(k + t, out id)) return id;
            if (m.TryGetValue(k, out id)) return id;
            foreach (var t in LocalTags) if (m.TryGetValue(k + t, out id)) return id;
            return null;
        }
    }

    // base types (English, also in the Thai client), which group they belong to, and unique names
    public class BaseDb
    {
        readonly List<string> bases;
        readonly Dictionary<string, string> group = new Dictionary<string, string>();
        readonly HashSet<string> uniques = new HashSet<string>();
        public BaseDb(object json)
        {
            var l = new List<string>();
            foreach (var g in J.A(J.G(json, "result")))
            {
                var gid = J.S(g, "id") ?? "";
                foreach (var e in J.A(J.G(g, "entries")))
                {
                    var type = J.S(e, "type"); if (type == null) continue;
                    if (J.G(e, "name") != null) { uniques.Add(J.S(e, "name")); continue; }
                    l.Add(type);
                    if (!group.ContainsKey(type)) group[type] = gid;
                }
            }
            bases = l.Distinct().OrderByDescending(b => b.Length).ToList();
        }
        public string Find(string line)
        {
            foreach (var b in bases) if (line.IndexOf(b, StringComparison.Ordinal) >= 0) return b;
            return null;
        }
        public string Group(string type) { string g; return type != null && group.TryGetValue(type, out g) ? g : ""; }
        public bool IsUniqueName(string n) { return n != null && uniques.Contains(n); }
    }

    // stackable item names (English and Thai) -> trade/poe.ninja id
    public class StaticDb
    {
        readonly Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public StaticDb(params object[] jsons)
        {
            foreach (var json in jsons)
                foreach (var g in J.A(J.G(json, "result")))
                    foreach (var e in J.A(J.G(g, "entries")))
                    {
                        var id = J.S(e, "id"); var t = J.S(e, "text");
                        if (id != null && t != null && id != "sep" && !ids.ContainsKey(t)) ids[t] = id;
                    }
        }
        public string Id(string name) { string id; return name != null && ids.TryGetValue(name.Trim(), out id) ? id : null; }
    }

    public static class Parser
    {
        static readonly Regex Num = new Regex(@"[+-]?\d+(?:\.\d+)?");
        static readonly Regex Range = new Regex(@"\(\s*[+-]?\d+(?:\.\d+)?\s*[-–]\s*[+-]?\d+(?:\.\d+)?\s*\)");
        static readonly Regex Tier = new Regex(@"\((?:Tier|อันดับ)\s*:\s*(\d+)\)", RegexOptions.IgnoreCase);
        static readonly Regex Suffix = new Regex(@"\s*\((implicit|rune|augment|enchant|crafted|desecrated|fractured|แฝง|ม็อดแฝง|วัตถุติดตั้ง|อักขระ|เอนแชนท์|ถูกคราฟท์|สามานย์|แตกร้าว)\)\s*$", RegexOptions.IgnoreCase);
        static readonly Regex StackRe = new Regex(@":\s*([\d,\.]+)\s*/\s*[\d,\.]+\s*$");
        static readonly Dictionary<string, string> Rarities = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "Normal", "Normal" }, { "ธรรมดา", "Normal" }, { "Magic", "Magic" }, { "เมจิก", "Magic" }, { "Rare", "Rare" }, { "แรร์", "Rare" },
            { "Unique", "Unique" }, { "ยูนิค", "Unique" }, { "ยูนีค", "Unique" }, { "Currency", "Currency" }, { "เงินตรา", "Currency" },
            { "Gem", "Gem" }, { "หิน", "Gem" }, { "Quest", "Quest" } };
        static readonly Dictionary<string, string> Kinds = new Dictionary<string, string> {
            { "augment", "rune" }, { "แฝง", "implicit" }, { "ม็อดแฝง", "implicit" }, { "วัตถุติดตั้ง", "rune" }, { "อักขระ", "rune" },
            { "เอนแชนท์", "enchant" }, { "ถูกคราฟท์", "crafted" }, { "สามานย์", "desecrated" }, { "แตกร้าว", "fractured" } };

        static bool Starts(string l, params string[] labels) { return labels.Any(x => l.StartsWith(x, StringComparison.Ordinal)); }
        static string After(string l) { var i = l.IndexOf(':'); return i < 0 ? "" : l.Substring(i + 1).Trim(); }

        public static Item Parse(string text, StatsDb db, BaseDb bases, StaticDb statics)
        {
            if (string.IsNullOrEmpty(text)) return null;
            text = text.Replace("\r", "");
            if (!text.Contains("\n--------") && !text.Contains("Rarity:")) return null;
            var it = new Item { Raw = text };
            var sections = Regex.Split(text, @"\n-{4,}\n?").ToList();
            var names = new List<string>(); int labelled = 0; string rawRarity = "";
            foreach (var raw in sections[0].Split('\n'))
            {
                var l = raw.Trim(); if (l.Length == 0) continue;
                if (labelled < 2 && names.Count == 0 && l.IndexOf(':') > 0)
                {
                    if (labelled == 0) it.Class = After(l); else rawRarity = After(l);
                    labelled++;
                }
                else names.Add(l);
            }
            if (labelled < 2) return null;
            string rar; it.Rarity = Rarities.TryGetValue(rawRarity, out rar) ? rar : rawRarity;

            if ((it.Rarity == "Rare" || it.Rarity == "Unique") && names.Count >= 2) { it.Name = names[0]; it.Base = names[1]; }
            else if (names.Count >= 2 && bases != null && bases.IsUniqueName(names[0])) { it.Rarity = "Unique"; it.Name = names[0]; it.Base = names[1]; }
            else if (names.Count > 0)
            {
                var line = names[names.Count - 1];
                if (line.StartsWith("Superior ")) line = line.Substring(9);
                it.Base = line;
                if (it.Rarity == "Magic" && bases != null) it.Base = bases.Find(line) ?? line;
            }
            if (bases != null) it.Group = bases.Group(it.Base);
            bool knownGear = it.Rarity == "Normal" || it.Rarity == "Magic" || it.Rarity == "Rare" || it.Rarity == "Unique";
            it.IsStackable = it.Rarity == "Currency" || (!knownGear && it.Group == "" && statics != null && statics.Id(it.Base) != null);
            if (it.Group == "accessory")
                it.Category = it.Base.Contains("Ring") ? "accessory.ring" : it.Base.Contains("Belt") ? "accessory.belt" : "accessory.amulet";
            else if (it.Group == "jewel") it.Category = "jewel";
            bool local = it.Group == "armour" || it.Group == "weapon";
            bool gem = it.Rarity == "Gem" || it.Class.IndexOf("Gem", StringComparison.OrdinalIgnoreCase) >= 0 || it.Class.StartsWith("หิน");

            for (int si = 1; si < sections.Count; si++)
            {
                int tier = 0; bool implicitBlock = false;
                foreach (var raw in sections[si].Split('\n'))
                {
                    var l = raw.Trim(); if (l.Length == 0) continue;
                    if (Starts(l, "Item Level:", "เลเวลไอเทม:")) { int.TryParse(After(l), out it.ItemLevel); continue; }
                    var stm = StackRe.Match(l);
                    if (stm.Success && si <= 2 && l.IndexOf('(') < 0) { int.TryParse(stm.Groups[1].Value.Replace(",", "").Replace(".", ""), out it.Stack); continue; }
                    if (l == "Corrupted" || l == "คอร์รัปต์") { it.Corrupted = true; continue; }
                    if (l == "Unidentified" || l == "ยังไม่ได้ระบุ") { it.Unidentified = true; continue; }
                    if (gem && Starts(l, "Level:", "เลเวล:"))
                    {
                        var mm = Num.Match(l); if (mm.Success) it.GemLevel = (int)double.Parse(mm.Value.TrimStart('+'), CultureInfo.InvariantCulture);
                        continue;
                    }
                    if (l.StartsWith("{"))
                    {
                        var tm = Tier.Match(l); tier = tm.Success ? int.Parse(tm.Groups[1].Value) : 0;
                        implicitBlock = l.IndexOf("Implicit", StringComparison.OrdinalIgnoreCase) >= 0 || l.Contains("แฝง");
                        continue;
                    }
                    if (db == null) continue;
                    string kind = implicitBlock ? "implicit" : "explicit";
                    var sm = Suffix.Match(l);
                    if (sm.Success)
                    {
                        var sfx = sm.Groups[1].Value.ToLowerInvariant(); string k2;
                        kind = Kinds.TryGetValue(sfx, out k2) ? k2 : sfx;
                        l = l.Substring(0, sm.Index);
                    }
                    var clean = Range.Replace(l, "").Trim();
                    var norm = Num.Replace(clean, "#");
                    double sign = 1;
                    string id = db.Find(kind, norm, local);
                    if (id == null && norm.Contains(" reduced "))
                    {
                        id = db.Find(kind, norm.Replace(" reduced ", " increased "), local);
                        if (id != null) sign = -1;
                    }
                    if (id == null && norm.StartsWith("ลด"))
                    {
                        id = db.Find(kind, "เพิ่ม" + norm.Substring(2), local);
                        if (id != null) sign = -1;
                    }
                    if (id == null) continue;
                    var nums = Num.Matches(clean).Cast<Match>().Select(x => double.Parse(x.Value.TrimStart('+'), CultureInfo.InvariantCulture)).ToList();
                    bool pair = nums.Count == 2 && (norm.Contains("# to #") || norm.Contains("# ถึง #"));
                    double val = nums.Count == 0 ? 0 : (pair ? (nums[0] + nums[1]) / 2 : nums[0]);
                    it.Mods.Add(new ModLine { Text = clean, Norm = norm, Kind = kind, StatId = id, EnText = db.English(id), Tier = tier, Value = val * sign });
                }
            }
            return it;
        }
    }

    // ---------------- trade site ----------------

    public class RateLimitedException : Exception
    {
        public int Seconds;
        public RateLimitedException(int s) : base("rate limited") { Seconds = s; }
    }

    class Limiter
    {
        List<int[]> rules;
        readonly List<DateTime> hits = new List<DateTime>();
        DateTime blockedUntil = DateTime.MinValue;
        public Limiter(params int[][] r) { rules = r.ToList(); }

        public TimeSpan Wait()
        {
            lock (this)
            {
                var now = DateTime.UtcNow;
                var w = blockedUntil > now ? blockedUntil - now : TimeSpan.Zero;
                foreach (var r in rules)
                {
                    var inWin = hits.Where(h => (now - h).TotalSeconds < r[1]).OrderBy(h => h).ToList();
                    int allow = Math.Max(1, r[0] - 2);          // keep 2 spare: the site counts our earlier requests too
                    if (inWin.Count >= allow)
                    {
                        var t = inWin[inWin.Count - allow].AddSeconds(r[1]) - now;
                        if (t > w) w = t;
                    }
                }
                return w;
            }
        }
        public void Hit() { lock (this) { hits.Add(DateTime.UtcNow); hits.RemoveAll(h => (DateTime.UtcNow - h).TotalSeconds > 3600); } }
        public string Save() { lock (this) return blockedUntil.Ticks + ";" + string.Join(",", hits.Select(h => h.Ticks.ToString())); }
        public void Load(string s)
        {
            try
            {
                var p = s.Split(';'); long b = long.Parse(p[0]);
                lock (this)
                {
                    blockedUntil = new DateTime(b, DateTimeKind.Utc);
                    if (p.Length > 1 && p[1].Length > 0) hits.AddRange(p[1].Split(',').Select(x => new DateTime(long.Parse(x), DateTimeKind.Utc)));
                    hits.RemoveAll(h => (DateTime.UtcNow - h).TotalSeconds > 3600);
                }
            }
            catch { }
        }
        public void Block(int sec) { lock (this) { var t = DateTime.UtcNow.AddSeconds(sec); if (t > blockedUntil) blockedUntil = t; } }
        public void Update(WebHeaderCollection h)
        {
            if (h == null) return;
            var rs = h["X-Rate-Limit-Ip"];
            if (!string.IsNullOrEmpty(rs))
            {
                var nr = new List<int[]>();
                foreach (var part in rs.Split(','))
                {
                    var p = part.Split(':'); int a, b;
                    if (p.Length >= 2 && int.TryParse(p[0], out a) && int.TryParse(p[1], out b)) nr.Add(new[] { a, b });
                }
                if (nr.Count > 0) lock (this) rules = nr;
            }
            var st = h["X-Rate-Limit-Ip-State"];
            if (!string.IsNullOrEmpty(st))
                foreach (var part in st.Split(','))
                {
                    var p = part.Split(':'); int pen;
                    if (p.Length >= 3 && int.TryParse(p[2], out pen) && pen > 0) Block(pen);
                }
        }
    }

    public static class Keys
    {
        // the lines our scorer calls key (gold frame) must be in every listing we compare with (replaces mods.json of POE2PriceCheck)
        public static void Mark(Item it, IEnumerable<string> keyLines)
        {
            var ks = new HashSet<string>(keyLines.Select(Poe2Triage.Engine.ThKey));
            foreach (var m in it.Mods) if (m.CanFilter && ks.Contains(Poe2Triage.Engine.ThKey(m.Text))) m.Need = true;
        }
    }

    public class PriceRow
    {
        public string Cur, Short, Icon;
        public double Amount, ValueEx, Score;
        public int Total, Recent;
        public bool Fast;
    }

    public class PriceResult
    {
        public Item Item;
        public List<PriceRow> Rows = new List<PriceRow>();
        public string Error, Note, Url;      // Url = the same search on the trade website
        public int Similar;
        public DateTime At = DateTime.Now;
        public List<Listed> Cheapest = new List<Listed>();   // the cheapest listings, cheapest first (owner 18 Dec: each with its age)
    }
    public class Listed { public double Amount; public string Cur; public DateTime At; }

    public class Trade
    {
        public static string Num(double a) { return a >= 100 ? a.ToString("#,0", CultureInfo.InvariantCulture) : a.ToString("0.##", CultureInfo.InvariantCulture); }
        const string Site = "https://www.pathofexile.com";
        const string UA = "poe2-triage/1.0 (personal tool)";
        readonly Limiter search = new Limiter(new[] { 5, 10 }, new[] { 15, 60 }, new[] { 30, 300 });
        readonly Limiter fetch = new Limiter(new[] { 12, 4 }, new[] { 16, 12 }, new[] { 50, 300 });
        readonly Limiter ninja = new Limiter(new[] { 20, 10 });
        readonly string cacheDir;
        public TradeCfg Cfg;
        public StatsDb Stats; public BaseDb Bases; public StaticDb Statics;
        public StringBuilder Debug;
        string league;
        Dictionary<string, double> exPer = new Dictionary<string, double>();   // currency id -> exalted value
        Dictionary<string, object[]> stackables;                               // item name -> [divValue, maxVolumeCurrency, id]
        DateTime ratesAt = DateTime.MinValue, stackAt = DateTime.MinValue;
        readonly Dictionary<string, PriceResult> cache = new Dictionary<string, PriceResult>();

        public Trade(string dir, TradeCfg cfg)
        {
            cacheDir = Path.Combine(dir, "cache", "trade"); Directory.CreateDirectory(cacheDir);
            Cfg = cfg;
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;  // TLS 1.2
            ServicePointManager.DefaultConnectionLimit = 8;
            try
            {
                var lp = Path.Combine(cacheDir, "limits.txt");
                if (File.Exists(lp)) { var l = File.ReadAllLines(lp); if (l.Length >= 2) { search.Load(l[0]); fetch.Load(l[1]); } }
            }
            catch { }
        }

        void SaveLimits()
        {
            try { File.WriteAllLines(Path.Combine(cacheDir, "limits.txt"), new[] { search.Save(), fetch.Save() }); } catch { }
        }

        string Http(string method, string url, string body, Limiter lim)
        {
            if (lim != null)
            {
                var w = lim.Wait();
                if (w.TotalSeconds > 6) throw new RateLimitedException((int)Math.Ceiling(w.TotalSeconds));
                if (w > TimeSpan.Zero) Thread.Sleep(w);
                lim.Hit();
                if (lim != ninja) SaveLimits();
            }
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method; req.UserAgent = UA; req.Accept = "application/json"; req.Timeout = 15000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (body != null)
            {
                var b = Encoding.UTF8.GetBytes(body);
                req.ContentType = "application/json";
                using (var s = req.GetRequestStream()) s.Write(b, 0, b.Length);
            }
            try
            {
                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    if (lim != null) lim.Update(resp.Headers);
                    using (var r = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd();
                }
            }
            catch (WebException ex)
            {
                var resp = ex.Response as HttpWebResponse;
                if (resp != null)
                {
                    if (lim != null) lim.Update(resp.Headers);
                    if ((int)resp.StatusCode == 429)
                    {
                        int sec; if (!int.TryParse(resp.Headers["Retry-After"], out sec)) sec = 60;
                        if (lim != null) { lim.Block(sec); if (lim != ninja) SaveLimits(); }
                        throw new RateLimitedException(sec);
                    }
                    string msg = "";
                    try { using (var r = new StreamReader(resp.GetResponseStream())) msg = r.ReadToEnd(); } catch { }
                    throw new Exception("HTTP " + (int)resp.StatusCode + " " + msg);
                }
                throw;
            }
        }

        string Cached(string name, string url, double days)
        {
            var p = Path.Combine(cacheDir, name);
            if (File.Exists(p) && (DateTime.Now - File.GetLastWriteTime(p)).TotalDays < days) return File.ReadAllText(p, Encoding.UTF8);
            try { var s = Http("GET", url, null, null); File.WriteAllText(p, s, Encoding.UTF8); return s; }
            catch { if (File.Exists(p)) return File.ReadAllText(p, Encoding.UTF8); throw; }
        }

        public void LoadStatic()
        {
            const string Th = "https://th.pathofexile.com";
            if (Stats == null) Stats = new StatsDb(J.Parse(Cached("stats.json", Site + "/api/trade2/data/stats", 3)), J.Parse(Cached("stats-th.json", Th + "/api/trade2/data/stats", 3)));
            if (Bases == null) Bases = new BaseDb(J.Parse(Cached("items.json", Site + "/api/trade2/data/items", 3)));
            if (Statics == null) Statics = new StaticDb(J.Parse(Cached("static.json", Site + "/api/trade2/data/static", 3)), J.Parse(Cached("static-th.json", Th + "/api/trade2/data/static", 3)));
        }

        public string League
        {
            get
            {
                if (!string.IsNullOrEmpty(Cfg.League)) return Cfg.League;
                if (league != null) return league;
                var j = J.Parse(Cached("leagues.json", Site + "/api/trade2/data/leagues", 0.5));
                foreach (var l in J.A(J.G(j, "result")))
                {
                    var id = J.S(l, "id") ?? "";
                    if (J.S(l, "realm") == "poe2" && id != "Standard" && id != "Hardcore" && !id.StartsWith("HC ") && id.IndexOf("Hardcore", StringComparison.Ordinal) < 0
                        && id.IndexOf("SSF", StringComparison.Ordinal) < 0) { league = id; break; }
                }
                return league ?? "Standard";
            }
        }

        string NinjaUrl(string type) { return "https://poe.ninja/poe2/api/economy/exchange/current/overview?league=" + Uri.EscapeDataString(League) + "&type=" + type; }

        void LoadRates()
        {
            if ((DateTime.Now - ratesAt).TotalMinutes < 30 && exPer.Count > 0) return;
            // poe2scout first (owner 28 Dec), poe.ninja when it is down
            try
            {
                var l1 = Scout.Category(League, "currency"); var e1 = l1.FirstOrDefault(x => x.Id == "exalted");
                if (e1 != null && e1.V > 0)
                {
                    var m1 = l1.Where(x => x.V > 0).ToDictionary(x => x.Id, x => x.V / e1.V);
                    m1["divine"] = 1 / e1.V; m1["exalted"] = 1; exPer = m1; ratesAt = DateTime.Now; return;
                }
            }
            catch (Exception ex) { Log.Write("poe2scout rates: " + ex.Message); }
            var j = J.Parse(Http("GET", NinjaUrl("Currency"), null, ninja));
            // values come in the league's main currency: Divine in a big league, Exalted in Standard (18 Dec)
            var core = J.G(j, "core"); var rates = J.G(core, "rates"); var prim = J.S(core, "primary") ?? "divine";
            Func<string, double> per = c => c == prim ? 1 : J.N(rates, c, 0);    // of c for 1 main
            double pd = per("divine"), exPerDiv = pd > 0 ? per("exalted") / pd : 0, chaosPerDiv = pd > 0 ? per("chaos") / pd : 0, exPerMain = per("exalted");
            if (exPerDiv <= 0 || exPerMain <= 0) throw new Exception("ไม่มีอัตราแลกเงินจาก poe.ninja");
            var m = new Dictionary<string, double>();
            foreach (var l in J.A(J.G(j, "lines")))
            {
                var id = J.S(l, "id"); var v = J.N(l, "primaryValue", 0);
                if (id != null && v > 0) m[id] = v * exPerMain;
            }
            m["divine"] = exPerDiv; m["exalted"] = 1;
            if (chaosPerDiv > 0) m["chaos"] = exPerDiv / chaosPerDiv;
            exPer = m; ratesAt = DateTime.Now;
        }

        double ExValue(string cur) { double v; return exPer.TryGetValue(cur, out v) ? v : 0; }

        static readonly string[] NinjaTypes = { "Currency", "Fragments", "Essences", "Runes", "SoulCores", "Ritual", "Expedition", "Delirium", "Breach", "Abyss", "UncutGems", "Idols", "LineageSupportGems", "Omens" };

        void LoadStackables()
        {
            if (stackables != null && (DateTime.Now - stackAt).TotalMinutes < 30) return;
            var m = new Dictionary<string, object[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in NinjaTypes)
            {
                object j;
                try { j = J.Parse(Http("GET", NinjaUrl(t), null, ninja)); } catch (Exception ex) { Log.Write("ninja " + t + ": " + ex.Message); continue; }
                var names = new Dictionary<string, string>();
                foreach (var i in J.A(J.G(j, "items"))) { var id = J.S(i, "id"); var n = J.S(i, "name"); if (id != null && n != null) names[id] = n; }
                foreach (var l in J.A(J.G(j, "lines")))
                {
                    var id = J.S(l, "id"); string n;
                    if (id == null) continue;
                    var v = new object[] { J.N(l, "primaryValue", 0), J.S(l, "maxVolumeCurrency"), id };
                    if (!m.ContainsKey("#" + id)) m["#" + id] = v;
                    if (names.TryGetValue(id, out n) && !m.ContainsKey(n)) m[n] = v;
                }
            }
            stackables = m; stackAt = DateTime.Now;
        }

        public PriceResult Check(Item it)
        {
            PriceResult cached;
            lock (cache)
                if (cache.TryGetValue(it.Raw, out cached) && (DateTime.Now - cached.At).TotalMinutes < Cfg.CacheMinutes && cached.Error == null) return cached;
            var r = new PriceResult { Item = it };
            try
            {
                LoadRates();
                if (it.IsStackable) Stackable(it, r); else Listings(it, r);
            }
            catch (RateLimitedException ex) { r.Error = "ตลาดให้เช็กถี่เกินไป รออีก " + ex.Seconds + " วิ"; }
            catch (Exception ex) { r.Error = "ดึงราคาไม่ได้"; Log.Write("check " + it.Title + ": " + ex); }
            lock (cache) cache[it.Raw] = r;
            return r;
        }

        void Stackable(Item it, PriceResult r)
        {
            LoadStackables(); LoadStatic();
            object[] s = null;
            var sid = Statics.Id(it.Base);
            if (sid == null || !stackables.TryGetValue("#" + sid, out s)) stackables.TryGetValue(it.Base, out s);
            if (s == null || (double)s[0] <= 0) { r.Error = "ไม่มีราคาใน poe.ninja"; return; }
            double ex = (double)s[0] * ExValue("divine");
            string fast = s[1] as string;
            foreach (var c in Cfg.Currencies)
            {
                var per = ExValue(c.Id); if (per <= 0 || c.Id == (string)s[2]) continue;
                r.Rows.Add(new PriceRow { Cur = c.Id, Short = c.Short, Icon = c.Icon, Amount = ex / per, ValueEx = ex, Fast = c.Id == fast });
            }
            r.Note = it.Stack > 1 ? "ต่อ 1 ชิ้น (กองนี้ " + it.Stack + ")" : "ต่อ 1 ชิ้น";
        }

        static List<object> StatFilters(List<ModLine> mods, int pct)
        {
            var sf = new List<object>();
            foreach (var m in mods)
            {
                var f = J.O("id", m.StatId);
                if (m.Value > 0 && m.Value <= 5 && m.Value == Math.Floor(m.Value)) f["value"] = J.O("min", m.Value);
                else if (m.Value > 0) f["value"] = J.O("min", Math.Floor(m.Value * pct / 100.0));
                else if (m.Value < 0) f["value"] = J.O("max", Math.Ceiling(m.Value * pct / 100.0));
                sf.Add(f);
            }
            return sf;
        }

        // keys (need/popular) must all be there; of the other mods at least othersMin, each rolled >= ModFilterPercent of ours
        object Query(Item it, List<ModLine> keys, List<ModLine> others, int othersMin, string cur)
        {
            var typeFilters = new Dictionary<string, object>();
            var q = J.O("status", J.O("option", Cfg.Status));
            if (it.Rarity == "Unique")
            {
                if (!it.Unidentified && it.Name.Length > 0) q["name"] = it.Name;
                q["type"] = it.Base;
                typeFilters["rarity"] = J.O("option", "unique");
            }
            else
            {
                if (keys.Count + othersMin > 0 && it.Category != null) typeFilters["category"] = J.O("option", it.Category);
                else q["type"] = it.Base;
                if (it.Rarity == "Rare" || it.Rarity == "Magic" || it.Rarity == "Normal") typeFilters["rarity"] = J.O("option", "nonunique");
            }
            var filters = new Dictionary<string, object>();
            if (typeFilters.Count > 0) filters["type_filters"] = J.O("filters", typeFilters);
            if (cur != null) filters["trade_filters"] = J.O("filters", J.O("price", J.O("option", cur)));
            if (it.GemLevel > 0) filters["misc_filters"] = J.O("filters", J.O("gem_level", J.O("min", it.GemLevel)));
            q["filters"] = filters;
            var groups = new List<object>();
            if (keys.Count > 0) groups.Add(J.O("type", "and", "filters", StatFilters(keys, Cfg.ModFilterPercent)));
            if (othersMin > 0) groups.Add(J.O("type", "count", "value", J.O("min", othersMin), "filters", StatFilters(others, Cfg.ModFilterPercent)));
            if (groups.Count > 0) q["stats"] = groups.ToArray();
            return J.O("query", q, "sort", J.O("price", "asc"));
        }

        // ONE search per item (the trade site allows only ~5 searches/10 s, 15/min, 30/5 min per IP and punishes
        // overruns with 1-10 min bans; the first version used 3 searches per item and got banned).
        // The search is sorted by price across all currencies; the cheapest 20 listings are grouped by currency.
        void Listings(Item it, PriceResult r)
        {
            LoadStatic();
            // compare with listings that have (nearly) the same mods: every need/popular mod, plus most of the others.
            // (The first version filtered only on need/popular mods, so a rare without them was priced as "any item of this
            // base" = the cheapest junk, and the owner could not find anything like it at that price. 17 Dec)
            var keys = new List<ModLine>(); var others = new List<ModLine>();
            if (it.Rarity != "Unique")
            {
                keys = it.KeyMods(Cfg.MaxKeyMods).Where(m => m.CanFilter).ToList();
                var seen = new HashSet<string>(keys.Select(m => m.StatId));
                foreach (var m in it.Mods) if (m.CanFilter && seen.Add(m.StatId)) others.Add(m);
            }
            int othersMin = others.Count <= 1 ? others.Count : (int)Math.Ceiling(others.Count * 0.6);
            var url = Site + "/api/trade2/search/poe2/" + Uri.EscapeDataString(League);
            object sj = null; int total = 0;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var body = J.Str(Query(it, keys, others, othersMin, null));
                if (Debug != null) Debug.AppendLine("query: " + body);
                try { sj = J.Parse(Http("POST", url, body, search)); }
                catch (RateLimitedException) { if (attempt == 0) throw; break; }
                total = (int)J.N(sj, "total", 0);
                if (total >= 5 || othersMin == 0) break;
                othersMin--;                                     // too few: allow one more of the other mods to differ (one retry only)
                if (othersMin == 0) others = new List<ModLine>();
            }
            var ids = J.A(J.G(sj, "result")).Select(x => x as string).Where(x => x != null).Take(20).ToList();
            r.Similar = total;
            if (J.S(sj, "id") != null) r.Url = "https://th.pathofexile.com/trade2/search/poe2/" + Uri.EscapeDataString(League) + "/" + J.S(sj, "id");
            if (ids.Count == 0) { r.Error = "ยังไม่มีคนขายของที่ออฟชั่นคล้ายกัน"; return; }

            var listings = new List<object>(); bool limited = false;
            for (int i = 0; i < ids.Count; i += 10)
            {
                try
                {
                    var fj = J.Parse(Http("GET", Site + "/api/trade2/fetch/" + string.Join(",", ids.Skip(i).Take(10)) + "?query=" + J.S(sj, "id") + "&realm=poe2", null, fetch));
                    listings.AddRange(J.A(J.G(fj, "result")));
                }
                catch (RateLimitedException) { if (listings.Count == 0) throw; limited = true; break; }
            }

            foreach (var c in Cfg.Currencies)
            {
                var row = new PriceRow { Cur = c.Id, Short = c.Short, Icon = c.Icon };
                var amounts = new List<double>();
                foreach (var x in listings)
                {
                    var lst = J.G(x, "listing"); var pr = J.G(lst, "price");
                    if (J.S(pr, "currency") != c.Id) continue;
                    var a = J.N(pr, "amount", 0); if (a <= 0) continue;
                    amounts.Add(a);
                    DateTime t;
                    if (DateTime.TryParse(J.S(lst, "indexed"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t)
                        && (DateTime.UtcNow - t).TotalHours < 24) row.Recent++;
                }
                if (amounts.Count == 0) continue;
                amounts.Sort();
                var low = amounts.Take(5).ToList();
                row.Amount = low[low.Count / 2];                 // typical of the cheapest few in this currency
                row.ValueEx = row.Amount * ExValue(c.Id);
                row.Total = amounts.Count;
                // sells fast & often = the currency with the most fresh (< 24 h) listings among the cheapest ones;
                // items nobody buys stay listed and grow old
                row.Score = row.Recent + amounts.Count * 0.01;
                r.Rows.Add(row);
            }
            // the listings themselves, in the site's order (cheapest first across all currencies)
            foreach (var x in listings)
            {
                var lst = J.G(x, "listing"); var pr = J.G(lst, "price");
                var a = J.N(pr, "amount", 0); var cur = J.S(pr, "currency"); if (a <= 0 || cur == null) continue;
                DateTime t; if (!DateTime.TryParse(J.S(lst, "indexed"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out t)) t = DateTime.MinValue;
                r.Cheapest.Add(new Listed { Amount = a, Cur = cur, At = t });
            }
            if (r.Rows.Count == 0 && r.Cheapest.Count == 0) { r.Error = "ของแบบนี้ไม่ได้ตั้งขายเป็น Div/Chaos/Ex"; return; }
            r.Rows = r.Rows.OrderByDescending(x => x.ValueEx).ToList();
            var best = r.Rows.OrderByDescending(x => x.Score).First();
            if (r.Rows.Count > 1 && best.Recent > 0) best.Fast = true;
            var notes = new List<string>();
            if (it.Rarity != "Unique" && keys.Count + othersMin == 0) notes.Add("ราคาฐาน (ไม่มีออฟชั่น)");
            else notes.Add("เทียบกับที่ขายอยู่ " + (total >= 10000 ? "10,000+" : total.ToString("#,0")) + " ชิ้น");
            if (limited) notes.Add("ดูได้แค่ 10 รายการ (ตลาดจำกัดความถี่)");
            if (notes.Count > 0) r.Note = string.Join(" · ", notes);
            if (Debug != null) Debug.AppendLine("total=" + total + " fetched=" + listings.Count);
        }
    }
}
