"""Télécharge et traite les sons retenus dans la page de choix.

Usage : python tools/sons/fetch.py "<texte du tour 1>" ["<texte du tour 2>" ...]  (un son repris plus loin remplace le précédent)
Écrit Assets/VRFPS/Audio/Recorded/<SoundId>_<n>.wav (PCM 16 bits, 48 kHz, mono) et CREDITS.md.
Les sons « aucun » sont listés pour un deuxième tour ; les tirs lointains sans choix sont dérivés du tir proche.
"""
import array
import json
import math
import re
import subprocess
import sys
import time
import wave
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
OUT = ROOT / "Assets" / "VRFPS" / "Audio" / "Recorded"
CACHE = ROOT / ".superpowers" / "sons-cache"
RATE = 48000
CC0 = "creativecommons.org/publicdomain/zero/1.0"
UA = "Mozilla/5.0 (sound-picker)"
SILENCE_DB = -50.0
MAX_SECONDS = 12.0          # RecordedSounds.MaxSeconds
SHOT_SECONDS = 3.0
SHORT = {"TargetFall": 1.0, "TargetRaise": 1.0}   # « grincement rapide » : coupé à 1 s, fondu de sortie 0,2 s
FADE = 0.005
PEAK = {"WindLoop": 0.7}    # sinon 0.89 (-1 dBFS), comme SoundCatalog
SILENT = {"WeaponGrab"}     # choix utilisateur : « rien » = aucun son
FAR_OF = {"ShotPistolFar": "ShotPistol", "ShotRifleFar": "ShotRifle",
          "ShotShotgunFar": "ShotShotgun", "ShotSniperFar": "ShotSniper"}
QUIET_OF = {"ShotPistolQuiet": "ShotPistol", "ShotRifleQuiet": "ShotRifle", "ShotSniperQuiet": "ShotSniper"}
WIND_LOOP = 10.0            # durée de la boucle de vent (s)
WIND_XFADE = 0.5


def parse(text):
    picks, again = {}, {}
    for part in text.strip().split(";"):
        if "=" not in part:
            continue
        sid, val = part.split("=", 1)
        sid, val = sid.strip(), val.strip()
        if val.startswith("aucun"):
            again[sid] = val[len("aucun"):].lstrip(":").strip()
        else:
            picks[sid] = [int(x) for x in val.split(",") if x.strip()]
    return picks, again


def candidates():
    data = json.loads((HERE / "candidats.json").read_text(encoding="utf-8"))
    by_fs = {}
    for v in data.values():
        for c in v["candidates"]:
            by_fs[c["fs"]] = c
    return by_fs


def curl(url, dest=None):
    args = ["curl", "-sL", "-A", UA, "--max-time", "60", url]
    if dest:
        args += ["-o", str(dest)]
    r = subprocess.run(args, capture_output=True)
    time.sleep(0.5)
    return r.stdout.decode("utf-8", "replace") if not dest else None


def decode(path):
    r = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"],
                       capture_output=True, check=True)
    a = array.array("f")
    a.frombytes(r.stdout)
    return a


def ffmpeg_filter(samples, filt):
    r = subprocess.run(["ffmpeg", "-v", "error", "-f", "f32le", "-ar", str(RATE), "-ac", "1", "-i", "-",
                        "-af", filt, "-f", "f32le", "-"], input=samples.tobytes(), capture_output=True, check=True)
    a = array.array("f")
    a.frombytes(r.stdout)
    return a


def trim(a, max_seconds):
    thr = 10 ** (SILENCE_DB / 20)
    start = next((i for i, x in enumerate(a) if abs(x) > thr), 0)
    end = len(a)
    while end > start and abs(a[end - 1]) <= thr:
        end -= 1
    start = max(0, start - int(0.002 * RATE))  # garde l'attaque
    end = min(len(a), end + int(0.02 * RATE), start + int(max_seconds * RATE))
    return a[start:end]


def fades(a, fade_out=FADE):
    n_in, n_out = int(FADE * RATE), int(fade_out * RATE)
    for i in range(min(n_in, len(a))):
        a[i] *= i / n_in
    for i in range(min(n_out, len(a))):
        a[len(a) - 1 - i] *= i / n_out
    return a


def normalize(a, peak):
    m = max((abs(x) for x in a), default=0.0)
    if m > 1e-6:
        g = peak / m
        for i in range(len(a)):
            a[i] *= g
    return a


def loop(a):
    """Boucle sans raccord : les WIND_XFADE dernières secondes se fondent dans le début."""
    n, x = int(WIND_LOOP * RATE), int(WIND_XFADE * RATE)
    skip = min(len(a) - n - x, int(5 * RATE)) if len(a) > n + x else 0
    a = a[skip:skip + n + x]
    out = a[:n]
    for i in range(x):
        t = i / x
        out[i] = a[n + i] * (1 - t) + a[i] * t
    return out


def far(near):
    """Tir lointain : étouffé, un seul écho léger (retour utilisateur : 4 échos trop marqués), fondu de sortie."""
    a = ffmpeg_filter(near, "apad=pad_dur=3,lowpass=f=1400,lowpass=f=2200,"
                            "aecho=0.8:0.9:420:0.3,atrim=duration=3.2,"
                            "afade=t=out:st=0.4:d=2.8")
    return a


def quiet(near):
    """Tir avec silencieux : le même coup, étouffé, sans écho, éteint en un quart de seconde."""
    top = max(range(len(near)), key=lambda i: abs(near[i]))
    a = ffmpeg_filter(near[max(0, top - int(0.004 * RATE)):][:int(0.45 * RATE)], "highpass=f=90,lowpass=f=1700,lowpass=f=3000")
    for i in range(len(a)):
        a[i] *= math.exp(-i / RATE / 0.06)
    return a


def read(path):
    with wave.open(str(path), "rb") as w:
        return array.array("f", (x / 32768 for x in array.array("h", w.readframes(w.getnframes()))))


def write_quiet(near, credits, report):
    if "ShotPistol" in near:  # la mitraillette : même cartouche que le pistolet, plus sèche
        a = ffmpeg_filter(near["ShotPistol"], "asetrate=51840,aresample=48000,highpass=f=110")
        a = array.array("f", (x * math.exp(-max(0.0, i / RATE - 0.05) / 0.22) for i, x in enumerate(a)))
        for sid, b, how in (("ShotSmg", normalize(fades(a, 0.05), 0.89), "un peu plus aigu, extinction plus rapide"),
                            ("ShotSmgFar", normalize(fades(far(a), FADE), 0.89), "idem, passe-bas, un écho léger")):
            write(OUT / f"{sid}_1.wav", b)
            credits.append(f"| {sid}_1.wav | {sid} | dérivé de ShotPistol_1.wav | — | — | CC0 1.0 | {how} |")
            report.append(f"{sid}_1.wav {len(b) / RATE:5.2f} s  dérivé de ShotPistol")
    for sid, base in QUIET_OF.items():
        if base not in near:
            continue
        a = normalize(fades(quiet(near[base]), 0.02), 0.89)
        name = f"{sid}_1.wav"
        write(OUT / name, a)
        credits.append(f"| {name} | {sid} | dérivé de {base}_1.wav | — | — | CC0 1.0 | passe-bas, sans écho, extinction rapide (silencieux) |")
        report.append(f"{name:22} {len(a) / RATE:5.2f} s  dérivé de {base}")


def only_quiet():
    """Les seuls tirs avec silencieux et de la mitraillette, d'après les tirs déjà choisis (rien d'autre n'est refait)."""
    credits, report = [], []
    write_quiet({b: read(OUT / f"{b}_1.wav") for b in QUIET_OF.values()}, credits, report)
    f = OUT / "CREDITS.md"
    old = [l for l in f.read_text(encoding="utf-8").rstrip("\n").split("\n") if "Quiet_1.wav" not in l and "ShotSmg" not in l]
    f.write_text("\n".join(old + credits) + "\n", encoding="utf-8")
    print("\n".join(report))


def write(path, a):
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(array.array("h", (int(round(max(-1.0, min(1.0, x)) * 32767)) for x in a)).tobytes())


def process(sid, src):
    a = decode(src)
    if sid == "WindLoop":
        a = loop(a)
        return normalize(a, PEAK.get(sid, 0.89))
    if sid in SHORT:
        return normalize(fades(trim(a, SHORT[sid]), 0.2), PEAK.get(sid, 0.89))
    a = trim(a, SHOT_SECONDS if sid.startswith("Shot") else MAX_SECONDS)
    a = fades(a, 0.05 if sid.startswith("Shot") else FADE)
    return normalize(a, PEAK.get(sid, 0.89))


def merge(texts):
    picks, again = {}, {}
    for t in texts:
        p, a = parse(t)
        for sid in list(p) + list(a):
            picks.pop(sid, None)
            again.pop(sid, None)
        picks.update(p)
        again.update(a)
    return picks, again


def main(*texts):
    picks, again = merge(texts)
    by_fs = candidates()
    OUT.mkdir(parents=True, exist_ok=True)
    CACHE.mkdir(parents=True, exist_ok=True)
    for f in OUT.glob("*.wav"):
        f.unlink()
    credits, report, refused, near = [], [], [], {}
    for sid, ids in picks.items():
        for n, fs in enumerate(ids, 1):
            c = by_fs.get(fs)
            if not c:
                refused.append(f"{sid} : {fs} inconnu (pas dans candidats.json)")
                continue
            if CC0 not in (curl(c["page"]) or ""):
                refused.append(f"{sid} : {fs} n'est plus CC0, refusé")
                continue
            src = CACHE / f"{fs}.ogg"
            if not src.exists():
                curl(c["preview"], src)
            a = process(sid, src)
            name = f"{sid}_{n}.wav"
            write(OUT / name, a)
            if n == 1:
                near[sid] = a
            how = ("boucle 10 s, fondu enchaîné 0,5 s" if sid == "WindLoop" else "silences coupés, fondus") + \
                  f", mono 48 kHz, crête {PEAK.get(sid, 0.89)}"
            credits.append(f"| {name} | {sid} | {c['title']} | {c['user']} | <{c['page']}> | CC0 1.0 | {how} |")
            report.append(f"{name:22} {len(a) / RATE:5.2f} s  {c['title']}")
    for sid in SILENT:
        if sid in again:
            write(OUT / f"{sid}_1.wav", array.array("f", [0.0] * int(0.05 * RATE)))
            credits.append(f"| {sid}_1.wav | {sid} | (silence) | — | — | — | choix utilisateur : aucun son |")
            report.append(f"{sid + '_1.wav':22}  0.05 s  silence")
            del again[sid]
    for sid, base in FAR_OF.items():
        if sid in picks or base not in near:
            continue
        a = normalize(fades(far(near[base]), FADE), 0.89)
        name = f"{sid}_1.wav"
        write(OUT / name, a)
        credits.append(f"| {name} | {sid} | dérivé de {base}_1.wav | — | — | CC0 1.0 | passe-bas, un écho léger, fondu de sortie |")
        report.append(f"{name:22} {len(a) / RATE:5.2f} s  dérivé de {base}")
        again.pop(sid, None)
    write_quiet(near, credits, report)
    (OUT / "CREDITS.md").write_text(
        "# Sons enregistrés — crédits\n\nSource : Freesound (versions d'écoute HQ), licence CC0 1.0 "
        "(<https://creativecommons.org/publicdomain/zero/1.0/>) relue sur la page de chaque son. "
        "Fichiers produits par `tools/sons/fetch.py`.\n\n"
        "| Fichier | Son du jeu | Titre | Auteur | Page | Licence | Traitement |\n|---|---|---|---|---|---|---|\n"
        + "\n".join(credits) + "\n", encoding="utf-8")
    print("\n".join(report))
    for r in refused:
        print("REFUS", r)
    print("Deuxième tour :", "; ".join(f"{k} ({v or 'sans idée'})" for k, v in again.items()))


if __name__ == "__main__":
    only_quiet() if sys.argv[1:] == ["silencieux"] else main(*sys.argv[1:])
