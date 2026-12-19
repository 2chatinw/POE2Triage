# Builds the Thai item names for the price compare (17 Dec 2569), from poe2db's English (/us/) and Thai (/th/) pages:
#   data/names-th.json  = {"English name": "Thai name"} for everything the exchange pages list
#   data/runeshape.json = the rewards of "Runeshape Combinations" (in game: ชุดรูปอักขระ) [{en, th, qty:[..]}]
# Run:  python -I tools/make-thai-names.py <work folder for the downloaded pages>   (from the POE2Triage folder)
import re, json, sys, os, html, urllib.request
work = sys.argv[1]; os.makedirs(work, exist_ok=True)
PAGES = ["Stackable_Currency", "Currency_Exchange", "Augment", "Lineage_Supports", "Omen", "Fate_of_the_Vaal", "Map_Fragments",
         "Pinnacle_Keys", "Expedition", "Delirium", "Liquid_Emotions", "Catalysts", "Essence", "Soul_Core", "Talismans",
         "Runes_of_Aldur_league", "Conquerors_of_Wraeclast_items", "Vault_Keys", "Breachstone", "Ritual", "Abyss", "Crafting", "Runeshape_Combinations"]
def page(lang, p):
    f = os.path.join(work, lang + "-" + p + ".html")
    if not os.path.exists(f):
        req = urllib.request.Request("https://poe2db.tw/" + lang + "/" + p, headers={"User-Agent": "Mozilla/5.0"})
        open(f, "wb").write(urllib.request.urlopen(req, timeout=60).read())
    return open(f, encoding="utf-8", errors="ignore").read()
LINK = r'href="(?:/(?:us|th)/)?([^"/?#]+)">(?:<img[^>]*/>)?([^<]+)</a>'
en2th = {}
for p in PAGES:
    try: us, th = page("us", p), page("th", p)
    except Exception as e: print("skip", p, e); continue
    t = {}
    for h, n in re.findall(LINK, th): t.setdefault(h, html.unescape(n).strip())
    for h, n in re.findall(LINK, us):
        n = html.unescape(n).strip()
        if h in t and n not in en2th: en2th[n] = t[h]
# rewards, in page order: a link (then " xN") or a plain <span> (Uncut Support Gem), then the level tag
REW = r'(?:href="[^"/?#]+">(?:<img[^>]*/>)?([^<]+)</a>\s*(?:x(\d+))?\s*|<span>([^<]+))</span>\s*<span class="default small">Lv'
def rewards(s): return [(html.unescape(a or c).strip(), int(q or 1)) for a, q, c in re.findall(REW, s)]
us, th = rewards(page("us", "Runeshape_Combinations")), rewards(page("th", "Runeshape_Combinations"))
if len(us) != len(th): print("WARNING: page lengths differ", len(us), len(th)); th = [(en2th.get(n, n), q) for n, q in us]
out = {}
for (n, q), (tn, _) in zip(us, th):
    base = re.sub(r"\s*\(Level \d+\)$", "", n)
    tn = re.sub(r"\s*\([^)]*\d+\)$", "", tn)
    r = out.setdefault(base, {"en": base, "th": tn, "qty": []})
    if q not in r["qty"]: r["qty"].append(q)
for r in out.values(): r["qty"].sort()
json.dump(en2th, open("data/names-th.json", "w", encoding="utf-8"), ensure_ascii=False, indent=0, sort_keys=True)
json.dump(sorted(out.values(), key=lambda r: r["en"]), open("data/runeshape.json", "w", encoding="utf-8"), ensure_ascii=False, indent=0)
print(len(en2th), "names,", len(out), "runeshape rewards from", len(us), "combinations")
