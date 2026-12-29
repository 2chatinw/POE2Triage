// Reads a copied POE2 item (Ctrl+Alt+C for tiers, Ctrl+C for the order the tooltip shows the lines in)
// and scores it: per mod, slot weight x tier factor (as the original Poe2Triage did), then (25 Dec) by what people really wear:
// one play style per item, enough good mods, a wanted base, and a type of item somebody buys (data\market.json, made by tools\rating\make-rating.py).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Poe2Triage
{
    enum Verdict { Priceless, Check, Valuable, Craft }

    class Mod
    {
        public string Kind;          // prefix, suffix, implicit, unique, other
        public int Tier;             // 0 = unknown
        public List<string> Lines = new List<string>();
        public double Points; public int Weight;
        public List<string> Cats = new List<string>();
    }

    // one line as the game shows it in the tooltip
    class ShownLine
    {
        public string Text;
        public List<Mod> Mods = new List<Mod>();
        public int Tier { get { var t = Mods.Where(m => m.Tier > 0).Select(m => m.Tier).ToList(); return t.Count > 0 ? t.Min() : 0; } }
        public double Points { get { return Mods.Count > 0 ? Mods.Max(m => m.Points) : 0; } }
        public bool Key;
    }

    class Result
    {
        public string Message;        // set when there is nothing to score (unique, unidentified, not an item...)
        public Verdict Verdict;
        public double Score;
        public int Prefixes, Suffixes, MaxAffix;
        public string Slot;
        public List<ShownLine> Lines = new List<ShownLine>();
        public List<string> Notes = new List<string>();
        public bool Corrupted;
        public bool InGameOrder;      // true when the plain copy told us the order the tooltip shows the lines in
    }

    class Engine
    {
        class Cat { public string Id; public Regex En; public HashSet<string> Th; }
        class Slot { public string Id; public Regex Match; public Dictionary<string, int> W = new Dictionary<string, int>(); public List<string> Req = new List<string>(); public Dictionary<string, int> Craft = new Dictionary<string, int>(); }
        readonly List<Cat> cats = new List<Cat>();
        readonly List<Slot> slots = new List<Slot>();
        // data\market.json
        double few; readonly List<KeyValuePair<Regex, double>> use = new List<KeyValuePair<Regex, double>>();   // item type -> % of players (level 90-95) wearing a rare one
        readonly Dictionary<string, int> bases = new Dictionary<string, int>(); readonly Dictionary<string, string> sideOf = new Dictionary<string, string>();
        const double GoodPoints = 1.6, BaseBonus = 0.5, FewSlack = 3;   // good = weight 2 at T1-2 or weight 3 at T1-3
        public double KeyPoints = 1.0, CutV = Rules.CutV, CutC = Rules.CutC;   // score lines for VALUABLE / CHECK (settings page)

        public Engine(string dataDir)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var th = (Dictionary<string, object>)js.DeserializeObject(File.ReadAllText(Path.Combine(dataDir, "thai-mod-texts.json"), Encoding.UTF8));
            foreach (object[] c in (object[])js.DeserializeObject(File.ReadAllText(Path.Combine(dataDir, "categories.json"), Encoding.UTF8)))
            {
                var id = (string)c[0];
                var set = new HashSet<string>();
                object list;
                if (th.TryGetValue(id, out list)) foreach (var s in (object[])list) set.Add(ThKey((string)s));
                cats.Add(new Cat { Id = id, En = new Regex((string)c[2], RegexOptions.IgnoreCase), Th = set });
            }
            foreach (var kv in (Dictionary<string, object>)js.DeserializeObject(File.ReadAllText(Path.Combine(dataDir, "slots.json"), Encoding.UTF8)))
            {
                var d = (Dictionary<string, object>)kv.Value;
                var s = new Slot { Id = kv.Key, Match = new Regex((string)d["m"], RegexOptions.IgnoreCase) };
                foreach (var w in (Dictionary<string, object>)d["w"]) s.W[w.Key] = Convert.ToInt32(w.Value);
                foreach (var r in (object[])d["req"]) s.Req.Add((string)r);
                foreach (var w in (Dictionary<string, object>)d["craft"]) s.Craft[w.Key] = Convert.ToInt32(w.Value);
                slots.Add(s);
            }
            var mf = Path.Combine(dataDir, "market.json");
            if (File.Exists(mf))
            {
                var d = (Dictionary<string, object>)js.DeserializeObject(File.ReadAllText(mf, Encoding.UTF8));
                few = Convert.ToDouble(d["few"], CultureInfo.InvariantCulture);
                foreach (object[] u in (object[])d["use"]) use.Add(new KeyValuePair<Regex, double>(new Regex((string)u[0], RegexOptions.IgnoreCase), Convert.ToDouble(u[1], CultureInfo.InvariantCulture)));
                foreach (var b in (Dictionary<string, object>)d["bases"]) bases[b.Key] = Convert.ToInt32(b.Value);
                foreach (var s in (Dictionary<string, object>)d["sides"]) foreach (var c in (object[])s.Value) sideOf[(string)c] = s.Key;
            }
            // the owner's own scores from the settings page (whole item types) replace the defaults (17 Dec)
            Dictionary<string, object> ui;
            double[] cut;
            foreach (var kv in Rules.LoadCustom(Path.GetDirectoryName(Path.GetFullPath(dataDir)), out ui, out cut))
            {
                var s = slots.FirstOrDefault(x => x.Id == kv.Key); if (s == null) continue;
                s.W = new Dictionary<string, int>(kv.Value.W); s.Req = new List<string>(kv.Value.Req); s.Craft = new Dictionary<string, int>(kv.Value.Craft);
            }
            CutV = cut[0]; CutC = cut[1];
        }

        // ---------- text helpers ----------
        static readonly Regex RangeRe = new Regex(@"\(-?[\d.]+-+-?[\d.]+\)");
        public static string Strip(string l) { return RangeRe.Replace(l, "").Trim(); }                       // "+61(57-61)" -> "+61"
        public static string Norm(string l) { return Regex.Replace(Regex.Replace(Strip(l), @"\d+(\.\d+)?", "#"), @"\s+", " ").Trim(); }
        internal static string ThKey(string l) { return Regex.Replace(Regex.Replace(Regex.Replace(Strip(l), @"\d+(\.\d+)?", "#"), @"[+\s]", ""), "#+", "#"); }
        static double Tf(int t) { return t == 1 ? 1 : t == 2 ? 0.8 : t == 3 ? 0.55 : t == 4 ? 0.3 : t <= 0 ? 0.5 : 0.12; }
        static string Get(IEnumerable<string> lines, string re)
        {
            foreach (var l in lines) { var m = Regex.Match(l, re); if (m.Success) return m.Groups[1].Value.Trim(); }
            return null;
        }
        static List<List<string>> Sections(string t)
        {
            t = (t ?? "").Replace("\r", "").Replace("﻿", "").Trim();
            return Regex.Split(t, @"\n-{4,}[ \t]*(?:\n|$)").Select(s => s.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList()).ToList();
        }
        static readonly Regex Special = new Regex(@"^(Corrupted|Mirrored|Unidentified|Note:|Sockets?:|Place into|Right click|มีมลทิน|ถูกสะท้อน|ยังไม่ได้ตรวจสอบ|รู:)");

        public static bool LooksLikeItem(string t) { return t != null && (t.Contains("Rarity:") || t.Contains("ความหายาก:")); }
        public static bool HasTiers(string t) { return t != null && Regex.IsMatch(t, @"^\{.*\}\s*$", RegexOptions.Multiline); }

        // ---------- judge ----------
        public Result Judge(string adv, string plain)
        {
            var r = new Result();
            var secs = Sections(adv);
            var all = secs.SelectMany(s => s).ToList();
            var cls = Get(all, @"^(?:Item Class|ชนิดไอเทม):\s*(.+)$");
            var rarity = Get(all, @"^(?:Rarity|ความหายาก):\s*(.+)$") ?? "";
            var ilvlS = Get(all, @"^(?:Item Level|เลเวลไอเทม):\s*(\d+)");
            if (cls == null) { r.Message = "อ่านของชิ้นนี้ไม่ได้"; return r; }
            if (all.Any(l => l == "Unidentified" || l == "ยังไม่ได้ตรวจสอบ")) { r.Message = "ยังไม่ได้ตรวจสอบ (ใช้ Scroll of Wisdom ก่อน)"; return r; }
            if (Regex.IsMatch(rarity, "unique|ยูนิค", RegexOptions.IgnoreCase)) { r.Message = "ของ Unique — ตัวนี้ให้คะแนนแค่ Rare / Magic"; return r; }
            bool rare = Regex.IsMatch(rarity, "rare|แรร์", RegexOptions.IgnoreCase), magic = Regex.IsMatch(rarity, "magic|เมจิก", RegexOptions.IgnoreCase);
            if (!rare && !magic) { r.Message = "ให้คะแนนแค่ของ Rare / Magic"; return r; }
            r.Corrupted = all.Contains("Corrupted") || all.Contains("มีมลทิน");

            // mods with their header { ... }
            var mods = new List<Mod>();
            foreach (var sec in secs)
            {
                Mod cur = null;
                foreach (var l in sec)
                {
                    var m = Regex.Match(l, @"^\{(.*)\}$");
                    if (m.Success)
                    {
                        var h = m.Groups[1].Value;
                        cur = new Mod
                        {
                            Kind = Regex.IsMatch(h, "Prefix|พรีฟิกซ์") ? "prefix" : Regex.IsMatch(h, "Suffix|ซัฟฟิกซ์") ? "suffix" :
                                   Regex.IsMatch(h, "Implicit|แฝง") ? "implicit" : Regex.IsMatch(h, "Unique|ยูนิค") ? "unique" : "other"
                        };
                        var t = Regex.Match(h, @"(?:Tier|Rank|อันดับ|ระดับ):\s*(\d+)");
                        if (t.Success) cur.Tier = int.Parse(t.Groups[1].Value);
                        mods.Add(cur);
                    }
                    else if (cur != null && !l.StartsWith("(")) cur.Lines.Add(l);
                }
            }
            var ex = mods.Where(m => m.Kind == "prefix" || m.Kind == "suffix").ToList();
            if (!HasTiers(adv)) { r.Message = "เกมไม่ได้ส่งข้อมูล Tier มา (ต้องก๊อปแบบ Ctrl+Alt+C)"; return r; }
            if (ex.Count == 0) { r.Message = "ไม่มี mod ให้คะแนน"; return r; }

            var slot = slots.FirstOrDefault(s => s.Match.IsMatch(cls)) ?? slots.First(s => s.Id == "other");
            r.Slot = slot.Id;
            foreach (var m in ex)
            {
                foreach (var l in m.Lines)
                {
                    string n = Norm(l), k = ThKey(l);
                    foreach (var c in cats) if (!m.Cats.Contains(c.Id) && (c.En.IsMatch(n) || c.Th.Contains(k))) m.Cats.Add(c.Id);
                }
            }
            // an item serves one play style: attack, spell or minion mods, whichever is worth most here; the others' mods count nothing
            string side = null; double best = -1;
            foreach (var s in new[] { "attack", "spell", "minion" })
            {
                double sum = ex.Sum(m => Worth(slot, m, s));
                if (sum > best) { best = sum; side = s; }
            }
            foreach (var m in ex) { m.Weight = WeightOf(slot, m, side); m.Points = Worth(slot, m, side); }
            int good = ex.Count(m => m.Points >= GoodPoints);
            r.Score = ex.Sum(m => m.Points);
            var head = secs[0];
            var bn = bases.Keys.FirstOrDefault(b => head.Any(l => l.Contains(b)));
            if (bn != null && good > 0) { r.Score += BaseBonus; r.Notes.Add("ฐานที่คนใช้เยอะ " + bn); }
            r.Score = Math.Round(r.Score, 1);
            // many middling mods do not make an item anybody buys
            if (good < 3 && r.Score >= CutV) { Cap(r, CutV); r.Notes.Add("mod ดีมีแค่ " + good); }
            if (good < 2 && r.Score >= CutC) { Cap(r, CutC); r.Notes.Add("mod ดีมีแค่ " + good); }
            r.Verdict = r.Score >= CutV ? Verdict.Valuable : r.Score >= CutC ? Verdict.Check : Verdict.Priceless;
            foreach (var need in slot.Req)
            {
                var have = ex.Where(m => m.Cats.Contains(need)).ToList();
                if (have.Count == 0) { Down(r); r.Notes.Add("ไม่มี " + need); }
                else if (have.Min(m => m.Tier <= 0 ? 9 : m.Tier) >= 4) { Down(r); r.Notes.Add(need + " Tier ต่ำ"); }
            }
            foreach (var u in use) if (u.Key.IsMatch(cls))
            {
                if (u.Value < few && r.Score < CutV + FewSlack) { Down(r); r.Notes.Add("คนใช้แค่ " + u.Value.ToString(CultureInfo.InvariantCulture) + "%"); }
                break;
            }
            r.Prefixes = ex.Count(m => m.Kind == "prefix"); r.Suffixes = ex.Count(m => m.Kind == "suffix");
            r.MaxAffix = rare ? 3 : 1;
            bool craftGood = ex.Any(m => m.Cats.Any(c => slot.Craft.ContainsKey(c) && m.Tier > 0 && m.Tier <= slot.Craft[c]));
            if (r.Verdict == Verdict.Priceless && craftGood && !r.Corrupted) r.Verdict = Verdict.Craft;
            int ilvl; if (ilvlS != null && int.TryParse(ilvlS, out ilvl) && ilvl < 75) r.Notes.Add("ilvl " + ilvl);

            // the order the tooltip shows the lines: from the plain copy when we have it
            var exLines = new List<KeyValuePair<string, Mod>>();
            foreach (var m in ex) foreach (var l in m.Lines) exLines.Add(new KeyValuePair<string, Mod>(l, m));
            List<string> order = null;
            if (!string.IsNullOrEmpty(plain) && !HasTiers(plain))
            {
                var stripped = new HashSet<string>(exLines.Select(x => Strip(x.Key)));
                var keys = new HashSet<string>(exLines.Select(x => ThKey(x.Key)));
                order = Sections(plain).SelectMany(s => s).Where(l => !Special.IsMatch(l) && (stripped.Contains(l) || keys.Contains(ThKey(l)))).ToList();
                if (order.Count == 0) order = null;
            }
            if (order != null) r.InGameOrder = true;
            else
            {
                // the game sent tiers on both copies: merge lines of the same stat the way the tooltip does
                // (e.g. life +26 and +141 shown as +167); the screen order is worked out later from line widths
                order = new List<string>();
                var seen = new Dictionary<string, int>();
                foreach (var x in exLines)
                {
                    var key = ThKey(x.Key); var txt = Strip(x.Key); int at;
                    if (seen.TryGetValue(key, out at)) order[at] = AddNumbers(order[at], txt);
                    else { seen[key] = order.Count; order.Add(txt); }
                }
            }
            foreach (var l in order)
            {
                var sl = new ShownLine { Text = l };
                foreach (var x in exLines) if (Strip(x.Key) == l && !sl.Mods.Contains(x.Value)) sl.Mods.Add(x.Value);
                if (sl.Mods.Count == 0) foreach (var x in exLines) if (ThKey(x.Key) == ThKey(l) && !sl.Mods.Contains(x.Value)) sl.Mods.Add(x.Value);
                sl.Key = sl.Points >= KeyPoints;
                r.Lines.Add(sl);
            }
            return r;
        }

        // "+26" + "+141" -> "+167" when both lines have exactly one number in the same place
        static string AddNumbers(string a, string b)
        {
            var ma = Regex.Matches(a, @"\d+(\.\d+)?"); var mb = Regex.Matches(b, @"\d+(\.\d+)?");
            if (ma.Count != 1 || mb.Count != 1) return a;
            double sum = double.Parse(ma[0].Value, CultureInfo.InvariantCulture) + double.Parse(mb[0].Value, CultureInfo.InvariantCulture);
            return a.Substring(0, ma[0].Index) + sum.ToString(CultureInfo.InvariantCulture) + a.Substring(ma[0].Index + ma[0].Length);
        }

        int WeightOf(Slot slot, Mod m, string side)
        {
            int w = 0;
            foreach (var c in m.Cats) { int v; string s; if (slot.W.TryGetValue(c, out v) && (!sideOf.TryGetValue(c, out s) || s == side)) w = Math.Max(w, v); }
            return w;
        }
        double Worth(Slot slot, Mod m, string side) { return Math.Round(WeightOf(slot, m, side) * Tf(m.Tier), 2); }

        // the number on screen always agrees with the verdict
        static void Cap(Result r, double line) { r.Score = Math.Min(r.Score, Math.Round(line - 0.1, 1)); }
        void Down(Result r)
        {
            if (r.Verdict == Verdict.Valuable) { r.Verdict = Verdict.Check; Cap(r, CutV); }
            else if (r.Verdict == Verdict.Check) { r.Verdict = Verdict.Priceless; Cap(r, CutC); }
        }

        public static string Describe(Result r)
        {
            var sb = new StringBuilder();
            if (r.Message != null) return "message: " + r.Message;
            sb.AppendLine("slot=" + r.Slot + " verdict=" + r.Verdict + " score=" + r.Score.ToString(CultureInfo.InvariantCulture) + " P " + r.Prefixes + "/" + r.MaxAffix + " S " + r.Suffixes + "/" + r.MaxAffix + (r.Corrupted ? " corrupted" : ""));
            foreach (var l in r.Lines) sb.AppendLine("  T" + l.Tier + " " + l.Points.ToString("0.0", CultureInfo.InvariantCulture) + (l.Key ? " KEY " : "     ") + l.Text + "  [" + string.Join(",", l.Mods.SelectMany(m => m.Cats).Distinct()) + "]");
            foreach (var n in r.Notes) sb.AppendLine("  note: " + n);
            return sb.ToString();
        }
    }
}
