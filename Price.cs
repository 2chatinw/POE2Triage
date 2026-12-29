// Price compare: a small Vaal Orb floating on screen the whole time POE2Triage runs (design 5, picked 17 Dec).
// Idle = faded; hovered = full + a red power button (asks before closing the program). Click the orb = the price
// strip (design 14 of POE2BuildOverlay: icons in a row, price in Exalted under each, orange dot = dearest);
// its "—" button folds it back into the orb. Drag the orb or the strip's header anywhere; the spot is remembered.
// Prices (28 Dec, owner: poe2scout instead of poe.ninja): api.poe2scout.com, hourly; poe.ninja only for the ~65 things poe2scout does not
// have (Silas' Hunger, 178 Div, is one) and when poe2scout is down. Divine values x the Exalted rate; refreshed when older than
// 30 minutes (at start, on opening the strip) or on ↻. Saved in price.json (slots, position) + cache\price\.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Poe2Triage
{
    class PxItem { public string Id, Name, Img, Cat, Dt, Ty, Src; public double V, Chg = double.NaN, Vol = double.NaN; }   // Vol: traded on poe.ninja, Divine (owner 22 Dec: no trades = 0 Div)   // Dt/Ty: poe.ninja's details id and overview type (for the pair rates)
    class PxPair { public string Cur, Src; public double Rate = double.NaN, Div = double.NaN, Vol; public bool Est; }   // Est: nobody trades this pair, worked out from the middle price   // 1 item = Rate of Cur (= Div Divine) · Vol = traded in Divine (poe.ninja)   // V = Divine · Chg = poe.ninja change over 7 days, %
    class PxSlot { public string Id = ""; public int Q = 1; public string Note; public bool Unsure; }   // Note: why this slot needs the owner (not saved)

    // poe2scout's own API for programs (api.poe2scout.com/swagger). Its data is the game's hourly exchange list, like poe.ninja's; the price of an
    // item is its average over all its pairs (poe.ninja follows one pair), so cheap things can differ several times between the two
    static class Scout
    {
        public const string Name = "poe2scout";
        class Zip : WebClient { protected override WebRequest GetWebRequest(Uri u) { var q = base.GetWebRequest(u); var h = q as HttpWebRequest; if (h != null) { h.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; h.Timeout = 20000; } return q; } }
        public static object Get(string league, string path)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var w = new Zip { Encoding = Encoding.UTF8 })
            {
                w.Headers[HttpRequestHeader.UserAgent] = "POE2Triage/1.0";
                return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(w.DownloadString("https://api.poe2scout.com/poe2/Leagues/" + Uri.EscapeDataString(league) + "/" + path));
            }
        }
        // its category -> the names used here; a new one keeps its own name
        static readonly Dictionary<string, string> Cats = new Dictionary<string, string> { { "currency", "Currency" }, { "fragments", "Fragments" }, { "runes", "Runes" }, { "essences", "Essences" }, { "ultimatum", "SoulCores" }, { "expedition", "Expedition" }, { "ritual", "Ritual" }, { "vaultkeys", "VaultKeys" }, { "breach", "Breach" },
            { "abyss", "AbyssalBones" }, { "uncutgems", "UncutGems" }, { "lineagesupportgems", "LineageSupportGems" }, { "delirium", "Delirium" }, { "incursion", "Incursion" }, { "idol", "Idols" }, { "verisium", "Verisium" }, { "vaal", "Vaal" } };
        static double N(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToDouble(v, CultureInfo.InvariantCulture) : double.NaN; }
        static string S(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }
        // one category, values in Divine. Vol = traded today + yesterday (UTC days), Divine; nothing traded in both = 0 Div (owner 22 Dec: no trades = 0)
        public static List<PxItem> Category(string league, string cat)
        {
            var res = new List<PxItem>(); string cn; if (!Cats.TryGetValue(cat, out cn)) cn = cat;
            for (int pg = 1, pages = 1; pg <= pages && pg <= 10; pg++)
            {
                var j = (Dictionary<string, object>)Get(league, "Currencies/ByCategory?category=" + Uri.EscapeDataString(cat) + "&page=" + pg + "&perPage=250&dataPoints=8&frequencyHours=24&referenceCurrency=divine");
                double pc = N(j, "Pages"); if (!double.IsNaN(pc)) pages = (int)pc;
                foreach (Dictionary<string, object> it in (object[])j["Items"])
                {
                    string id = S(it, "ApiId"); double v = N(it, "CurrentPrice"); if (id == "" || double.IsNaN(v)) continue;
                    object lo; var logs = it.TryGetValue("PriceLogs", out lo) && lo is object[] ? ((object[])lo).Select(x => x as Dictionary<string, object>).ToList() : new List<Dictionary<string, object>>();
                    double q = logs.Take(2).Where(x => x != null).Sum(x => { double n = N(x, "Quantity"); return double.IsNaN(n) ? 0 : n; });
                    var o = new PxItem { Id = id, Name = S(it, "Text"), Img = S(it, "IconUrl"), Cat = cn, Src = "s", Vol = q * v, V = q > 0 ? v : 0 };
                    double old = logs.Count >= 8 ? N(logs[7], "Price") : double.NaN; if (old > 0 && v > 0) o.Chg = (v / old - 1) * 100;   // over 7 days, in Divine
                    res.Add(o);
                }
            }
            // a Divine is always 1 Divine: its own move is the one against Chaos (as poe.ninja shows it)
            var dv = res.FirstOrDefault(x => x.Id == "divine"); var ch = res.FirstOrDefault(x => x.Id == "chaos");
            if (dv != null) dv.Chg = ch != null && !double.IsNaN(ch.Chg) && ch.Chg > -99 ? (1 / (1 + ch.Chg / 100) - 1) * 100 : double.NaN;
            return res;
        }
        // every category at once; null = that one failed
        public static List<PxItem>[] All(string league)
        {
            List<string> cats = null;
            try { cats = ((object[])((Dictionary<string, object>)Get(league, "Items/Categories"))["CurrencyCategories"]).Select(x => S((Dictionary<string, object>)x, "ApiId")).Where(x => x != "").ToList(); }
            catch (Exception ex) { Log.Write("poe2scout categories: " + ex.Message); }
            if (cats == null || cats.Count == 0) cats = Cats.Keys.ToList();
            var ts = cats.Select(c => Task.Run(() => { try { return Category(league, c); } catch (Exception ex) { Log.Write("poe2scout " + c + ": " + ex.Message); return null; } })).ToArray();
            Task.WaitAll(ts); return ts.Select(x => x.Result).ToArray();
        }
        // the last hour's pairs against Divine / Exalted / Chaos: item -> its rates (what was paid / how many were traded)
        public static readonly string[] Money = { "divine", "exalted", "chaos" };
        public static Dictionary<string, List<PxPair>> Pairs(string league, double ex, double chaos)
        {
            var m = new Dictionary<string, List<PxPair>>();
            foreach (Dictionary<string, object> p in (object[])Get(league, "SnapshotPairs"))
            {
                string a = S((Dictionary<string, object>)p["CurrencyOne"], "ApiId"), b = S((Dictionary<string, object>)p["CurrencyTwo"], "ApiId");
                double qa = N((Dictionary<string, object>)p["CurrencyOneData"], "VolumeTraded"), qb = N((Dictionary<string, object>)p["CurrencyTwoData"], "VolumeTraded");
                if (!(qa > 0) || !(qb > 0)) continue;
                Add(m, a, b, qb / qa, qb, ex, chaos); Add(m, b, a, qa / qb, qa, ex, chaos);
            }
            return m;
        }
        static void Add(Dictionary<string, List<PxPair>> m, string item, string cur, double rate, double paid, double ex, double chaos)
        {
            if (!Money.Contains(cur)) return;
            double per = cur == "divine" ? 1 : cur == "exalted" ? ex : chaos;   // of cur for 1 Divine
            List<PxPair> l; if (!m.TryGetValue(item, out l)) m[item] = l = new List<PxPair>();
            l.Add(new PxPair { Cur = cur, Rate = rate, Src = "s", Div = per > 0 ? rate / per : double.NaN, Vol = per > 0 ? paid / per : 0 });
        }
    }

    class PriceData
    {
        public static string SrcName(PxItem it) { return it != null && it.Src == "s" ? Scout.Name : "poe.ninja"; }
        public static readonly string[] Types = { "Currency", "UncutGems", "LineageSupportGems", "Runes", "Essences", "SoulCores", "Fragments", "Ritual", "Delirium", "Expedition", "Idols", "Verisium", "Forgemarks", "Omens", "LiquidEmotions", "BreachCatalyst", "AbyssalBones", "Talismans" };
        public Dictionary<string, PxItem> Items = new Dictionary<string, PxItem>();
        public double Ex; public DateTime At = DateTime.MinValue;
        public bool Busy, Err;
        // the league (18 Dec): Pick = the owner's choice, "" = the current one from poe.ninja's list (a new league is picked up by itself)
        public string Pick = "", Auto, PricesLeague;
        public List<string> Leagues = new List<string>();
        public string League { get { return !string.IsNullOrEmpty(Pick) ? Pick : Auto ?? "Conquerors of Wraeclast"; } }
        string LeagueFile { get { return System.IO.Path.Combine(dir, "leagues.json"); } }
        // poe.ninja's league list, kept 6 hours: the newest non-hardcore league with prices = Auto
        public void LoadLeagues(bool fetch)
        {
            try
            {
                var f = LeagueFile; string t = File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8) : null;
                if (fetch && (t == null || (DateTime.Now - File.GetLastWriteTime(f)).TotalHours > 6))
                {
                    try { using (var w = Web()) { var n = w.DownloadString("https://poe.ninja/poe2/api/data/index-state"); if (n.Contains("economyLeagues")) { t = n; File.WriteAllText(f, n, new UTF8Encoding(false)); } } }
                    catch (Exception ex) { Log.Write("leagues: " + ex.Message); }
                }
                if (t == null) return;
                var j = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(t);
                var all = new List<string>(); string auto = null;
                foreach (Dictionary<string, object> l in (object[])j["economyLeagues"])
                {
                    object v; bool hc = l.TryGetValue("hardcore", out v) && v is bool && (bool)v, idx = l.TryGetValue("indexed", out v) && v is bool && (bool)v, priv = l.TryGetValue("isPrivate", out v) && v is bool && (bool)v;
                    var name = S(l, "name"); if (string.IsNullOrEmpty(name) || priv || !idx) continue;
                    all.Add(name);
                    if (auto == null && !hc && name != "Standard") auto = name;
                }
                if (all.Count > 0) Leagues = all;
                if (auto != null) Auto = auto;
            }
            catch (Exception ex) { Log.Write("leagues read: " + ex.Message); }
        }
        readonly string dir, imgDir;
        public Dictionary<string, string> ThNames = new Dictionary<string, string>();   // English -> Thai (data\names-th.json, from poe2db)
        public string Th(PxItem it) { string t; return it != null && ThNames.TryGetValue(it.Name, out t) && t != it.Name ? t : null; }
        public PriceData(string root)
        {
            try
            {
                var f = System.IO.Path.Combine(root, "data", "names-th.json");
                if (File.Exists(f)) foreach (var kv in (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(f, Encoding.UTF8))) ThNames[kv.Key] = Convert.ToString(kv.Value);
            }
            catch (Exception ex) { Log.Write("thai names: " + ex.Message); }
            dir = System.IO.Path.Combine(root, "cache", "price"); imgDir = System.IO.Path.Combine(dir, "img");
            try { Directory.CreateDirectory(imgDir); } catch { }
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        }

        public void Load()
        {
            try
            {
                var f = System.IO.Path.Combine(dir, "prices.json"); if (!File.Exists(f)) return;
                var j = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(f, Encoding.UTF8));
                var m = new Dictionary<string, PxItem>();
                foreach (Dictionary<string, object> it in (object[])j["items"])
                {
                    var x = new PxItem { Id = S(it, "id"), Name = S(it, "name"), Img = S(it, "img"), Cat = S(it, "cat"), Dt = S(it, "dt"), Ty = S(it, "ty"), Src = S(it, "src"), V = Convert.ToDouble(it["v"], CultureInfo.InvariantCulture) };
                    object cg; if (it.TryGetValue("chg", out cg) && cg != null) x.Chg = Convert.ToDouble(cg, CultureInfo.InvariantCulture);
                    object vo; if (it.TryGetValue("vol", out vo) && vo != null) x.Vol = Convert.ToDouble(vo, CultureInfo.InvariantCulture);
                    m[x.Id] = x;
                }
                Items = m; Ex = Convert.ToDouble(j["ex"], CultureInfo.InvariantCulture); PricesLeague = S(j, "league");
                object cj; if (j.TryGetValue("chaos", out cj) && cj != null) Chaos = Convert.ToDouble(cj, CultureInfo.InvariantCulture);
                LoadLeagues(false);
                DateTime at; if (DateTime.TryParseExact(S(j, "at"), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) At = at;
            }
            catch (Exception ex) { Log.Write("price load: " + ex.Message); }
        }
        // ---------- prices read off the game's ค้าเงินตรา window (17 Dec): beat poe.ninja for 3 hours (ninja is 1-2 h behind) ----------
        public class GameRate { public double V; public DateTime At; public string Rate, Have, W, H; }   // W, H: the ids of the scan's want / have sides ("L : R" = L of W for R of H)
        public Dictionary<string, GameRate> Game = new Dictionary<string, GameRate>();
        public const double GameHours = 3;
        public GameRate GameOf(PxItem it) { GameRate g; return it != null && Game.TryGetValue(it.Id, out g) && (DateTime.Now - g.At).TotalHours < GameHours ? g : null; }
        public double Val(PxItem it) { var g = GameOf(it); return g != null ? g.V : it.V; }   // Divine
        public string GameFile { get { return System.IO.Path.Combine(dir, "game.json"); } }
        public void LoadGame()
        {
            try
            {
                if (!File.Exists(GameFile)) return;
                foreach (var kv in (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(GameFile, Encoding.UTF8)))
                {
                    var d = (Dictionary<string, object>)kv.Value; DateTime at;
                    if (!DateTime.TryParseExact(S(d, "at"), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) continue;
                    Game[kv.Key] = new GameRate { V = Convert.ToDouble(d["v"], CultureInfo.InvariantCulture), At = at, Rate = S(d, "rate"), Have = S(d, "have"), W = S(d, "w"), H = S(d, "h") };
                }
            }
            catch (Exception ex) { Log.Write("game rates: " + ex.Message); }
        }
        public void SaveGame()
        {
            try
            {
                var o = Game.Where(kv => (DateTime.Now - kv.Value.At).TotalHours < 24).ToDictionary(kv => kv.Key, kv => (object)new Dictionary<string, object> {
                    { "v", kv.Value.V }, { "at", kv.Value.At.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) }, { "rate", kv.Value.Rate }, { "have", kv.Value.Have }, { "w", kv.Value.W }, { "h", kv.Value.H } });
                File.WriteAllText(GameFile, new JavaScriptSerializer().Serialize(o), new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Write("game rates save: " + ex.Message); }
        }
        // a name read off the screen (Thai or English) -> the item, by whole-name edits (≤ 30 % of the name)
        public PxItem Find(string read) { double d; return Find(read, out d); }
        public PxItem Find(string read, out double bd)
        {
            bd = 1;
            if (string.IsNullOrEmpty(read)) return null;
            // Thai names are often English + a Thai word ("Jeweller's Orb ชั้นสูง"): compare the English letters too, not the Thai alone
            // (18 Dec: "ชั้นสูง" alone matched Greater Regal Orb first)
            string rt = Mix(read), re = new string(read.ToLowerInvariant().Where(char.IsLetter).Where(c => c < 128).ToArray());
            PxItem best = null; bool readThai = Tess.Norm(read).Length > 0;
            foreach (var it in Items.Values)
            {
                string th = Th(it);
                // a read with a Thai word only matches names with one, and the other way round ("Exalted Orb ชั้นสูง" is not Exalted Orb)
                if (th != null && rt.Length >= 3 && (Tess.Norm(th).Length > 0) == readThai) { string n = Mix(th); if (n.Length > 0) { double d = (double)Tess.Lev(rt, n) / n.Length; if (d < bd) { bd = d; best = it; } } }
                if (!readThai && re.Length >= 3) { string n = new string(it.Name.ToLowerInvariant().Where(char.IsLetter).ToArray()); if (n.Length > 0) { double d = (double)Tess.Lev(re, n) / n.Length; if (d < bd) { bd = d; best = it; } } }
            }
            return bd <= 0.3 ? best : null;
        }
        // a name read with Thai on first, then the English-only read of the same box
        // the closer of the two reads wins (18 Dec: the Thai read of "Orb of Transmutation" had Thai junk and matched "เศษ Transmutation")
        public PxItem Find(string read, string readEn)
        {
            double a, b; var x = Find(read, out a); var y = Find(readEn, out b);
            if (x != null || y != null) return x == null ? y : y == null ? x : (b < a ? y : x);
            return FindParts(read, readEn);
        }
        // a name off the ค้าเงินตรา page: with a II / III mark on its icon only the Greater / Perfect ones count
        public PxItem Match(ExchRead x, bool want)
        {
            int tier = want ? x.WantTier : x.HaveTier; string read = want ? x.Want : x.Have, en = want ? x.WantEn : x.HaveEn;
            if (tier < 2) return Find(read, en);
            string pre = tier == 2 ? "Greater " : "Perfect ";
            string txt = new string(((en ?? "") + " " + (read ?? "")).ToLowerInvariant().Where(c => c >= 'a' && c <= 'z').ToArray());
            var words = System.Text.RegularExpressions.Regex.Split(((en ?? "") + " " + (read ?? "")).ToLowerInvariant(), "[^a-z]+").Where(w => w.Length >= 6).ToList();
            PxItem best = null; double bd = 1; int bl = 0;
            foreach (var it in Items.Values)
            {
                if (!it.Name.StartsWith(pre, StringComparison.Ordinal)) continue;
                string b = new string(it.Name.Substring(pre.Length).ToLowerInvariant().Where(c => c >= 'a' && c <= 'z').ToArray());
                if (b.Length < 3) continue;
                double d = (double)Inside(b, txt) / b.Length;
                // or a long word of the read inside the name ("lransmutation" when "Orb of" came out as junk)
                foreach (var w in words) d = Math.Min(d, (double)Inside(w, b) / w.Length);
                if (d < bd || (d == bd && b.Length > bl)) { bd = d; best = it; bl = b.Length; }
            }
            return bd <= 0.2 ? best : null;
        }
        // the English part is sure but its grade word came out as junk ("Jeweller's Orb [snd"): the grades cost very different
        // amounts, so the one whose poe.ninja price is near the price just read wins — only when no other grade is near (18 Dec)
        public PxItem MatchByPrice(ExchRead x, PxItem have)
        {
            if (have == null || x.L <= 0 || x.R <= 0) return null;
            double v = x.R / x.L * have.V;
            string lr = new string(((x.WantEn ?? "") + " " + (x.Want ?? "")).ToLowerInvariant().Where(c => c >= 'a' && c <= 'z').ToArray());
            if (lr.Length < 5) return null;
            var cands = new List<KeyValuePair<int, PxItem>>();
            foreach (var it in Items.Values)
            {
                string th = Th(it) ?? it.Name;
                string lt = new string(th.ToLowerInvariant().Where(c => c >= 'a' && c <= 'z').ToArray());
                if (lt.Length >= 5 && it.V > 0 && Inside(lt, lr) <= lt.Length * 0.15) cands.Add(new KeyValuePair<int, PxItem>(lt.Length, it));
            }
            if (cands.Count == 0) return null;
            int top = cands.Max(c => c.Key);   // the longest English name read (all grades share it)
            var near = cands.Where(c => c.Key == top).Select(c => new { it = c.Value, d = Math.Abs(Math.Log(v / c.Value.V)) }).OrderBy(c => c.d).ToList();
            if (near[0].d > Math.Log(2.5)) return null;
            if (near.Count > 1 && near[1].d <= Math.Log(2.5)) return null;
            return near[0].it;
        }
        // last try: the English words from the English read (junk around them allowed) + the tier word from the Thai read
        // (18 Dec, Regal Orb ชั้นสูง: Thai read "ฟิลธุล|! 0ชั้นสูง", English read "Regal Orb guao")
        PxItem FindParts(string read, string readEn)
        {
            string lr = new string((readEn ?? "").ToLowerInvariant().Where(c => c >= 'a' && c <= 'z').ToArray()), tr = Tess.Norm(read);
            if (lr.Length < 3) return null;
            string tier = "";
            foreach (var w in new[] { "ชั้นสูง", "ไร้ที่ติ", "ชั้นต่ำ" }.Select(Tess.Norm))
                if (tr.Length >= w.Length && Tess.Lev(tr.Substring(tr.Length - w.Length), w) <= 1) tier = w;
            string shard = Tess.Norm("เศษ"); if (tr.Length >= 3 && Tess.Lev(tr.Substring(0, 3), shard) <= 1) tier = shard + tier;
            PxItem best = null; double bd = 1; int bl = 0;
            foreach (var it in Items.Values)
            {
                string th = Th(it); if (th == null) continue;
                string lt = new string(th.ToLowerInvariant().Where(c => c >= 'a' && c <= 'z').ToArray());
                if (lt.Length < 3 || Tess.Norm(th) != tier) continue;
                double d = (double)Inside(lt, lr) / lt.Length;
                if (d < bd || (d == bd && lt.Length > bl)) { bd = d; best = it; bl = lt.Length; }
            }
            return bd <= 0.15 ? best : null;
        }
        // edits to find p anywhere inside t (letters before and after it are free)
        static int Inside(string p, string t)
        {
            var prev = new int[t.Length + 1]; var cur = new int[t.Length + 1];
            for (int i = 1; i <= p.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= t.Length; j++) cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + (p[i - 1] == t[j - 1] ? 0 : 1));
                var k = prev; prev = cur; cur = k;
            }
            return prev.Min();
        }
        static string Mix(string s) { return new string((s ?? "").ToLowerInvariant().Where(c => c >= 'a' && c <= 'z').ToArray()) + Tess.Norm(s); }
        static string S(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, CultureInfo.InvariantCulture) : ""; }

        // things poe.ninja does not list (nobody trades them, e.g. Vision Rune): name + picture from the official trade site's list,
        // so a read set still shows them (17 Dec) · cache\price\static.json, fetched again after 7 days
        public Dictionary<string, PxItem> Extra = new Dictionary<string, PxItem>();
        public PxItem Any(string id) { PxItem it; return string.IsNullOrEmpty(id) ? null : Items.TryGetValue(id, out it) ? it : Extra.TryGetValue(id, out it) ? it : null; }
        // a copied item -> what Ange's currency exchange trades it as, by its exact name (Thai or English); null = gear and everything else (24 Dec)
        // qty = the pile's size ("…: 7/20"). Rare / Magic / Unique things are never looked up: they keep the MOD score.
        static readonly System.Text.RegularExpressions.Regex GearRarity = new System.Text.RegularExpressions.Regex("unique|rare|magic|ยูนิค|ยูนีค|แรร์|เมจิก", System.Text.RegularExpressions.RegexOptions.IgnoreCase),
            PileRe = new System.Text.RegularExpressions.Regex(@"^[^(]*:\s*([\d,.]+)\s*/\s*[\d,.]+\s*$");
        static string Key(string s) { return new string((s ?? "").Replace("\u0E4D\u0E32", "\u0E33").Where(c => !char.IsWhiteSpace(c) && c != '\uFEFF').ToArray()).ToLowerInvariant(); }
        public PxItem FromCopy(string text, out int qty)
        {
            qty = 1;
            var secs = System.Text.RegularExpressions.Regex.Split((text ?? "").Replace("\r", ""), @"\n-{4,}[ \t]*(?:\n|$)");
            var head = secs[0].Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            int ri = head.FindIndex(l => l.StartsWith("Rarity:", StringComparison.Ordinal) || l.StartsWith("ความหายาก:", StringComparison.Ordinal));
            if (ri < 0 || ri + 1 >= head.Count || GearRarity.IsMatch(head[ri].Substring(head[ri].IndexOf(':') + 1))) return null;
            string name = Key(head[head.Count - 1]);
            PxItem hit = null;
            foreach (var set in new[] { Items, Extra })
            {
                hit = set.Values.FirstOrDefault(it => it.Cat != "Waystones" && (Key(it.Name) == name || Key(Th(it)) == name));
                if (hit != null) break;
            }
            if (hit != null && secs.Length > 1)
                foreach (var l in secs[1].Split('\n'))
                {
                    var m = PileRe.Match(l.Trim()); int n;
                    if (m.Success && int.TryParse(m.Groups[1].Value.Replace(",", "").Replace(".", ""), out n) && n > 0) { qty = n; break; }
                }
            return hit;
        }
        public void LoadExtra(bool fetch)
        {
            var f = System.IO.Path.Combine(dir, "static.json");
            try
            {
                if (fetch && (!File.Exists(f) || (DateTime.Now - File.GetLastWriteTime(f)).TotalDays > 7))
                    using (var w = Web()) { var t = w.DownloadString("https://www.pathofexile.com/api/trade2/data/static"); if (t.Contains("\"result\"")) File.WriteAllText(f, t, new UTF8Encoding(false)); }
                if (!File.Exists(f)) return;
                var m = new Dictionary<string, PxItem>();
                var j = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(f, Encoding.UTF8));
                foreach (Dictionary<string, object> g in (object[])j["result"])
                    foreach (Dictionary<string, object> e in (object[])g["entries"])
                    {
                        string id = S(e, "id"), img = S(e, "image"), name = S(e, "text");
                        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(img) || string.IsNullOrEmpty(name)) continue;
                        m[id] = new PxItem { Id = id, Name = name, Cat = S(g, "label") ?? S(g, "id"), Img = img.StartsWith("http") ? img : "https://web.poecdn.com" + img, V = double.NaN };
                    }
                Extra = m;
            }
            catch (Exception ex) { Log.Write("trade static: " + ex.Message); }
        }
        static WebClient Web() { var w = new WebClient { Encoding = Encoding.UTF8 }; w.Headers[HttpRequestHeader.UserAgent] = "POE2Triage/1.0"; return w; }

        // fetch every category off the UI thread; done() runs back on the UI thread
        public void Refresh(Dispatcher ui, Action done)
        {
            if (Busy) return;
            Busy = true; Err = false;
            Task.Run(() =>
            {
                LoadLeagues(true); var league = League;
                var items = new Dictionary<string, PxItem>(); double ex = 0, chaos = 0; bool err = false;
                var tasks = Types.Select(t => Task.Run(() =>
                {
                    try { using (var w = Web()) return w.DownloadString("https://poe.ninja/poe2/api/economy/exchange/current/overview?league=" + Uri.EscapeDataString(league) + "&type=" + t); }
                    catch { return null; }
                })).ToArray();
                var scout = Task.Run(() => Scout.All(league)); var before = PricesLeague == league ? Items : null;
                Task.WaitAll(tasks);
                for (int ti = 0; ti < tasks.Length; ti++)
                {
                    var tk = tasks[ti]; string type = Types[ti];
                    if (tk.Result == null)
                    {
                        err = true;   // what only poe.ninja has keeps its last price instead of turning into 0
                        if (before != null) foreach (var o in before.Values.Where(o => o.Ty == type && !items.ContainsKey(o.Id))) items[o.Id] = o;
                        continue;
                    }
                    try
                    {
                        var r = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(tk.Result);
                        var v = new Dictionary<string, double>(); var chg = new Dictionary<string, double>(); var vol = new Dictionary<string, double>();
                        // values come in the league's main currency: Divine in a big league, Exalted in Standard (18 Dec) -> always Divine here
                        double toDiv = 1; string prim = "divine"; Dictionary<string, object> rts = null;
                        object co0; if (r.TryGetValue("core", out co0) && co0 is Dictionary<string, object>)
                        {
                            var cd = (Dictionary<string, object>)co0; prim = S(cd, "primary") ?? "divine"; object rr0; if (cd.TryGetValue("rates", out rr0)) rts = rr0 as Dictionary<string, object>;
                            if (prim != "divine" && rts != null && rts.ContainsKey("divine")) toDiv = Convert.ToDouble(rts["divine"], CultureInfo.InvariantCulture);
                        }
                        foreach (Dictionary<string, object> l in (object[])r["lines"])
                        {
                            object pv; if (l.TryGetValue("primaryValue", out pv) && pv != null) v[S(l, "id")] = Convert.ToDouble(pv, CultureInfo.InvariantCulture) * toDiv;
                            object vp; vol[S(l, "id")] = l.TryGetValue("volumePrimaryValue", out vp) && vp != null ? Convert.ToDouble(vp, CultureInfo.InvariantCulture) * toDiv : 0;
                            object sp, tc; if (l.TryGetValue("sparkline", out sp) && sp is Dictionary<string, object> && ((Dictionary<string, object>)sp).TryGetValue("totalChange", out tc) && tc != null)
                                chg[S(l, "id")] = Convert.ToDouble(tc, CultureInfo.InvariantCulture);
                        }
                        foreach (Dictionary<string, object> it in (object[])r["items"])
                        {
                            var id = S(it, "id"); double val;
                            // no trades (no volume) = 0 Div (owner 22 Dec), whatever price the line still carries
                            double vl = double.NaN;
                            if (v.TryGetValue(id, out val) && !items.ContainsKey(id)) { if (vol.TryGetValue(id, out vl) && !(vl > 0)) val = 0; items[id] = new PxItem { Id = id, Name = S(it, "name"), Img = S(it, "image"), Cat = S(it, "category"), Dt = S(it, "detailsId"), Ty = type, Src = "n", V = val, Vol = vl }; double c; if (chg.TryGetValue(id, out c)) items[id].Chg = c; }
                        }
                        if (rts != null)
                        {
                            Func<string, double> per = c => c == prim ? 1 : rts.ContainsKey(c) ? Convert.ToDouble(rts[c], CultureInfo.InvariantCulture) : 0;   // of c for 1 main
                            double pd = per("divine"), pe = per("exalted"), pc = per("chaos");
                            if (pd > 0 && pe > 0) ex = pe / pd;          // Exalted for 1 Divine
                            if (pd > 0 && pc > 0) chaos = pc / pd;       // Chaos for 1 Divine
                        }
                    }
                    catch { err = true; }
                }
                // poe2scout over it: its price, move and volume win; poe.ninja's ids for the pair page stay
                int ns = 0;
                foreach (var part in scout.Result)
                {
                    if (part == null) { err = true; continue; }
                    foreach (var s in part)
                    {
                        PxItem o; if (items.TryGetValue(s.Id, out o)) { s.Name = o.Name; s.Cat = o.Cat; s.Dt = o.Dt; s.Ty = o.Ty; if (!string.IsNullOrEmpty(o.Img)) s.Img = o.Img; }
                        items[s.Id] = s; ns++;
                    }
                    var e1 = part.FirstOrDefault(x => x.Id == "exalted"); var c1 = part.FirstOrDefault(x => x.Id == "chaos");
                    if (e1 != null && e1.V > 0) ex = 1 / e1.V; if (c1 != null && c1.V > 0) chaos = 1 / c1.V;
                }
                ui.BeginInvoke(new Action(() =>
                {
                    Busy = false; Err = err;
                    if (items.Count > 0 && ex > 0)
                    {
                        Items = items; Ex = ex; if (chaos > 0) Chaos = chaos; At = DateTime.Now; PricesLeague = league; lock (pairs) { pairs.Clear(); scoutPairs = null; }
                        try
                        {
                            var o = new Dictionary<string, object> { { "at", At.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) }, { "league", league }, { "ex", Ex }, { "chaos", Chaos },
                                { "items", items.Values.Select(x => new Dictionary<string, object> { { "id", x.Id }, { "name", x.Name }, { "img", x.Img }, { "cat", x.Cat }, { "dt", x.Dt }, { "ty", x.Ty }, { "src", x.Src }, { "v", x.V }, { "chg", double.IsNaN(x.Chg) ? null : (object)x.Chg }, { "vol", double.IsNaN(x.Vol) ? null : (object)x.Vol } }).ToArray() } };
                            File.WriteAllText(System.IO.Path.Combine(dir, "prices.json"), new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(o), new UTF8Encoding(false));
                        }
                        catch { }
                    }
                    else Err = true;
                    Log.Write("price refresh: " + items.Count + " items (" + ns + " from poe2scout), 1 div = " + ex + " ex" + (err ? " (some failed)" : ""));
                    done();
                }));
            });
        }

        // ---------- Best Selling Rate (owner 18 Dec): what 1 item fetches against Divine / Exalted / Chaos ----------
        // poe2scout's last hour (28 Dec); a pair nobody traded in that hour comes from poe.ninja (its day so far); each pair has its own rate (cheap items fetch more as Divine, 18 Dec)
        public double Chaos;   // Chaos for 1 Divine
        readonly Dictionary<string, KeyValuePair<DateTime, List<PxPair>>> pairs = new Dictionary<string, KeyValuePair<DateTime, List<PxPair>>>();
        Dictionary<string, List<PxPair>> scoutPairs; DateTime scoutPairsAt; string scoutPairsLeague; readonly object scoutLock = new object();
        List<PxPair> FromScout(string id, string league, double ex, double ch)
        {
            lock (scoutLock)
            {
                var m = scoutPairs;
                if (m == null || scoutPairsLeague != league || (DateTime.Now - scoutPairsAt).TotalMinutes >= 30)
                {
                    try { m = Scout.Pairs(league, ex, ch); scoutPairs = m; scoutPairsAt = DateTime.Now; scoutPairsLeague = league; }
                    catch (Exception e) { Log.Write("poe2scout pairs: " + e.Message); return new List<PxPair>(); }
                }
                List<PxPair> l; return m.TryGetValue(id, out l) ? l.ToList() : new List<PxPair>();
            }
        }
        public List<PxPair> PairsNow(PxItem it)
        {
            KeyValuePair<DateTime, List<PxPair>> c;
            lock (pairs) return it != null && pairs.TryGetValue(it.Id, out c) && (DateTime.Now - c.Key).TotalMinutes < 30 ? c.Value : null;
        }
        public void Pairs(PxItem it, Dispatcher ui, Action<List<PxPair>> done)
        {
            var have = PairsNow(it); if (have != null) { done(have); return; }
            if (it == null) { done(null); return; }
            string league = League; double ex = Ex, ch = Chaos;
            Task.Run(() =>
            {
                List<PxPair> res = FromScout(it.Id, league, ex, ch); int have0 = res.Count;
                bool more = !string.IsNullOrEmpty(it.Dt) && !string.IsNullOrEmpty(it.Ty) && Scout.Money.Any(m => m != it.Id && res.All(x => x.Cur != m));
                if (!more) lock (pairs) pairs[it.Id] = new KeyValuePair<DateTime, List<PxPair>>(DateTime.Now, res);
                else try
                {
                    string t; using (var w = Web()) t = w.DownloadString("https://poe.ninja/poe2/api/economy/exchange/current/details?league=" + Uri.EscapeDataString(league) + "&type=" + Uri.EscapeDataString(it.Ty) + "&id=" + Uri.EscapeDataString(it.Dt));
                    var j = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(t);
                    // the league's main currency (Divine, or Exalted in Standard): the traded amount comes in it
                    string prim = "divine"; double primDiv = 1;
                    object co; if (j.TryGetValue("core", out co) && co is Dictionary<string, object>)
                    {
                        var cd = (Dictionary<string, object>)co; prim = S(cd, "primary") ?? "divine";
                        object rr; if (prim != "divine" && cd.TryGetValue("rates", out rr) && rr is Dictionary<string, object> && ((Dictionary<string, object>)rr).ContainsKey("divine"))
                            primDiv = Convert.ToDouble(((Dictionary<string, object>)rr)["divine"], CultureInfo.InvariantCulture);
                    }
                    object ps; if (j.TryGetValue("pairs", out ps) && ps is object[])
                        foreach (var po in (object[])ps)
                        {
                            var pd = po as Dictionary<string, object>; if (pd == null) continue;
                            var x = new PxPair { Cur = S(pd, "id"), Src = "n" }; if (res.Any(y => y.Cur == x.Cur)) continue;
                            object rv; if (pd.TryGetValue("rate", out rv) && rv != null) x.Rate = Convert.ToDouble(rv, CultureInfo.InvariantCulture);
                            object vv; if (pd.TryGetValue("volumePrimaryValue", out vv) && vv != null) x.Vol = Convert.ToDouble(vv, CultureInfo.InvariantCulture) * primDiv;
                            double per = x.Cur == "divine" ? 1 : x.Cur == "exalted" ? ex : x.Cur == "chaos" ? ch : 0;   // of Cur for 1 Divine
                            if (!double.IsNaN(x.Rate) && x.Rate > 0 && per > 0) x.Div = x.Rate / per;
                            res.Add(x);
                        }
                    lock (pairs) pairs[it.Id] = new KeyValuePair<DateTime, List<PxPair>>(DateTime.Now, res);
                }
                catch (Exception ex2) { Log.Write("pairs " + it.Id + ": " + ex2.Message); if (have0 == 0) res = null; else lock (pairs) pairs[it.Id] = new KeyValuePair<DateTime, List<PxPair>>(DateTime.Now, res); }   // kept, or the page asks again and again
                ui.BeginInvoke(new Action(() => done(res)));
            });
        }

        // the game's II / III mark on the higher grades that share their base orb's picture (owner 18 Dec: "like in the game")
        static readonly string[] TierBases = { "Orb of Augmentation", "Orb of Transmutation", "Regal Orb", "Exalted Orb", "Chaos Orb" };
        public static UIElement TierMark(PxItem it, double size)
        {
            if (it == null || it.Name == null) return null;
            int n = it.Name.StartsWith("Greater ", StringComparison.Ordinal) ? 2 : it.Name.StartsWith("Perfect ", StringComparison.Ordinal) ? 3 : 0;
            if (n == 0 || !TierBases.Contains(it.Name.Substring(8))) return null;
            double h = Math.Round(size * 0.3), w = Math.Max(1.5, Math.Round(size * 0.055 * 2) / 2);
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, size * 0.04, size * 0.04), IsHitTestVisible = false };
            sp.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 2, ShadowDepth = 0, Opacity = 1, Color = Colors.Black };
            for (int i = 0; i < n; i++) sp.Children.Add(new Rectangle { Width = w, Height = h, Fill = Brushes.White, Margin = new Thickness(i == 0 ? 0 : w * 0.8, 0, 0, 0) });
            return sp;
        }

        // item pictures are fetched only when shown, kept in cache\price\img
        readonly Dictionary<string, BitmapSource> bmps = new Dictionary<string, BitmapSource>();
        readonly Dictionary<string, List<Image>> waiting = new Dictionary<string, List<Image>>();
        public Image Img(PxItem it, double size, Dispatcher ui)
        {
            var im = new Image { Width = size, Height = size };
            RenderOptions.SetBitmapScalingMode(im, BitmapScalingMode.HighQuality);
            if (it == null || string.IsNullOrEmpty(it.Img)) return im;
            var url = it.Img;
            var f = System.IO.Path.Combine(imgDir, string.Join("_", System.Text.RegularExpressions.Regex.Replace(url, "^https?://[^/]+/", "").Split(System.IO.Path.GetInvalidFileNameChars())));
            if (File.Exists(f)) { im.Source = Bmp(f); return im; }
            List<Image> w;
            if (waiting.TryGetValue(f, out w)) { w.Add(im); return im; }
            waiting[f] = new List<Image> { im };
            Task.Run(() =>
            {
                try { using (var c = Web()) File.WriteAllBytes(f, c.DownloadData(url)); } catch { }
                ui.BeginInvoke(new Action(() =>
                {
                    List<Image> ws; if (!waiting.TryGetValue(f, out ws)) return; waiting.Remove(f);
                    if (!File.Exists(f)) return;
                    var b = Bmp(f); foreach (var x in ws) x.Source = b;
                }));
            });
            return im;
        }
        BitmapSource Bmp(string f)
        {
            BitmapSource b;
            if (bmps.TryGetValue(f, out b)) return b;
            try { var bi = new BitmapImage(); bi.BeginInit(); bi.UriSource = new Uri(f); bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); bi.Freeze(); b = bi; }
            catch { b = null; }
            bmps[f] = b; return b;
        }

        // prices in Divine (owner 18 Dec: Divine is the unit everywhere): small amounts keep 2 significant digits (0.0039)
        public static string Div(double x)
        {
            if (x <= 0) return "0";
            if (x >= 1) return Fmt(x);
            int d = Math.Min(6, (int)Math.Ceiling(-Math.Log10(x)) + 1);
            return Math.Round(x, d).ToString("0." + new string('#', d), CultureInfo.InvariantCulture);
        }
        public static string Fmt(double x)
        {
            var c = CultureInfo.InvariantCulture;
            if (x >= 10000) return (x / 1000).ToString("0.#", c) + "k";
            if (x >= 100) return x.ToString("0", c);
            if (x >= 10) return x.ToString("0.#", c);
            if (x >= 1) return x.ToString("0.##", c);
            return x.ToString("0.###", c);
        }
    }

    partial class Floater : Window   // the orb, its menu and the Elemental Calculator: OrbMenu.cs
    {
        const double Orb = 44;
        readonly PriceData px;
        readonly string stateFile;
        readonly Action quit;
        List<PxSlot> slots = new List<PxSlot>();
        double ox = double.NaN, oy = double.NaN;   // the orb's top-left (DIPs)
        bool open, up;                             // strip shown; strip grows upward from the orb
        List<PxSlot> saved; string setTitle;
        readonly HashSet<string> favs = new HashSet<string>();   // the pick list's stars (owner 18 Dec)
        // the pages (owner 18 Dec): click the title -> 3 buttons
        static readonly string[] PageNames = { "Best Exchange Rate", "Best Selling Rate", "Simplifying Ratios", "Currency Rankings", "Low Trading Volume" };   // Low Trading Volume: owner 22 Dec, 5th   // Simplifying Ratios: owner 19 Dec, 3rd
        int page; string sellId; StackPanel sellBox, rankBox, ratioBox; bool sellCheap;
        string ratioWant = "divine", ratioHave = "exalted"; int ratioN = 1, ratioM = 1; bool ratioFromHave; int unit; public Action ScanExchange;   // ratioFromHave: the owner typed the right box last (22 Dec) public Action ScanExchange;   // Simplifying Ratios (owner 19 Dec: 1ก Divine, 2ก Exalted)   // sellCheap: the selling table cheapest first (owner 18 Dec menu)      // a set filled in from the game (ชุดรูปอักขระ): the owner's own list waits in saved
        IntPtr hwnd, prevFg;
        readonly Grid root = new Grid();
        readonly DispatcherTimer topT = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        readonly DispatcherTimer saveT = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };

        // collapsed parts
        public Action OpenSettings;
        // strip parts
        // the scan key (one key: item check + the runes page), set from the strip's bottom row (17 Dec)
        public Func<string> GetKey; public Action StartCapture; public Action<string> FinishCapture;
        bool capturing; DispatcherTimer capTimer; Border keyChip; TextBlock keyText; StackPanel leagueBox; Border leagueBtn; PopWin scanPop, leaguePop, pagePop;
        WrapPanel strip; TextBlock status; StackPanel pick; TextBox q; StackPanel list; int pickSlot;
        class El { public TextBlock Sub; public int I; public PxItem It; public Border Badge; public TextBlock Bt, Price; public Border Pill, X; public System.Windows.Shapes.Path Star; public Canvas Shine; public TranslateTransform ShineT; public StackPanel Col; public ToolTip Tip; public bool Editing; }
        readonly List<El> els = new List<El>();

        static SolidColorBrush B(string h) { return Look.B(h); }
        static TextBlock T(string s, double size, string color, FontWeight? w = null)
        {
            var t = new TextBlock { Text = s, FontSize = size, Foreground = B(color), FontFamily = Look.Ui, VerticalAlignment = VerticalAlignment.Center };
            if (w.HasValue) t.FontWeight = w.Value; return t;
        }

        public Floater(PriceData px, string stateFile, Action quit)
        {
            this.px = px; this.stateFile = stateFile; this.quit = quit;
            WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
            ShowInTaskbar = false; ShowActivated = false; ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight;
            Left = -20000; Top = -20000; UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            PreviewKeyDown += (s, e) =>
            {
                if (!capturing) return;
                e.Handled = true;
                var k = e.Key == Key.System ? e.SystemKey : e.Key;
                if (k == Key.Escape) { KeyCaptured(null); return; }
                if (k == Key.LeftCtrl || k == Key.RightCtrl || k == Key.LeftAlt || k == Key.RightAlt || k == Key.LeftShift || k == Key.RightShift || k == Key.LWin || k == Key.RWin) return;
                var m = Keyboard.Modifiers; string pre = ((m & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((m & ModifierKeys.Alt) != 0 ? "Alt+" : "") + ((m & ModifierKeys.Shift) != 0 ? "Shift+" : "");
                KeyCaptured(pre + ((System.Windows.Forms.Keys)KeyInterop.VirtualKeyFromKey(k)).ToString());
            };
            Content = root;
            // every tooltip goes in our own window in front of the strip (18 Dec: WPF's tooltip showed BEHIND the topmost strip)
            tips = new TipHost(this);
            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle;
                NoActivate(true);
            };
            Loaded += delegate { if (TestOff) return; LoadState(); ShowOrb(); };   // a test has already put it off the screen
            SizeChanged += delegate { if (open) { if (up) Top = oy + Orb - ActualHeight; Clamp(); } };
            topT.Tick += delegate { if (hwnd != IntPtr.Zero) Native.SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); TipHost.Raise(); };
            topT.Start();
            saveT.Tick += delegate { saveT.Stop(); SaveState(); };
        }

        void NoActivate(bool on)
        {
            if (hwnd == IntPtr.Zero) return;
            int ex = Native.GetWindowLong(hwnd, -20);
            Native.SetWindowLong(hwnd, -20, on ? ex | 0x80 | 0x08000000 : (ex | 0x80) & ~0x08000000);   // tool window, no-activate
        }
        // typing needs the keyboard: take it for a moment, then hand it back to the game
        void TakeKeys() { var fg = Native.GetForegroundWindow(); if (fg != hwnd) prevFg = fg; NoActivate(false); Activate(); }
        void GiveKeys()
        {
            Keyboard.ClearFocus(); NoActivate(true);
            if (prevFg != IntPtr.Zero) { Native.SetForegroundWindow(prevFg); prevFg = IntPtr.Zero; }
        }

        // ---------- remembered state: price.json ----------
        internal void LoadState()
        {
            try
            {
                if (File.Exists(stateFile))
                {
                    var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(stateFile, Encoding.UTF8));
                    object v;
                    if (d.TryGetValue("x", out v)) ox = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                    if (d.TryGetValue("y", out v)) oy = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                    if (d.TryGetValue("leaguePick", out v) && v != null) px.Pick = Convert.ToString(v);
                    if (d.TryGetValue("page", out v) && v != null) page = Math.Max(0, Math.Min(PageNames.Length - 1, Convert.ToInt32(v)));
                    if (!d.ContainsKey("rw") && page == 2) page = 3;   // saved before Simplifying Ratios came in as page 3 (19 Dec): 2 was Currency rankings
                    if (d.TryGetValue("rw", out v) && v != null) ratioWant = Convert.ToString(v);
                    if (d.TryGetValue("rh", out v) && v != null) ratioHave = Convert.ToString(v);
                    if (d.TryGetValue("rn", out v) && v != null) ratioN = Math.Max(1, Convert.ToInt32(v));
                    if (d.TryGetValue("rm", out v) && v != null) ratioM = Math.Max(1, Convert.ToInt32(v));
                    if (d.TryGetValue("rf", out v) && v is bool) ratioFromHave = (bool)v;
                    if (d.TryGetValue("unit", out v) && v is string) unit = Math.Max(0, Array.IndexOf(UnitKeys, (string)v));
                    if (d.TryGetValue("sell", out v) && v != null) sellId = Convert.ToString(v);
                    if (d.TryGetValue("sellCheap", out v) && v is bool) sellCheap = (bool)v;
                    LoadCalc(d); LoadTimer(d); LoadWay(d); LoadMods(d);
                    if (d.TryGetValue("favs", out v) && v is object[]) foreach (var f in (object[])v) if (f != null) favs.Add(Convert.ToString(f));
                    if (d.TryGetValue("slots", out v) && v is object[])
                        slots = ((object[])v).OfType<Dictionary<string, object>>().Select(s => new PxSlot { Id = s.ContainsKey("id") ? Convert.ToString(s["id"]) : "", Q = s.ContainsKey("q") ? Math.Max(1, Convert.ToInt32(s["q"])) : 1 }).ToList();
                }
                else
                {
                    // first run: start from the list already picked in POE2BuildOverlay's price compare, if there is one
                    var bo = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')), "POE2BuildOverlay", "build.json");
                    if (File.Exists(bo))
                    {
                        var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(bo, Encoding.UTF8).TrimStart('﻿'));
                        object v; if (d.TryGetValue("price", out v) && v is object[])
                            slots = ((object[])v).OfType<Dictionary<string, object>>().Select(s => new PxSlot { Id = s.ContainsKey("id") ? Convert.ToString(s["id"]) : "", Q = s.ContainsKey("q") ? Math.Max(1, Convert.ToInt32(s["q"])) : 1 }).ToList();
                    }
                }
            }
            catch (Exception ex) { Log.Write("price state: " + ex.Message); }
            if (slots.Count == 0) EmptySlots();
            var wa = SystemParameters.WorkArea;
            if (double.IsNaN(ox) || double.IsNaN(oy)) { ox = wa.Right - Orb - 24; oy = wa.Top + wa.Height * 0.55; }
        }
        // --test-price: the three looks as pictures (orb idle, orb hovered with the close question, strip with the picker)
        public void Snap(string outBase)
        {
            // the owner's game.json (prices read off the game) is put back byte for byte at the end: the test never loaded it, so its
            // SaveGame wrote {} over it (found 22 Dec)
            byte[] gameRaw = File.Exists(px.GameFile) ? File.ReadAllBytes(px.GameFile) : null;
            try { SnapAll(outBase); }
            finally { if (gameRaw != null) File.WriteAllBytes(px.GameFile, gameRaw); else if (File.Exists(px.GameFile)) File.Delete(px.GameFile); }
        }
        void SnapAll(string outBase)
        {
            LoadState(); px.Load();
            if (px.Items.Count == 0 || px.Items.Values.All(i => double.IsNaN(i.Chg)) || px.Items.Values.All(i => string.IsNullOrEmpty(i.Src))) { bool done = false; px.Refresh(Dispatcher, () => done = true); Pump(() => done, 40000); }
            ShowOrb(); Save(outBase + "-orb.png");
            Expand(); Pump(() => false, 6000); Render(); Pump(() => false, 300); Save(outBase + "-strip.png"); if (els.Count > 0) { els[els.Count - 1].X.Visibility = Visibility.Visible; els[els.Count - 1].Badge.Visibility = Visibility.Visible; Save(outBase + "-hover.png"); els[els.Count - 1].X.Visibility = Visibility.Collapsed; }
            if (px.Leagues.Count < 2) px.Leagues = new List<string> { "Conquerors of Wraeclast", "HC Conquerors of Wraeclast", "Standard", "Hardcore", "Early Access", "HC Early Access" };   // the real list, for the picture
            { var keepS = slots; slots = new[] { "transmute", "greater-orb-of-transmutation", "perfect-orb-of-transmutation", "regal", "greater-regal-orb", "perfect-regal-orb", "greater-jewellers-orb" }.Select(id => new PxSlot { Id = id }).ToList();
              Render(); UpdateLayout(); Save(outBase + "-tiers.png"); slots = keepS; Render(); }
            { int keepP = page; string keepSell = sellId;
              page = 3; Expand(); Pump(() => false, 300); Save(outBase + "-rank.png");
              rankFind = "chaos"; Expand(); Pump(() => false, 300); Save(outBase + "-rank-find.png");
              page = 4; rankFind = ""; Expand(); Pump(() => false, 2000); Save(outBase + "-low.png");
              rankFind = "อักขระ"; Expand(); Pump(() => false, 1000); Save(outBase + "-low-find.png"); rankFind = "";
              { string kw = ratioWant, kh = ratioHave; int kn = ratioN, km = ratioM; bool kf = ratioFromHave; ratioFromHave = false;
                page = 2; Expand(); Pump(() => false, 1500); Save(outBase + "-ratio.png");
                ratioWant = "regal"; ratioHave = "exalted"; ratioN = 2; Expand(); Pump(() => false, 1500); Save(outBase + "-ratio2.png");
                ratioWant = "exalted"; ratioHave = "divine"; ratioN = 1; Expand(); Pump(() => false, 1500); Save(outBase + "-ratio3.png");
                var keepG = px.Game; px.Game = new Dictionary<string, PriceData.GameRate>();
                page = 2; Expand(); ShowGameRate(new ExchRead { Want = "Chaos Orb", Have = "Exalted Orb", Rate = "1:15", L = 1, R = 15 }); ratioN = 2; FillRatio(); Pump(() => false, 800); Save(outBase + "-ratio4.png");
                var t1 = ratioWant; ratioWant = ratioHave; ratioHave = t1; ratioN = 30; FillRatio(); Pump(() => false, 800); Save(outBase + "-ratio5.png");
                px.Game = keepG; px.SaveGame();
                // owner 22 Dec: 50 Perfect Augmentation from the left box, then 2,978 Ex typed in the right box (rounded down)
                ratioWant = "perfect-orb-of-augmentation"; ratioHave = "exalted"; ratioN = 50; ratioFromHave = false; FillRatio(); Pump(() => false, 800); Save(outBase + "-ratio6.png");
                ratioM = 2978; ratioFromHave = true; RatioCalc(); Pump(() => false, 800); Save(outBase + "-ratio7.png");
                ratioWant = kw; ratioHave = kh; ratioN = kn; ratioM = km; ratioFromHave = kf; }
              page = 1; sellId = "iron-rune"; Expand(); Pump(() => px.PairsNow(px.Any("iron-rune")) != null, 8000); FillSell(); Pump(() => false, 300); Save(outBase + "-sell.png");
              sellCheap = true; FillSell(); Pump(() => false, 300); Save(outBase + "-sell-cheap.png"); sellCheap = false;
              sellId = "mirror"; FillSell(); Pump(() => px.PairsNow(px.Any("mirror")) != null, 8000); FillSell(); Pump(() => false, 300); Save(outBase + "-sell-mirror.png");
              page = 0; Expand(); Pump(() => false, 200); SavePop(pagePop, outBase + "-pages.png");
              page = keepP; sellId = keepSell; page = 0; Expand(); Render(); }
            SavePop(leaguePop, outBase + "-league.png"); SavePop(scanPop, outBase + "-scan.png");
            pick.Visibility = Visibility.Visible; pickSlot = 0; Fill(); Pump(() => false, 6000); Save(outBase + "-pick.png");
            q.Text = "อักขระ ชั้นสูง"; Fill(); Pump(() => false, 4000); Save(outBase + "-thai.png");
            ShowRunes(new List<RuneReward> { new RuneReward { En = "Greater Orb of Transmutation", Th = "Orb of Transmutation ชั้นสูง", Q = 1 }, new RuneReward { En = "Greater Orb of Augmentation", Th = "Orb of Augmentation ชั้นสูง", Q = 1 },
                new RuneReward { En = "Uncut Support Gem", Th = "หินเสริมหยาบ", Q = 1 }, new RuneReward { En = "Uncut Skill Gem", Th = "หินสกิลหยาบ", Q = 1 } });
            Pump(() => false, 4000); Render(); Pump(() => false, 300); Save(outBase + "-runes.png");
            OpenPick(3); Pump(() => false, 3000); Save(outBase + "-runes-pick.png");
            // the owner's set of 17 Dec: Vision Rune / Greater Vision Rune are not on poe.ninja -> picture + "ไม่มีราคา"
            px.LoadExtra(true);
            ShowRunes(new[] { "Warding Rune of Protection", "Greater Inspiration Rune", "Greater Rebirth Rune", "Greater Vision Rune", "Inspiration Rune", "Rebirth Rune", "Vision Rune", "Exalted Orb" }
                .Select(n => new RuneReward { En = n, Th = n, Q = 1 }).ToList());
            Pump(() => false, 5000); Render(); Pump(() => false, 300); Save(outBase + "-runes8.png");
            // owner 22 Dec: everything in Ex (the money bag), then back
            { int keepU = unit; int keepP = page; string keepSell = sellId;
              foreach (int tu in new[] { 0, 1, 2 }) { unit = tu; page = 0; Expand(); Pump(() => false, 300); Save(outBase + "-unit-" + UnitKeys[tu] + ".png"); }   // the 3 units (owner 23 Dec); the pages below stay in Chaos
              Expand(); Pump(() => false, 300); Save(outBase + "-unit-strip.png");
              page = 3; Expand(); Pump(() => false, 300); Save(outBase + "-unit-rank.png");
              page = 1; sellId = "iron-rune"; Expand(); FillSell(); Pump(() => false, 300); Save(outBase + "-unit-sell.png");
              page = 4; Expand(); Pump(() => false, 300); Save(outBase + "-unit-low.png"); unit = keepU; page = keepP; sellId = keepSell; page = 0; Expand(); Render(); }
            ClosePick(); capturing = true; KeyLook(); Pump(() => false, 300); SavePop(scanPop, outBase + "-key.png"); capturing = false; KeyLook();
            // the owner's ค้าเงินตรา screen (17 Dec): Iron Rune 1 : 19 Exalted -> "ในเกม" under its price; the real game.json is put back after
            var keepGame = new Dictionary<string, PriceData.GameRate>(px.Game);
            RestoreSet(); ShowGameRate(new ExchRead { Want = "อักขระเหล็ก", Have = "Exalted Orb", Rate = "1:19", L = 1, R = 19 });
            Pump(() => false, 3000); Render(); Pump(() => false, 300); Save(outBase + "-game.png");
            px.Game = keepGame; px.SaveGame();
        }
        void Pump(Func<bool> until, int ms)
        {
            var end = DateTime.Now.AddMilliseconds(ms);
            while (!until() && DateTime.Now < end)
            {
                var f = new DispatcherFrame();
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => f.Continue = false));
                Dispatcher.PushFrame(f); System.Threading.Thread.Sleep(30);
            }
        }
        // the strip with a popup drawn where it opens (left of its button)
        void SavePop(PopWin p, string f)
        {
            if (p == leaguePop) LeagueList();
            var c = (FrameworkElement)p.Content; c.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); c.Arrange(new Rect(c.DesiredSize)); c.UpdateLayout();
            var r = (FrameworkElement)root; r.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); r.Arrange(new Rect(r.DesiredSize)); r.UpdateLayout();
            var at = p.Target.TranslatePoint(new Point(0, 0), r);
            double cw = c.DesiredSize.Width, ch = c.DesiredSize.Height, x0 = Math.Max(0, cw + 8 - at.X);
            int w = (int)Math.Ceiling(Math.Max(r.DesiredSize.Width + x0, x0 + at.X)) + 20, h = (int)Math.Ceiling(Math.Max(r.DesiredSize.Height, at.Y - 10 + ch)) + 20;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(B("#FF3A4A3A"), null, new Rect(0, 0, w, h));
                dc.DrawRectangle(new VisualBrush(r) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(10 + x0, 10, r.DesiredSize.Width, r.DesiredSize.Height));
                dc.DrawRectangle(new VisualBrush(c) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(10 + x0 + at.X - 8 - cw, 10 + Math.Max(0, at.Y - 10), cw, ch));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(f)) enc.Save(fs);
        }
        void Save(string f)
        {
            var r = (FrameworkElement)root; r.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); r.Arrange(new Rect(r.DesiredSize)); r.UpdateLayout();
            int w = (int)Math.Ceiling(r.DesiredSize.Width) + 20, h = (int)Math.Ceiling(r.DesiredSize.Height) + 20;
            var host = new Grid { Width = w, Height = h, Background = B("#FF3A4A3A") }; // game-ish backdrop
            var vb = new VisualBrush(r) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, Viewbox = new Rect(0, 0, w - 20, h - 20), ViewboxUnits = BrushMappingMode.Absolute };
            var rect = new Rectangle { Width = w - 20, Height = h - 20, Fill = vb, Margin = new Thickness(10), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            host.Children.Add(rect); host.Measure(new Size(w, h)); host.Arrange(new Rect(0, 0, w, h)); host.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rtb.Render(host);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(f)) enc.Save(fs);
        }

        void EmptySlots() { slots = new List<PxSlot> { new PxSlot(), new PxSlot() }; }
        void SaveSoon() { saveT.Stop(); saveT.Start(); }
        void SaveState()
        {
            try
            {
                var o = new Dictionary<string, object> { { "x", Math.Round(ox, 1) }, { "y", Math.Round(oy, 1) }, { "leaguePick", px.Pick }, { "favs", favs.OrderBy(f => f).ToArray() }, { "page", page }, { "sell", sellId }, { "sellCheap", sellCheap }, { "rw", ratioWant }, { "rh", ratioHave }, { "rn", ratioN }, { "rm", ratioM }, { "rf", ratioFromHave }, { "unit", UnitKeys[unit] }, { "res", resNow }, { "resGoal", resGoal }, { "timerDown", timeDown }, { "timerMin", countDown.Goal / 60 }, { "way", SaveWay() }, { "mods", SaveMods() },
                    { "slots", (saved ?? slots).Select(s => new Dictionary<string, object> { { "id", s.Id }, { "q", s.Q } }).ToArray() } };
                File.WriteAllText(stateFile, new JavaScriptSerializer().Serialize(o), new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Write("price save: " + ex.Message); }
        }

        void Clamp()
        {
            var wa = SystemParameters.VirtualScreenWidth > 0 ? new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight) : SystemParameters.WorkArea;
            if (!open) wa.Inflate(RingPad - 1, RingPad - 1);   // the fire round the orb may hang over the edge
            if (ActualWidth <= 0 || TestOff) return;
            if (Left + ActualWidth > wa.Right) Left = Math.Max(wa.Left, wa.Right - ActualWidth);
            if (Top + ActualHeight > wa.Bottom) Top = Math.Max(wa.Top, wa.Bottom - ActualHeight);
            if (Left < wa.Left) Left = wa.Left; if (Top < wa.Top) Top = wa.Top;
        }

        // ---------- dragging (a press that moves > 4 px drags, otherwise it is a click) ----------
        void Draggable(FrameworkElement h, Action click)
        {
            Point start = new Point(); double sl = 0, st = 0; bool down = false, moved = false;
            h.MouseLeftButtonDown += (s, e) =>
            {
                if (e.OriginalSource is TextBox) return;
                down = true; moved = false; start = PointToScreenDip(); sl = Left; st = Top; h.CaptureMouse(); e.Handled = true;
            };
            h.MouseMove += (s, e) =>
            {
                if (!down) return;
                var p = PointToScreenDip();
                if (!moved && Math.Abs(p.X - start.X) + Math.Abs(p.Y - start.Y) < 4) return;
                moved = true; Left = sl + p.X - start.X; Top = st + p.Y - start.Y;
            };
            h.MouseLeftButtonUp += (s, e) =>
            {
                if (!down) return;
                down = false; h.ReleaseMouseCapture(); e.Handled = true;
                if (moved) { Clamp(); ox = Left; oy = open ? (up ? Top + ActualHeight - Orb : Top) : Top + RingPad; if (!open) ox += RingPad - 3; SaveSoon(); }
                else if (click != null) click();
            };
        }
        Point PointToScreenDip()
        {
            Native.POINT p; Native.GetCursorPos(out p);
            var src = PresentationSource.FromVisual(this);
            double d = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1;
            return new Point(p.X / d, p.Y / d);
        }

        static UIElement PowerIcon(double s)
        {
            var p = new System.Windows.Shapes.Path { Stroke = Brushes.White, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = s, Height = s, Stretch = Stretch.Uniform,
                Data = Geometry.Parse("M12,3 L12,12 M6.3,7.3 A8,8 0 1 0 17.7,7.3"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            return p;
        }
        static BitmapSource logo;   // the POE2 logo (owner 24 Dec); the Vaal Orb before
        static BitmapSource LogoImage()
        {
            if (logo != null) return logo;
            try
            {
                var f = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logo.ico");
                var dec = BitmapDecoder.Create(new Uri(f), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                logo = dec.Frames.OrderByDescending(x => x.PixelWidth).Where(x => x.PixelWidth <= 128).FirstOrDefault() ?? dec.Frames[0];
            }
            catch { }
            return logo;
        }

        // ---------- the strip ----------
        void Expand()
        {
            KillPops(); HideTip(); open = true; calc = false; StopRing(); root.Children.Clear();
            IsVisibleChanged -= HidePops; IsVisibleChanged += HidePops;
            var wa = SystemParameters.WorkArea;
            up = oy + Orb / 2 > wa.Top + wa.Height / 2;   // lower half of the screen: open upward
            var card = new Border { Background = B("#F716171B"), BorderBrush = B("#FF2C2E35"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 8, 10, 10), Margin = new Thickness(0, 0, 6, 6) };
            card.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 14, ShadowDepth = 4, Opacity = 0.7 };
            var sp = new StackPanel();
            // header: title · price time and rate · ↻ · — (fold back to the orb)
            var head = new DockPanel { Background = B("#01000000"), Cursor = Cursors.SizeAll, LastChildFill = true };
            // ↻ and — as round buttons that stand out (owner 17 Dec)
            var min = SqBtn("ย่อเป็นไอคอน");
            min.Child = new Rectangle { Width = 10, Height = 2, Fill = B("#FFE2E6EE"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            min.MouseLeftButtonDown += (s, e) => e.Handled = true;
            min.MouseLeftButtonUp += (s, e) => { e.Handled = true; Collapse(); };
            var hl = new StackPanel { Orientation = Orientation.Horizontal };
            // the title = a button: click -> the 3 pages
            var tbtn = new StackPanel { Orientation = Orientation.Horizontal, Cursor = Cursors.Hand, Background = B("#01000000"), ToolTip = "เปลี่ยนหน้า" };
            var tt = T(PageNames[page], 13.5, "#F08A3C", FontWeights.Bold); tt.VerticalAlignment = VerticalAlignment.Center; tbtn.Children.Add(tt);
            var chev = T("\uE70D", 9, "#F08A3C"); chev.FontFamily = new FontFamily("Segoe MDL2 Assets"); chev.VerticalAlignment = VerticalAlignment.Center; chev.Margin = new Thickness(5, 2, 0, 0); tbtn.Children.Add(chev);
            tbtn.MouseLeftButtonDown += (s, e) => e.Handled = true;
            tbtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; TogglePop(pagePop); };
            hl.Children.Add(tbtn);
            var pm = new StackPanel { MinWidth = 190 };
            for (int pi = 0; pi < PageNames.Length; pi++)
            {
                int n = pi; bool cur = n == page;
                var r = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 5, 10, 6), Margin = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand, Background = B(cur ? "#FF2A2410" : "#00000000") };
                r.Child = T(PageNames[n], 13, cur ? "#FFEFCF6A" : "#FFD6DBE4", cur ? FontWeights.SemiBold : FontWeights.Normal);
                if (!cur) { r.MouseEnter += (s, e) => r.Background = B("#FF262C38"); r.MouseLeave += (s, e) => r.Background = B("#00000000"); }
                r.MouseLeftButtonDown += (s, e) => e.Handled = true;
                r.MouseLeftButtonUp += (s, e) => { e.Handled = true; ClosePops(); if (n != page) { page = n; rankFind = ""; SaveSoon(); ClosePick(); Expand(); } };
                pm.Children.Add(r);
            }
            pagePop = Pop(tbtn, pm); pagePop.Below = true;
            var rf = RoundBtn("ดึงราคาใหม่ตอนนี้"); rf.Margin = new Thickness(8, 0, 0, 0);
            var rfi = T("\uE72C", 11.5, "#FFE2E6EE"); rfi.FontFamily = new FontFamily("Segoe MDL2 Assets"); rfi.HorizontalAlignment = HorizontalAlignment.Center; rfi.VerticalAlignment = VerticalAlignment.Center; rf.Child = rfi;
            rf.MouseLeftButtonUp += (s, e) => { e.Handled = true; Refresh(); };
            hl.Children.Add(rf);
            status = T("", 11.5, "#8A8F99"); status.Margin = new Thickness(8, 0, 4, 0); status.VerticalAlignment = VerticalAlignment.Center; hl.Children.Add(status);
            head.Children.Add(hl);
            Draggable(head, null);
            sp.Children.Add(head);
            strip = null; els.Clear(); sellBox = rankBox = ratioBox = null;
            if (page == 0) { strip = new WrapPanel { Margin = new Thickness(0, 2, 0, 0), MaxWidth = 640 }; sp.Children.Add(strip); }   /* 8 slots + "+ ล้าง" on one row (17 Dec: 560 dropped ล้าง to a 2nd row) */
            else if (page == 1) { sellBox = new StackPanel { Margin = new Thickness(0, 6, 0, 0), Width = 340, HorizontalAlignment = HorizontalAlignment.Left }; sp.Children.Add(sellBox); }
            else if (page == 2) { ratioBox = new StackPanel { Margin = new Thickness(0, 8, 0, 0), Width = 380, HorizontalAlignment = HorizontalAlignment.Left }; sp.Children.Add(ratioBox); }
            else { sp.Children.Add(RankSearch()); rankBox = new StackPanel { Margin = new Thickness(0, 6, 0, 0) }; sp.Children.Add(rankBox); }
            // the item picker (opens under the strip on clicking a picture or +)
            pick = new StackPanel { Margin = new Thickness(0, 8, 0, 0), Width = 380, HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
            var pr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var px2 = T("", 12, "#9A8F86"); px2.FontFamily = new FontFamily("Segoe MDL2 Assets"); px2.Margin = new Thickness(8, 0, 2, 0); px2.Cursor = Cursors.Hand; px2.ToolTip = "ปิด";
            px2.MouseLeftButtonUp += (s, e) => ClosePick();
            DockPanel.SetDock(px2, Dock.Right); pr.Children.Add(px2);
            q = new TextBox { FontSize = 13, Padding = new Thickness(6, 3, 6, 3), Background = B("#FF1E2024"), Foreground = B("#FFF3E9DC"), CaretBrush = B("#FFF3E9DC"), BorderBrush = B("#FF5A5F6A"), FontFamily = Look.Ui, ToolTip = "พิมพ์ชื่อของ ไทยหรืออังกฤษ เช่น อักขระ, ลางบอกเหตุ, divine" };
            q.TextChanged += delegate { Fill(); };
            q.PreviewMouseLeftButtonDown += delegate { TakeKeys(); q.Focus(); };
            q.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) ClosePick();
                else if (e.Key == Key.Return) { var f1 = list.Children.OfType<Border>().FirstOrDefault(); if (f1 != null) Choose((string)f1.Tag); }
            };
            pr.Children.Add(q); pick.Children.Add(pr);
            var sv = new ScrollViewer { MaxHeight = 300, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            list = new StackPanel(); sv.Content = list; pick.Children.Add(sv);
            if (page < 3) sp.Children.Add(pick);
            // the gold "back to our list" button sits in the header now (the bottom row is gone, 18 Dec)
            if (saved != null && page == 0)
            {
                // icon only (owner 17 Dec): a small gold circle with the "back" arrow
                var chip = new Border { Width = 20, Height = 20, Background = B("#FF2A2410"), BorderBrush = B("#FF6A5A2A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
                    Margin = new Thickness(4, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = "กลับรายการเดิม (ก่อน" + setTitle + ")", VerticalAlignment = VerticalAlignment.Center };
                var ic = T("\uE7A7", 10.5, "#EFCF6A"); ic.FontFamily = new FontFamily("Segoe MDL2 Assets"); ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center;
                chip.Child = ic;
                chip.MouseEnter += (s, e) => chip.Background = B("#FF3A3216"); chip.MouseLeave += (s, e) => chip.Background = B("#FF2A2410");
                chip.MouseLeftButtonDown += (s, e) => e.Handled = true;
                chip.MouseLeftButtonUp += (s, e) => { e.Handled = true; RestoreSet(); };
                hl.Children.Add(chip);
            }
            // right column (owner's drawing 18 Dec): ① fold to the orb ② scan key (barcode) ③ league (compass); ② ③ open a popup
            // 22 Dec: ④ money bag = prices in Div ⇄ Ex; the keys are rounded squares 6 apart (4 keys = the old 3 round ones' 106 px)
            var side = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            side.Children.Add(min);
            var scanBtn = SqBtn("ปุ่มสแกนไอเทม"); scanBtn.Margin = new Thickness(0, 6, 0, 0); scanBtn.Child = Icon(BarcodeIcon, 12);
            var lgBtn = SqBtn(""); lgBtn.Margin = new Thickness(0, 6, 0, 0); lgBtn.Child = Icon(CompassIcon, 13); leagueBtn = lgBtn;
            var unitBtn = SqBtn("แสดงราคาเป็น " + UL + " · คลิก = เปลี่ยนเป็น " + UnitLong[NextUnit]); unitBtn.Margin = new Thickness(0, 6, 0, 0);
            unitBtn.Child = Icon(BagIcon, 14, UnitColor[Un]);
            unitBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; unit = NextUnit; SaveSoon(); ClosePops(); Expand(); };
            side.Children.Add(scanBtn); side.Children.Add(lgBtn); side.Children.Add(unitBtn);
            // ② the scan key
            keyText = T("", 11.5, "#D6DBE4"); keyText.VerticalAlignment = VerticalAlignment.Center;
            keyChip = new Border { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1, 1, 1, 2), Padding = new Thickness(7, 1, 7, 2), Cursor = Cursors.Hand, Child = keyText, HorizontalAlignment = HorizontalAlignment.Left,
                ToolTip = "คลิกแล้วกดปุ่มใหม่ (Esc = ยกเลิก)" };
            keyChip.MouseLeftButtonDown += (s, e) => e.Handled = true;
            keyChip.MouseLeftButtonUp += (s, e) => { e.Handled = true; if (capturing) KeyCaptured(null); else BeginCapture(); };
            KeyLook();
            var sc = new StackPanel();
            sc.Children.Add(T("ปุ่มสแกนไอเทม", 12.5, "#F08A3C", FontWeights.Bold));
            var sh = T("ใช้ทั้งเช็คไอเทม และสแกนหน้า\nชุดรูปอักขระ / ค้าเงินตรา", 11, "#8A8F99"); sh.Margin = new Thickness(0, 2, 0, 8); sc.Children.Add(sh);
            sc.Children.Add(keyChip);
            var sh2 = T("คลิกที่ปุ่มแล้วกดปุ่มใหม่ · Esc = ยกเลิก", 11, "#6E737D"); sh2.Margin = new Thickness(0, 6, 0, 0); sc.Children.Add(sh2);
            scanPop = Pop(scanBtn, sc);
            scanBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; TogglePop(scanPop); };
            // ③ the league
            var lc = new StackPanel { MinWidth = 210 };
            lc.Children.Add(T("ลีกที่ใช้ดึงราคา", 12.5, "#F08A3C", FontWeights.Bold));
            leagueBox = new StackPanel { Margin = new Thickness(0, 6, 0, 0) }; lc.Children.Add(leagueBox);
            leaguePop = Pop(lgBtn, lc);
            lgBtn.MouseLeftButtonUp += (s, e) => { e.Handled = true; TogglePop(leaguePop); };
            LeagueLook();

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition()); body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(side, 1); body.Children.Add(sp); body.Children.Add(side);
            card.Child = body; root.Children.Add(card);
            Render();
            UpdateLayout();
            Left = ox; Top = up ? oy + Orb - ActualHeight : oy; Clamp();
            Maybe();
        }
        // the unit prices are shown in (owner 22 Dec: Div or Ex everywhere, the money bag in the right column); values stay Divine inside
        // 23 Dec: 3 units, the bag goes Div -> Ex -> Chaos -> Div (Chaos is passed over while its rate is unknown)
        static readonly string[] UnitKeys = { "div", "ex", "chaos" }, UnitShort = { "Div", "Ex", "Chaos" }, UnitLong = { "Divine", "Exalted", "Chaos" }, UnitColor = { "#FFE2E6EE", "#FFEFCF6A", "#FFF08A3C" };
        double PerDiv(int u) { return u == 1 ? px.Ex : u == 2 ? px.Chaos : 1; }   // of the unit for 1 Divine
        int Un { get { return PerDiv(unit) > 0 ? unit : 0; } }
        int NextUnit { get { int n = (Un + 1) % 3; return PerDiv(n) > 0 ? n : (n + 1) % 3; } }
        string M(double div) { return PriceData.Div(div * PerDiv(Un)); }
        string U { get { return UnitShort[Un]; } }
        string UL { get { return UnitLong[Un]; } }
        // the right column's keys (owner 22 Dec, his picture 2): rounded squares packed close, 4 in the height the 3 round ones took
        Border SqBtn(string tip)
        {
            var b = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(5), Background = B("#FF262A33"), BorderBrush = B("#FF3A3F4A"), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = tip, VerticalAlignment = VerticalAlignment.Top };
            b.MouseEnter += (s, e) => b.Background = B("#FF343946"); b.MouseLeave += (s, e) => b.Background = B("#FF262A33");
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            return b;
        }
        Border RoundBtn(string tip)
        {
            var b = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = B("#FF262A33"), BorderBrush = B("#FF3A3F4A"), BorderThickness = new Thickness(1), Cursor = Cursors.Hand, ToolTip = tip, VerticalAlignment = VerticalAlignment.Center };
            b.MouseEnter += (s, e) => b.Background = B("#FF343946"); b.MouseLeave += (s, e) => b.Background = B("#FF262A33");
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            return b;
        }
        public static string KeyThai(string k)
        {
            return (k ?? "MButton").Replace("MButton", "ปุ่มเมาส์กลาง").Replace("XButton1", "ปุ่มข้างเมาส์ (ถอยหลัง)").Replace("XButton2", "ปุ่มข้างเมาส์ (ไปหน้า)");
        }
        void LeagueLook()
        {
            if (leagueBtn == null) return;
            leagueBtn.ToolTip = "ลีก: " + (string.IsNullOrEmpty(px.Pick) ? "อัตโนมัติ · " + px.League : px.League);
            if (leaguePop != null && leaguePop.IsVisible) LeagueList();
        }
        void LeagueList()
        {
            leagueBox.Children.Clear();
            var names = new List<string> { "" }; names.AddRange(px.Leagues);
            if (!string.IsNullOrEmpty(px.Pick) && !px.Leagues.Contains(px.Pick)) names.Add(px.Pick);
            foreach (var n in names)
            {
                var name = n; bool cur = name == px.Pick;
                var r = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 3, 8, 4), Margin = new Thickness(0, 0, 0, 2), Cursor = Cursors.Hand, Background = B(cur ? "#FF2A2410" : "#00000000") };
                r.Child = T(name == "" ? "อัตโนมัติ (ตอนนี้ " + (px.Auto ?? px.League) + ")" : name, 12, cur ? "#FFEFCF6A" : "#FFD6DBE4", cur ? FontWeights.SemiBold : FontWeights.Normal);
                if (!cur) { r.MouseEnter += (s, e) => r.Background = B("#FF262C38"); r.MouseLeave += (s, e) => r.Background = B("#00000000"); }
                r.MouseLeftButtonDown += (s, e) => e.Handled = true;
                r.MouseLeftButtonUp += (s, e) =>
                {
                    e.Handled = true; ClosePops();
                    if (name == px.Pick) return;
                    px.Pick = name; SaveSoon(); LeagueLook(); Refresh();
                };
                leagueBox.Children.Add(r);
            }
        }
        // a small panel to the left of its button (18 Dec: a WPF Popup opened BEHIND the topmost strip in the game);
        // an owned window always stays in front of its owner, and never takes the focus from the game
        public class PopWin : Window
        {
            public UIElement Target; readonly Window owner; public bool Below, Right;   // Right: opens to the right of the button
            public PopWin(Window owner, UIElement target, UIElement content)
            {
                this.owner = owner; Target = target;
                WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true; ShowInTaskbar = false; ShowActivated = false;
                ResizeMode = ResizeMode.NoResize; SizeToContent = SizeToContent.WidthAndHeight; UseLayoutRounding = true; Left = -20000; Top = -20000;
                var box = new Border { Background = B("#F816171B"), BorderBrush = B("#FF3A3F4A"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 10, 10), Margin = new Thickness(0, 0, 8, 8), Child = content };
                box.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, ShadowDepth = 3, Opacity = 0.7 };
                TextOptions.SetTextFormattingMode(box, TextFormattingMode.Display);
                Content = box;
                SourceInitialized += delegate { var h = new WindowInteropHelper(this).Handle; Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x80 | 0x08000000); };
            }
            // t = the button on the screen
            public static Point Place(Rect t, double w, double h, Rect wa, bool right, bool below)
            {
                double x = t.X - 8 - w + 8, y = t.Y - 10;
                if (below) { x = t.X - 12; y = t.Bottom + 2; }
                if ((x < wa.Left || right) && !below) x = t.Right + 8;
                return new Point(Math.Max(wa.Left, Math.Min(x, wa.Right - w)), Math.Max(wa.Top, Math.Min(y, wa.Bottom - h)));
            }
            public void Open()
            {
                if (Owner == null && owner.IsVisible) Owner = owner;   // owned = always in front of the strip
                Opacity = 0; Show(); UpdateLayout();
                // right edge 8 px left of the button, top 10 px above it; kept on the screen
                var pt = Target.TranslatePoint(new Point(0, 0), owner);
                var te = (FrameworkElement)Target; var at = Place(new Rect(owner.Left + pt.X, owner.Top + pt.Y, te.ActualWidth, te.ActualHeight), ActualWidth, ActualHeight, SystemParameters.WorkArea, Right, Below);
                if (!TestOff) { Left = at.X; Top = at.Y; }
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
            }
        }
        PopWin Pop(UIElement target, UIElement content) { var w = new PopWin(this, target, content); tips.Attach(w); return w; }

        // ---------- tooltips: TipHost (end of this file), one for the strip and its popups ----------
        TipHost tips;
        public void HideTip() { if (tips != null) tips.Hide(); }
        void TogglePop(PopWin p)
        {
            bool on = !p.IsVisible; ClosePops(); if (!on) return;
            if (p == leaguePop) LeagueList();
            p.Open();
        }
        void ClosePops()
        {
            if (capturing) KeyCaptured(null);
            if (scanPop != null) scanPop.Hide();
            if (leaguePop != null) leaguePop.Hide();
            if (pagePop != null) pagePop.Hide();
            if (orbPop != null) CloseMenu();
        }
        // the strip is built again: its old panels go
        void KillPops()
        {
            if (capturing) KeyCaptured(null);
            foreach (var w in new[] { scanPop, leaguePop, pagePop, orbPop }) if (w != null) { try { w.Close(); } catch { } }
            scanPop = leaguePop = pagePop = orbPop = null;
        }
        void HidePops(object s, DependencyPropertyChangedEventArgs e) { if (!IsVisible) ClosePops(); }
        const string BarcodeIcon = "M3,8 V5 A2,2 0 0 1 5,3 H8 M16,3 H19 A2,2 0 0 1 21,5 V8 M21,16 V19 A2,2 0 0 1 19,21 H16 M8,21 H5 A2,2 0 0 1 3,19 V16 M4.5,12 H19.5 M7.5,7 V9.5 M10.5,7 V9.5 M13.5,7 V9.5 M16.5,7 V9.5 M7.5,14.5 V17 M10.5,14.5 V17 M13.5,14.5 V17 M16.5,14.5 V17";
        const string CompassIcon = "M12,1 L13.4,4.6 L10.6,4.6 Z M23,12 L19.4,13.4 L19.4,10.6 Z M1,12 L4.6,10.6 L4.6,13.4 Z M16.4,7.6 L13,13 L7.6,16.4 L11,11 Z";
        // a money bag with $ (owner 22 Dec)
        const string BagIcon = "M9,2.5 H15 L13.4,6.3 M10.6,6.3 L9,2.5 M10.6,6.3 H13.4 M10.6,6.3 C6.8,8 4,12 4,15.8 C4,19.3 7,21.5 12,21.5 C17,21.5 20,19.3 20,15.8 C20,12 17.2,8 13.4,6.3 M14.2,11.6 C13.7,10.9 12.9,10.6 12,10.6 C10.8,10.6 9.9,11.3 9.9,12.2 C9.9,14.3 14.1,13.4 14.1,15.6 C14.1,16.6 13.2,17.3 12,17.3 C11,17.3 10.2,16.9 9.7,16.2 M12,9.3 V18.6";
        static UIElement Icon(string data, double size) { return Icon(data, size, "#FFE2E6EE"); }
        static UIElement Icon(string data, double size, string color)
        {
            var g = Geometry.Parse(data);
            var p = new System.Windows.Shapes.Path { Data = g, Stroke = B(color), StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            var cv = new Canvas { Width = 24, Height = 24 };
            if (data == CompassIcon)   // ring drawn, tips and needle filled
            {
                cv.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M12,5.2 A6.8,6.8 0 1 1 11.99,5.2"), Stroke = B("#FFE2E6EE"), StrokeThickness = 1.8 });
                p.Fill = B("#FFE2E6EE"); p.StrokeThickness = 0.8;
            }
            cv.Children.Add(p);
            return new Viewbox { Width = size, Height = size, Child = cv, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }
        void KeyLook()
        {
            if (keyChip == null) return;
            keyText.Text = capturing ? "กดปุ่มที่ต้องการ…" : KeyThai(GetKey != null ? GetKey() : null);
            keyText.Foreground = B(capturing ? "#FFFFC27A" : "#FFD6DBE4");
            keyChip.Background = B(capturing ? "#FF2C2114" : "#FF232733");
            keyChip.BorderBrush = B(capturing ? "#FFE8963A" : "#FF3A4150");
        }
        void BeginCapture()
        {
            capturing = true; KeyLook(); TakeKeys(); Focus();
            if (StartCapture != null) StartCapture();
            if (capTimer == null) { capTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) }; capTimer.Tick += delegate { if (capturing) KeyCaptured(null); }; }
            capTimer.Stop(); capTimer.Start();
        }
        // a key or mouse button pressed while waiting (null = cancelled): saved by the app
        public void KeyCaptured(string key)
        {
            if (!capturing) return;
            capturing = false; if (capTimer != null) capTimer.Stop();
            GiveKeys();
            if (FinishCapture != null) FinishCapture(key);
            KeyLook();
        }
        void Collapse() { ClosePops(); HideTip(); ClosePick(); if (saved != null) { slots = saved; saved = null; } ShowOrb(); }

        // ---------- the game's ค้าเงินตรา window read off the screen: its market rate becomes the price for 3 hours ----------
        static readonly HashSet<string> BaseCur = new HashSet<string> { "divine", "exalted", "chaos" };
        public string ShowGameRate(ExchRead x)
        {
            var want = px.Match(x, true); var have = px.Match(x, false);
            if (want == null) want = px.MatchByPrice(x, have);
            if (want == null || have == null) return null;
            PxItem target; double v; string other;
            // "L : R" = L of what is wanted for R of what is given
            if (BaseCur.Contains(have.Id) || !BaseCur.Contains(want.Id)) { target = want; v = x.R / x.L * have.V; other = have.Name; }
            else { target = have; v = x.L / x.R * want.V; other = want.Name; }
            if (target == null || v <= 0 || double.IsNaN(v)) return null;
            px.Game[target.Id] = new PriceData.GameRate { V = v, At = DateTime.Now, Rate = x.Rate, Have = other, W = want.Id, H = have.Id };
            px.SaveGame();
            if (!slots.Any(sl => sl.Id == target.Id))
            {
                int empty = slots.FindIndex(sl => string.IsNullOrEmpty(sl.Id));
                if (empty >= 0) slots[empty].Id = target.Id; else slots.Add(new PxSlot { Id = target.Id });
                SaveSoon();
            }
            if (open && !calc && page == 2) { ratioWant = want.Id; ratioHave = have.Id; SaveSoon(); FillRatio(); }   // Simplifying Ratios: the scanned pair
            else if (!open || calc || page != 0) { page = 0; Expand(); } else Render();
            return target.Name + " = " + PriceData.Fmt(v * px.Ex) + " Ex (" + x.Rate + " " + other + ")";
        }

        // ---------- a set read off the game ("ชุดรูปอักขระ", middle mouse on that page) ----------
        public void ShowRunes(List<RuneReward> rr)
        {
            var set = new List<PxSlot>();
            foreach (var r in rr)
            {
                bool lvKnown = r.En.EndsWith(")", StringComparison.Ordinal) && r.En.Contains(" (Level "), gem = r.En.StartsWith("Uncut ", StringComparison.Ordinal) && !lvKnown;
                string name = gem ? r.En + " (Level 1)" : r.En;   // the page shows no level: Level 1 until the owner picks (owner 17 Dec); "(เลเวล 19)" rows come with it
                var it = px.Items.Values.FirstOrDefault(x => x.Name == name);
                var known = it ?? px.Extra.Values.FirstOrDefault(x => x.Name == name);   // not on poe.ninja: picture only
                set.Add(new PxSlot { Id = known != null ? known.Id : "", Q = Math.Max(1, r.Q),
                    Note = r.New ? "ชุดรูปนี้ยังไม่เคยเจอ (ไม่อยู่ในสมุดจำ) · อ่านจากตัวหนังสือ อาจผิด: " + r.Th + " · เก็บรูปไว้ในโฟลเดอร์ runes-new แล้ว ส่งให้ Claude เพิ่มได้"
                        : gem ? "ในเกมไม่บอกเลเวล ตั้งเป็นเลเวล 1 ไว้ · คลิกเพื่อเลือกเลเวลเอง" : it == null ? "ไม่มีการซื้อขายบน poe2scout / poe.ninja = 0 Div: " + r.Th
                        : r.Alt != null ? "อ่านชื่อไม่ชัด อาจเป็น " + r.Alt + " · คลิกเพื่อเลือกเอง" : null,
                    Unsure = r.Alt != null || known == null || r.New });
            }
            if (saved == null) saved = slots;
            slots = set; setTitle = "ชุดรูปอักขระ"; page = 0;
            ClosePick(); Expand();
        }
        void RestoreSet() { if (saved == null) return; slots = saved; saved = null; ClosePick(); Expand(); }

        public void Maybe() { if (!px.Busy && ((DateTime.Now - px.At).TotalMinutes > 30 || (px.Items.Count > 0 && px.Items.Values.All(i => string.IsNullOrEmpty(i.Src))) || (px.PricesLeague != null && px.PricesLeague != px.League))) Refresh(); }
        public Action PricesNew;   // fresh prices are in (the card by the mouse redraws itself)
        void Refresh() { px.Refresh(Dispatcher, () => { if (open && !calc) Render(); LeagueLook(); if (PricesNew != null) PricesNew(); }); Status(); }

        // ---------- the thing under the mouse, for what the currency exchange trades (owner 24 Dec): name, price, the whole pile ----------
        // same look as the market price line; the unit is the strip's (the money bag)
        public Border HoverCard(PxItem it, int qty)
        {
            Func<string, double, string, TextBlock> T = (s, fs, c) => new TextBlock { Text = s, FontSize = fs, Foreground = Look.B(c), FontFamily = Look.Ui, VerticalAlignment = VerticalAlignment.Center };
            var g = px.GameOf(it); double v = px.Val(it); var ci = CultureInfo.InvariantCulture;
            bool none = double.IsNaN(v) || v <= 0;   // nobody trades it = 0 (owner 22 Dec)
            var txt = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
            var nm = T(px.Th(it) ?? it.Name, 13.5, "#E8D9A8"); nm.FontWeight = FontWeights.SemiBold; txt.Children.Add(nm);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var p = T(none ? "0" : M(v), 20, "#FFFFFF"); p.FontWeight = FontWeights.Bold; row.Children.Add(p);
            var u = T(" " + U, 13.5, "#C9C2B8"); u.Margin = new Thickness(0, 4, 0, 0); row.Children.Add(u);
            if (qty > 1 && !none)
            {
                var sep = T("|", 15, "#5A5F6A"); sep.Margin = new Thickness(10, 2, 10, 0); row.Children.Add(sep);
                var a = T("กองนี้ " + qty.ToString("#,0", ci) + " ชิ้น = ", 13.5, "#C9C2B8"); a.Margin = new Thickness(0, 4, 0, 0); row.Children.Add(a);
                var b2 = T(M(v * qty), 17, "#EFCF6A"); b2.FontWeight = FontWeights.Bold; b2.Margin = new Thickness(0, 2, 0, 0); row.Children.Add(b2);
                var u2 = T(" " + U, 13.5, "#EFCF6A"); u2.Margin = new Thickness(0, 4, 0, 0); row.Children.Add(u2);
            }
            txt.Children.Add(row);
            string src = g != null ? "ราคาในเกม " + g.At.ToString("HH:mm", ci) : px.Items.Count == 0 ? (px.Busy ? "กำลังโหลดราคา…" : "ยังไม่มีราคา")
                : none ? "ไม่มีการซื้อขาย" : "ราคา ณ " + px.At.ToString(px.At.Date == DateTime.Today ? "HH:mm" : "d/M HH:mm", ci) + (px.Busy ? " · กำลังอัปเดต…" : "");
            txt.Children.Add(T(src, 12, g != null ? "#EFCF6A" : "#9A8F86"));
            var im = px.Img(it, 40, Dispatcher); im.VerticalAlignment = VerticalAlignment.Center;
            var pic = new Grid { Width = 40, Height = 40, VerticalAlignment = VerticalAlignment.Center }; pic.Children.Add(im);
            var tm = PriceData.TierMark(it, 40); if (tm != null) pic.Children.Add(tm);
            var sp = new StackPanel { Orientation = Orientation.Horizontal }; sp.Children.Add(pic); sp.Children.Add(txt);
            var b = new Border { Background = Look.B("#F00B0B0D"), BorderBrush = Look.B("#FFEFCF6A"), BorderThickness = new Thickness(0, 2, 0, 0), Padding = new Thickness(12, 7, 14, 8), Child = sp };
            TextOptions.SetTextFormattingMode(b, TextFormattingMode.Display);
            return b;
        }

        void Status()
        {
            if (status == null) return;
            string t;
            if (px.Items.Count == 0) t = px.Busy ? "กำลังโหลดราคา…" : "ยังไม่มีราคา (เน็ตหลุด?) · กด ↻ ลองใหม่";
            else
            {
                var c = CultureInfo.InvariantCulture;
                t = "ณ " + (px.At.Date == DateTime.Today ? px.At.ToString("HH:mm", c) : px.At.ToString("d/M HH:mm", c)) + (Un == 0 ? " · 1 Divine = " + PriceData.Fmt(px.Ex) + " Ex" : " · " + U + " · 1 Div = " + PriceData.Fmt(PerDiv(Un)))
                    + (px.Busy ? " · กำลังอัปเดต…" : px.Err ? " · บางหมวดโหลดไม่ได้" : "");
            }
            status.Text = t;
        }

        // the name as the Thai game shows it (Thai where poe2db has one), the English under it in small grey small caps
        TextBlock ItemName(PxItem it, double size)
        {
            string col = (it.Cat ?? "").Contains("Gem") ? "#1BA29B" : "#AA9E82", th = px.Th(it);
            if (th != null) return T(th, size, col);
            var t = T(it.Name, size, col);
            t.FontFamily = new FontFamily("Palatino Linotype"); System.Windows.Documents.Typography.SetCapitals(t, FontCapitals.SmallCaps); return t;
        }
        FrameworkElement ItemNames(PxItem it, double size)
        {
            var main = ItemName(it, size); main.TextTrimming = TextTrimming.CharacterEllipsis;
            if (px.Th(it) == null) return main;
            var sp = new StackPanel(); sp.Children.Add(main);
            var en = T(it.Name, size * 0.72, "#7F7A72"); en.FontFamily = new FontFamily("Palatino Linotype"); System.Windows.Documents.Typography.SetCapitals(en, FontCapitals.SmallCaps);
            en.TextTrimming = TextTrimming.CharacterEllipsis; en.Margin = new Thickness(0, -1, 0, 0); sp.Children.Add(en);
            return sp;
        }
        static Grid Dash(string s, double fs)
        {
            var g = new Grid { Width = 40, Height = 40 };
            g.Children.Add(new Rectangle { RadiusX = 7, RadiusY = 7, Stroke = B("#FF5A5F6A"), StrokeThickness = 1.2, StrokeDashArray = new DoubleCollection(new double[] { 3, 2 }) });
            var t = T(s, fs, "#8A8F9A"); t.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(t);
            return g;
        }

        void Render()
        {
            if (page == 1) { FillSell(); Status(); return; }
            if (page == 2) { FillRatio(); Status(); return; }
            if (page >= 3) { FillRank(); Status(); return; }
            if (strip == null) return;
            strip.Children.Clear(); els.Clear();
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i]; PxItem it = null; if (!string.IsNullOrEmpty(s.Id)) px.Items.TryGetValue(s.Id, out it);
                PxItem shown = it ?? px.Any(s.Id);   // no price, but known: still its picture
                var col = new StackPanel { MinWidth = 58, Margin = new Thickness(0, 0, 4, 0), Background = B("#01000000"), Cursor = Cursors.Hand };
                var g = new Grid { Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
                if (shown != null) { g.Children.Add(px.Img(shown, 40, Dispatcher)); var tm = PriceData.TierMark(shown, 40); if (tm != null) g.Children.Add(tm); } else g.Children.Add(Dash("?", 18));
                // number badge top-right (shown for 1 only on hover) · click = type a number
                var bd = new Border { Height = 17, MinWidth = 17, CornerRadius = new CornerRadius(8.5), Padding = new Thickness(4, 0, 4, 0), Background = B("#F02A2E38"), BorderBrush = B("#FF6A707C"),
                    BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -8, -12, 0), Cursor = Cursors.IBeam };
                var bt = T("1", 10.5, "#FFFFFF", FontWeights.Bold); bt.HorizontalAlignment = HorizontalAlignment.Center; bd.Child = bt;
                g.Children.Add(bd);
                // ✕ top-left, shown on hover = take this one out
                var xb = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = B("#FFB33A3A"), BorderBrush = B("#FF101114"), BorderThickness = new Thickness(1.2),
                    HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-9, -7, 0, 0), Cursor = Cursors.Hand, Visibility = Visibility.Collapsed, ToolTip = "เอาออก" };
                xb.Child = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L6,6 M6,0 L0,6"), Stroke = Brushes.White, StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                g.Children.Add(xb);
                if (s.Unsure)   // read off the game but not sure: an orange "?" (bottom-left)
                {
                    var um = new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(7.5), Background = B("#FFF08A3C"), BorderBrush = B("#FF101114"), BorderThickness = new Thickness(1.2),
                        HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(-8, 0, 0, -6), IsHitTestVisible = false };
                    var ut = T("?", 10.5, "#1E1702", FontWeights.Bold); ut.HorizontalAlignment = HorizontalAlignment.Center; ut.Margin = new Thickness(0, -1, 0, 0); um.Child = ut; g.Children.Add(um);
                }
                col.Children.Add(g);
                // the dearest one: a gold pill with a star, like the key mods of the item column (glow, sweep of light, breathing)
                var ph = new Grid { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
                var pill = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 1, 6, 2), BorderThickness = new Thickness(1) };
                var pr = new StackPanel { Orientation = Orientation.Horizontal };
                var star = new System.Windows.Shapes.Path { Data = Geometry.Parse("M12 2l2.9 6.9 7.1.6-5.4 4.7 1.7 7-6.3-3.9-6.3 3.9 1.7-7L2 9.5l7.1-.6z"), Fill = B("#FFEFCF6A"), Stretch = Stretch.Uniform,
                    Width = 11, Height = 11, Margin = new Thickness(0, 1, 4, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
                pr.Children.Add(star);
                var pt = T("", 12.5, "#B9AD9C"); pr.Children.Add(pt); pill.Child = pr; ph.Children.Add(pill);
                var shine = new Canvas { ClipToBounds = true, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
                var shT = new TranslateTransform(-30, 0);
                shine.Children.Add(new Rectangle { Width = 26, Height = 30, RenderTransform = shT,
                    Fill = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 246, 214), 0), new GradientStop(Color.FromArgb(0x88, 255, 246, 214), 0.5), new GradientStop(Color.FromArgb(0, 255, 246, 214), 1) }, new Point(0, 0), new Point(1, 0.3)) });
                ph.Children.Add(shine); col.Children.Add(ph);
                var sub = T("", 10.5, "#8A8F99"); sub.HorizontalAlignment = HorizontalAlignment.Center; sub.Margin = new Thickness(0, 1, 0, 0); sub.Visibility = Visibility.Collapsed; col.Children.Add(sub);
                var tip = new ToolTip { Background = B("#FF141518"), BorderBrush = B("#FF5A4A32"), Foreground = B("#FFF3E9DC"), Padding = new Thickness(8, 6, 8, 6) };
                col.ToolTip = tip; ToolTipService.SetInitialShowDelay(col, 250);
                var e = new El { Sub = sub, I = i, It = it, Badge = bd, Bt = bt, Price = pt, Pill = pill, Star = star, Shine = shine, ShineT = shT, X = xb, Col = col, Tip = tip };
                xb.MouseLeftButtonDown += (o, ev) => ev.Handled = true;
                xb.MouseLeftButtonUp += (o, ev) => { ev.Handled = true; Remove(e.I); };
                bd.MouseLeftButtonDown += (o, ev) => ev.Handled = true;
                bd.MouseLeftButtonUp += (o, ev) => { ev.Handled = true; if (!e.Editing && e.It != null) EditQty(e); };
                col.MouseLeftButtonUp += (o, ev) => OpenPick(e.I);
                col.MouseRightButtonUp += (o, ev) => { ev.Handled = true; Remove(e.I); };
                col.MouseEnter += delegate { e.X.Visibility = Visibility.Visible; if (e.It != null && !e.Editing) e.Badge.Visibility = Visibility.Visible; };
                col.MouseLeave += delegate { e.X.Visibility = Visibility.Collapsed; if (!e.Editing && (e.I >= slots.Count || slots[e.I].Q <= 1))   /* the column may already be gone (17 Dec log: index out of range) */ e.Badge.Visibility = Visibility.Collapsed; };
                col.PreviewMouseWheel += (o, ev) =>
                {
                    if (e.It == null || e.Editing) return;
                    int step = (Native.GetAsyncKeyState(0x10) & 0x8000) != 0 ? 10 : 1;
                    slots[e.I].Q = Math.Max(1, Math.Min(99999, slots[e.I].Q + (ev.Delta > 0 ? step : -step)));
                    ev.Handled = true; Values(); SaveSoon();
                };
                strip.Children.Add(col); els.Add(e);
            }
            // + (dashed) = one more slot, picker opens at once · "ล้าง" = back to 2 empty slots
            var add = Dash("+", 20); add.Margin = new Thickness(4, 8, 8, 0); add.VerticalAlignment = VerticalAlignment.Top; add.Cursor = Cursors.Hand; add.Background = B("#01000000"); add.ToolTip = "เพิ่มของอีกชิ้น";
            add.MouseLeftButtonUp += delegate { slots.Add(new PxSlot()); Render(); OpenPick(slots.Count - 1); };
            // + and ล้าง stay together at the end of the row (never ล้าง alone on a row of its own)
            var tail = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            tail.Children.Add(add);
            var clr = T("ล้าง", 12.5, "#8A8F9A"); clr.VerticalAlignment = VerticalAlignment.Top; clr.Margin = new Thickness(6, 19, 4, 0); clr.Cursor = Cursors.Hand; clr.Background = B("#01000000"); clr.ToolTip = "ล้างทั้งหมด เหลือ 2 ช่องว่าง";
            clr.MouseLeftButtonUp += delegate { EmptySlots(); ClosePick(); SaveSoon(); Render(); };
            tail.Children.Add(clr); strip.Children.Add(tail);
            Values(); Status();
        }

        void Highlight(El e, bool on)
        {
            if (on == (e.Star.Visibility == Visibility.Visible)) return;
            e.Star.Visibility = e.Shine.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            e.Pill.Background = on ? B("#FF1E1702") : Brushes.Transparent;
            e.Pill.BorderBrush = on ? B("#FFEFCF6A") : Brushes.Transparent;
            e.Pill.Effect = on ? new System.Windows.Media.Effects.DropShadowEffect { Color = Look.C("#FFF3C4"), ShadowDepth = 0, BlurRadius = 12, Opacity = 1 } : null;
            if (on)
            {
                var sweep = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(2.5) };
                sweep.KeyFrames.Add(new LinearDoubleKeyFrame(-30, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                sweep.KeyFrames.Add(new EasingDoubleKeyFrame(90, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.5)), new SineEase { EasingMode = EasingMode.EaseInOut }));
                sweep.KeyFrames.Add(new DiscreteDoubleKeyFrame(90, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.5))));
                e.ShineT.BeginAnimation(TranslateTransform.XProperty, sweep);
                e.Pill.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0.78, TimeSpan.FromSeconds(0.9)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });
            }
            else { e.ShineT.BeginAnimation(TranslateTransform.XProperty, null); e.Pill.BeginAnimation(UIElement.OpacityProperty, null); e.Pill.Opacity = 1; }
        }

        void Remove(int i) { slots.RemoveAt(i); if (slots.Count == 0) EmptySlots(); ClosePick(); SaveSoon(); Render(); }

        void Values()
        {
            double mx = 0; var val = new double[els.Count];
            for (int k = 0; k < els.Count; k++) { var e = els[k]; if (e.It != null) val[k] = px.Val(e.It) * slots[e.I].Q; if (val[k] > mx) mx = val[k]; }
            int n = els.Count(e => e.It != null);
            for (int k = 0; k < els.Count; k++)
            {
                var e = els[k]; int qn = slots[e.I].Q; e.Bt.Text = qn.ToString(CultureInfo.InvariantCulture);
                if (!e.Editing) e.Badge.Visibility = e.It != null && (qn > 1 || e.Col.IsMouseOver) ? Visibility.Visible : Visibility.Collapsed;
                if (e.It != null)
                {
                    bool top = n >= 2 && mx > 0 && val[k] >= mx;
                    e.Price.Text = M(val[k]); e.Price.Foreground = B(top ? "#EFCF6A" : "#B9AD9C"); e.Price.FontWeight = top ? FontWeights.Bold : FontWeights.Normal;
                    Highlight(e, top);
                    var tp = new StackPanel(); tp.Children.Add(ItemNames(e.It, 16));
                    double one = px.Val(e.It); var gr = px.GameOf(e.It);
                    // second line under the price: the game's own rate (read off ค้าเงินตรา) or poe.ninja's 7-day move
                    if (gr != null) { e.Sub.Text = "ในเกม " + gr.At.ToString("HH:mm"); e.Sub.Foreground = B("#FFD9C38A"); e.Sub.Visibility = Visibility.Visible; }
                    else if (!double.IsNaN(e.It.Chg) && Math.Abs(e.It.Chg) >= 5)
                    {
                        e.Sub.Text = (e.It.Chg > 0 ? "↑" : "↓") + PriceData.Fmt(Math.Abs(e.It.Chg)) + "%"; e.Sub.Foreground = B(e.It.Chg > 0 ? "#FF7BD88F" : "#FFE8787A"); e.Sub.Visibility = Visibility.Visible;
                    }
                    else e.Sub.Visibility = Visibility.Collapsed;
                    var l2 = "ชิ้นละ " + M(one) + " " + UL; if (qn > 1) l2 += " · " + qn + " ชิ้น = " + M(val[k]) + " " + UL;
                    l2 += Un != 0 ? " (≈ " + PriceData.Div(val[k]) + " Div)" : " (≈ " + PriceData.Fmt(val[k] * px.Ex) + " Ex)";
                    tp.Children.Add(T(l2, 12.5, "#F3E9DC"));
                    if (gr != null) tp.Children.Add(T("ราคาจากหน้าค้าเงินตราในเกม " + gr.At.ToString("HH:mm") + " (อัตรา " + gr.Rate + " กับ " + gr.Have + ") · " + PriceData.SrcName(e.It) + " ว่า " + M(e.It.V) + " " + UL + " · ใช้ราคาในเกม " + PriceData.GameHours + " ชม.", 12, "#D9C38A"));
                    if (!double.IsNaN(e.It.Chg)) tp.Children.Add(T(PriceData.SrcName(e.It) + " 7 วัน: " + (e.It.Chg >= 0 ? "ขึ้น " : "ลง ") + PriceData.Fmt(Math.Abs(e.It.Chg)) + "%", 12, e.It.Chg >= 0 ? "#7BD88F" : "#E8787A"));
                    if (slots[e.I].Note != null) tp.Children.Add(T(slots[e.I].Note, 12, "#EFCF6A"));
                    tp.Children.Add(T("ลูกกลิ้ง = เพิ่ม/ลด · คลิกเลขมุมรูป = พิมพ์ · คลิก = เปลี่ยน · ✕ หรือคลิกขวา = เอาออก", 11, "#8A8F9A"));
                    e.Tip.Content = tp;
                }
                else
                {
                    e.Sub.Visibility = Visibility.Collapsed;
                    // not on poe.ninja = nobody trades it = 0 Div (owner 22 Dec)
                    bool none = px.Items.Count > 0 && px.Any(slots[e.I].Id) != null;
                    e.Price.Text = !string.IsNullOrEmpty(slots[e.I].Id) && px.Items.Count == 0 ? "…" : none ? "0" : "เลือก"; e.Price.Foreground = B(none ? "#B9AD9C" : "#6F6A66"); e.Price.FontWeight = FontWeights.Normal;
                    Highlight(e, false); e.Tip.Content = slots[e.I].Note ?? (none ? "ไม่มีการซื้อขายบน poe2scout / poe.ninja ในลีก " + px.League + " = 0 " + U : "คลิกเพื่อเลือกของ");
                }
            }
        }

        // ---------- page 2: Best Selling Rate — one item, the 3 currencies it fetches the most in (as Divine), best first ----------
        static readonly Dictionary<string, string> CurName = new Dictionary<string, string> { { "divine", "Divine Orb" }, { "exalted", "Exalted Orb" }, { "chaos", "Chaos Orb" } };
        // owner's drawing 19 Dec: a narrow left column — the item box ("?" until one is picked, click = pick) with "เลือก" under it,
        // then ซื้อ above ขาย — and the table on the right (always 5 numbered rows, empty when there is no data)
        void FillSell()
        {
            if (sellBox == null) return;
            sellBox.Children.Clear();
            PxItem it = null; if (!string.IsNullOrEmpty(sellId)) px.Items.TryGetValue(sellId, out it);
            bool buy = sellCheap;
            List<PxPair> ps = null; string note = null;
            if (it == null) note = "คลิก ? เพื่อเลือกของ";
            else
            {
                ps = px.PairsNow(it);
                if (ps == null)
                {
                    note = "กำลังดึงอัตราแลก…";
                    string want = it.Id;
                    px.Pairs(it, Dispatcher, r => { if (page == 1 && sellId == want && sellBox != null) { if (r == null) FillSellError(); else FillSell(); } });
                }
            }
            var real = ps == null ? new List<PxPair>() : ps.Where(x => !double.IsNaN(x.Div) && x.Div > 0).ToList();
            var ok = (buy ? real.OrderBy(x => x.Div) : real.OrderByDescending(x => x.Div)).Take(3).ToList();   // 3 rows (owner 19 Dec, was 5)
            // left column: as tall as the table, the two buttons share what is left under the item box (owner 19 Dec)
            var side = new Grid { Width = 48, Margin = new Thickness(0, 0, 12, 0) };
            foreach (var h in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Star) }) side.RowDefinitions.Add(new RowDefinition { Height = h });
            var box = new Grid { Width = 46, Height = 46, Cursor = Cursors.Hand, Background = B("#01000000"), HorizontalAlignment = HorizontalAlignment.Center };
            if (it != null)
            {
                box.Children.Add(new Rectangle { RadiusX = 7, RadiusY = 7, Fill = B("#F0161A22"), Stroke = B("#FF3A3F4A"), StrokeThickness = 1 });
                var im = px.Img(it, 40, Dispatcher); im.HorizontalAlignment = HorizontalAlignment.Center; im.VerticalAlignment = VerticalAlignment.Center; box.Children.Add(im);
                var tm = PriceData.TierMark(it, 46); if (tm != null) box.Children.Add(tm);
                var tip = new StackPanel(); tip.Children.Add(ItemNames(it, 14)); tip.Children.Add(T("ราคากลาง " + M(px.Val(it)) + " " + U + " · คลิกเพื่อเปลี่ยน", 11.5, "#8A8F99"));
                box.ToolTip = tip;
            }
            else { var d = Dash("?", 20); d.Width = 46; d.Height = 46; box.Children.Add(d); box.ToolTip = "คลิกเพื่อเลือกของ"; }
            box.MouseLeftButtonUp += (o, ev) => { ev.Handled = true; OpenPick(-1); };
            side.Children.Add(box);
            var lb = T("เลือก", 10.5, "#8A8F99"); lb.HorizontalAlignment = HorizontalAlignment.Center; lb.Margin = new Thickness(0, 1, 0, 3); Grid.SetRow(lb, 1); side.Children.Add(lb);
            foreach (var opt in new[] { true, false }) { var sb = SellModeButton(opt); Grid.SetRow(sb, opt ? 2 : 3); side.Children.Add(sb); }
            // the table
            var tb = new Grid();
            foreach (var w in new[] { new GridLength(20), new GridLength(1, GridUnitType.Star), new GridLength(1, GridUnitType.Auto), new GridLength(1, GridUnitType.Auto) }) tb.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
            Action<UIElement, int, int> put = (e, r, c) => { Grid.SetRow(e, r); Grid.SetColumn(e, c); tb.Children.Add(e); };
            tb.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            string[] hd = buy ? new[] { "", "ซื้อด้วย", "จ่าย", "เทียบ" } : new[] { "", "ขายเป็น", "ได้", "เทียบ" };
            for (int c = 0; c < 4; c++) { var h = T(hd[c], 10.5, "#6E737D"); h.Margin = new Thickness(c >= 2 ? 14 : 0, 0, 0, 3); if (c >= 2) h.HorizontalAlignment = HorizontalAlignment.Right; put(h, 0, c); }
            for (int k = 0; k < 3; k++)
            {
                int r = k + 1; PxPair x = k < ok.Count ? ok[k] : null; bool best = k == 0 && x != null;
                tb.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) });
                var line = new Border { BorderBrush = B("#FF23272F"), BorderThickness = new Thickness(0, 1, 0, 0) }; Grid.SetColumnSpan(line, 4); put(line, r, 0);
                string fg = best ? "#EFCF6A" : "#E8E2D8"; var fw = best ? FontWeights.Bold : FontWeights.Normal;
                var rk = T(r.ToString(), 11.5, best ? "#EFCF6A" : x != null ? "#6E737D" : "#3E434C", fw); rk.VerticalAlignment = VerticalAlignment.Center; rk.Margin = new Thickness(2, 0, 0, 0); put(rk, r, 0);
                if (x == null) continue;
                var cell = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var cur = px.Any(x.Cur);
                if (cur != null) { var im = px.Img(cur, 22, Dispatcher); im.Margin = new Thickness(0, 0, 6, 0); im.VerticalAlignment = VerticalAlignment.Center; cell.Children.Add(im); }
                string cn; CurName.TryGetValue(x.Cur, out cn);
                var nm = T((cn ?? x.Cur).Replace(" Orb", ""), 12.5, fg, fw); nm.VerticalAlignment = VerticalAlignment.Center; cell.Children.Add(nm);
                if (x.Vol < 1) { var few = T("  แลกกันน้อย", 10, "#E8A060"); few.VerticalAlignment = VerticalAlignment.Center; cell.Children.Add(few); }
                cell.ToolTip = (buy ? "ซื้อ 1 ชิ้น จ่าย " : "ขาย 1 ชิ้น ได้ ") + PriceData.Div(x.Rate) + " " + (cn ?? x.Cur) + (x.Vol >= 1 ? " · แลกกัน ≈ " + M(x.Vol) + " " + U : " · แลกกันน้อยมาก เชื่อได้น้อย") + (x.Src == "s" ? " · จาก poe2scout 1 ชม. ล่าสุด" : " · จาก poe.ninja");
                put(cell, r, 1);
                var got = T(PriceData.Div(x.Rate), 12.5, fg, fw); got.HorizontalAlignment = HorizontalAlignment.Right; got.VerticalAlignment = VerticalAlignment.Center; got.Margin = new Thickness(14, 0, 0, 0); put(got, r, 2);
                var dv = T(M(x.Div) + " " + U, 12.5, fg, fw); dv.HorizontalAlignment = HorizontalAlignment.Right; dv.VerticalAlignment = VerticalAlignment.Center; dv.Margin = new Thickness(14, 0, 0, 0); put(dv, r, 3);
            }
            var body = new DockPanel(); DockPanel.SetDock(side, Dock.Left); body.Children.Add(side); body.Children.Add(tb);
            sellBox.Children.Add(body);
            if (note == null) note = real.Count == 0 ? "ยังไม่มีคนแลกของชิ้นนี้กับ Divine / Exalted / Chaos ในลีก " + px.League : "จาก " + string.Join(" + ", real.Select(x => x.Src == "s" ? "poe2scout (1 ชม. ล่าสุด)" : "poe.ninja").Distinct()) + " · ลีก " + px.League;
            var nt = T(note, 10, it != null && ps != null && real.Count == 0 ? "#E8A060" : "#5E636D"); nt.TextWrapping = TextWrapping.Wrap; nt.Margin = new Thickness(0, 6, 0, 0);
            sellBox.Children.Add(nt);
        }
        // ซื้อ / ขาย — design 3 (owner 19 Dec): no frame, the chosen one has a gold bar on its left and bright gold text
        FrameworkElement SellModeButton(bool opt)
        {
            bool on = sellCheap == opt;
            var t = T(opt ? "ซื้อ" : "ขาย", 13, on ? "#EFCF6A" : "#6E737D", on ? FontWeights.Bold : FontWeights.Normal); t.VerticalAlignment = VerticalAlignment.Center;
            var bt = new Border { MinHeight = 22, Margin = new Thickness(0, 1, 0, 1), Background = B("#01000000"), BorderBrush = B(on ? "#FFEFCF6A" : "#00000000"), BorderThickness = new Thickness(2, 0, 0, 0), Padding = new Thickness(10, 0, 0, 0), Cursor = Cursors.Hand,
                Child = t, ToolTip = opt ? "ซื้อ: เงินตราไหนจ่ายถูกที่สุด" : "ขาย: เงินตราไหนได้มากที่สุด" };
            if (!on) { bt.MouseEnter += delegate { t.Foreground = B("#B9B3A8"); }; bt.MouseLeave += delegate { t.Foreground = B("#6E737D"); }; }
            bt.MouseLeftButtonUp += (o, ev) => { ev.Handled = true; if (sellCheap != opt) { sellCheap = opt; SaveSoon(); FillSell(); } };
            return bt;
        }
        void FillSellError()
        {
            if (sellBox == null) return;
            if (sellBox.Children.Count > 0) sellBox.Children.RemoveAt(sellBox.Children.Count - 1);
            sellBox.Children.Add(T("ดึงอัตราแลกไม่ได้ (เน็ตหลุด?) · กด ↻ ลองใหม่", 10.5, "#E8A060"));
        }
        // ---------- page 3: Simplifying Ratios (owner 19 Dec, design 2 of 6): what is wanted | what is given, as the game's ค้าเงินตรา window.
        // The game takes whole numbers only, so the rate becomes its lowest whole ratio: the decimals moved away (× 10^n), then ÷ the
        // greatest common divisor (1.25 : 3 -> 125 : 300 -> 5 : 12). The real numbers (owner 3ข): a rate read off the game as it is;
        // a poe.ninja one with 2 decimals on its bigger side (268.37 Ex for 1 Divine -> 100 : 26837).
        // owner 22 Dec: both boxes take a number; typing one works the other out, rounded down; a row of the real values (decimals)
        // under them; the line under that short: only that what is paid is not more than enough
        TextBlock ratioBig, ratioSub, ratioLine, ratioRealW, ratioRealH; TextBox ratioQty, ratioPayBox; bool ratioSetting;
        void FillRatio()
        {
            if (ratioBox == null) return;
            ratioBox.Children.Clear();
            PxItem w = px.Any(ratioWant), h = px.Any(ratioHave);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Func<bool, FrameworkElement> side = (want) =>
            {
                var it = want ? w : h;
                var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                var lab = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 1, 8, 2), Background = B(want ? "#FF2A3420" : "#FF3A2A18"), HorizontalAlignment = HorizontalAlignment.Center,
                    Child = T(want ? "เงินตราที่ต้องการ" : "เงินตราที่มี", 11.5, want ? "#FFBFD9A0" : "#FFF2C48A", FontWeights.SemiBold) };
                col.Children.Add(lab);
                var box = new Grid { Width = 46, Height = 46, Cursor = Cursors.Hand, Background = B("#01000000"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 6) };
                if (it != null)
                {
                    box.Children.Add(new Rectangle { RadiusX = 7, RadiusY = 7, Fill = B("#F0161A22"), Stroke = B("#FF3A3F4A"), StrokeThickness = 1 });
                    var im = px.Img(it, 40, Dispatcher); im.HorizontalAlignment = HorizontalAlignment.Center; im.VerticalAlignment = VerticalAlignment.Center; box.Children.Add(im);
                    var tm = PriceData.TierMark(it, 46); if (tm != null) box.Children.Add(tm);
                    var tip = new StackPanel(); tip.Children.Add(ItemNames(it, 14)); tip.Children.Add(T("ราคากลาง " + M(px.Val(it)) + " " + U + " · คลิกเพื่อเปลี่ยน", 11.5, "#8A8F99"));
                    box.ToolTip = tip;
                }
                else { var d = Dash("?", 20); d.Width = 46; d.Height = 46; box.Children.Add(d); box.ToolTip = "คลิกเพื่อเลือกเงินตรา"; }
                box.MouseLeftButtonUp += (o, ev) => { ev.Handled = true; OpenPick(want ? -2 : -3); };
                col.Children.Add(box);
                var tb = new TextBox { MinWidth = 58, FontSize = 14, FontWeight = FontWeights.SemiBold, HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(2, 2, 2, 3),
                    Background = B("#00000000"), Foreground = B("#FFF3E9DC"), CaretBrush = B("#FFF3E9DC"), BorderThickness = new Thickness(0), FontFamily = Look.Ui,
                    ToolTip = want ? "จำนวนที่อยากได้ (พิมพ์แล้วโปรแกรมคิดฝั่งขวาให้)" : "จำนวนที่มี (พิมพ์แล้วโปรแกรมคิดฝั่งซ้ายให้)" };
                tb.PreviewMouseLeftButtonDown += delegate { TakeKeys(); tb.Focus(); };
                tb.TextChanged += delegate
                {
                    if (ratioSetting) return;
                    int n; if (!int.TryParse(tb.Text.Replace(",", ""), out n) || n < 1) return;
                    n = Math.Min(9999999, n);
                    if (want) { ratioN = n; ratioFromHave = false; } else { ratioM = n; ratioFromHave = true; }
                    SaveSoon(); RatioCalc();
                };
                tb.KeyDown += (o, ev) => { if (ev.Key == Key.Return || ev.Key == Key.Escape) { RatioCalc(); GiveKeys(); } };
                tb.LostKeyboardFocus += delegate { RatioCalc(); };   // a half-typed box ("c", "") goes back to the number
                // owner 22 Dec: arrows inside the box, « ‹ = −10 −1, › » = +1 +10 (this box becomes the one typed)
                var frame = new Border { BorderBrush = B("#FF5A5F6A"), BorderThickness = new Thickness(1), Background = B("#FF0F1218"), HorizontalAlignment = HorizontalAlignment.Center , ToolTip = "ลูกกลิ้งเมาส์ = เพิ่ม/ลดทีละ 1 · ‹ › = ทีละ 1 · « » = ทีละ 10" };
                var row = new DockPanel { LastChildFill = true };
                Func<string, int, Dock, Border> arrow = (glyph, step, dock) =>
                {
                    var t = T(glyph, 14, "#FF8A8F99", FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
                    var ab = new Border { Width = 17, Background = B("#01000000"), Cursor = Cursors.Hand, Child = t, ToolTip = (step > 0 ? "+" : "−") + Math.Abs(step) };
                    ab.MouseEnter += delegate { t.Foreground = B("#FFEFCF6A"); ab.Background = B("#FF1C212B"); }; ab.MouseLeave += delegate { t.Foreground = B("#FF8A8F99"); ab.Background = B("#01000000"); };
                    ab.MouseLeftButtonDown += (o, ev) =>
                    {
                        ev.Handled = true;
                        int cur; if (!int.TryParse(tb.Text.Replace(",", ""), out cur)) cur = want ? ratioN : ratioM;
                        int nv = Math.Max(1, Math.Min(9999999, cur + step));
                        if (want) { ratioN = nv; ratioFromHave = false; } else { ratioM = nv; ratioFromHave = true; }
                        SaveSoon(); RatioCalc();
                    };
                    DockPanel.SetDock(ab, dock); return ab;
                };
                row.Children.Add(arrow("«", -10, Dock.Left)); row.Children.Add(arrow("‹", -1, Dock.Left));
                row.Children.Add(arrow("»", 10, Dock.Right)); row.Children.Add(arrow("›", 1, Dock.Right));
                row.Children.Add(tb); frame.Child = row;
                // owner 22 Dec: the mouse wheel over the box = +1 / −1 (this box becomes the one typed)
                frame.PreviewMouseWheel += (o, ev) =>
                {
                    ev.Handled = true;
                    int cur; if (!int.TryParse(tb.Text.Replace(",", ""), out cur)) cur = want ? ratioN : ratioM;
                    int nv = Math.Max(1, Math.Min(9999999, cur + (ev.Delta > 0 ? 1 : -1)));
                    if (want) { ratioN = nv; ratioFromHave = false; } else { ratioM = nv; ratioFromHave = true; }
                    SaveSoon(); RatioCalc();
                };
                col.Children.Add(frame);
                if (want) ratioQty = tb; else ratioPayBox = tb;
                var real = T("", 10.5, "#8A8F99"); real.HorizontalAlignment = HorizontalAlignment.Center; real.Margin = new Thickness(0, 3, 0, 0);
                col.Children.Add(real);
                if (want) ratioRealW = real; else ratioRealH = real;
                return col;
            };
            var l = side(true); Grid.SetColumn(l, 0); g.Children.Add(l);
            var mid = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0) };
            var ml = T("อัตราลงตัว", 11, "#8A8F99"); ml.HorizontalAlignment = HorizontalAlignment.Center; mid.Children.Add(ml);
            ratioBig = T("–", 24, "#FFEFCF6A", FontWeights.Bold); ratioBig.HorizontalAlignment = HorizontalAlignment.Center; mid.Children.Add(ratioBig);
            ratioSub = T("", 10.5, "#8A8F99"); ratioSub.HorizontalAlignment = HorizontalAlignment.Center; ratioSub.TextAlignment = TextAlignment.Center; mid.Children.Add(ratioSub);
            Grid.SetColumn(mid, 1); g.Children.Add(mid);
            var r = side(false); Grid.SetColumn(r, 2); g.Children.Add(r);
            ratioBox.Children.Add(g);
            ratioLine = T("", 11.5, "#B9B3A8"); ratioLine.TextWrapping = TextWrapping.Wrap; ratioLine.TextAlignment = TextAlignment.Center; ratioLine.Margin = new Thickness(0, 8, 0, 0);
            ratioBox.Children.Add(ratioLine);
            // scan the ค้าเงินตรา window on screen: its rate updates the prices everywhere (as the scan key does) and fills both sides
            var foot = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var scan = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = B("#FF6A5A2A"), Background = B("#FF2A2410"), Padding = new Thickness(9, 2, 9, 3), Cursor = Cursors.Hand,
                ToolTip = "เปิดหน้าค้าเงินตราในเกมไว้ แล้วกด: อ่านเงินตรา 2 ฝั่ง + อัตราตลาดจากจอ (อัปเดตราคาทั้งโปรแกรม)", Child = T("สแกนหน้าค้าเงินตรา", 11.5, "#FFEFCF6A", FontWeights.SemiBold) };
            scan.MouseEnter += delegate { scan.Background = B("#FF3A3216"); }; scan.MouseLeave += delegate { scan.Background = B("#FF2A2410"); };
            scan.MouseLeftButtonDown += (o, ev) => ev.Handled = true;
            scan.MouseLeftButtonUp += (o, ev) => { ev.Handled = true; if (ScanExchange != null) ScanExchange(); };
            DockPanel.SetDock(scan, Dock.Right); foot.Children.Add(scan);
            var swap = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), BorderBrush = B("#FF3A3F4A"), Padding = new Thickness(9, 2, 9, 3), Cursor = Cursors.Hand, Background = B("#00000000"),
                ToolTip = "สลับ ต้องการ ⇄ มี", Child = T("⇄ สลับ", 11.5, "#FFC9CED8"), HorizontalAlignment = HorizontalAlignment.Left };
            swap.MouseLeftButtonDown += (o, ev) => ev.Handled = true;
            swap.MouseLeftButtonUp += (o, ev) => { ev.Handled = true; var t0 = ratioWant; ratioWant = ratioHave; ratioHave = t0; SaveSoon(); FillRatio(); };
            foot.Children.Add(swap);
            ratioBox.Children.Add(foot);
            RatioCalc();
        }
        static long Gcd(long a, long b) { while (b != 0) { long t = a % b; a = b; b = t; } return Math.Abs(a); }
        // "2.4" -> 24, 1 decimal
        static bool Dec(string s, out long num, out int dec)
        {
            num = 0; dec = 0; s = (s ?? "").Trim().Replace(",", "");
            var m = System.Text.RegularExpressions.Regex.Match(s, @"^(\d+)(?:\.(\d+))?$"); if (!m.Success) return false;
            string f = m.Groups[2].Value; dec = f.Length;
            return long.TryParse(m.Groups[1].Value + f, out num) && dec <= 6;
        }
        // want : have as the smallest whole numbers; how: the steps, for the line under it
        public static bool Lowest(string L, string R, out long a, out long b)
        {
            a = b = 0; long ln, rn; int ld, rd;
            if (!Dec(L, out ln, out ld) || !Dec(R, out rn, out rd) || ln <= 0 || rn <= 0) return false;
            int d = Math.Max(ld, rd); for (int i = ld; i < d; i++) ln *= 10; for (int i = rd; i < d; i++) rn *= 10;   // × 10^d both sides
            long g = Gcd(ln, rn); a = ln / g; b = rn / g;                                                             // ÷ ห.ร.ม.
            return true;
        }
        void RatioCalc()
        {
            if (ratioBig == null) return;
            PxItem w = px.Any(ratioWant), h = px.Any(ratioHave);
            var c = CultureInfo.InvariantCulture;
            Action<TextBox, string> put = (tb, t) => { if (tb.IsKeyboardFocusWithin && tb.Text.Replace(",", "") == t.Replace(",", "")) return; ratioSetting = true; tb.Text = t; ratioSetting = false; };
            Action<string, string> say = (big, line) =>
            {
                ratioBig.Text = big; ratioSub.Text = ""; ratioLine.Text = line; ratioLine.Foreground = B("#FFB9B3A8");
                if (!ratioQty.IsKeyboardFocusWithin) put(ratioQty, ratioN.ToString(c)); if (!ratioPayBox.IsKeyboardFocusWithin) put(ratioPayBox, ratioM.ToString(c));
                ratioRealW.Text = ratioRealH.Text = "";
            };
            if (w == null || h == null) { say("–", "คลิกรูปเพื่อเลือกเงินตราทั้งสองฝั่ง"); return; }
            if (w.Id == h.Id) { say("–", "เลือกเงินตราคนละอย่าง"); return; }
            // the rate: read off the game for this very pair (3 h), else the prices (game or poe.ninja) with 2 decimals on the bigger side
            string L = null, R = null, from;
            var gw = px.GameOf(w); var gh = px.GameOf(h);
            Func<PriceData.GameRate, bool> pair = z => z != null && z.Rate != null && z.Rate.Contains(":") && ((z.W == w.Id && z.H == h.Id) || (z.W == h.Id && z.H == w.Id));
            var gr = pair(gw) ? gw : pair(gh) ? gh : null;
            if (gr != null)
            {
                var pr = gr.Rate.Split(':'); L = pr[0].Trim(); R = pr[1].Trim();
                if (gr.W != w.Id) { var t0 = L; L = R; R = t0; }   // scanned the other way round
                from = "ในเกม " + gr.At.ToString("HH:mm", c);
            }
            else
            {
                double vw = px.Val(w), vh = px.Val(h);
                if (!(vw > 0) || !(vh > 0)) { say("–", "ยังไม่มีราคาของ " + (vw > 0 ? h.Name : w.Name) + " · กด ↻ หรือสแกนหน้าค้าเงินตรา"); return; }
                double rr = vw / vh;   // have for 1 wanted
                if (rr >= 1) { L = "1"; R = Math.Round(rr, 2).ToString("0.##", c); } else { L = Math.Round(1 / rr, 2).ToString("0.##", c); R = "1"; }
                if (R == "0" || L == "0") { say("–", "ราคาต่างกันมากเกินไป"); return; }
                from = px.GameOf(w) != null || px.GameOf(h) != null ? "ราคาในเกม + " + PriceData.SrcName(px.GameOf(w) != null ? h : w) : PriceData.SrcName(w) == PriceData.SrcName(h) ? PriceData.SrcName(w) : "poe2scout + poe.ninja";
            }
            long a, b;
            if (!Lowest(L, R, out a, out b)) { say("–", "อ่านอัตรา " + L + " : " + R + " ไม่ได้"); return; }
            ratioBig.Text = a.ToString("#,0", c) + " : " + b.ToString("#,0", c);
            ratioSub.Text = "อัตรา " + L + " : " + R + "\n" + from;
            ratioBig.ToolTip = L + " : " + R + " → ×10 ยกกำลังเท่าจำนวนทศนิยม → ÷ ห.ร.ม. = " + a + " : " + b;
            // the box typed last decides; the other one = the rate × it, rounded down (no decimals in the game)
            decimal realW, realH; long showW, showH; bool exact;
            if (!ratioFromHave) { long n = ratioN; realW = n; realH = (decimal)n * b / a; showW = n; showH = (long)Math.Floor(realH); exact = n * b % a == 0; ratioM = (int)Math.Min(int.MaxValue, Math.Max(1, showH)); }
            else { long m = ratioM; realH = m; realW = (decimal)m * a / b; showH = m; showW = (long)Math.Floor(realW); exact = m * a % b == 0; ratioN = (int)Math.Max(1, showW); }
            put(ratioQty, showW.ToString("#,0", c)); put(ratioPayBox, showH.ToString("#,0", c));
            ratioRealW.Text = "ค่าจริง " + realW.ToString("#,0.####", c); ratioRealH.Text = "ค่าจริง " + realH.ToString("#,0.####", c);
            var calc = ratioFromHave ? ratioQty : ratioPayBox;   // the side worked out: orange when it was rounded down
            calc.Foreground = B(exact ? "#FFF3E9DC" : "#FFE8A060"); (ratioFromHave ? ratioPayBox : ratioQty).Foreground = B("#FFF3E9DC");
            string wn = w.Name.Replace(" Orb", ""), hn = h.Name.Replace(" Orb", "");
            if (exact) { ratioLine.Text = "ลงตัวพอดี ✓"; ratioLine.Foreground = B("#FF7BD88F"); }
            else
            {
                ratioLine.Text = !ratioFromHave ? "ปัดเศษลง · จ่าย " + showH.ToString("#,0", c) + " " + hn + " ไม่เกินค่าจริง"
                                                : "ปัดเศษลง · ได้ " + showW.ToString("#,0", c) + " " + wn + " ไม่เกินเงินที่มี";
                ratioLine.Foreground = B("#FFE8A060");
            }
        }
        // ---------- page 4: Currency Rankings — every item of the Currency group by value, 4 columns, all shown (owner 18 Dec: all, no scrolling) ----------
        // ---------- page 5: Low Trading Volume (owner 22 Dec) — every poe.ninja item, least traded first, the same cards + how much is traded ----------
        // both pages: a search box over the cards, Thai or English, every word in one of the two names (as the item picker); ranks keep their place
        string rankFind = ""; const int LowShow = 40;
        FrameworkElement RankSearch()
        {
            var g = new Grid { Margin = new Thickness(0, 6, 0, 0), Width = 300, HorizontalAlignment = HorizontalAlignment.Left };
            var tb = new TextBox { Text = rankFind, FontSize = 12.5, Padding = new Thickness(24, 3, 6, 3), Background = B("#FF0F1218"), Foreground = B("#FFF3E9DC"), CaretBrush = B("#FFF3E9DC"), BorderBrush = B("#FF3A3F4A"), FontFamily = Look.Ui };
            var hint = T("ค้นหาชื่อ (ไทยหรืออังกฤษ)", 12, "#6E737D"); hint.Margin = new Thickness(26, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center; hint.IsHitTestVisible = false;
            var ic = T("\uE721", 11, "#8A8F99"); ic.FontFamily = new FontFamily("Segoe MDL2 Assets"); ic.Margin = new Thickness(8, 0, 0, 0); ic.VerticalAlignment = VerticalAlignment.Center; ic.IsHitTestVisible = false;
            var clr = T("\uE711", 10, "#8A8F99"); clr.FontFamily = new FontFamily("Segoe MDL2 Assets"); clr.HorizontalAlignment = HorizontalAlignment.Right; clr.VerticalAlignment = VerticalAlignment.Center; clr.Margin = new Thickness(0, 0, 8, 0);
            clr.Cursor = Cursors.Hand; clr.ToolTip = "ล้างคำค้น"; clr.Background = B("#01000000");
            Action look = () => { hint.Visibility = tb.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; clr.Visibility = tb.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible; };
            tb.TextChanged += delegate { rankFind = tb.Text; look(); FillRank(); };
            tb.PreviewMouseLeftButtonDown += delegate { TakeKeys(); tb.Focus(); };
            tb.KeyDown += (o, ev) => { if (ev.Key == Key.Escape) { if (tb.Text.Length > 0) tb.Text = ""; else GiveKeys(); } else if (ev.Key == Key.Return) GiveKeys(); };
            clr.MouseLeftButtonDown += (o, ev) => ev.Handled = true;
            clr.MouseLeftButtonUp += (o, ev) => { ev.Handled = true; tb.Text = ""; };
            g.Children.Add(tb); g.Children.Add(hint); g.Children.Add(ic); g.Children.Add(clr); look();
            return g;
        }
        bool Finds(PxItem it, string[] words)
        {
            var th = px.Th(it) ?? "";
            return words.All(w => it.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0 || th.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        }
        void FillRank()
        {
            if (rankBox == null) return;
            rankBox.Children.Clear();
            bool low = page == 4;
            var top = low ? px.Items.Values.OrderBy(it => double.IsNaN(it.Vol) ? 0 : it.Vol).ThenBy(it => px.Val(it)).ToList()
                          : px.Items.Values.Where(it => it.Cat == "Currency").OrderByDescending(it => px.Val(it)).ToList();
            if (top.Count == 0) { rankBox.Children.Add(T(px.Busy ? "กำลังโหลดราคา…" : "ยังไม่มีราคา · กด ↻ ลองใหม่", 12.5, "#8A8F99")); return; }
            var words = (rankFind ?? "").Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var shown = Enumerable.Range(0, top.Count).Where(k => words.Length == 0 || Finds(top[k], words)).ToList();
            if (low) shown = shown.Take(LowShow).ToList();
            if (shown.Count == 0) { rankBox.Children.Add(T("ไม่เจอชื่อนี้ (พิมพ์ชื่อไทยหรืออังกฤษ เช่น อักขระ, chaos)", 12.5, "#8A8F99")); }
            var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4, Rows = Math.Max(1, (shown.Count + 3) / 4) };
            foreach (int k in shown)
            {
                var it = top[k];
                // Divine and Exalted, the two money units, stand out in their own colours (owner 18 Dec)
                string hl = it.Id == "divine" ? "#5BB8F0" : it.Id == "exalted" ? "#7BD88F" : null;
                var cell = new Border { Width = 176, Background = B(hl == "#5BB8F0" ? "#F0132A3C" : hl != null ? "#F0142E1E" : "#F0161A22"), CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 5, 8, 5), Margin = new Thickness(0, 0, 4, 4), 
                    BorderBrush = hl != null ? B(hl) : null, BorderThickness = new Thickness(hl != null ? 1.5 : 0) };
                var dp = new DockPanel();
                var rk = T((k + 1).ToString(), 11, k < 3 ? (low ? "#E8A060" : "#EFCF6A") : "#6E737D", FontWeights.Bold); rk.Width = k >= 99 ? 22 : 16; rk.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(rk, Dock.Left); dp.Children.Add(rk);
                var g = new Grid { Width = 30, Height = 30, Margin = new Thickness(0, 0, 6, 0) }; g.Children.Add(px.Img(it, 30, Dispatcher)); var tm = PriceData.TierMark(it, 30); if (tm != null) g.Children.Add(tm);
                DockPanel.SetDock(g, Dock.Left); dp.Children.Add(g);
                var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var nm = T(px.Th(it) ?? it.Name, 11.5, hl ?? "#D6DBE4"); nm.TextTrimming = TextTrimming.CharacterEllipsis; sp.Children.Add(nm);
                sp.Children.Add(T(M(px.Val(it)) + " " + U, 12.5, hl ?? (!low && k < 3 ? "#EFCF6A" : "#F3E9DC"), FontWeights.SemiBold));
                double vol = double.IsNaN(it.Vol) ? 0 : it.Vol;
                if (low) sp.Children.Add(T("ยอดแลก ≈ " + M(vol) + " " + U, 10.5, "#E8A060"));
                var tip = new StackPanel(); tip.Children.Add(ItemNames(it, 14));
                tip.Children.Add(T("ราคากลาง " + M(px.Val(it)) + " " + U + " · ยอดแลกบน " + (it.Src == "s" ? "poe2scout (วันนี้ + เมื่อวาน)" : "poe.ninja") + " ≈ " + M(vol) + " " + U, 11.5, "#8A8F99"));
                cell.ToolTip = tip;
                dp.Children.Add(sp); cell.Child = dp; grid.Children.Add(cell);
            }
            if (shown.Count > 0) rankBox.Children.Add(grid);
            string foot = low ? "ยอดแลกน้อยสุดก่อน · ของทั้งหมด " + top.Count + " ชนิด" + (words.Length == 0 ? " · แสดง " + Math.Min(LowShow, top.Count) + " อันดับแรก" : "")
                              : "เงินตราทั้งหมด " + top.Count + " ชนิด";
            if (words.Length > 0) foot = "เจอ " + Enumerable.Range(0, top.Count).Count(k => Finds(top[k], words)) + (low && shown.Count >= LowShow ? " (แสดง " + LowShow + ")" : "") + " · " + foot;
            var cnt = T(foot, 10.5, "#6E737D"); cnt.Margin = new Thickness(0, 4, 0, 0); rankBox.Children.Add(cnt);
        }

        void EditQty(El e)
        {
            var tb = new TextBox { Text = slots[e.I].Q.ToString(CultureInfo.InvariantCulture), MinWidth = 40, FontSize = 11, Padding = new Thickness(1, 0, 1, 0), BorderThickness = new Thickness(0),
                Background = B("#FF262C38"), Foreground = Brushes.White, CaretBrush = Brushes.White, HorizontalContentAlignment = HorizontalAlignment.Center };
            e.Editing = true; e.Badge.Child = tb; e.Badge.Visibility = Visibility.Visible;
            TakeKeys();
            tb.Loaded += delegate { tb.Focus(); tb.SelectAll(); };
            tb.PreviewTextInput += (o, ev) => { if (!ev.Text.All(char.IsDigit)) ev.Handled = true; };
            tb.KeyDown += (o, ev) => { if (ev.Key == Key.Return) EndQty(e, tb, true); else if (ev.Key == Key.Escape) EndQty(e, tb, false); };
            tb.LostKeyboardFocus += delegate { EndQty(e, tb, true); };
            tb.MouseLeftButtonUp += (o, ev) => ev.Handled = true;
        }
        void EndQty(El e, TextBox tb, bool ok)
        {
            if (!e.Editing) return; e.Editing = false;
            int n; if (ok && int.TryParse(tb.Text, out n) && n >= 1) { slots[e.I].Q = Math.Min(99999, n); SaveSoon(); }
            e.Badge.Child = e.Bt;
            GiveKeys(); Values();
        }

        void OpenPick(int i)
        {
            pickSlot = i; pick.Visibility = Visibility.Visible;
            if (i < 0) { q.Text = ""; Fill(); TakeKeys(); q.Focus(); return; }   // Best Selling Rate: any item
            // an Uncut gem: list its levels; a name with no price: search by it
            PxItem cur = null; if (i < slots.Count && !string.IsNullOrEmpty(slots[i].Id)) px.Items.TryGetValue(slots[i].Id, out cur);
            q.Text = cur != null && cur.Name.StartsWith("Uncut ", StringComparison.Ordinal) ? System.Text.RegularExpressions.Regex.Replace(cur.Name, @"\s*\(Level \d+\)$", "")
                : cur == null && i < slots.Count && slots[i].Note != null && slots[i].Note.StartsWith("ไม่มีการซื้อขาย", StringComparison.Ordinal) ? slots[i].Note.Substring(slots[i].Note.IndexOf(':') + 1).Trim()
                : i < slots.Count && slots[i].Unsure && cur != null ? CommonStart(px.Th(cur) ?? cur.Name, slots[i].Note) : "";
            q.CaretIndex = q.Text.Length; Fill();
            TakeKeys(); q.Focus();
        }
        // "อักขระเหล็กชั้นสูง" + "อ่านชื่อไม่ชัด อาจเป็น อักขระชาร์จชั้นสูง ·" -> "อักขระ": the search shows both
        static string CommonStart(string a, string note)
        {
            int k = note.IndexOf("อาจเป็น ", StringComparison.Ordinal); if (k < 0) return "";
            string b = note.Substring(k + 8); int n = 0;
            while (n < a.Length && n < b.Length && a[n] == b[n]) n++;
            return a.Substring(0, n).Trim();
        }
        void ClosePick()
        {
            if (pick == null || pick.Visibility != Visibility.Visible) return;
            pick.Visibility = Visibility.Collapsed; GiveKeys();
        }
        void Choose(string id)
        {
            if (page == 1) { sellId = id; ClosePick(); SaveSoon(); FillSell(); return; }
            if (page == 2) { if (pickSlot == -3) ratioHave = id; else ratioWant = id; ClosePick(); SaveSoon(); FillRatio(); return; }
            if (slots.Where((sl, k) => k != pickSlot).Any(sl => sl.Id == id)) { ClosePick(); return; }   // already there
            if (pickSlot >= 0 && pickSlot < slots.Count) { slots[pickSlot].Id = id; slots[pickSlot].Note = null; slots[pickSlot].Unsure = false; }
            ClosePick(); SaveSoon(); Render();
        }
        void Fill()
        {
            list.Children.Clear();
            var words = q.Text.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            // Thai or English: every word must be in one of the two names
            // already in the strip (another slot) = not offered again (owner 18 Dec: no duplicates)
            var taken = new HashSet<string>(page != 0 ? new string[0] : slots.Where((sl, k) => k != pickSlot && !string.IsNullOrEmpty(sl.Id)).Select(sl => sl.Id));
            // the owner's stars come first, each group in the usual order (most valuable first)
            var all = px.Items.Values.Where(it => !taken.Contains(it.Id)).Where(it => { var th = px.Th(it) ?? ""; return words.All(w => it.Name.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0 || th.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0); })
                .OrderByDescending(it => favs.Contains(it.Id)).ThenByDescending(it => it.V).Take(50).ToList();
            // picking an Uncut gem's level: level order reads easier than price order
            if (all.Count > 0 && all.All(it => it.Name.StartsWith("Uncut ", StringComparison.Ordinal)))
                all = all.OrderBy(it => it.Name.Substring(0, it.Name.IndexOf('(') < 0 ? it.Name.Length : it.Name.IndexOf('('))).ThenBy(it => { var m = System.Text.RegularExpressions.Regex.Match(it.Name, @"Level (\d+)"); return m.Success ? int.Parse(m.Groups[1].Value) : 0; }).ToList();
            if (all.Count == 0)
            {
                var nt = T(px.Items.Count > 0 ? "ไม่เจอของชื่อนี้ (พิมพ์ชื่อไทยหรืออังกฤษ เช่น อักขระ, หินสกิล, exalted)" : "ยังไม่มีราคา รอโหลดสักครู่", 12.5, "#9A8F86"); nt.Margin = new Thickness(4, 6, 0, 6);
                list.Children.Add(nt); return;
            }
            foreach (var it in all)
            {
                var r = new Border { Background = B("#F0161A22"), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 0, 3), Cursor = Cursors.Hand, Tag = it.Id };
                r.MouseEnter += delegate { r.Background = B("#F0262C38"); }; r.MouseLeave += delegate { r.Background = B("#F0161A22"); };
                var dp = new DockPanel();
                var im = px.Img(it, 26, Dispatcher); var ig = new Grid { Width = 26, Height = 26, Margin = new Thickness(0, 0, 8, 0) }; ig.Children.Add(im);
                var tm = PriceData.TierMark(it, 26); if (tm != null) ig.Children.Add(tm);
                DockPanel.SetDock(ig, Dock.Left); dp.Children.Add(ig);
                var pv = T(M(px.Val(it)) + " " + U, 12.5, "#F3E9DC"); pv.Margin = new Thickness(8, 0, 2, 0); DockPanel.SetDock(pv, Dock.Right); dp.Children.Add(pv);
                // the star right after the name: gold = favourite; a faint outline on the hovered row = click to add
                bool fav = favs.Contains(it.Id);
                var star = new TextBlock { Text = fav ? "★" : "☆", FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 17, Foreground = B(fav ? "#FFF2C94C" : "#FFB9AD9C"),
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Cursor = Cursors.Hand, Opacity = fav ? 1 : 0, Background = B("#01000000"),
                    ToolTip = fav ? "เอาออกจากรายการโปรด" : "เพิ่มเป็นรายการโปรด (ขึ้นบนสุด)" };
                var sid = it.Id;
                star.MouseLeftButtonDown += (o, ev) => ev.Handled = true;
                star.MouseLeftButtonUp += (o, ev) => { ev.Handled = true; if (!favs.Remove(sid)) favs.Add(sid); SaveSoon(); Fill(); };
                if (!fav) { r.MouseEnter += delegate { star.Opacity = 0.75; }; r.MouseLeave += delegate { star.Opacity = 0; }; }
                var nm = new StackPanel { Orientation = Orientation.Horizontal }; var names = ItemNames(it, 14.5); names.VerticalAlignment = VerticalAlignment.Center;
                nm.Children.Add(names); nm.Children.Add(star);
                dp.Children.Add(nm);
                r.Child = dp;
                var id = it.Id; r.MouseLeftButtonUp += delegate { Choose(id); };
                list.Children.Add(r);
            }
        }
    }

    // Tooltips of every window of ours (23 Dec: also the picture bar and the MOD settings). WPF's own tooltip has no owner window, so it
    // falls BEHIND as soon as its window or the strip (every 2 s) is raised. This one is a small window owned by the window it
    // belongs to, raised again with the strip; the mouse goes through it.
    class TipHost
    {
        static TipHost cur; public static bool TestOff;   // TestOff: stays off the screen (--test-tips)
        readonly Window host; Window win; Border box; ContentControl cc; FrameworkElement on; ToolTip from; object kept;
        public TipHost(Window host)
        {
            this.host = host; Attach(host);
            host.IsVisibleChanged += delegate { if (!host.IsVisible) Hide(); };
            host.Closed += delegate { Hide(); };
        }
        public void Attach(Window w) { w.AddHandler(ToolTipService.ToolTipOpeningEvent, new ToolTipEventHandler(Opening)); }
        public IntPtr Handle { get { return win == null ? IntPtr.Zero : new WindowInteropHelper(win).Handle; } }
        // NOSIZE | NOMOVE | NOACTIVATE | NOOWNERZORDER: the tooltip alone goes to the front
        public static void Raise() { if (cur != null && cur.win != null && cur.win.IsVisible) Native.SetWindowPos(cur.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0200); }
        void Opening(object sender, ToolTipEventArgs e)
        {
            var fe = e.Source as FrameworkElement; if (fe == null) return;
            e.Handled = true;   // no WPF tooltip
            Show(fe);
        }
        public void Show(FrameworkElement fe)
        {
            if (cur != null && cur != this) cur.Hide();
            Hide();
            object c = fe.ToolTip; var t = c as ToolTip; if (c == null || !host.IsVisible) return;
            if (win == null)
            {
                cc = new ContentControl { FontFamily = Look.Ui, FontSize = 12 };
                box = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Child = cc, Margin = new Thickness(0, 0, 6, 6) };
                box.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 8, ShadowDepth = 2, Opacity = 0.6 };
                TextOptions.SetTextFormattingMode(box, TextFormattingMode.Display);
                win = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false, ShowActivated = false,
                    ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, Left = -20000, Top = -20000, Content = box, IsHitTestVisible = false, Owner = host };
                win.SourceInitialized += delegate { var h = Handle; Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x20 | 0x80 | 0x08000000); };
            }
            if (t != null)
            {
                kept = t.Content; from = t; t.Content = null;   // an element can have one parent: borrowed, given back on hide
                box.Background = t.Background ?? Look.B("#FF141518"); box.BorderBrush = t.BorderBrush ?? Look.B("#FF5A4A32"); box.Padding = t.Padding; cc.Foreground = t.Foreground ?? Look.B("#FFF3E9DC");
                cc.Content = Body(kept);
            }
            else
            {
                box.Background = Look.B("#FF141518"); box.BorderBrush = Look.B("#FF3A3F4A"); box.Padding = new Thickness(8, 4, 8, 5); cc.Foreground = Look.B("#FFF3E9DC");
                cc.Content = Body(c);
            }
            var w = Window.GetWindow(fe) ?? host;
            win.Opacity = 0; win.Show(); win.UpdateLayout();
            var m = Mouse.GetPosition(w); double x = w.Left + m.X + 12, y = w.Top + m.Y + 22;
            var wa = Area(w);
            if (y + win.ActualHeight > wa.Bottom) y = w.Top + m.Y - 8 - win.ActualHeight;   // no room below: above the mouse
            x = Math.Max(wa.Left, Math.Min(x, wa.Right - win.ActualWidth));
            if (!TestOff) { win.Left = x; win.Top = Math.Max(wa.Top, y); }
            win.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(100)));
            on = fe; fe.MouseLeave += Leave; fe.PreviewMouseDown += Leave;
            cur = this; Raise();
        }
        static object Body(object c) { return c is string ? new TextBlock { Text = (string)c, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 } : c; }
        // the work area of the screen the mouse is on (a picture may float on the second screen)
        static Rect Area(Window w)
        {
            try
            {
                var src = PresentationSource.FromVisual(w); double k = src.CompositionTarget.TransformToDevice.M11;
                var a = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
                return new Rect(a.X / k, a.Y / k, a.Width / k, a.Height / k);
            }
            catch { return SystemParameters.WorkArea; }
        }
        void Leave(object s, EventArgs e) { Hide(); }
        public void Hide()
        {
            if (on != null) { on.MouseLeave -= Leave; on.PreviewMouseDown -= Leave; on = null; }
            if (win != null && win.IsVisible) win.Hide();
            if (cc != null) cc.Content = null;
            if (from != null) { if (from.Content == null) from.Content = kept; from = null; kept = null; }
            if (cur == this) cur = null;
        }
        // --test-tips <out.txt>: the z-order, everything off the screen
        static bool Above(IntPtr a, IntPtr b) { for (var h = GetWindow(a, 2); h != IntPtr.Zero; h = GetWindow(h, 2)) if (h == b) return true; return false; }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        static Window Off(UIElement c) { var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Topmost = true, ShowInTaskbar = false, ShowActivated = false, Left = -20000, Top = -20000, Width = 60, Height = 60, Content = c }; w.Show(); return w; }
        public static string Test()
        {
            TestOff = true; var sb = new StringBuilder(); var el = new Border { ToolTip = "ทดสอบ" };
            Window a = Off(el), strip = Off(new Border()); IntPtr ha = new WindowInteropHelper(a).Handle, hs = new WindowInteropHelper(strip).Handle; var tip = new TipHost(a);
            Action<string> say = n => sb.AppendLine((Above(tip.Handle, ha) && Above(tip.Handle, hs) ? "ok   " : "FAIL ") + n);
            tip.Show(el); say("shown");
            Native.SetWindowPos(ha, new IntPtr(-1), 0, 0, 0, 0, 0x13); say("its window raised");
            Native.SetWindowPos(hs, new IntPtr(-1), 0, 0, 0, 0, 0x13); Raise(); say("strip tick");
            tip.Hide(); Native.SetWindowPos(hs, new IntPtr(-1), 0, 0, 0, 0, 0x13); tip.Show(el); say("shown again after a strip tick");
            tip.Hide(); sb.AppendLine((cur == null && !tip.win.IsVisible ? "ok   " : "FAIL ") + "hidden");
            a.Close(); strip.Close(); return sb.ToString();
        }
    }
}
