"""Ciels photographiés (Poly Haven, CC0) : télécharge les .hdr et mesure la place du soleil, l'horizon et l'ambiance (à recopier dans SkyPhotos.cs)."""
import json, os, urllib.request
import numpy as np
OUT = "Assets/VRFPS/Textures/Sky"
SKIES = dict(Dawn="kloppenheim_06_puresky", Noon="kloofendal_48d_partly_cloudy_puresky", Afternoon="table_mountain_2_puresky",
             Dusk="belfast_sunset_puresky", MoonNight="qwantani_moon_noon_puresky", DarkNight="qwantani_night_puresky")
get = lambda u: urllib.request.urlopen(urllib.request.Request(u, headers={"User-Agent": "texture-picker/1.0"}), timeout=90).read()

def read(path):
    b = open(path, "rb").read(); i = b.index(b"\n\n") + 2; j = b.index(b"\n", i); f = b[i:j].split(); h, w = int(f[1]), int(f[3]); p = j + 1
    out = np.zeros((h, w, 4), np.uint8)
    for y in range(h):
        assert b[p] == 2 and b[p+1] == 2; p += 4
        for c in range(4):
            x = 0
            while x < w:
                n = b[p]; p += 1
                if n > 128: out[y, x:x+n-128, c] = b[p]; p += 1; x += n - 128
                else: out[y, x:x+n, c] = np.frombuffer(b, np.uint8, n, p); p += n; x += n
    return out[..., :3] * np.exp2(out[..., 3:].astype(np.float32) - 136)

for when, name in SKIES.items():
    path = f"{OUT}/Sky{when}.hdr"
    if not os.path.exists(path): open(path, "wb").write(get(json.loads(get(f"https://api.polyhaven.com/files/{name}"))["hdri"]["2k"]["hdr"]["url"]))
    a = read(path); h, w, _ = a.shape; l = a @ np.array([.3, .59, .11])
    top = l[:h//2]; y, x = np.unravel_index(top.argmax(), top.shape)
    soft = np.minimum(a, np.percentile(l, 99.0) * 3)
    m = lambda s: [round(float(v), 3) for v in s.reshape(-1, 3).mean(0)]
    print(f"{when:10} u={(x+.5)/w:.4f} hauteur={90-(y+.5)/h*180:.1f} max={l.max():.0f} zenith={m(soft[:h//4])} equateur={m(soft[h//3:h//2])} horizon={m(soft[int(h*.47):h//2])}")
