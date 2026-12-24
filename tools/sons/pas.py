"""Pas plus longs : au choc du talon s'ajoute la pointe qui déroule et crisse, tirée du même enregistrement (CC0, voir docs/da/sources.md).
Repart toujours de l'enregistrement d'origine (git), jamais d'une version déjà allongée. usage : python tools/sons/pas.py"""
import io, subprocess, wave
import numpy as np

ORIGINE = "5997616"
for n in (1, 2, 3):
    f = f"Assets/VRFPS/Audio/Recorded/FootstepGravel_{n}.wav"
    w = wave.open(io.BytesIO(subprocess.check_output(["git", "show", f"{ORIGINE}:{f}"])))
    rate, a = w.getframerate(), np.frombuffer(w.readframes(w.getnframes()), np.int16) / 32768
    slow = np.interp(np.arange(0, len(a) - 1, 0.74), np.arange(len(a)), a)          # la pointe : plus grave, plus étirée
    slow = np.convolve(slow, np.ones(5) / 5, "same")
    at, total = int(0.15 * rate), int(0.72 * rate)
    out = np.zeros(total)
    out[: min(total, len(a))] += a[:total]
    m = min(total - at, len(slow))
    out[at : at + m] += 0.6 * slow[:m] * np.minimum(1, np.arange(m) / (0.02 * rate))
    out *= np.minimum(1, (total - np.arange(total)) / (0.22 * rate))
    out *= np.abs(a).max() / np.abs(out).max()
    with wave.open(f, "wb") as o:
        o.setnchannels(1); o.setsampwidth(2); o.setframerate(rate)
        o.writeframes((out * 32767).astype(np.int16).tobytes())
    print(f, round(len(a) / rate, 2), "->", total / rate, "s")
