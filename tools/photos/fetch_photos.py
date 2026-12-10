#!/usr/bin/env python3
"""Fotografii reale pentru retetele din seed, luate de pe Wikimedia Commons (licente libere).

  python3 tools/photos/fetch_photos.py candidates <dir>   # cauta variante si face planse de comparat
  python3 tools/photos/fetch_photos.py download  <dir>   # descarca variantele alese din picks.json

queries.json: cheie reteta -> cautari (in ordinea preferintei).
picks.json:   cheie reteta -> indexul variantei alese din <dir>/candidates.json.
Rezultat: seed/photos/<cheie>.jpg + seed/photos/CREDITS.md (autor si licenta pentru fiecare poza).
"""
import html
import io
import json
import re
import sys
import time
import urllib.parse
import urllib.error
import urllib.request
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
API = "https://commons.wikimedia.org/w/api.php"
UA = {"User-Agent": "TastyHubSeedFetcher/1.0 (educational student project)"}
PER_RECIPE = 6
THUMB_W = 330
FINAL_W = 960
BAD = re.compile(r"\.(svg|pdf|tiff?|gif|webm|ogv|djvu)$|logo|map|diagram|menu|label|packag|icon|coat of arms", re.I)


def get(url, tries=4):
    for i in range(tries):
        try:
            with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=40) as r:
                return r.read()
        except urllib.error.HTTPError as e:
            if i == tries - 1:
                raise
            wait = int(e.headers.get("Retry-After") or 0) if e.code == 429 else 0
            time.sleep(max(wait, 5 * (i + 1) ** 2))
        except Exception:
            if i == tries - 1:
                raise
            time.sleep(3 * (i + 1))


def search(query, width):
    q = urllib.parse.urlencode({
        "action": "query", "format": "json", "generator": "search", "gsrnamespace": 6,
        "gsrsearch": f"{query} filetype:bitmap", "gsrlimit": 15, "prop": "imageinfo",
        "iiprop": "url|extmetadata|size|mime", "iiurlwidth": width})
    pages = json.loads(get(f"{API}?{q}")).get("query", {}).get("pages", {})
    out = []
    for p in sorted(pages.values(), key=lambda p: p.get("index", 99)):
        ii = (p.get("imageinfo") or [{}])[0]
        w, h = ii.get("width", 0), ii.get("height", 1)
        if BAD.search(p["title"]) or ii.get("mime") not in ("image/jpeg", "image/png") or w < 640 or not (0.75 <= w / h <= 2.2):
            continue
        m = ii.get("extmetadata", {})
        val = lambda k: re.sub(r"<[^>]+>", "", html.unescape(m.get(k, {}).get("value", ""))).strip()
        out.append({"title": p["title"], "thumb": ii["thumburl"], "page": ii["descriptionurl"],
                    "author": val("Artist") or "necunoscut", "license": val("LicenseShortName") or "vezi pagina",
                    "licenseUrl": m.get("LicenseUrl", {}).get("value", "")})
    return out


def candidates(work: Path):
    queries = json.loads((HERE / "queries.json").read_text())
    work.mkdir(parents=True, exist_ok=True)

    def one(key):
        cache = work / f"{key}.json"
        if cache.exists():
            return key, json.loads(cache.read_text())
        seen, found = set(), []
        for q in queries[key]:
            for c in search(q, THUMB_W):
                if c["title"] not in seen:
                    seen.add(c["title"]); found.append(c)
            if len(found) >= PER_RECIPE:
                break
        found = found[:PER_RECIPE]
        for i, c in enumerate(found):
            try:
                (work / f"{key}__{i}.jpg").write_bytes(get(c["thumb"]))
            except Exception:
                c["thumb"] = None
            time.sleep(0.5)
        cache.write_text(json.dumps(found, ensure_ascii=False))
        return key, found

    allc = {}
    for key in queries:
        allc[key] = one(key)[1]
        print(key, len(allc[key]), flush=True)
    (work / "candidates.json").write_text(json.dumps(allc, ensure_ascii=False, indent=1))
    sheets(work, allc)
    print("fara variante:", [k for k, v in allc.items() if not v])


def sheets(work: Path, allc, rows=10):
    cw, ch, lw = 220, 150, 230
    font = ImageFont.load_default(size=16)
    keys = list(allc)
    for s in range(0, len(keys), rows):
        part = keys[s:s + rows]
        img = Image.new("RGB", (lw + PER_RECIPE * (cw + 4), len(part) * (ch + 4)), "white")
        d = ImageDraw.Draw(img)
        for r, key in enumerate(part):
            y = r * (ch + 4)
            d.text((4, y + 4), f"{s + r}. {key}", fill="black", font=font)
            for i, c in enumerate(allc[key]):
                f = work / f"{key}__{i}.jpg"
                if not c.get("thumb") or not f.exists():
                    continue
                t = Image.open(f).convert("RGB"); t.thumbnail((cw, ch))
                x = lw + i * (cw + 4)
                img.paste(t, (x, y))
                d.rectangle((x, y, x + 22, y + 20), fill="yellow"); d.text((x + 6, y + 1), str(i), fill="black", font=font)
        img.save(work / f"sheet_{s // rows:02d}.jpg", quality=80)


def download(work: Path):
    allc = json.loads((work / "candidates.json").read_text())
    picks = json.loads((HERE / "picks.json").read_text())
    out = ROOT / "seed" / "photos"; out.mkdir(exist_ok=True)
    credits = ["# Surse fotografii", "", "Fotografiile retetelor din seed provin de pe Wikimedia Commons, sub licentele indicate.", "",
               "| Reteta | Fisier | Autor | Licenta |", "|---|---|---|---|"]
    for key, idx in picks.items():
        if idx is None:
            continue
        c = allc[key][idx]
        thumb = re.sub(r"/\d+px-", f"/{FINAL_W}px-", c["thumb"])
        im = Image.open(io.BytesIO(get(thumb))).convert("RGB")
        im.thumbnail((FINAL_W, FINAL_W))
        im.save(out / f"{key}.jpg", quality=82, optimize=True, progressive=True)
        author = c["author"].replace("|", "/").replace("\n", " ")[:80]
        lic = f"[{c['license']}]({c['licenseUrl']})" if c["licenseUrl"] else c["license"]
        credits.append(f"| {key} | [{c['title'][5:]}]({c['page']}) | {author} | {lic} |")
        time.sleep(0.3)
    (out / "CREDITS.md").write_text("\n".join(credits) + "\n")
    print("descarcate:", sum(1 for v in picks.values() if v is not None))


if __name__ == "__main__":
    {"candidates": candidates, "download": download}[sys.argv[1]](Path(sys.argv[2]))
