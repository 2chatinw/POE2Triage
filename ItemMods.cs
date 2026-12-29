// Item Mods (29 Dec, owner's request after craftofexile.com): every mod each kind of item can have, from data\mods\mods.json
// (made by tools\mods, numbers from poe2db), and a try-out item: tick mods, and what cannot be on one item together is greyed out.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Poe2Triage
{
    class ModTier { public int Lv, Pic; public double W; public string[] Val = new string[2], Name = new string[2]; }
    class ItemMod
    {
        public string Sect; public int Side, Kind, AddP, AddS; public string[] Text = new string[2], Key = new string[2]; public string[] Tags, Fam; public List<ModTier> T = new List<ModTier>(); public string Hay; public double Pct = -1;
        public bool Sided { get { return Side == 1 || Side == 2; } }
        public bool Crafted { get { return Sect == "essence" || Sect == "perfect_essence" || Sect == "liquid"; } }
        public bool Enchant { get { return Sect == "corrupted" || Sect == "corruption_upgrade"; } }
        public bool Socket { get { return Array.IndexOf(ModBook.Sockets, Sect) >= 0; } }
        public bool ByLevel { get { return Sect == "normal" || Sect == "desecrated"; } }   // only for these is it known that the item level holds a tier back
        public string Id { get { return Sect + "|" + Side + "|" + Text[1] + "|" + string.Join("/", Fam); } }
        public string Full(int tier, int lang)   // the sentence with its numbers in it
        {
            var v = T[tier].Val[lang].Split(new[] { " / " }, StringSplitOptions.None); int i = 0; return Regex.Replace(Text[lang], "#", m => i < v.Length ? v[i++] : "#");
        }
    }
    class ItemBase { public string Id { get { return Name + "|" + string.Join("|", Imp[1]); } }   // Two-Stone Ring stands three times, with other resistances
        public string Name, Pic; public int Lv, P, S, Sock; public string[][] Props = new string[2][], Imp = new string[2][]; }
    class ItemType { public string Id, Th, Group, Pic; public int P, S, Sock; public List<ItemBase> Bases = new List<ItemBase>(); public Dictionary<string, List<ItemMod>> Mods = new Dictionary<string, List<ItemMod>>(); }
    class ModPick { public ItemMod M; public int T, N = 1; public bool Abyss; }   // Abyss: a normal mod that came out of the Well of Souls · N: how many of the same rune

    class ModBook
    {
        public List<ItemType> Types = new List<ItemType>(); public Dictionary<string, string> SectPic = new Dictionary<string, string>(); public string Dir;
        public static readonly string[] Sockets = { "Rune", "SoulCore", "UniqueRune", "Idol", "AbyssalEye", "CongealedMist" };
        public static readonly string[] Groups = { "ปกติ", "สามานย์", "เอสเซนส์", "รอยเลือด", "รอยหลอม", "ต้นมาตุรงค์", "อารมณ์เหลว", "มลทิน", "ของใส่รู", "สายสัมพันธ์" };
        public static readonly string[][] Sects = { new[] { "normal" }, new[] { "desecrated" }, new[] { "essence", "perfect_essence" }, new[] { "bloodmark" }, new[] { "soul", "chronomancy", "marksman", "decay", "destruction", "berserking", "rotmother" },
            new[] { "breach_otherworldly", "breach_minion", "breach_caster" }, new[] { "liquid" }, new[] { "corrupted", "corruption_upgrade" }, Sockets, new[] { "bonded" } };
        // name · what the Thai text has · colour · drawing (24 x 24)
        public static readonly string[] KindName = { "ทุกธาตุ", "ไฟ", "น้ำแข็ง", "สายฟ้า", "เคออส", "พลังชีวิต", "มานา", "ป้องกัน", "หลบหลีก", "STR", "INT", "มิเนียน", "โจมตี", "อื่น ๆ" };
        static readonly string[] KindRe = { "ธาตุ", "ไฟ|ลุกไหม้", "น้ำแข็ง|แช่แข็ง|หนาวเย็น", "สายฟ้า|ช็อค", "เคออส|พิษ", "พลังชีวิต|เลือด", "มานา", "โล่พลังงาน|เกราะ|บล็อค|บล็อก", "หลบหลีก|Dexterity", "Strength", "Intelligence", "มิเนียน|พันธมิตร|เพื่อนในระยะ", "ความเสียหาย|โจมตี|คริติคอล|แม่นยำ|กายภาพ|เวท|สกิล|ร่าย" };
        public static readonly string[] KindColor = { "#e8b04a", "#ff8a4c", "#79c4ff", "#f6dc55", "#c98bff", "#ff6f78", "#6d9bff", "#8fd6e8", "#7fdc8a", "#ff9f85", "#8fb0ff", "#ff9ad5", "#e0c3a0", "#b3bac7" };
        public static readonly string[] KindIcon = {
            "M12,3l2.6,5.8 6.4,.7-4.8,4.3 1.4,6.2L12,16.8 6.4,20l1.4-6.2L3,9.5l6.4-.7z", "M12,3c.6,4 5,5.8 5,11a5,5 0 0 1-10,.5c0-2.6 1.6-3.8 2.2-5.5 1,.8 1.4,1.8 1.5,3C12.3,9.5 12.7,6.5 12,3z", "M12,3v18M4.2,7.5l15.6,9M19.8,7.5l-15.6,9",
            "M14,3L6,13.5h5L9.5,21 18,10h-5z", "M12,12c1-1 2.6,0 2.2,1.6-.6,2-3.4,2.4-4.9,.7C7.4,12 9,8.5 12,8.2c3.8-.3 6.2,3 5.6,6.4C16.8,18.5 12.5,20.5 9,19", "M12,20S4,15 4,9.3A4.2,4.2 0 0 1 12,7.5a4.2,4.2 0 0 1 8,1.8C20,15 12,20 12,20z",
            "M12,3s6,6.8 6,11.2a6,6 0 0 1-12,0C6,9.8 12,3 12,3z", "M12,3l7.5,2.8V11c0,5-3.2,8.3-7.5,10-4.3-1.7-7.5-5-7.5-10V5.8z", "M5,19C5,9 11,4 20,4c0,9-5,15-15,15zM5,19l8-8", "M5,9v6M8,7v10M16,7v10M19,9v6M8,12h8",
            "M4,6c3-1.2 6-.8 8,1 2-1.8 5-2.2 8-1v12c-3-1.2-6-.8-8,1-2-1.8-5-2.2-8-1zM12,7v12", "M6,10a6,6 0 0 1 12,0v4l-2,2v4H8v-4l-2-2zM9.5,11.5v1M14.5,11.5v1M12,17v3", "M19,4L9,14M7,12l5,5M4,20l4.5-4.5M19,4h-4M19,4v4", "M12,5v14M5,12h14" };

        public static ModBook Load(string dir)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 100 }; var d = (Dictionary<string, object>)js.DeserializeObject(File.ReadAllText(System.IO.Path.Combine(dir, "mods.json"), Encoding.UTF8));
            var S = ((object[])d["S"]).Cast<string>().ToArray(); var P = ((object[])d["P"]).Cast<string>().ToArray(); var b = new ModBook { Dir = dir }; Func<object, int> n = o => Convert.ToInt32(o, CultureInfo.InvariantCulture); Func<object, string> pic = o => n(o) < 0 ? null : P[n(o)];
            Func<object, string[]> strs = o => ((object[])o).Cast<string>().ToArray(); foreach (var x in (Dictionary<string, object>)d["sect"]) b.SectPic[x.Key] = pic(x.Value);
            var res = KindRe.Select(r => new Regex(r)).ToArray(); var kinds = new Dictionary<string, int>(); var keys = new Dictionary<string, string>(); Func<string, string> key = s => { string k; if (!keys.TryGetValue(s, out k)) keys[s] = k = Key(s); return k; };
            var bases = (Dictionary<string, object>)d["bases"]; var items = (Dictionary<string, object>)d["items"];
            foreach (object[] t in (object[])d["types"])
            {
                var lim = (object[])t[4]; var y = new ItemType { Id = (string)t[0], Th = (string)t[1], Group = (string)t[2], Pic = pic(t[3]), P = n(lim[0]), S = n(lim[1]), Sock = n(t[5]) }; b.Types.Add(y);
                foreach (object[] q in (object[])bases[y.Id])
                    y.Bases.Add(new ItemBase { Name = (string)q[0], Pic = pic(q[1]), Lv = n(q[2]), Props = new[] { strs(q[3]), strs(q[5]) }, Imp = new[] { strs(q[4]), strs(q[6]) }, P = n(q[7]), S = n(q[8]), Sock = n(q[9]) });
                foreach (var sect in (Dictionary<string, object>)items[y.Id])
                {
                    var L = y.Mods[sect.Key] = new List<ItemMod>();
                    foreach (object[] g in (object[])sect.Value)
                    {
                        var m = new ItemMod { Sect = sect.Key, Side = n(g[0]), Text = new[] { Bare.Replace(S[n(g[1])], "$1"), Bare.Replace(S[n(g[2])], "$1") }, Tags = ((object[])g[3]).Select(o => S[n(o)]).ToArray(), Fam = ((object[])g[5]).Select(o => S[n(o)]).Where(f => f != "").ToArray() }; L.Add(m);
                        foreach (object[] r in (object[])g[4]) m.T.Add(new ModTier { Lv = n(r[0]), W = Convert.ToDouble(r[1], CultureInfo.InvariantCulture), Val = new[] { S[n(r[2])], S[n(r[4])] }, Name = new[] { S[n(r[3])], S[n(r[5])] }, Pic = n(r[6]) });
                        for (int i = 0; i < 2; i++) m.Key[i] = key(m.Text[i]);
                        int k; if (!kinds.TryGetValue(m.Text[0], out k)) { for (k = 0; k < res.Length && !res[k].IsMatch(m.Text[0]); k++) { } kinds[m.Text[0]] = k; } m.Kind = k;
                        m.Hay = (m.Text[0] + " " + m.Text[1] + " " + string.Join(" ", m.Tags) + " " + (m.Socket || m.Crafted || m.Sect == "bonded" ? string.Join(" ", m.T.Select(x => x.Name[0] + " " + x.Name[1])) : "")).ToLowerInvariant();
                        foreach (Match a in Regex.Matches(m.Text[1], @"\+(\d+) (Prefix|Suffix) Modifiers? allowed")) if (a.Groups[2].Value == "Prefix") m.AddP += int.Parse(a.Groups[1].Value); else m.AddS += int.Parse(a.Groups[1].Value);
                    }
                }
            }
            b.Pics = P; return b;
        }
        public static string Key(string s) { return Engine.ThKey(Range.Replace(s, "#")); }
        public string[] Pics; static readonly Regex Bare = new Regex(@"\((\d+(?:\.\d+)?[–-]\d+(?:\.\d+)?)\)"), Range = new Regex(@"\(?\d+(\.\d+)?[–-]\d+(\.\d+)?\)?");
        readonly Dictionary<string, BitmapSource> seen = new Dictionary<string, BitmapSource>();
        public BitmapSource Pic(string file)
        {
            if (file == null) return null; BitmapSource s; if (seen.TryGetValue(file, out s)) return s;
            try { var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.UriSource = new Uri(System.IO.Path.Combine(Dir, file)); i.EndInit(); i.Freeze(); s = i; } catch (Exception ex) { Log.Write("mod picture " + file + ": " + ex.Message); }
            return seen[file] = s;
        }
        // chance of each normal mod on its own side at this item level. Weight 0 or 1 in poe2db = not known; too many of those = no numbers at all
        public static void Chances(List<ItemMod> l, int ilvl)
        {
            foreach (int side in new[] { 1, 2 })
            {
                var g = l.Where(m => m.Side == side).ToList(); double sum = 0; int no = g.Count(m => m.T[0].W <= 1); var w = new Dictionary<ItemMod, double>();
                foreach (var m in g) { double x = m.T.Where(t => t.Lv <= ilvl && t.W > 1).Sum(t => t.W); w[m] = x; sum += x; }
                foreach (var m in g) m.Pct = no > g.Count * 0.2 || m.T[0].W <= 1 || sum <= 0 ? -1 : w[m] / sum * 100;
            }
        }
    }

    // The try-out item. What may be together (checked with real items on the market, 29 Dec):
    //  · two mods of one FAMILY never — whatever section and side they come from (plain mana + mana out of the Well of Souls = the same family)
    //  · so many prefixes and suffixes (the base may change it) · one desecrated · one crafted (essence / liquid emotion) · one blood mark
    //  · the corruption enchant is outside all that: one, two when corrupted twice
    class ModSim
    {
        public ItemType Type; public ItemBase Base; public int Ilvl = 82; public List<ModPick> Picks = new List<ModPick>();
        public int MaxP { get { return Math.Max(0, Type.P + (Base == null ? 0 : Base.P) + Picks.Sum(p => p.M.AddP * p.N)); } }
        public int MaxS { get { return Math.Max(0, Type.S + (Base == null ? 0 : Base.S) + Picks.Sum(p => p.M.AddS * p.N)); } }
        public int Sock { get { return Base == null || Base.Sock == 0 ? Type.Sock : Base.Sock < 0 ? Type.Sock + 1 : Base.Sock; } }
        public int Count(int side) { return Picks.Count(p => p.M.Side == side && p.M.Sided); }
        public int Used { get { return Picks.Where(p => p.M.Socket).Sum(p => p.N); } }
        public static bool Black(ModPick p) { return p.M.Sect == "desecrated" || p.Abyss; }
        public ModPick Has(ItemMod m) { return Picks.FirstOrDefault(p => p.M == m); }
        public int Best(ItemMod m) { if (!m.ByLevel) return 0; for (int i = 0; i < m.T.Count; i++) if (m.T[i].Lv <= Ilvl) return i; return -1; }

        // the one already on the item that shares a family with m
        public ModPick Same(ItemMod m)
        {
            return m.Sided ? Picks.FirstOrDefault(p => p.M.Sided && p.M != m && p.M.Fam.Intersect(m.Fam).Any()) : null;
        }
        // why m cannot be ticked now (null = it can). kind: dup · full · one · level · no
        public string Why(ItemMod m, int lang, out string kind)
        {
            kind = null; if (Has(m) != null) return null; Func<ModPick, string> q = p => "“" + p.M.Text[lang].Replace("\n", " ") + "”";
            if (m.Sect == "bonded") { kind = "no"; return "ได้มาพร้อมของใส่รูชิ้นนั้นเอง เลือกแยกไม่ได้"; }
            if (m.Socket) return null;
            if (m.Enchant) { if (Picks.Count(p => p.M.Enchant) < 2) return null; kind = "one"; return "มลทินมีได้มากสุด 2 อัน (แตกมลทินซ้อน)"; }
            var s = Same(m); if (s != null) { kind = "dup"; return "ซ้ำกับ " + q(s); }
            if (Best(m) < 0) { kind = "level"; return "ต้องเลเวลไอเทม " + m.T[m.T.Count - 1].Lv + " ขึ้นไป"; }
            s = m.Sect == "desecrated" ? Picks.FirstOrDefault(Black) : null; if (s != null) { kind = "one"; return "ม็อดสามานย์มีได้อันเดียว มี " + q(s) + " อยู่แล้ว"; }
            s = m.Crafted ? Picks.FirstOrDefault(p => p.M.Crafted) : null; if (s != null) { kind = "one"; return "เอสเซนส์ / อารมณ์เหลว ใส่ได้อันเดียว มี " + q(s) + " อยู่แล้ว"; }
            s = m.Sect == "bloodmark" ? Picks.FirstOrDefault(p => p.M.Sect == "bloodmark") : null; if (s != null) { kind = "one"; return "รอยเลือดมีได้อันเดียว มี " + q(s) + " อยู่แล้ว"; }
            int max = m.Side == 1 ? MaxP + m.AddP : MaxS + m.AddS; if (Count(m.Side) >= max) { kind = "full"; return (m.Side == 1 ? "พรีฟิกซ์" : "ซัฟฟิกซ์") + (max == 0 ? " ฐานนี้ใส่ไม่ได้" : " เต็มแล้ว " + Count(m.Side) + "/" + max); }
            return null;
        }
        public string Tick(ItemMod m, int tier, int lang)   // null = done
        {
            var p = Has(m); if (p == null) { string k; var why = Why(m, lang, out k); if (why != null) return why; }
            int t = tier < 0 ? Best(m) : tier; if (t < 0) t = 0; if (m.ByLevel && m.T[t].Lv > Ilvl) return "อันดับนี้ต้องเลเวลไอเทม " + m.T[t].Lv + " ขึ้นไป";
            if (p == null) Picks.Add(new ModPick { M = m, T = t }); else p.T = t; return null;
        }
        public string Blacken(ModPick p)   // a normal mod <-> the same one out of the Well of Souls
        {
            if (p.Abyss) { p.Abyss = false; return null; } if (p.M.Sect != "normal") return "ทำได้เฉพาะม็อดปกติ"; if (Picks.Any(Black)) return "ม็อดสามานย์มีได้อันเดียว"; p.Abyss = true; return null;
        }
        public List<string> Wrong()   // things that no longer fit, after the base / level / another mod was changed
        {
            var r = new List<string>(); if (Count(1) > MaxP) r.Add("พรีฟิกซ์เกิน " + Count(1) + "/" + MaxP); if (Count(2) > MaxS) r.Add("ซัฟฟิกซ์เกิน " + Count(2) + "/" + MaxS);
            var hi = Picks.Where(p => p.M.ByLevel && p.M.T[p.T].Lv > Ilvl).Select(p => p.M.T[p.T].Lv).ToList(); if (hi.Count > 0) r.Add("มีม็อดที่ต้องเลเวลไอเทม " + hi.Max());
            if (Used > Sock) r.Add("ใส่รู " + Used + " แต่ฐานนี้ปกติมี " + Sock + " รู"); return r;
        }
        public Dictionary<string, object> Save()
        {
            return new Dictionary<string, object> { { "b", Base == null ? null : Base.Id }, { "l", Ilvl }, { "p", Picks.Select(p => (object)new Dictionary<string, object> { { "id", p.M.Id }, { "t", p.T }, { "n", p.N }, { "a", p.Abyss } }).ToArray() } };
        }
        public static ModSim Load(ItemType y, Dictionary<string, object> d)
        {
            var s = new ModSim { Type = y, Base = First(y) }; object v; if (d == null) return s;
            if (d.TryGetValue("b", out v) && v is string) s.Base = y.Bases.FirstOrDefault(b => b.Id == (string)v) ?? s.Base; if (d.TryGetValue("l", out v) && v != null) s.Ilvl = Math.Max(1, Math.Min(100, Convert.ToInt32(v)));
            if (d.TryGetValue("p", out v) && v is object[]) foreach (var o in ((object[])v).OfType<Dictionary<string, object>>())
            {
                object x; if (!o.TryGetValue("id", out x)) continue; var id = Convert.ToString(x); var m = y.Mods.SelectMany(k => k.Value).FirstOrDefault(k => k.Id == id); if (m == null || s.Has(m) != null) continue;
                s.Picks.Add(new ModPick { M = m, T = o.TryGetValue("t", out x) ? Math.Max(0, Math.Min(m.T.Count - 1, Convert.ToInt32(x))) : 0, N = o.TryGetValue("n", out x) ? Math.Max(1, Convert.ToInt32(x)) : 1, Abyss = o.TryGetValue("a", out x) && x is bool && (bool)x });
            }
            return s;
        }
        public static ItemBase First(ItemType y) { return y.Bases.Where(b => !b.Name.StartsWith("Rune")).OrderByDescending(b => b.Lv).FirstOrDefault() ?? y.Bases.FirstOrDefault(); }   // the highest plain base
    }

    // what the scan button copied from the game: which type, which base, which mods of the list it has
    class ModScan
    {
        public class Line { public ItemMod M; public int T; public string Text; public bool Abyss; }
        public ItemType Type; public ItemBase Base; public int Ilvl; public string Name = ""; public List<Line> Mods = new List<Line>(); public List<string> Unknown = new List<string>();
        public static ModScan Read(ModBook book, string adv)
        {
            if (string.IsNullOrEmpty(adv)) return null; var secs = Regex.Split(adv.Replace("\r", "").TrimStart('\uFEFF'), @"^-{4,}\s*$", RegexOptions.Multiline).Select(s => s.Split('\n').Select(l => l.Trim()).Where(l => l != "").ToList()).Where(s => s.Count > 0).ToList(); if (secs.Count < 2) return null;
            var cm = Regex.Match(secs[0][0], @"^(?:Item Class|ชนิดไอเทม):\s*(.+)$"); if (!cm.Success) return null; var head = string.Join("\n", secs[0].Skip(1)); var r = new ModScan(); var im = Regex.Match(adv, @"(?:Item Level|เลเวลไอเทม):\s*(\d+)"); if (im.Success) r.Ilvl = int.Parse(im.Groups[1].Value);
            r.Name = secs[0].Count > 2 ? secs[0][2] : "";
            // the lines under each { prefix/suffix "name" (tier) } head
            var raw = new List<Tuple<int, string, int, bool, List<string>>>(); List<string> cur = null;
            foreach (var l in secs.Skip(1).SelectMany(s => s.Concat(new[] { "" })))
            {
                var h = Regex.Match(l, @"^\{(.*)\}$"); if (l == "") { cur = null; continue; }
                if (h.Success)
                {
                    var t = h.Groups[1].Value; int side = Regex.IsMatch(t, "Prefix|พรีฟิกซ์") ? 1 : Regex.IsMatch(t, "Suffix|ซัฟฟิกซ์") ? 2 : 0; cur = null; if (side == 0) continue; var nm = Regex.Match(t, "\"([^\"]*)\""); var tn = Regex.Match(t, @"(?:Tier|Rank|อันดับ|ระดับ):\s*(\d+)");
                    raw.Add(Tuple.Create(side, nm.Groups[1].Value, tn.Success ? int.Parse(tn.Groups[1].Value) : 0, Regex.IsMatch(t, "Desecrated|สามาน"), cur = new List<string>()));
                }
                else if (cur != null && !l.StartsWith("(")) cur.Add(l);
            }
            var cls = cm.Groups[1].Value.Trim(); Func<ItemType, string> bare = y => Regex.Replace(y.Th, @"\s*\(.*\)$", "");
            Func<ItemType, List<Line>> read = y =>
            {
                var o = new List<Line>();
                foreach (var x in raw)
                {
                    var k = Engine.ThKey(string.Join("\n", x.Item5)); Line best = null; int score = -1;
                    foreach (var g in y.Mods) foreach (var m in g.Value)
                    {
                        if (m.Side != x.Item1 || !m.Sided || (m.Key[0] != k && m.Key[1] != k)) continue;
                        int t = x.Item2 == "" ? -1 : m.T.FindIndex(q => q.Name[0] == x.Item2 || q.Name[1] == x.Item2); int sc = (t >= 0 ? 4 : 0) + (g.Key == "normal" ? 2 : 0) + (x.Item4 == (g.Key == "desecrated") ? 1 : 0); if (sc <= score) continue;
                        score = sc; best = new Line { M = m, T = t >= 0 ? t : Math.Max(0, Math.Min(m.T.Count - 1, x.Item3 - 1)), Text = Engine.Strip(string.Join(" ", x.Item5)), Abyss = x.Item4 && g.Key == "normal" };
                    }
                    if (best != null && !o.Any(z => z.M == best.M)) o.Add(best);
                }
                return o;
            };
            // the longest base name standing in the item's name; one name may be in two types: the one that knows more of its mods
            var hit = book.Types.SelectMany(y => y.Bases.Where(b => Regex.IsMatch(head, @"(?<![A-Za-z])" + Regex.Escape(b.Name) + @"(?![A-Za-z])")).Select(b => Tuple.Create(y, b))).ToList();
            int len = hit.Count == 0 ? 0 : hit.Max(h => h.Item2.Name.Length); var cand = hit.Where(h => h.Item2.Name.Length == len).ToList(); if (cand.Any(h => bare(h.Item1) == cls)) cand = cand.Where(h => bare(h.Item1) == cls).ToList();
            if (cand.Count == 0) cand = book.Types.Where(y => bare(y) == cls).Select(y => Tuple.Create(y, (ItemBase)null)).ToList(); if (cand.Count == 0) return null;
            var keys = new HashSet<string>(secs.SelectMany(s => s).Select(Engine.ThKey)); int top = -1;
            foreach (var c in cand) { var l = read(c.Item1); int sc = l.Count * 10 + (c.Item2 == null ? 0 : c.Item2.Imp[0].Concat(c.Item2.Imp[1]).Count(i => keys.Contains(ModBook.Key(i)))); if (sc <= top) continue; top = sc; r.Type = c.Item1; r.Base = c.Item2; r.Mods = l; }
            if (r.Mods.Count < raw.Count) r.Unknown = raw.Where(x => !r.Mods.Any(m => m.Text == Engine.Strip(string.Join(" ", x.Item5)))).Select(x => string.Join(" ", x.Item5)).ToList();
            return r;
        }
        public void Into(ModSim s)
        {
            if (Base != null) s.Base = Base; if (Ilvl > 0) s.Ilvl = Ilvl; s.Picks.Clear(); foreach (var m in Mods) s.Picks.Add(new ModPick { M = m.M, T = m.T, Abyss = m.Abyss });
        }
    }

    partial class Floater
    {
        ModBook modBook; ModSim sim; ModScan modScan; string modRaw, modFind = "", modSay; int modLang, modGroup, modKind = -1, modPage; string modType = "Rings"; ItemMod modOpen; bool modsOn; readonly double[] modAt = new double[2];
        Dictionary<string, object> modSims = new Dictionary<string, object>();   // the try-out item of every type, as saved
        Action<string, string> modTell;

        void LoadMods(Dictionary<string, object> d)
        {
            object v; if (!d.TryGetValue("mods", out v) || !(v is Dictionary<string, object>)) return; var w = (Dictionary<string, object>)v;
            if (w.TryGetValue("type", out v) && v is string) modType = (string)v; if (w.TryGetValue("en", out v) && v is bool) modLang = (bool)v ? 1 : 0; if (w.TryGetValue("sims", out v) && v is Dictionary<string, object>) modSims = (Dictionary<string, object>)v;
        }
        Dictionary<string, object> SaveMods() { KeepSim(); return new Dictionary<string, object> { { "type", modType }, { "en", modLang == 1 }, { "sims", modSims } }; }
        void KeepSim() { if (sim == null) return; if (sim.Picks.Count == 0 && sim.Base == ModSim.First(sim.Type) && sim.Ilvl == 82) modSims.Remove(sim.Type.Id); else modSims[sim.Type.Id] = sim.Save(); }
        void ModGo(string type)
        {
            KeepSim(); var y = modBook.Types.FirstOrDefault(x => x.Id == type) ?? modBook.Types[0]; modType = y.Id; object v; modSims.TryGetValue(y.Id, out v); sim = ModSim.Load(y, v as Dictionary<string, object>);
            modGroup = 0; modKind = -1; modFind = ""; modOpen = null; modPage = 0; modAt[0] = modAt[1] = 0;
        }
        bool ModScanned { get { return modScan != null && sim != null && modScan.Type == sim.Type; } }
        ModScan.Line ModMine(ItemMod m) { return ModScanned ? modScan.Mods.FirstOrDefault(x => x.M == m) : null; }
        // the scan button copied an item: the next opening (or the open card) goes to that type and marks its mods
        internal void ModItem(string adv)
        {
            if (string.IsNullOrEmpty(adv)) return; modRaw = adv; if (modsOn && calc && open) ShowMods();
        }
        void ModTakeScan()
        {
            if (modRaw == null) return; var raw = modRaw; modRaw = null;
            try
            {
                var s = ModScan.Read(modBook, raw); if (s == null) return; modScan = s; if (sim == null || sim.Type != s.Type) ModGo(s.Type.Id); modGroup = 0; modKind = -1; modFind = ""; modPage = 0; modAt[0] = modAt[1] = 0;
                Log.Write("item mods: " + s.Type.Id + " / " + (s.Base == null ? "?" : s.Base.Name) + ", " + s.Mods.Count + " mods, not found " + s.Unknown.Count + (s.Unknown.Count > 0 ? ": " + string.Join(" | ", s.Unknown) : ""));
            }
            catch (Exception ex) { Log.Write("item mods scan: " + ex.Message); }
        }
        List<ItemMod> ModRows()   // of the section, after the search box
        {
            var l = ModBook.Sects[modGroup].SelectMany(k => sim.Type.Mods.ContainsKey(k) ? sim.Type.Mods[k] : new List<ItemMod>()).ToList(); if (modGroup == 0) ModBook.Chances(l, sim.Ilvl);
            var w = modFind.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); return w.Length == 0 ? l : l.Where(m => w.All(m.Hay.Contains)).ToList();
        }
        static System.Windows.Shapes.Path ModDraw(int kind, double size, Brush ink)
        {
            return new System.Windows.Shapes.Path { Data = Geometry.Parse(ModBook.KindIcon[kind]), Stroke = ink, StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 24, Height = 24, LayoutTransform = new ScaleTransform(size / 24, size / 24), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }
        Image ModPic(string file, double w, double h) { return new Image { Source = modBook.Pic(file), Width = w, Height = h, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.Both, VerticalAlignment = VerticalAlignment.Center }; }
        static void ModClick(FrameworkElement e, Action act) { e.Cursor = Cursors.Hand; e.MouseLeftButtonDown += (s, a) => a.Handled = true; e.MouseLeftButtonUp += (s, a) => { a.Handled = true; act(); }; }
        static ScrollViewer ModScroll(UIElement body, double h)
        {
            var sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = body, Height = h }; sv.Resources.Add(typeof(System.Windows.Controls.Primitives.ScrollBar), System.Windows.Markup.XamlReader.Parse(ThinBar)); return sv;
        }
        static TextBlock ModText(string s, double size, string color) { var t = T(s, size, color); t.TextWrapping = TextWrapping.Wrap; return t; }

        const double ModW = 1140, ModSide = 286, ModGap = 10, ModH = 462;
        System.Threading.Tasks.Task<ModBook> modLoad;   // read in the background as soon as the menu opens: 1 s
        void PreloadMods() { if (modLoad == null) modLoad = System.Threading.Tasks.Task.Run(() => ModBook.Load(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "mods"))); }
        void ShowMods()
        {
            if (modBook == null)
            {
                PreloadMods(); try { modBook = modLoad.Result; }
                catch (Exception ex) { modLoad = null; Log.Write("mods.json: " + ex.GetBaseException().Message); MenuPage(T("ไม่พบไฟล์ data\\mods\\mods.json", 12.5, "#FFC27A"), true); return; }
            }
            if (sim == null) ModGo(modType); ModTakeScan();
            bool again = modsOn && calc && open; double left = Left, top = Top; StartCard(); modsOn = true; double W1 = ModW - ModSide - ModGap;
            var card = SmallCard(); card.Background = B("#FA0F1013"); var sp = new StackPanel { Width = ModW };

            // ---- head: name · type · find · item level · language
            var head = new DockPanel { Background = B("#01000000"), Cursor = Cursors.SizeAll, LastChildFill = false, Margin = new Thickness(0, 0, 0, 8) }; var title = T("Item Mods", 13, "#F08A3C", FontWeights.SemiBold); title.Margin = new Thickness(0, 0, 12, 0); head.Children.Add(title); head.Children.Add(FoldBtn());
            var tb = new StackPanel { Orientation = Orientation.Horizontal }; tb.Children.Add(ModPic(sim.Type.Pic, 20, 20)); var tn = T(sim.Type.Th, 12.5, "#FFFFFF", FontWeights.SemiBold); tn.Margin = new Thickness(7, 0, 8, 0); tb.Children.Add(tn); tb.Children.Add(T(modPage == 1 ? "▲" : "▼", 8.5, "#8A8F99"));
            var typ = new Border { Background = B("#FF23262F"), CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 2, 9, 2), Child = tb, Tag = "mod-type", ToolTip = "เลือกชนิดไอเทม" }; ModClick(typ, () => { GiveKeysIfTyping(); modPage = modPage == 1 ? 0 : 1; ShowMods(); }); head.Children.Add(typ);
            var find = WayText(modFind, 230, 60); find.Tag = "mod-find"; find.Padding = new Thickness(6, 2, 20, 3); var hint = T("ค้นหาม็อด ไทยหรืออังกฤษ", 11, "#5F6572"); hint.IsHitTestVisible = false; hint.Margin = new Thickness(8, 0, 0, 0); var cx = new Border { Background = B("#01000000"), Padding = new Thickness(6, 0, 6, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Child = T("✕", 10.5, "#C9CDD6"), Tag = "mod-find-clear", ToolTip = "ล้างคำค้นหา" };
            ModClick(cx, () => find.Text = ""); find.KeyDown += (s, e) => { if (e.Key == Key.Return) { e.Handled = true; GiveKeys(); } }; var fg = new Grid { Margin = new Thickness(10, 0, 0, 0) }; fg.Children.Add(find); fg.Children.Add(hint); fg.Children.Add(cx); head.Children.Add(fg);
            foreach (int l in new[] { 1, 0 })
            {
                int k = l; var b = new Border { Background = B("#01000000"), Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(0, 0, l == 1 ? 10 : 0, 0), Child = T(l == 0 ? "ไทย" : "English", 11.5, modLang == l ? "#F08A3C" : "#8A8F99", FontWeights.SemiBold), Tag = l == 0 ? "mod-th" : "mod-en" };
                ModClick(b, () => { if (modLang == k) return; modLang = k; SaveSoon(); ShowMods(); }); DockPanel.SetDock(b, Dock.Right); head.Children.Add(b);
            }
            Action fill = null, side = null; List<Action> looks = new List<Action>(); Action changed = () => { foreach (var a in looks) a(); side(); SaveSoon(); };
            var lv = NumBox(() => sim.Ilvl, v => { sim.Ilvl = v; fill(); changed(); }, 1, 100, 34, 12, "เลเวลของไอเทม (1–100) · อันดับที่ต้องเลเวลสูงกว่านี้จะจาง · ลูกกลิ้งเมาส์ = ทีละ 1"); lv.Margin = new Thickness(6, 0, 12, 0); DockPanel.SetDock(lv, Dock.Right); head.Children.Add(lv); var ll = T("เลเวลไอเทม", 11.5, "#8A8F99"); DockPanel.SetDock(ll, Dock.Right); head.Children.Add(ll);
            Draggable(head, null); sp.Children.Add(head);

            var leftP = new StackPanel { Width = W1 }; var rightP = new Border { Width = ModSide, Margin = new Thickness(ModGap, 0, 0, 0) }; var both = new StackPanel { Orientation = Orientation.Horizontal }; both.Children.Add(leftP); both.Children.Add(rightP); sp.Children.Add(both);

            // ---- the element buttons
            var bar = new System.Windows.Controls.Primitives.UniformGrid { Columns = ModBook.KindName.Length, Margin = new Thickness(-2, 0, -2, 7) }; var barLook = new List<Action<int[]>>();
            for (int i = 0; i < ModBook.KindName.Length; i++)
            {
                int k = i; var col = Look.C(ModBook.KindColor[i]); var full = B(ModBook.KindColor[i]); Color dark = Look.C("#1a1c22"); Func<double, Brush> mix = f => { var c = new SolidColorBrush(Color.FromRgb((byte)(dark.R + (col.R - dark.R) * f), (byte)(dark.G + (col.G - dark.G) * f), (byte)(dark.B + (col.B - dark.B) * f))); c.Freeze(); return c; };
                var ic = ModDraw(i, 17, full); var t = T(ModBook.KindName[i], 10.5, ModBook.KindColor[i], FontWeights.SemiBold); t.HorizontalAlignment = HorizontalAlignment.Center; var s = new StackPanel(); s.Children.Add(ic); s.Children.Add(t);
                var b = new Border { Background = mix(0.15), CornerRadius = new CornerRadius(7), Margin = new Thickness(2, 0, 2, 0), Padding = new Thickness(0, 4, 0, 3), Child = s, Tag = "kind " + i }; bool any = true;
                b.MouseEnter += delegate { if (modKind != k) b.Background = mix(0.3); }; b.MouseLeave += delegate { if (modKind != k) b.Background = mix(0.15); };
                ModClick(b, () => { if (!any && modKind != k) return; modKind = modKind == k ? -1 : k; modAt[0] = modAt[1] = 0; fill(); }); bar.Children.Add(b);
                barLook.Add(n => { any = n[k] > 0; bool on = modKind == k; b.Background = on ? full : mix(0.15); ic.Stroke = on ? B("#FF101216") : full; t.Foreground = ic.Stroke; b.Opacity = any || on ? 1 : 0.28; b.ToolTip = ModBook.KindName[k] + " · " + n[k] + " ม็อด" + (on ? " · กดอีกที = ดูทั้งหมด" : ""); });
            }
            leftP.Children.Add(bar);

            // ---- the sections
            var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 5) };
            for (int i = 0; i < ModBook.Groups.Length; i++)
            {
                int g = i, n = ModBook.Sects[i].Sum(k => sim.Type.Mods.ContainsKey(k) ? sim.Type.Mods[k].Count : 0); if (n == 0) continue; bool on = modGroup == i && modPage == 0;
                var h = new StackPanel { Orientation = Orientation.Horizontal }; h.Children.Add(T(ModBook.Groups[i], 11.5, on ? "#14161B" : "#C9CDD6", FontWeights.SemiBold)); var c = T(n.ToString(), 10, on ? "#4A3A20" : "#6E737D"); c.Margin = new Thickness(5, 1, 0, 0); h.Children.Add(c);
                var b = new Border { Background = B(on ? "#FFF08A3C" : "#FF23262F"), CornerRadius = new CornerRadius(5), Padding = new Thickness(9, 2, 9, 3), Margin = new Thickness(0, 0, 5, 2), Child = h, Tag = "sect " + i, ToolTip = ModAbout[i] }; ModClick(b, () => { if (on) return; modGroup = g; modPage = 0; modKind = -1; modOpen = null; modAt[0] = modAt[1] = 0; ShowMods(); }); chips.Children.Add(b);
            }
            leftP.Children.Add(chips);

            // ---- the table, or the list of types / bases in its place
            var place = new Border { Height = ModH }; leftP.Children.Add(place);
            var say = T("", 11.5, "#8A8F99"); say.TextTrimming = TextTrimming.CharacterEllipsis; say.Tag = "mod-say"; say.Margin = new Thickness(4, 6, 0, 0); leftP.Children.Add(say); string calm = modPage == 1 ? "กดเลือกชนิดไอเทม" : modPage == 2 ? "กดเลือกฐานของไอเทมจำลอง" : modGroup == 1 ? "บ่อวิญญาณ (อะบิส) สุ่มได้ม็อดปกติด้วย เช่น มานา ซึ่งนับซ้ำกับมานาปกติ · หน้านี้คือม็อดที่มีเฉพาะสามานย์" : modGroup == 9 ? "ผลพิเศษที่มาพร้อมของใส่รู ดูได้อย่างเดียว" : "ติ๊ก = ใส่ในไอเทมจำลอง · กดที่แถว = ดูทุกอันดับ · แถวจาง = เลือกไม่ได้ ชี้ดูเหตุผล";
            say.Text = calm; System.Windows.Threading.DispatcherTimer back = null; modTell = (s, c) => { say.Text = s; say.Foreground = B(c); if (back != null) back.Stop(); back = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; back.Tick += (o, e) => { ((System.Windows.Threading.DispatcherTimer)o).Stop(); say.Text = calm; say.Foreground = B("#FF8A8F99"); }; back.Start(); };

            fill = () =>
            {
                looks.Clear(); hint.Visibility = find.Text == "" ? Visibility.Visible : Visibility.Hidden; cx.Visibility = find.Text == "" ? Visibility.Hidden : Visibility.Visible;
                var all = ModRows(); var many = new int[ModBook.KindName.Length]; foreach (var m in all) many[m.Kind]++; foreach (var a in barLook) a(many);
                if (modPage == 1) { place.Child = ModTypes(W1); return; } if (modPage == 2) { place.Child = ModBases(W1); return; }
                var show = modKind < 0 ? all : all.Where(m => m.Kind == modKind).ToList();
                if (show.Count == 0) { var no = T(modFind != "" ? "ไม่พบม็อดที่ค้นหา" : "ไม่มีม็อดในหมวดนี้", 12.5, "#8A8F99"); no.HorizontalAlignment = HorizontalAlignment.Center; place.Child = no; return; }
                var cols = new[] { show.Where(m => m.Side == 1).ToList(), show.Where(m => m.Side == 2).ToList(), show.Where(m => !m.Sided).ToList() }; bool one = cols[2].Count > 0; var g = new Grid(); int at = 0;
                foreach (int c in one ? new[] { 2 } : new[] { 0, 1 })
                {
                    int k = c, slot = at++; double w = one ? W1 : (W1 - 14) / 2; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) }); if (!one && c == 0) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
                    var tt = T("", 12, "#F3E9DC", FontWeights.SemiBold); tt.Margin = new Thickness(4, 0, 0, 5); tt.Tag = "mod-title " + c; int n = cols[c].Count;
                    looks.Add(() => { if (k == 2) { tt.Text = (modGroup == 7 ? "มลทิน " + sim.Picks.Count(p => p.M.Enchant) + "/2" : modGroup == 8 ? "ใส่รู " + sim.Used + "/" + sim.Sock : "ไม่แบ่งฝั่ง") + "  ·  " + n + " ม็อด"; return; } int a = sim.Count(k + 1), max = k == 0 ? sim.MaxP : sim.MaxS; tt.Text = (k == 0 ? "พรีฟิกซ์ " : "ซัฟฟิกซ์ ") + a + "/" + max + (a > max ? " เกิน" : a == max ? " เต็ม" : "") + "  ·  " + n + " ม็อด"; tt.Foreground = B(a > max ? "#FFFF9C92" : "#FFF3E9DC"); });
                    var body = new StackPanel { Width = w - 12, HorizontalAlignment = HorizontalAlignment.Left }; foreach (var m in cols[c]) body.Children.Add(ModRow(m, looks, changed, fill)); if (n == 0) { var no = T("ไม่มี", 11.5, "#5F6572"); no.Margin = new Thickness(6); body.Children.Add(no); }
                    var sv = ModScroll(body, ModH - 22); sv.Tag = "mod-list " + c; double was = modAt[slot]; sv.ScrollChanged += delegate { modAt[slot] = sv.VerticalOffset; }; sv.Loaded += delegate { sv.ScrollToVerticalOffset(was); }; var col = new StackPanel(); col.Children.Add(tt); col.Children.Add(sv); Grid.SetColumn(col, slot * 2); g.Children.Add(col);
                }
                foreach (var a in looks) a(); place.Child = g;
            };
            find.TextChanged += delegate { modFind = find.Text; if (modPage != 1) modPage = 0; modAt[0] = modAt[1] = 0; fill(); };
            side = () => rightP.Child = ModSimPanel(() => { fill(); changed(); });
            fill(); side();
            card.Child = sp; root.Children.Add(card); UpdateLayout(); if (modSay != null) { modTell(modSay, "#FFFFC27A"); modSay = null; }
            if (again) { Left = left; Top = top; } else { Left = ox; Top = up ? oy + Orb - ActualHeight : oy; } Clamp();
        }
        static readonly string[] ModAbout = { "ม็อดที่สุ่มได้ทั่วไป", "ม็อดที่มีเฉพาะสามานย์ (กระดูกอะบิส แล้วเปิดที่บ่อวิญญาณ) · ได้ชิ้นละ 1 อัน", "ม็อดจากเอสเซนส์ · ได้ชิ้นละ 1 อัน", "ม็อดจากขวดเลือด (Bloodvial) · ได้ชิ้นละ 1 อัน กินที่ซัฟฟิกซ์", "ม็อดจากรอยหลอม (Forgemark)", "ม็อดของชิ้นที่ได้จากต้นมาตุรงค์", "ม็อดจากอารมณ์เหลว (จิวเวล) · ได้ชิ้นละ 1 อัน",
            "ผลจากการทำให้มีมลทิน (Vaal Orb) · อยู่นอกพรีฟิกซ์ / ซัฟฟิกซ์", "รูน แกนวิญญาณ และของใส่รูอื่น ๆ · ไม่กินที่พรีฟิกซ์ / ซัฟฟิกซ์", "ผลพิเศษที่มาพร้อมของใส่รู" };

        // one mod: tick · ring · name · best value now; a click on the row opens all its tiers
        UIElement ModRow(ItemMod m, List<Action> looks, Action changed, Action fill)
        {
            var full = B(ModBook.KindColor[m.Kind]); var mine = ModMine(m); bool named = m.Socket || m.Crafted || m.Sect == "bonded"; string why = null, kind = null; var box = new StackPanel();
            var mark = new System.Windows.Shapes.Path { Data = Geometry.Parse("M2.5,6 L5,8.5 L9.5,3.5"), Stroke = B("#FF111318"), StrokeThickness = 2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var sq = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1.4), Child = mark }; var hit = new Border { Background = B("#01000000"), Width = 28, Child = sq, Tag = "tick " + m.Id };
            var ic = ModDraw(m.Kind, 17, full); var ring = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(2), BorderBrush = full, Child = ic, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            var nm = ModText(m.Text[modLang], 12.5, "#D7DAE1"); var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; txt.Children.Add(nm);
            if (named) { var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 0) }; int show = Math.Max(0, sim.Best(m)); if (m.T[show].Pic >= 0) h.Children.Add(ModPic(modBook.Pics[m.T[show].Pic], 15, 15)); var st = T(m.T[show].Name[modLang] + (m.T.Count > 1 ? "  +" + (m.T.Count - 1) + " ระดับ" : ""), 10.5, "#8A8F99"); st.Margin = new Thickness(5, 0, 0, 0); h.Children.Add(st); txt.Children.Add(h); }
            if (mine != null) { var p = T("ของคุณ T" + (mine.T + 1), 10, "#14161B", FontWeights.SemiBold); txt.Children.Add(new Border { Background = B("#FFFFD54A"), CornerRadius = new CornerRadius(7), Padding = new Thickness(6, 0, 6, 1), Margin = new Thickness(0, 2, 0, 1), HorizontalAlignment = HorizontalAlignment.Left, Child = p, ToolTip = mine.Text, Tag = "mine" }); }
            var note = ModText("", 10.5, "#FF9C92"); note.Visibility = Visibility.Collapsed; txt.Children.Add(note);
            var val = T("", 13, "#FFFFFF"); val.Margin = new Thickness(10, 0, 6, 0); val.TextAlignment = TextAlignment.Right; val.MaxWidth = 150; val.TextWrapping = TextWrapping.Wrap;
            var d = new DockPanel(); DockPanel.SetDock(hit, Dock.Left); DockPanel.SetDock(ring, Dock.Left); DockPanel.SetDock(val, Dock.Right); d.Children.Add(hit); d.Children.Add(ring); d.Children.Add(val); d.Children.Add(txt);
            var row = new Border { Background = B("#01000000"), BorderBrush = B("#FF24262D"), BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 5, 0, 5), MinHeight = 40, Child = d, Tag = "row " + m.Id }; box.Children.Add(row);
            row.MouseEnter += delegate { row.Background = B("#FF191B20"); }; row.MouseLeave += delegate { row.Background = B("#01000000"); };
            Action<int> pick = t =>
            {
                var p = sim.Has(m); if (p != null && (t < 0 || p.T == t)) sim.Picks.Remove(p); else { var no = sim.Tick(m, t, modLang); if (no != null) { modTell("เลือกไม่ได้: " + no, "#FFFF9C92"); return; } } changed();
            };
            ModClick(hit, () => pick(-1)); ModClick(row, () => { modOpen = modOpen == m ? null : m; fill(); });
            looks.Add(() =>
            {
                var p = sim.Has(m); why = sim.Why(m, modLang, out kind); bool on = p != null; mark.Visibility = on ? Visibility.Visible : Visibility.Hidden; sq.Background = on ? full : B("#FF14161B"); sq.BorderBrush = on ? full : B("#FF5A606D"); sq.Visibility = kind == "no" ? Visibility.Hidden : Visibility.Visible;
                ring.Background = on ? full : Brushes.Transparent; ic.Stroke = on ? B("#FF111318") : full; nm.Foreground = B(on || mine != null ? "#FFFFD54A" : "#FFD7DAE1"); nm.FontWeight = on || mine != null ? FontWeights.SemiBold : FontWeights.Normal;
                d.Opacity = why != null && kind != "no" ? 0.38 : 1; note.Text = kind == "dup" ? why : ""; note.Visibility = kind == "dup" ? Visibility.Visible : Visibility.Collapsed; hit.ToolTip = on ? "เอาออกจากไอเทมจำลอง" : why ?? "ใส่ในไอเทมจำลอง";
                int t = on ? p.T : sim.Best(m); val.Text = t < 0 ? "เลเวลไม่ถึง" : m.Text[modLang].Contains("#") ? m.T[t].Val[modLang] : ""; val.FontSize = t < 0 ? 10.5 : 13; val.Foreground = B(t < 0 ? "#FF8A8F99" : on ? "#FFFFD54A" : "#FFFFFFFF");
                row.ToolTip = (why != null ? why + "\n" : "") + (m.Pct >= 0 && modGroup == 0 ? "โอกาสออก " + m.Pct.ToString("0.0", CultureInfo.InvariantCulture) + "% ของฝั่งนี้ ที่เลเวลไอเทม " + sim.Ilvl : modGroup == 0 ? "ไม่มีข้อมูลโอกาสออก" : m.Tags.Length > 0 ? string.Join(" · ", m.Tags) : ModAbout[modGroup]);
            });
            if (modOpen != m) return box;
            var tiers = new StackPanel(); box.Children.Add(new Border { Background = B("#FF16181D"), CornerRadius = new CornerRadius(0, 0, 6, 6), Padding = new Thickness(8, 4, 8, 6), Margin = new Thickness(28, 0, 0, 4), Child = tiers });
            for (int i = 0; i < m.T.Count; i++)
            {
                int k = i; var t = m.T[i]; var r = new DockPanel(); var no = T("T" + (i + 1), 11.5, ModBook.KindColor[m.Kind], FontWeights.Bold); no.Width = 32; DockPanel.SetDock(no, Dock.Left); var lv = T("เลเวล " + t.Lv, 10.5, "#8A8F99"); DockPanel.SetDock(lv, Dock.Right); r.Children.Add(no); if (t.Lv > 1) r.Children.Add(lv);
                if (t.Pic >= 0) { var im = ModPic(modBook.Pics[t.Pic], 18, 18); im.Margin = new Thickness(0, 0, 6, 0); DockPanel.SetDock(im, Dock.Left); r.Children.Add(im); }
                var tx = ModText((m.Text[modLang].Contains("#") ? t.Val[modLang] : m.Text[modLang]) + (named && t.Name[modLang] != "" ? "  ·  " + t.Name[modLang] : "") + (mine != null && mine.T == i ? "  ·  ของคุณ " + mine.Text : ""), 12, "#FFFFFF"); r.Children.Add(tx);
                var line = new Border { Background = B("#01000000"), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 2, 5, 2), Child = r, Tag = "tier " + i, ToolTip = !m.ByLevel || t.Name[modLang] == "" ? null : t.Name[modLang] }; ModClick(line, () => pick(k));
                line.MouseEnter += delegate { line.Background = B("#FF262A33"); }; tiers.Children.Add(line); Action look = () => { var p = sim.Has(m); bool on = p != null && p.T == k; line.Background = B(on ? "#FF3A3216" : "#01000000"); tx.Foreground = B(on || mine != null && mine.T == k ? "#FFFFD54A" : "#FFFFFFFF"); line.Opacity = m.ByLevel && t.Lv > sim.Ilvl ? 0.4 : 1; }; line.MouseLeave += delegate { look(); }; looks.Add(look);
            }
            return box;
        }

        UIElement ModTypes(double w)
        {
            var sp = new StackPanel { Width = w - 12, HorizontalAlignment = HorizontalAlignment.Left }; var find = modFind.ToLowerInvariant();
            foreach (var g in modBook.Types.GroupBy(t => t.Group))
            {
                var t0 = T(g.Key, 11.5, "#F08A3C", FontWeights.SemiBold); t0.Margin = new Thickness(4, sp.Children.Count == 0 ? 0 : 7, 0, 3); sp.Children.Add(t0); var wrap = new WrapPanel(); sp.Children.Add(wrap);
                foreach (var y in g)
                {
                    var one = y; bool on = sim.Type == y; var h = new DockPanel(); var im = ModPic(y.Pic, 30, 30); im.Margin = new Thickness(0, 0, 7, 0); DockPanel.SetDock(im, Dock.Left); h.Children.Add(im); h.Children.Add(ModText(y.Th, 11.5, on ? "#FFD54A" : "#D7DAE1"));
                    var b = new Border { Width = (w - 12) / 5 - 5, Height = 40, Margin = new Thickness(0, 0, 5, 5), Background = B("#FF191B20"), BorderBrush = B(on ? "#FFFFD54A" : "#FF24262D"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(6, 0, 4, 0), Child = h, Tag = "type " + y.Id };
                    b.MouseEnter += delegate { b.Background = B("#FF262A33"); }; b.MouseLeave += delegate { b.Background = B("#FF191B20"); }; ModClick(b, () => { ModGo(one.Id); SaveSoon(); ShowMods(); }); wrap.Children.Add(b);
                }
            }
            return ModScroll(sp, ModH);
        }
        UIElement ModBases(double w)
        {
            var wrap = new WrapPanel { Width = w - 12, HorizontalAlignment = HorizontalAlignment.Left };
            foreach (var x in sim.Type.Bases.OrderByDescending(b => b.Lv).ThenBy(b => b.Name))
            {
                var one = x; bool on = sim.Base == x; var h = new DockPanel(); var im = ModPic(x.Pic, 46, 46); im.Margin = new Thickness(0, 0, 9, 0); DockPanel.SetDock(im, Dock.Left); h.Children.Add(im); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(T(x.Name, 12, on ? "#FFD54A" : "#FFFFFF", FontWeights.SemiBold));
                foreach (var s in x.Imp[modLang]) t.Children.Add(ModText(s, 10.5, "#8F9BFF")); if (x.Props[modLang].Length > 0) t.Children.Add(ModText(string.Join(" · ", x.Props[modLang]), 10, "#8A8F99")); h.Children.Add(t);
                var b = new Border { Width = (w - 12) / 2 - 5, MinHeight = 58, Margin = new Thickness(0, 0, 5, 5), Background = B("#FF191B20"), BorderBrush = B(on ? "#FFFFD54A" : "#FF24262D"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 5, 6, 5), Child = h, Tag = "base " + x.Name };
                b.MouseEnter += delegate { b.Background = B("#FF262A33"); }; b.MouseLeave += delegate { b.Background = B("#FF191B20"); }; ModClick(b, () => { sim.Base = one; modPage = 0; SaveSoon(); ShowMods(); }); wrap.Children.Add(b);
            }
            return ModScroll(wrap, ModH);
        }

        // the try-out item, drawn like the game's own item window
        UIElement ModSimPanel(Action redo)
        {
            var b = sim.Base; var sp = new StackPanel(); Func<UIElement> rule = () => new Border { Height = 1, Background = B("#FF4A3F26"), Margin = new Thickness(18, 6, 18, 6) };
            Action<string, double, string> mid = (s, z, c) => { var t = ModText(s, z, c); t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(8, 1, 8, 1); sp.Children.Add(t); };
            Func<ModPick, UIElement> line = p =>
            {
                string c = ModSim.Black(p) ? "#7FD18A" : p.M.Enchant ? "#C98BFF" : p.M.Crafted ? "#B8DAFF" : p.M.Socket ? "#8FD6E8" : p.M.Sect == "normal" ? "#8F9BFF" : "#E0A85A"; var d = new DockPanel { Margin = new Thickness(8, 2, 4, 2) };
                var x = new Border { Background = B("#01000000"), Padding = new Thickness(5, 0, 5, 1), Child = T("✕", 10, "#8A8F99"), ToolTip = "เอาออก", Tag = "off " + p.M.Id }; ModClick(x, () => { if (p.N > 1) p.N--; else sim.Picks.Remove(p); redo(); }); DockPanel.SetDock(x, Dock.Right); d.Children.Add(x);
                if (p.M.Socket) { var pl = new Border { Background = B("#01000000"), Padding = new Thickness(5, 0, 5, 1), Child = T("＋", 10, "#8A8F99"), ToolTip = "ใส่ชิ้นเดียวกันอีกรู", Tag = "more " + p.M.Id }; ModClick(pl, () => { if (p.N < 6) p.N++; redo(); }); DockPanel.SetDock(pl, Dock.Right); d.Children.Add(pl); }
                if ((p.M.Sect == "normal") && sim.Type.Mods.ContainsKey("desecrated")) { var a = new Border { Background = B(p.Abyss ? "#FF23402A" : "#FF1C1F26"), CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0, 4, 1), VerticalAlignment = VerticalAlignment.Center, Child = T("อะบิส", 9.5, p.Abyss ? "#7FD18A" : "#6E737D"), ToolTip = p.Abyss ? "ม็อดนี้ได้จากบ่อวิญญาณ · กด = กลับเป็นม็อดธรรมดา" : "กด = นับว่าได้ม็อดนี้จากบ่อวิญญาณ (สามานย์ ชิ้นละ 1 อัน)", Tag = "abyss " + p.M.Id }; ModClick(a, () => { var no = sim.Blacken(p); if (no != null) modTell("เลือกไม่ได้: " + no, "#FFFF9C92"); redo(); }); DockPanel.SetDock(a, Dock.Right); d.Children.Add(a); }
                var tg = T(p.M.Socket ? (p.N > 1 ? "×" + p.N : "รู") : p.M.Enchant ? "มลทิน" : "T" + (p.T + 1), 10, "#6E737D", FontWeights.SemiBold); tg.Width = p.M.Enchant ? 34 : 24; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(0, 2, 0, 0); DockPanel.SetDock(tg, Dock.Left); d.Children.Add(tg); var t = ModText(p.M.Full(p.T, modLang), 12, c); t.ToolTip = p.M.T[p.T].Name[modLang] == "" ? null : p.M.T[p.T].Name[modLang]; d.Children.Add(t); return d;
            };
            // name plate and picture: a click changes the base
            var plate = new StackPanel(); var n1 = T("ไอเทมจำลอง", 13, "#FFFF77", FontWeights.SemiBold); n1.HorizontalAlignment = HorizontalAlignment.Center; var n2 = T(b == null ? sim.Type.Th : b.Name, 13, "#FFFF77"); n2.HorizontalAlignment = HorizontalAlignment.Center; plate.Children.Add(n1); plate.Children.Add(n2);
            sp.Children.Add(new Border { Background = new LinearGradientBrush(Look.C("#FF3A3413"), Look.C("#FF17150B"), 90), BorderBrush = B("#FF6B5A2E"), BorderThickness = new Thickness(0, 0, 0, 1), CornerRadius = new CornerRadius(5, 5, 0, 0), Padding = new Thickness(6, 4, 6, 5), Child = plate });
            string pic = b != null ? b.Pic : sim.Type.Pic; if (pic != null)
            {
                bool more = sim.Type.Bases.Count > 1; var g = new Grid { Height = 92, Background = B("#01000000"), Margin = new Thickness(0, 5, 0, 2), Tag = "mod-base", ToolTip = more ? "เปลี่ยนฐาน" : null }; g.Children.Add(ModPic(pic, 92, 92)); if (more) { var ch = new Border { Background = B("#FF23262F"), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1, 6, 2), Margin = new Thickness(0, 0, 8, 2), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Child = T("เปลี่ยนฐาน", 10, "#C9CDD6") }; g.Children.Add(ch); ModClick(g, () => { modPage = modPage == 2 ? 0 : 2; ShowMods(); }); } sp.Children.Add(g);
            }
            mid(sim.Type.Th, 11, "#8A8F99"); if (b != null) foreach (var s in b.Props[modLang]) mid(s, 11, "#A6ABB6"); mid("เลเวลไอเทม: " + sim.Ilvl, 11, "#A6ABB6");
            var en = sim.Picks.Where(p => p.M.Enchant).ToList(); if (en.Count > 0) { sp.Children.Add(rule()); foreach (var p in en) sp.Children.Add(line(p)); } var so = sim.Picks.Where(p => p.M.Socket).ToList(); if (so.Count > 0) { sp.Children.Add(rule()); foreach (var p in so) sp.Children.Add(line(p)); }
            if (b != null && b.Imp[modLang].Length > 0) { sp.Children.Add(rule()); foreach (var s in b.Imp[modLang]) mid(s, 12, "#8F9BFF"); }
            foreach (int k in new[] { 1, 2 })
            {
                sp.Children.Add(rule()); int a = sim.Count(k), max = k == 1 ? sim.MaxP : sim.MaxS; var hd = T((k == 1 ? "พรีฟิกซ์ " : "ซัฟฟิกซ์ ") + a + "/" + max, 10.5, a > max ? "#FF9C92" : "#8A8F99", FontWeights.SemiBold); hd.Margin = new Thickness(8, 0, 0, 1); hd.Tag = "sim-count " + k; sp.Children.Add(hd);
                foreach (var p in sim.Picks.Where(p => p.M.Side == k && p.M.Sided)) sp.Children.Add(line(p)); if (a == 0) { var e = T(max == 0 ? "ฐานนี้ใส่ไม่ได้" : "ว่าง", 11, "#4A505C"); e.Margin = new Thickness(32, 1, 0, 1); sp.Children.Add(e); }
            }
            if (en.Count > 0) mid("มีมลทิน" + (en.Count > 1 ? " (แตกมลทินซ้อน)" : ""), 12, "#E0645C"); foreach (var s in sim.Wrong()) mid(s, 11, "#FFC27A");
            if (sim.Picks.Count(p => ModBook.Sects[4].Contains(p.M.Sect)) > 1) mid("รอยหลอมหลายอัน ต้องใส่ให้ครบก่อนหลอม เพราะหลอมได้ครั้งเดียว", 10.5, "#FFC27A");
            var foot = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
            if (ModScanned) foot.Children.Add(WayBtn("ใส่ม็อดของชิ้นที่สแกน", "#FF5A4A1C", "#FF715E26", modScan.Name + (modScan.Unknown.Count > 0 ? "\nอ่านไม่ออก " + modScan.Unknown.Count + " ม็อด" : "") + "\nแทนที่ของที่ติ๊กไว้ตอนนี้", () => { modScan.Into(sim); SaveSoon(); if (modScan.Unknown.Count > 0) modSay = "มีม็อดที่หาในรายการไม่เจอ: " + string.Join(" | ", modScan.Unknown); ShowMods(); }));
            if (sim.Picks.Count > 0) foot.Children.Add(WayBtn("ล้าง", "#FF7A2A2A", "#FF963434", "เอาม็อดออกจากไอเทมจำลองทั้งหมด", () => { sim.Picks.Clear(); redo(); }));
            var box = new Border { Background = B("#FF08090B"), BorderBrush = B("#FF6B5A2E"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = sp, Padding = new Thickness(0, 0, 0, 8) }; var o = new StackPanel(); o.Children.Add(box); o.Children.Add(foot); o.Width = ModSide - 10; o.HorizontalAlignment = HorizontalAlignment.Left; var sv = ModScroll(o, ModH + 106); sv.Tag = "mod-sim"; return sv;
        }

        // --test-mods <out> [folder of real copied items]: the rules, the scan, every type and section
        internal string SnapMods(string outBase, string real)
        {
            TestOff = true; Show(); LoadState(); ox = oy = -20000; var log = new StringBuilder(); Action<string, bool> check = (n, ok) => log.AppendLine((ok ? "ok    " : "FAIL  ") + n);
            Action<string> press = tag => { var e = Tagged<FrameworkElement>(root, tag); if (e == null) { log.AppendLine("FAIL  no button " + tag); return; } e.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent }); UpdateLayout(); };
            modSims.Clear(); modRaw = null; sim = null; modType = "Rings"; modLang = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); ShowMods(); log.AppendLine("first opening " + sw.ElapsedMilliseconds + " ms, card " + ActualWidth + " x " + ActualHeight); sw.Restart(); ShowMods(); log.AppendLine("again " + sw.ElapsedMilliseconds + " ms"); Pump(() => false, 200); Save(outBase + "-empty.png");
            check(modBook.Types.Count + " types, every one with a picture but the strongbox", modBook.Types.Count == 75 && modBook.Types.All(y => y.Pic != null || y.Id == "Strongbox")); check("every picture is there", modBook.Pics.All(f => modBook.Pic(f) != null));

            // ---- the rules
            Func<string, ItemType> type = id => modBook.Types.First(y => y.Id == id); ItemType at = null; Func<string, string, int, ItemMod> mod = (sect, en, sd) => { var m = at.Mods.ContainsKey(sect) ? at.Mods[sect].FirstOrDefault(x => x.Text[1].Contains(en) && (sd == 0 || x.Side == sd)) : null; if (m == null) log.AppendLine("FAIL  no mod " + at.Id + " " + sect + " " + en); return m; };
            Func<string, ModSim> fresh = id => { at = type(id); return new ModSim { Type = at, Base = at.Bases.FirstOrDefault(b => b.P == 0 && b.S == 0) }; };
            Func<ModSim, ItemMod, string> k = (q, m) => { string kd; if (m == null) return "?"; q.Why(m, 0, out kd); return kd; };
            var s = fresh("Rings"); var mana = mod("normal", "to maximum Mana", 1); check("mana goes in", s.Tick(mana, -1, 0) == null && s.Count(1) == 1); check("mana again from an essence = the same family", k(s, mod("essence", "to maximum Mana", 1)) == "dup");
            check("mana out of the Well of Souls is the same mod, so only one of them; it takes the desecrated place", s.Blacken(s.Picks[0]) == null && s.Picks[0].Abyss && at.Mods["desecrated"].All(m => { var w = k(s, m); return w == "one" || w == "dup" || w == "full"; })); s.Blacken(s.Picks[0]);
            check("no mana among the mods only the Well of Souls has", at.Mods["desecrated"].All(m => !m.Fam.Contains("IncreasedMana")));
            var str = mod("normal", "to Strength", 2); s.Tick(str, -1, 0); check("Strength + desecrated Strength and Intelligence: no (0 on the market)", k(s, at.Mods["desecrated"].First(m => m.Fam.Contains("Strength") && m.Fam.Contains("Intelligence"))) == "dup"); check("Strength + desecrated Dexterity and Intelligence: yes", k(s, at.Mods["desecrated"].First(m => m.Fam.Contains("Dexterity") && m.Fam.Contains("Intelligence") && !m.Fam.Contains("Strength"))) == null);
            s = fresh("Rings"); s.Tick(mod("normal", "to Fire Resistance", 2), -1, 0); var fc = at.Mods["desecrated"].First(m => m.Text[1].Contains("Fire and Chaos Resistance")); check("fire resistance + desecrated fire and chaos: yes (3,980 on the market)", s.Tick(fc, -1, 0) == null); check("a second desecrated: no", at.Mods["desecrated"].Where(m => m != fc).All(m => k(s, m) != null));
            s.Tick(str, -1, 0); check("suffixes full", k(s, mod("normal", "to Cold Resistance", 2)) == "full" && k(s, mana) == null); s.Tick(mana, -1, 0); check("another tier of the same mod is a change, not a second one", s.Tick(mana, 3, 0) == null && s.Picks.Count(p => p.M == mana) == 1 && s.Has(mana).T == 3);
            s.Base = at.Bases.First(b => b.Name == "Dusk Ring"); check("Dusk Ring: 4 prefixes, 2 suffixes, and says there is one too many", s.MaxP == 4 && s.MaxS == 2 && s.Wrong().Count == 1); s.Base = at.Bases.First(b => b.Name == "Penumbra Ring"); check("Penumbra Ring: 5 and 1", s.MaxP == 5 && s.MaxS == 1);
            s = fresh("Rings"); var es = at.Mods["essence"]; s.Tick(es.First(m => m.Side == 1), -1, 0); check("a second essence: no", es.Concat(at.Mods["perfect_essence"]).All(m => s.Has(m) != null || k(s, m) != null)); var any = es.Where(m => m.T[0].Name[0].Contains("1 ใน 3")).ToList();
            s = fresh("Rings"); s.Tick(str, -1, 0); check("the essence of one of three attributes: Strength is taken, the other two fit", any.Count == 3 && any.Count(m => k(s, m) == "dup") == 1 && k(s, any.First(m => m.Fam.Contains("Strength"))) == "dup" && k(s, any.First(m => m.Fam.Contains("Dexterity"))) == null);
            check("corruption: outside prefix/suffix, two at most, mana there does not count as the same", at.Mods["corrupted"].Where(m => k(s, m) == null).Count() == at.Mods["corrupted"].Count && s.Tick(at.Mods["corrupted"][0], -1, 0) == null && s.Tick(at.Mods["corrupted"][1], -1, 0) == null && k(s, at.Mods["corrupted"][2]) == "one");
            s = fresh("Rings"); var bl = at.Mods["bloodmark"]; s.Tick(bl[0], -1, 0); check("one blood mark", bl.Skip(1).All(m => k(s, m) != null)); s.Ilvl = 1; check("item level 1: high mods locked", at.Mods["normal"].Count(m => k(s, m) == "level") > 0); s.Ilvl = 30; s.Tick(mana, -1, 0); check("best tier at item level 30: needs " + mana.T[s.Has(mana).T].Lv, mana.T[s.Has(mana).T].Lv <= 30 && (s.Has(mana).T == 0 || mana.T[s.Has(mana).T - 1].Lv > 30)); check("a tier above the level is refused", s.Tick(mana, 0, 0) != null); s.Ilvl = 5; check("lower level afterwards: says so", s.Wrong().Count == 1);
            s = fresh("Belts"); var tn = at.Mods["normal"].First(m => m.Fam.Contains("Thorns")); s.Tick(tn, -1, 0); var tc = at.Mods["desecrated"].First(m => m.Side == 2 && m.Fam.Contains("Thorns")); check("same family on the other side: no (0 on the market)", k(s, tc) == "dup");
            s = fresh("Helmets_int"); s.Tick(mod("normal", "to maximum Mana", 1), -1, 0); var hy = at.Mods["normal"].Where(m => m.Text[1].Contains("maximum Mana") && m != s.Picks[0].M).ToList(); check("helmet: energy shield + mana together with plain mana: allowed (" + hy.Count + ")", hy.Any(m => k(s, m) == null));
            s = fresh("Ruby"); check("jewel 2 + 2", s.MaxP == 2 && s.MaxS == 2); s.Tick(at.Mods["liquid"].First(m => m.AddS > 0), -1, 0); check("Contempt: a third suffix, a prefix used", s.MaxS == 3 && s.Count(1) == 1); s = fresh("Life_Flasks"); check("flask 1 + 1", s.MaxP == 1 && s.MaxS == 1);
            s = fresh("Body_Armours_int"); var ru = at.Mods["Rune"][0]; s.Tick(ru, -1, 0); s.Has(ru).N = 2; check("two of one rune, " + s.Sock + " sockets", s.Used == 2 && s.Sock == 2 && s.Wrong().Count == 0); s.Has(ru).N = 3; check("three: says so", s.Wrong().Count == 1);
            { int bad = 0, pairs = 0; foreach (var y in modBook.Types) { var q = new ModSim { Type = y, Base = ModSim.First(y) }; var l = y.Mods.SelectMany(x => x.Value).Where(m => m.Sided).ToList(); foreach (var a in l) { q.Picks.Clear(); q.Picks.Add(new ModPick { M = a }); foreach (var b in l) { if (a == b) continue; pairs++; if ((q.Same(b) != null) != a.Fam.Intersect(b.Fam).Any()) bad++; } } } check("every pair of mods of every type: " + pairs + " pairs", bad == 0); }

            // ---- the window
            at = type("Rings"); ModGo("Rings"); ShowMods(); press("tick " + mana.Id); check("a tick in the window", sim.Has(mana) != null && Texts(root).Any(t => t.StartsWith("พรีฟิกซ์ 1/3"))); press("sect 2"); check("essence page: the mana one says what it repeats", Texts(root).Any(t => t.StartsWith("ซ้ำกับ “มานาสูงสุด"))); var em = mod("essence", "to maximum Mana", 1); press("tick " + em.Id); check("ticking it anyway: refused, with the reason", sim.Picks.Count == 1 && Tagged<TextBlock>(root, "mod-say").Text.StartsWith("เลือกไม่ได้: ซ้ำกับ")); Pump(() => false, 100); Save(outBase + "-essence.png");
            press("tick " + mod("perfect_essence", "", 2).Id); press("sect 1"); press("tick " + fc.Id); Save(outBase + "-abyss.png"); press("sect 0"); press("tick " + mod("normal", "to maximum Life", 1).Id); press("row " + str.Id); Pump(() => false, 100); int t2 = 2; press("tier " + t2); check("a tier picked from the open row", sim.Has(str) != null && sim.Has(str).T == t2); press("sect 7"); press("tick " + at.Mods["corrupted"][0].Id); Save(outBase + "-corrupt.png"); press("sect 0"); Pump(() => false, 100); Save(outBase + "-full.png");
            press("abyss " + mana.Id); check("mana as desecrated while there is one already: refused", !sim.Has(mana).Abyss); press("off " + fc.Id); press("abyss " + mana.Id); check("and after that one is gone: works", sim.Has(mana).Abyss); press("kind 6"); check("element button", modKind == 6); Pump(() => false, 100); Save(outBase + "-kind.png"); press("kind 6"); check("again = all", modKind == -1);
            Tagged<TextBox>(root, "mod-find").Text = "มานา ฟื้นฟู"; check("find Thai", ModRows().Count > 0 && ModRows().All(m => m.Text[0].Contains("มานา"))); Tagged<TextBox>(root, "mod-find").Text = "fire resist"; check("find English", ModRows().Count > 0 && ModRows().All(m => m.Hay.Contains("fire"))); Tagged<TextBox>(root, "mod-find").Text = "กกกก"; UpdateLayout(); check("nothing found: says so", Texts(root).Contains("ไม่พบม็อดที่ค้นหา")); press("mod-find-clear");
            press("mod-base"); Pump(() => false, 100); Save(outBase + "-bases.png"); press("base Dusk Ring"); check("base changed", sim.Base.Name == "Dusk Ring" && sim.MaxP == 4 && modPage == 0); Save(outBase + "-dusk.png"); press("mod-en"); Pump(() => false, 100); Save(outBase + "-en.png"); press("mod-th"); press("mod-type"); Pump(() => false, 100); Save(outBase + "-types.png");
            { var was = Newtype(sim); press("type Body_Armours_int"); check("another type", sim.Type.Id == "Body_Armours_int" && sim.Picks.Count == 0); press("sect 8"); press("tick " + sim.Type.Mods["Rune"][0].Id); press("more " + sim.Type.Mods["Rune"][0].Id); check("a rune twice", sim.Used == 2); Pump(() => false, 100); Save(outBase + "-rune.png"); SaveState(); modSims = new Dictionary<string, object>(); sim = null; modType = "x"; LoadState(); ox = oy = -20000; ShowMods(); check("remembered in the file", sim.Type.Id == "Body_Armours_int" && sim.Used == 2); press("mod-type"); press("type Rings"); check("and the ring is as it was left", Newtype(sim) == was && was != ""); press("ล้าง"); check("cleared", sim.Picks.Count == 0); }

            // ---- real items copied from the game
            if (real != "") foreach (var f in Directory.GetFiles(real, "*-adv.txt"))
            {
                var raw = File.ReadAllText(f, Encoding.UTF8); var r = ModScan.Read(modBook, raw); int want = Regex.Matches(raw, "(?m)^\\{ (ม็อดพรีฟิกซ์|ม็อดซัฟฟิกซ์|Prefix|Suffix)").Count; var nm = System.IO.Path.GetFileName(f);
                if (r == null) { check(nm + ": not read", want == 0); continue; } string tiers = ""; int ti = 0; foreach (Match h in Regex.Matches(raw, "(?m)^\\{ ม็อด(พรีฟิกซ์|ซัฟฟิกซ์) \"[^\"]*\" \\(อันดับ: (\\d+)\\)")) { if (r.Unknown.Count == 0 && ti < r.Mods.Count && r.Mods[ti].T + 1 != int.Parse(h.Groups[2].Value)) tiers += " tier " + h.Groups[2].Value + "→" + (r.Mods[ti].T + 1) + " " + r.Mods[ti].Text; ti++; }
                check(nm + ": " + r.Type.Id + " / " + (r.Base == null ? "?" : r.Base.Name) + ", level " + r.Ilvl + ", " + r.Mods.Count + "/" + want + (r.Unknown.Count > 0 ? " NOT FOUND " + string.Join(" | ", r.Unknown) : "") + tiers, r.Mods.Count == want && r.Base != null);
                var q = new ModSim { Type = r.Type, Base = r.Base }; r.Into(q); foreach (var p in q.Picks.ToList()) { q.Picks.Remove(p); string kd; var why = q.Why(p.M, 0, out kd); if (why != null) log.AppendLine("FAIL  the rules forbid a real item: " + nm + " " + p.M.Text[1] + " — " + why); q.Picks.Add(p); } if (q.Wrong().Count > 0) log.AppendLine("FAIL  real item, but: " + nm + " " + string.Join(", ", q.Wrong()));
            }
            if (real != "") { var f = Directory.GetFiles(real, "*-adv.txt")[0]; ModItem(File.ReadAllText(f, Encoding.UTF8)); check("a scan turns the open card to its type and marks " + modScan.Mods.Count, sim.Type == modScan.Type && Tagged<Border>(root, "mine") != null); Pump(() => false, 100); Save(outBase + "-scan.png"); press("ใส่ม็อดของชิ้นที่สแกน"); check("taken over", sim.Picks.Count == modScan.Mods.Count && sim.Base == modScan.Base && sim.Ilvl == modScan.Ilvl);
                { var two = "ชนิดไอเทม: แหวน\nความหายาก: แรร์\nX Y\nTwo-Stone Ring\n--------\nเลเวลไอเทม: 70\n--------\n{ ม็อดแฝง }\n" ; var ts = type("Rings").Bases.Where(b => b.Name == "Two-Stone Ring").ToList(); check("Two-Stone Ring: the right one of " + ts.Count, ts.Count > 1 && ts.All(b => ModScan.Read(modBook, two + Regex.Replace(b.Imp[0][0], @"\(.*?\)", "14(12-16)") + "\n--------\n").Base == b)); } Pump(() => false, 100); Save(outBase + "-scan2.png"); ShowCalc(); ModItem(File.ReadAllText(f, Encoding.UTF8)); check("another card open: it stays", calc && !modsOn && modRaw != null); ShowMods(); }

            // ---- every type and section: does it draw, does anything stick out
            sw.Restart(); int pages = 0, rows = 0, wide = 0; long slow = 0; var sv0 = Tagged<ScrollViewer>(root, "mod-sim");
            foreach (var y in modBook.Types) { ModGo(y.Id); for (int g = 0; g < ModBook.Groups.Length; g++) { if (!ModBook.Sects[g].Any(c => y.Mods.ContainsKey(c))) continue; modGroup = g; long t0 = sw.ElapsedMilliseconds; ShowMods(); slow = Math.Max(slow, sw.ElapsedMilliseconds - t0); pages++; rows += ModRows().Count; if (ActualWidth > ModW + 40) { wide++; log.AppendLine("wide: " + y.Id + " " + g + " " + ActualWidth); } } }
            check(pages + " pages, " + rows + " rows, slowest " + slow + " ms, all " + sw.ElapsedMilliseconds + " ms", wide == 0 && rows == modBook.Types.Sum(y => y.Mods.Where(c => c.Key != "").Sum(c => c.Value.Count)));
            Hide(); return (log.ToString().Contains("FAIL") ? "FAIL\r\n" : "ok\r\n") + log;
        }
        static string Newtype(ModSim s) { return new JavaScriptSerializer().Serialize(s.Save()); }
    }
}
