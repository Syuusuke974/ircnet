"""ASHVEIL — modèle d'équilibrage v0.1.
Génère design/balance.json, la source unique des chiffres du GDD.
Usage : python3 design/balance.py
"""
import json, math, random, pathlib

OUT = pathlib.Path(__file__).with_name("balance.json")
KILLS_PER_MIN = 12          # rythme cible en zone de farm (hordes)

# ---------- Courbe d'XP ----------
def minutes_per_level(L):   # temps de jeu visé pour passer L -> L+1
    return 0.8 * math.exp(L / 68)

def mob_xp(L):
    return round(10 * (1 + L / 8) ** 1.35)

def nice(n):                # arrondi à 2 chiffres significatifs
    if n < 100: return int(round(n))
    p = 10 ** (len(str(int(n))) - 2)
    return int(round(n / p) * p)

xp_rows, cum_min = [], 0.0
for L in range(1, 400):
    req = nice(minutes_per_level(L) * KILLS_PER_MIN * mob_xp(L))
    cum_min += req / (KILLS_PER_MIN * mob_xp(L))
    xp_rows.append({"level": L, "xp_to_next": req, "mob_xp": mob_xp(L),
                    "cum_hours": round(cum_min / 60, 2)})

# ---------- Monstres ----------
def mob_hp(L): return round(50 * (1 + L / 10) ** 1.75)
def def_k(L): return 40 + 10 * L               # constante de mitigation
COMBO_MV = 0.80 + 0.85 + 0.95 + 1.10 + 1.60    # combo complet A1→A5a
PAR_MITIG = 1 - 0.6 / 1.6                      # DEF par = 0.6·K → 37,5 % réduits
monsters = []
for L in (1, 10, 20, 50, 100, 150, 200, 300, 400):
    hp = mob_hp(L)
    monsters.append({"level": L, "hp_normal": hp, "hp_elite": hp * 12,
                     "hp_zone_boss": hp * 120, "hp_world_boss": hp * 1500,
                     "par_atk": round(hp / (COMBO_MV * PAR_MITIG)),
                     "par_def": round(0.6 * def_k(L))})

# ---------- Amélioration +0 → +15 ----------
ENH = {  # palier visé: (taux %, Larmes par essai, perte si échec)
    7: (80, 1, 0), 8: (70, 1, 0), 9: (60, 1, 0),
    10: (50, 2, 0), 11: (42, 2, 0), 12: (35, 2, 0),
    13: (28, 3, 1), 14: (22, 3, 1), 15: (15, 3, 1)}
FERVEUR = 3   # perte : seuls +13→+15 font redescendre d'un palier (plancher +12)
# +3 points de % par échec sur le même palier, remis à 0 au succès

def simulate(protect, runs=20000, seed=7):
    rng = random.Random(seed)
    per_step = {k: 0 for k in ENH}; tot_l = tot_h = tot_a = 0
    for _ in range(runs):
        lvl, ferv = 6, {k: 0 for k in ENH}
        while lvl < 15:
            t = lvl + 1; rate, cost, loss = ENH[t]
            tot_l += cost; per_step[t] += cost; tot_a += 1
            if protect and loss: tot_h += 1
            if rng.random() * 100 < min(100, rate + ferv[t]):
                lvl, ferv[t] = t, 0
            else:
                ferv[t] += FERVEUR
                if loss and not protect: lvl = max(12, lvl - loss)
    return {"larmes": round(tot_l / runs, 1), "coeurs": round(tot_h / runs, 1),
            "essais": round(tot_a / runs, 1),
            "larmes_par_palier": {f"+{k}": round(v / runs, 1) for k, v in per_step.items()}}

LARMES_PAR_HEURE = 60 * KILLS_PER_MIN / 200    # 1 Larme / 200 kills au niveau ≥ 80
enh_free, enh_prot = simulate(False), simulate(True)
for r in (enh_free, enh_prot):
    r["heures_de_farm"] = round(r["larmes"] / LARMES_PAR_HEURE, 1)

# ---------- Butin ----------
RARITY = ["Commun", "Magique", "Rare", "Excellent", "Ancestral", "Mythique"]
LOOT = {
    "Monstre normal (3 % d'objet)": [68, 24, 6.5, 1.4, 0.1, 0],
    "Élite (1 objet garanti)":       [30, 40, 22, 7, 1, 0],
    "Boss de zone (3 objets)":       [0, 30, 45, 20, 4.5, 0.5],
    "Coffre de la Tour, /10 étages": [0, 0, 40, 45, 14, 1],
    "Boss mondial (5 objets)":       [0, 0, 30, 45, 20, 5],
}
def night(w, mult):         # multiplie Rare+ puis renormalise
    raw = [x if i < 2 else x * mult for i, x in enumerate(w)]
    s = sum(raw); return [round(100 * x / s, 2) for x in raw]
loot = {src: {"jour": w, "nuit_x1.5": night(w, 1.5), "lune_rouge_x2.5": night(w, 2.5)}
        for src, w in LOOT.items()}
ELITES_PAR_HEURE = 60 * KILLS_PER_MIN / 40
per_hour = {
    "objets_normaux": round(60 * KILLS_PER_MIN * 0.03, 1),
    "excellents": round(60 * KILLS_PER_MIN * 0.03 * 0.014 + ELITES_PAR_HEURE * 0.07, 2),
    "ancestraux": round(60 * KILLS_PER_MIN * 0.03 * 0.001 + ELITES_PAR_HEURE * 0.01, 3),
}

data = {"xp": xp_rows, "monsters": monsters, "combo_mv": COMBO_MV,
        "enhancement": {"rates": {f"+{k}": v[0] for k, v in ENH.items()},
                        "sans_protection": enh_free, "avec_coeur_de_forge": enh_prot,
                        "larmes_par_heure": LARMES_PAR_HEURE},
        "loot": loot, "loot_per_hour": per_hour}
OUT.write_text(json.dumps(data, ensure_ascii=False, indent=1))

# ---------- Résumé console ----------
for L in (10, 20, 50, 100, 150, 200, 250, 300, 350, 399):
    r = xp_rows[L - 1]; print(f"niv {L:3}: {r['xp_to_next']:>12,} XP  cumul {r['cum_hours']:7.1f} h  mobXP {r['mob_xp']}")
print(json.dumps(monsters, ensure_ascii=False))
print("sans protection", enh_free); print("avec Coeur", enh_prot)
print(json.dumps(loot, ensure_ascii=False)); print(per_hour)
