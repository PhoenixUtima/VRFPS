"""Ajoute des sons choisis dans candidats.json sans toucher à ceux déjà là.

Usage : python -I tools/sons/ajout.py   (les choix sont ci-dessous ; les autres enregistrements ne sont pas refaits)
"""
import math
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import fetch as f  # noqa: E402

PICKS = {
    "DoorOpen": [400327, 752063], "DoorClose": [455541], "GlassBreak": [221528, 141563, 536763], "WoodBreak": [536777, 164472],
    "JetPass": [420560, 397165], "PlaneDrone": [392486], "Explosion": [220062, 186951], "AirGuns": [854635],
    "DistantBattle": [209769, 879283], "DogBark": [581478, 792440], "CrowCall": [512781, 512780], "NightLoop": [522299], "FireLoop": [181563],
}
LOOPS = {"NightLoop", "FireLoop"}
# Durée gardée, autour du moment le plus fort (s), et fondus.
AROUND = {"JetPass": 11.5, "PlaneDrone": 11.5}
LONGEST = {"DoorOpen": 1.6, "DoorClose": 1.0, "GlassBreak": 2.5, "WoodBreak": 1.2, "AirGuns": 1.5, "DistantBattle": 8.0}


def around(a, seconds):
    step = f.RATE // 4
    levels = [math.sqrt(sum(x * x for x in a[i:i + step]) / step) for i in range(0, len(a) - step, step)]
    top = max(range(len(levels)), key=levels.__getitem__) * step
    n = min(len(a), int(seconds * f.RATE))
    start = max(0, min(len(a) - n, top - n // 2))
    return a[start:start + n]


def one(job):
    sid, n, c = job
    src = f.CACHE / f"{c['fs']}.ogg"
    if not src.exists():
        f.curl(c["preview"], src)
    a = f.decode(src)
    if sid in LOOPS:
        a, how = f.normalize(f.loop(a), 0.7), "boucle 10 s, fondu enchaîné 0,5 s, mono 48 kHz, crête 0.7"
    elif sid in AROUND:
        a = around(a, AROUND[sid])
        k = int(1.5 * f.RATE)
        for i in range(k):
            a[i] *= i / k
            a[len(a) - 1 - i] *= i / k
        a, how = f.normalize(a, 0.89), "passage le plus fort, fondus, mono 48 kHz, crête 0.89"
    else:
        a, how = f.normalize(f.fades(f.trim(a, LONGEST.get(sid, f.MAX_SECONDS)), 0.15), 0.89), "silences coupés, fondus, mono 48 kHz, crête 0.89"
    name = f"{sid}_{n}.wav"
    f.write(f.OUT / name, a)
    return (f"| {name} | {sid} | {c['title']} | {c['user']} | <{c['page']}> | {c['license']} | {how} |", f"{name:22} {len(a) / f.RATE:5.2f} s")


def main():
    f.CACHE.mkdir(parents=True, exist_ok=True)
    known = f.candidates()
    jobs = [(sid, n, known[i]) for sid, ids in PICKS.items() for n, i in enumerate((i for i in ids if i in known), 1)]
    for sid, ids in PICKS.items():
        for i in ids:
            if i not in known:
                print("ABSENT", sid, i)
    with ThreadPoolExecutor(4) as pool:
        done = list(pool.map(one, jobs))
    book = f.OUT / "CREDITS.md"
    old = [l for l in book.read_text(encoding="utf-8").rstrip("\n").split("\n") if not any(l.startswith(f"| {sid}_") for sid in PICKS)]
    book.write_text("\n".join(old + [d[0] for d in done]) + "\n", encoding="utf-8")
    print("\n".join(d[1] for d in done))


main()
