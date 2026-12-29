# data/waystone.json for the Waystone Regex card (Waystone.cs): every line a waystone can show, Thai + English, and the shortest
# piece of text that is on that line only. Own work: the texts are the game's (trade site stat lists in cache\trade), nothing is copied from poe2.re.
#   python tools\make-waystone.py [folder with th.txt / us.txt = poe2db's Waystones page as text]   (optional: more lines to keep clear of)
import json, os, re, sys
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
def load(n): return json.load(open(os.path.join(R, 'cache', 'trade', n), encoding='utf-8-sig'))
def flat(d): return {e['id']: e['text'] for g in d['result'] for e in g['entries']}
EN, TH = flat(load('stats.json')), flat(load('stats-th.json'))
# English trade text, lowest and highest value (None = no number), how it reads on the item where the trade site turns the sign round
MODS = [
 ('#% maximum Player Resistances', 3, 10, 'neg'), ('#% increased Monster Damage', 5, 24), ('#% less effect of Curses on Monsters', 20, 50), ('#% more Monster Life', 10, 30),
 ('+#% Monster Elemental Resistances', 20, 40), ('Area has patches of Chilled Ground',), ('Area has patches of Ignited Ground',), ('Area has patches of Shocked Ground',),
 ('Monster Damage Penetrates #% Elemental Resistances', 6, 16), ('Monster have #% increased Elemental Ailment Application', 60, 130), ('Monsters are Armoured',), ('Monsters are Evasive',),
 ('Monsters Break Armour equal to #% of Physical Damage dealt', 15, 45), ('Monsters deal #% of Damage as Extra Chaos', 5, 24), ('Monsters deal #% of Damage as Extra Cold', 5, 24),
 ('Monsters deal #% of Damage as Extra Fire', 5, 24), ('Monsters deal #% of Damage as Extra Lightning', 5, 24), ('Monsters gain #% of maximum Life as Extra maximum Energy Shield', 12, 25),
 ('Monsters have #% chance to inflict Bleeding on Hit', 5, 25), ('Monsters have #% chance to Poison on Hit', 13, 40), ('Monsters have #% increased Accuracy Rating', 10, 50),
 ('Monsters have #% increased Attack, Cast and Movement Speed', 10, 15), ('Monsters have #% increased Critical Hit Chance', 80, 300), ('Monsters have #% increased Stun Buildup', 50, 110),
 ('Monsters have #% increased Stun Threshold', 30, 79), ('Monsters take #% reduced Extra Damage from Critical Hits', 15, 30), ('Players are periodically Cursed with Elemental Weakness',),
 ('Players are periodically Cursed with Enfeeble',), ('Players are periodically Cursed with Temporal Chains',), ('Players gain #% reduced Flask Charges', 20, 35),
 ('Players have #% more Cooldown Recovery Rate', 15, 30, 'less'), ('Players have #% less Recovery Rate of Life and Energy Shield', 20, 40)]
ALSO = {'Monsters have #% increased Critical Hit Chance': 'Monsters have #% Critical Damage Bonus', 'Monsters have #% increased Stun Threshold': 'Monsters have #% increased Ailment Threshold'}   # the mod's second line, shown in the list
PROPS = {'iir': ('ระดับความหายากของไอเทม: ', 'Item Rarity: '), 'pack': ('ขนาดกองมอนสเตอร์: ', 'Pack Size: '), 'mrar': ('ระดับความหายากของมอนสเตอร์: ', 'Monster Rarity: '),
         'eff': ('ประสิทธิภาพของมอนสเตอร์: ', 'Monster Effectiveness: '), 'drop': ('โอกาสดรอปศิลานำทาง: ', 'Waystone Drop Chance: '), 'rev': ('จำนวนสิทธิ์คืนชีพ: ', 'Revives Available: ')}
TAGS = (['ความเสียหาย', 'ธาตุ', 'ไฟ', 'น้ำแข็ง', 'สายฟ้า', 'เคออส', 'กายภาพ', 'โจมตี', 'นักเวท', 'ความเร็ว', 'คริติคอล', 'เจ็บป่วย', 'พลังชีวิต', 'โล่พลังงาน', 'มานา', 'ค่าต้านทาน', 'เกราะ', 'การหลบหลีก'],
        ['Damage', 'Elemental', 'Fire', 'Cold', 'Lightning', 'Chaos', 'Physical', 'Attack', 'Caster', 'Speed', 'Critical', 'Ailment', 'Life', 'Energy Shield', 'Mana', 'Resistance', 'Armour', 'Evasion'])
FIX = (['ชนิดไอเทม: ศิลานำทาง', 'ความหายาก: แรร์', 'ความหายาก: เมจิก', 'ความหายาก: ปกติ', 'ความหายาก: ธรรมดา', 'ศิลานำทาง (ระดับ 15)', 'เลเวลมอนสเตอร์: 79', 'เลเวลไอเทม: 80', 'มีมลทิน', 'ยังไม่ได้ระบุ',
        'ใช้ใน เครื่องเปิดแผนที่ เพื่อเข้าไปยังแผนที่หนึ่ง ศิลานำทางสามารถใช้ได้เพียงครั้งเดียวเท่านั้น', '{ ม็อดพรีฟิกซ์ "" (อันดับ: 1) — ' + ', '.join(TAGS[0]) + ' }', '{ ม็อดซัฟฟิกซ์สามานย์ "" (อันดับ: 1) }'],
       ['Item Class: Waystones', 'Rarity: Rare', 'Rarity: Magic', 'Rarity: Normal', 'Waystone (Tier 15)', 'Monster Level: 79', 'Item Level: 80', 'Corrupted', 'Unidentified',
        'Can be used in a Map Device, allowing you to enter a Map. Waystones can only be used once.', '{ Prefix Modifier "" (Tier: 1) — ' + ', '.join(TAGS[1]) + ' }', '{ Desecrated Suffix Modifier "" (Tier: 1) }'])
DELI = ('ผู้เล่น ในด่าน จะอยู่ใน เดลิเรียม #%', 'Players in Area are #% Delirious')
# short name Thai / English, what the mod pays (eff = Monster Effectiveness, rar = Item Rarity, pack = Pack Size, mrar = Monster Rarity), how many %, + waystone drop chance %.
# From poe2db's Waystones page (29 Dec): the same for every tier and roll, several mods simply add up - --test-waystone checks the sums on real waystones
PAYS = {
 '3376488707':('ค่าต้านสูงสุดของเรา ลดลง', 'Your max resistances lower', 'pack', 10, 25),
 '1890519597':('ดาเมจมอน เพิ่มขึ้น', 'More monster damage', 'mrar', 25, 20),
 '3796523155':('คำสาปใส่มอน ผลลดลง', 'Curses on monsters weaker', 'rar', 10, 10),
 '95249895':  ('เลือดมอน เพิ่มขึ้น', 'More monster life', 'mrar', 23, 15),
 '1054098949':('มอนต้านทานธาตุ', 'Monster elemental resistances', 'rar', 14, 10),
 '349586058': ('พื้นหนาวเย็น', 'Chilled ground', 'rar', 12, 15),
 '133340941': ('พื้นลุกไหม้', 'Ignited ground', 'eff', 15, 15),
 '3477720557':('พื้นช็อค', 'Shocked ground', 'pack', 7, 15),
 '1898978455':('มอนเจาะต้านทานธาตุ', 'Penetrates your elemental res', 'rar', 16, 20),
 '3877264671':('มอนสร้างสถานะเจ็บป่วยธาตุ', 'More elemental ailments', 'rar', 11, 15),
 '2539290279':('มอนหุ้มเกราะ', 'Armoured monsters', 'mrar', 18, 15),
 '2570249991':('มอนหลบหลีก', 'Evasive monsters', 'pack', 6, 15),
 '1879340377':('มอนหักเกราะเรา', 'Breaks your armour', 'mrar', 19, 10),
 '2200661314':('มอนเสริมดาเมจ เคออส', 'Extra chaos damage', 'rar', 15, 15),
 '211727':    ('มอนเสริมดาเมจ น้ำแข็ง', 'Extra cold damage', 'rar', 14, 15),
 '92381065':  ('มอนเสริมดาเมจ ไฟ', 'Extra fire damage', 'eff', 16, 15),
 '512071314': ('มอนเสริมดาเมจ สายฟ้า', 'Extra lightning damage', 'pack', 8, 15),
 '2887760183':('มอนมีโล่พลังงาน', 'Monster energy shield', 'rar', 13, 15),
 '2506820610':('มอนทำเลือดไหล', 'Bleeding on hit', 'eff', 13, 10),
 '95221307':  ('มอนทำพิษ', 'Poison on hit', 'pack', 7, 10),
 '1588049749':('มอนแม่นยำขึ้น', 'More monster accuracy', 'pack', 7, 10),
 '3909654181':('มอนตี ร่าย เดิน เร็วขึ้น', 'Faster attack, cast, movement', 'pack', 9, 25),
 '2753083623':('มอนคริติคอล', 'Monster critical hits', 'pack', 9, 15),
 '115425161': ('มอนทำเราสตันง่ายขึ้น', 'More stun buildup on you', 'eff', 13, 15),
 '4101943684':('มอนติดสตันยากขึ้น', 'Harder to stun or afflict', 'eff', 13, 10),
 '337935900': ('มอนโดนคริเบาลง', 'Less crit damage taken', 'mrar', 18, 10),
 '554690751': ('สาป แพ้ธาตุ', 'Cursed: Elemental Weakness', 'rar', 13, 20),
 '2029171424':('สาป หมดเรี่ยวแรง', 'Cursed: Enfeeble', 'eff', 16, 20),
 '1629357380':('สาป โซ่กาลเวลา', 'Cursed: Temporal Chains', 'pack', 8, 20),
 '2549889921':('ชาร์จขวดยา ลดลง', 'Fewer flask charges', 'pack', 7, 15),
 '941368244': ('คูลดาวน์ช้าลง', 'Slower cooldowns', 'rar', 12, 15),
 '4181072906':('เติมเลือดและโล่ ช้าลง', 'Slower life and ES recovery', 'rar', 15, 20)}
COMB = 'ัิีึืฺุู็่้๊๋์ํำๅ'
def sid(en):
    c = [i for i, t in EN.items() if t == en and i.startswith('explicit.')]
    assert len(c) == 1, (en, c); return c[0]
def shown(t, kind, lang):
    if kind == 'neg': return t.replace('#%', '-#%', 1)
    if kind == 'less': return t.replace('เพิ่มขึ้น อีก', 'ลดลง อีก') if lang == 0 else t.replace('more', 'less')
    return t
rows = []
for m in MODS:
    i = sid(m[0]); k = m[3] if len(m) > 3 else ''
    r = {'id': i, 'th': shown(TH[i], k, 0), 'en': shown(EN[i], k, 1)}
    if len(m) > 1: r['lo'], r['hi'] = m[1], m[2]
    if k: r['neg'] = True
    if m[0] in ALSO: j = sid(ALSO[m[0]]); r['th2'], r['en2'] = TH[j], EN[j]
    r['thS'], r['enS'], r['cat'], r['pay'], r['drop'] = PAYS[i.split('_')[1]]
    rows.append(r)
# lines that must not be hit: the 1.0 mods the page does not list (desecrated ones, projectiles ...)
extra = [[], []]
if len(sys.argv) > 1:
    for l, f, a, b in ((0, 'th.txt', 'Desecrated Waystone Mods /19', 'Mods /107'), (1, 'us.txt', 'Desecrated Waystone Mods /19', 'Mods /107')):
        s = open(os.path.join(sys.argv[1], f), encoding='utf-8').read(); s = s[s.rindex(a):]; s = s[:s.index('Level Resist Penalty', 200)]
        extra[l] = [re.sub(r'\s+', ' ', x).strip() for x in re.sub(r'\([^)]*\)|\d+', '0', s).split('\n') if len(x) > 6 and not re.match(r'\s*(map |ground )', x)]
norm = lambda s: re.sub(r'\s+', '', re.sub(r'[\d#+()\-—.]', '', s)).lower()
out = {'mods': [], 'th': {}, 'en': {}}
for l, L in ((0, 'th'), (1, 'en')):
    lines = {('m', n): r[L] for n, r in enumerate(rows)}
    lines.update({('2', n): r[L + '2'] for n, r in enumerate(rows) if L + '2' in r})
    lines.update({('p', k): v[l] + '+0%' for k, v in PROPS.items()}); lines.update({('f', n): t for n, t in enumerate(FIX[l])}); lines['d', 0] = DELI[l]
    known = {norm(t) for t in lines.values()}
    for n, t in enumerate(extra[l]):
        if not any(norm(t) in k or k in norm(t) for k in known if k): lines['x', n] = t
    low = {k: v.lower() for k, v in lines.items()}
    def ok(tok, key, seg):
        if tok != tok.strip() or tok[0] in COMB or tok[-1] in 'เแโใไ' or re.search(r'[#+\\().*%"|!\[\]]', tok): return False
        if len(tok) < 4 + l: return False   # longer than it has to be: easier to read, and safe next to lines this list does not know (rare names are English words)
        if any(lines[key][m.end():m.end() + 1] in tuple(COMB) for m in re.finditer(re.escape(tok), lines[key])): return False   # never cut between a letter and its mark
        return not any(tok.lower() in v for k, v in low.items() if k != key)
    def best(key, seg):   # the shortest piece
        c = [seg[i:j] for i in range(len(seg)) for j in range(i + 4, len(seg) + 1) if ok(seg[i:j], key, seg)]
        return min(c, key=lambda t: (len(t) + ('ำ' in t) * 2, seg.index(t))) if c else None
    def numbered(key, pre, post):
        # pre: token + anything + number, or the token right at the number · post: number + anything + token
        o = []
        t = best(key, pre)
        if t: o.append((len(t) + 2, {'a': t + '.*'}))
        for i in range(len(pre) - 1, -1, -1):
            p = pre[i:]
            if p.strip() and p[0] not in COMB and p[0] != ' ' and not re.search(r'[#\\().*%"|!\[\]]', p.rstrip('+- ')) and not any(p.lower() in v for k, v in low.items() if k != key) and len(p.strip(' +-')) >= 4 + l:
                o.append((len(p), {'a': re.sub(r'([+])', r'\\\1', p)})); break
        t = best(key, post)
        if t: o.append((len(t) + 2, {'b': '.*' + t}))
        assert o, key; return min(o, key=lambda x: x[0])[1]
    for n, r in enumerate(rows):
        seg = r[L].split('#'); parts = [re.sub(r'^%', '', s) for s in seg]
        c = [t for t in (best(('m', n), p) for p in parts) if t]; assert c, r
        r[L + 'T'] = min(c, key=len)
        if 'lo' in r: r[L + 'N'] = numbered(('m', n), seg[0], seg[1][1:] if len(seg) > 1 else '')
    for k, v in PROPS.items(): out[L][k] = best(('p', k), v[l].rstrip(': '))
    t = PROPS['rev'][l]; out[L]['rev'] = min((t[i:] for i in range(len(t) - 5) if t[i] not in COMB + ' ' and not any(t[i:].lower() in v for k, v in low.items() if k != ('p', 'rev'))), key=len)
    out[L]['pack'] = out[L]['pack'] or 'Size:'   # 'pack size' is also in other lines, with no colon
    out[L]['deli'] = ('เดลิเรียม', 'Delirious')[l]
for r in rows: out['mods'].append(r)
json.dump(out, open(os.path.join(R, 'data', 'waystone.json'), 'w', encoding='utf-8', newline='\n'), ensure_ascii=False, indent=0)
for r in rows: print(r['thT'], '|', r.get('thN'), '|', r['enT'], '|', r.get('enN'), '|', r['en'])
assert all(out[L].values()), out
print(out['th'], out['en'])
