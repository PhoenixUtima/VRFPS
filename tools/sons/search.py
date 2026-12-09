"""Cherche, pour chaque son de sons.json, des candidats Freesound sous licence CC0.

Usage : python tools/sons/search.py [Id ...]   (sans argument : tous les sons ; résultat dans candidats.json)
Avec des Id, seuls ces sons sont recherchés à nouveau (option --q "mots" pour changer la recherche d'un seul son).
"""
import html
import json
import re
import subprocess
import sys
import time
import urllib.parse
from pathlib import Path

HERE = Path(__file__).resolve().parent
UA = "Mozilla/5.0 (sound-picker)"
CC0 = "creativecommons.org/publicdomain/zero/1.0"
KEEP = 3
EXCLUDE = re.compile(r"\b(loop|pack|multiple|several|burst|sequence|compilation|music|song|beat|voice)\b", re.I)


def get(url):
    r = subprocess.run(["curl", "-sL", "-A", UA, "--max-time", "30", url], capture_output=True)
    time.sleep(1.0)
    return r.stdout.decode("utf-8", "replace")


def attr(block, name):
    m = re.search(name + r'="([^"]*)"', block)
    return html.unescape(m.group(1)) if m else ""


def results(query, pages=2):
    out = []
    for n in range(1, pages + 1):
        out += results_page(query, n)
    return out


def results_page(query, n):
    url = "https://freesound.org/search/?" + urllib.parse.urlencode(
        {"q": query, "f": 'license:"Creative Commons 0"', "page": n})
    page = get(url)
    out = []
    for block in page.split('class="bw-player"')[1:]:
        block = block[:3000]
        sid = attr(block, "data-sound-id")
        if not sid:
            continue
        out.append({
            "fs": int(sid),
            "user": attr(block, "data-username"),
            "title": attr(block, "data-title"),
            "duration": float(attr(block, "data-duration") or 0),
            "downloads": int(attr(block, "data-num-downloads") or 0),
            "preview": attr(block, "data-ogg").replace("-lq.ogg", "-hq.ogg"),
            "wave": attr(block, "data-waveform"),
        })
    return out


def check(c):
    """Relit la page du son : licence CC0 exigée ; ajoute lien et mots-clés."""
    c["page"] = f"https://freesound.org/people/{c['user']}/sounds/{c['fs']}/"
    page = get(c["page"])
    if CC0 not in page:
        return False
    tags = re.findall(r'href="/browse/tags/([^/"]+)/"', page)
    c["tags"] = list(dict.fromkeys(tags))[:8]
    c["license"] = "CC0 1.0"
    return True


def pick(sound, query):
    found = [c for c in results(query) if sound["min"] <= c["duration"] <= sound["max"]
             and not EXCLUDE.search(c["title"])]
    found = sorted(found[:16], key=lambda c: -c["downloads"])
    keep = []
    for c in found:
        if len(keep) == KEEP:
            break
        if check(c):
            keep.append(c)
    return keep


def main(argv):
    sounds = json.loads((HERE / "sons.json").read_text(encoding="utf-8"))
    path = HERE / "candidats.json"
    done = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
    q_override = None
    if "--q" in argv:
        i = argv.index("--q")
        q_override = argv[i + 1]
        argv = argv[:i] + argv[i + 2:]
    wanted = set(argv) or {s["id"] for s in sounds}
    for s in sounds:
        if s["id"] not in wanted:
            continue
        query = q_override or s["q"]
        keep = pick(s, query)
        done[s["id"]] = {"query": query, "candidates": keep}
        print(f"{s['id']:16} {len(keep)}  ({query})", flush=True)
        path.write_text(json.dumps(done, ensure_ascii=False, indent=1), encoding="utf-8")


if __name__ == "__main__":
    main(sys.argv[1:])
