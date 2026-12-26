"""Découpage des mises à jour légères (le même que BlockCutter, Core/UpdateBlocks.cs : ne rien changer ici sans l'y changer aussi).

  zip(sortie, fichiers)      archive ordinaire, où chaque bloc se décompresse seul, et son sommaire <sortie>.blocs
  apk(chemin)                sommaire <chemin>.blocs d'une appli : ses blocs sont pris tels quels dans l'APK
usage en ligne : blocs_maj.py apk <fichier.apk>
"""
import builtins, gzip, hashlib, os, struct, sys, zlib
from concurrent.futures import ThreadPoolExecutor
import numpy as np

SMALLEST, LARGEST, BITS = 8 << 10, 128 << 10, 15
EQUIPE = ThreadPoolExecutor(max(1, min(8, (os.cpu_count() or 2) - 2)))


def _gear():
    g, x, m = [], 2463534242, 0xFFFFFFFF
    for _ in range(256):
        x ^= (x << 13) & m; x ^= x >> 17; x ^= (x << 5) & m
        g.append(x)
    return np.array(g, np.uint32)


GEAR = _gear()


def couper(b):
    """Bornes des blocs de b."""
    a, n, pas = np.frombuffer(b, np.uint8), len(b), 4 << 20

    def marques_de(debut):  # par tranches, avec les 31 octets d'avant
        d = max(0, debut - 31); g = GEAR[a[d:min(n, debut + pas)]]; h = np.zeros(len(g), np.uint32)
        for k in range(min(32, len(g))): h[k:] += g[:len(g) - k] << np.uint32(k)
        ou = np.nonzero((h >> np.uint32(32 - BITS)) == 0)[0] + d
        return ou[ou >= debut]
    marques = list(EQUIPE.map(marques_de, range(0, n, pas)))
    marques = np.concatenate(marques) if marques else np.array([], np.int64)
    bornes = [0]
    while bornes[-1] < n:
        de = bornes[-1]; stop = min(n, de + LARGEST)
        i = np.searchsorted(marques, de + SMALLEST)
        bornes.append(int(marques[i]) + 1 if i < len(marques) and marques[i] < stop else stop)
    return bornes


def _sommaire(sortie, fichiers):
    r = [struct.pack("<Ii", 0x314D4256, len(fichiers))]
    for nom, taille, sha, comprime, blocs in fichiers:
        e = nom.encode()
        r.append(struct.pack("<H", len(e)) + e + struct.pack("<q", taille) + sha + struct.pack("<?i", comprime, len(blocs)))
        r += [cle + struct.pack("<iqi", t, ou, p) for cle, t, ou, p in blocs]
    with open(sortie, "wb") as f: f.write(gzip.compress(b"".join(r), 9, mtime=0))
    return os.path.getsize(sortie)


def _presse(m):
    z = zlib.compressobj(6, zlib.DEFLATED, -15); return len(m), hashlib.sha256(m).digest()[:16], z.compress(m) + z.flush(zlib.Z_FULL_FLUSH)


def zip(sortie, fichiers):
    """fichiers : (nom, octets). Rend la taille de l'archive et celle du sommaire."""
    central, liste, date = [], [], (0, (2026 - 1980) << 9 | 1 << 5 | 1)
    with open(sortie, "wb") as f:
        for nom, b in fichiers:
            e, debut = nom.encode(), f.tell()
            bornes, blocs, corps = couper(b), [], 0
            ou = debut + 30 + len(e); f.write(b"\0" * (30 + len(e)))
            for m, cle, c in EQUIPE.map(_presse, (b[x:y] for x, y in builtins.zip(bornes, bornes[1:]))):
                f.write(c); blocs.append((cle, m, ou + corps, len(c))); corps += len(c)
            f.write(b"\3\0"); corps += 2  # bloc final vide
            crc, taille = zlib.crc32(b), len(b)
            assert max(taille, f.tell()) < 0xFFFFFFFF, "archive trop grosse pour un zip simple"
            f.seek(debut); f.write(struct.pack("<IHHHHHIIIHH", 0x04034B50, 20, 0x800, 8, *date, crc, corps, taille, len(e), 0) + e); f.seek(0, 2)
            central.append(struct.pack("<IHHHHHHIIIHHHHHII", 0x02014B50, 20, 20, 0x800, 8, *date, crc, corps, taille, len(e), 0, 0, 0, 0, 0, debut) + e)
            liste.append((nom, taille, hashlib.sha256(b).digest(), True, blocs))
        ou = f.tell(); f.write(b"".join(central))
        f.write(struct.pack("<IHHHHIIH", 0x06054B50, 0, 0, len(central), len(central), f.tell() - ou, ou, 0))
        taille = f.tell()
    return taille, _sommaire(sortie + ".blocs", liste)


def apk(chemin):
    b = open(chemin, "rb").read(); bornes = couper(b)
    blocs = [(hashlib.sha256(b[x:y]).digest()[:16], y - x, x, y - x) for x, y in builtins.zip(bornes, bornes[1:])]
    return _sommaire(chemin + ".blocs", [("jeu.apk", len(b), hashlib.sha256(b).digest(), False, blocs)])


if __name__ == "__main__":
    assert sys.argv[1] == "apk"; print(sys.argv[2] + ".blocs", apk(sys.argv[2]) >> 10, "Ko")
