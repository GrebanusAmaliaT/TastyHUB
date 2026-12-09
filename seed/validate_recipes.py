#!/usr/bin/env python3
"""Valideaza fisierele seed/recipes/*.json fata de dictionarul seed/ingredients.csv.
Utilizare: python3 seed/validate_recipes.py [fisier.json ...]   (fara argumente: toate)
Afiseaza si raportul de acoperire: cele mai folosite 50 de ingrediente trebuie sa apara in >= 5 retete."""
import csv, json, sys, glob, os, collections
HERE = os.path.dirname(os.path.abspath(__file__))
UNITS = {"g","kg","ml","l","lingură","linguriță","cană","bucată","cățel","legătură","felie","praf"}
CATEGORIES = {"Mic dejun","Supe și ciorbe","Feluri principale cu carne","Pește și fructe de mare",
              "Vegetariene și de post","Paste, orez și cereale","Salate","Aperitive și gustări","Deserturi"}
BASIC = {"sare","piper","ulei","apă","zahăr"}
rows = list(csv.DictReader(open(os.path.join(HERE,"ingredients.csv"), encoding="utf-8")))
names = {r["nume"] for r in rows}
files = sys.argv[1:] or sorted(glob.glob(os.path.join(HERE,"recipes","*.json")))
errors = []; keys = {}; titles = {}; usage = collections.Counter(); total = 0
for f in files:
    try: data = json.load(open(f, encoding="utf-8"))
    except Exception as e: errors.append(f"{f}: JSON invalid: {e}"); continue
    for i, r in enumerate(data):
        where = f"{os.path.basename(f)}[{i}] {r.get('title','?')}"
        for fld in ("key","title","category","description","prepMinutes","difficulty","cost","servings","ingredients","steps"):
            if fld not in r: errors.append(f"{where}: lipseste campul {fld}")
        if r.get("category") not in CATEGORIES: errors.append(f"{where}: categorie invalida {r.get('category')}")
        if not isinstance(r.get("prepMinutes"), int) or not 1 <= r["prepMinutes"] <= 600: errors.append(f"{where}: prepMinutes invalid")
        for fld in ("difficulty","cost"):
            if r.get(fld) not in (1,2,3): errors.append(f"{where}: {fld} trebuie 1..3")
        if not isinstance(r.get("servings"), int) or not 1 <= r["servings"] <= 20: errors.append(f"{where}: servings invalid")
        ings = r.get("ingredients", [])
        if len(ings) < 2: errors.append(f"{where}: minim 2 ingrediente")
        if len(r.get("steps", [])) < 1: errors.append(f"{where}: minim 1 pas")
        for s in r.get("steps", []):
            if not isinstance(s, str) or len(s) < 10: errors.append(f"{where}: pas prea scurt: {s!r}")
        seen = set()
        for ing in ings:
            n = ing.get("name")
            if not ing.get("freeText") and n not in names: errors.append(f"{where}: ingredient necunoscut {n!r}")
            if n in seen: errors.append(f"{where}: ingredient duplicat {n!r}")
            seen.add(n)
            q = ing.get("qty")
            if not isinstance(q, (int, float)) or q <= 0: errors.append(f"{where}: cantitate invalida la {n}")
            if ing.get("unit") not in UNITS: errors.append(f"{where}: unitate invalida {ing.get('unit')!r} la {n}")
            if not ing.get("freeText") and not ing.get("optional") and n not in BASIC: usage[n] += 1
        k = r.get("key"); t = r.get("title")
        if k in keys: errors.append(f"{where}: key duplicat {k} (si in {keys[k]})")
        keys[k] = f; 
        if t in titles: errors.append(f"{where}: titlu duplicat {t}")
        titles[t] = f; total += 1
print(f"Retete: {total}, fisiere: {len(files)}")
top = usage.most_common(50)
under = [(n,c) for n,c in top if c < 5]
print("Top 50 ingrediente (principale, fara cele de baza):", ", ".join(f"{n}={c}" for n,c in top))
print("Subacoperite (<5 retete) in top 50:", under or "niciunul")
if errors:
    print(f"\n{len(errors)} ERORI:"); print("\n".join(errors[:200])); sys.exit(1)
print("OK")
