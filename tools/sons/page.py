"""Fabrique tools/sons/choix.html d'après sons.json et candidats.json (page locale, ouverte dans le navigateur)."""
import html
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
AUDIO = ROOT / "Assets" / "VRFPS" / "Audio"

FAMILIES = [
    ("Tirs", lambda i: i.startswith("Shot")),
    ("Mécanique des armes", lambda i: i.startswith(("Mag", "Slide", "Charging", "Shell", "Pump", "Bolt", "Dry", "Fire", "Casing"))),
    ("Cibles et impacts", lambda i: i.startswith(("Steel", "Target", "Impact"))),
    ("Interface, viseurs, prise de l'arme", lambda i: i.startswith(("Menu", "Optic", "Weapon"))),
    ("Ambiance", lambda i: True),
]


def current(sound_id):
    """Chemin relatif (depuis la page) du son actuel (synthèse), s'il existe."""
    for f in sorted(AUDIO.glob(f"*/{sound_id}_1.wav")):
        if f.parent.name != "Recorded":
            return "../../" + f.relative_to(ROOT).as_posix()
    return None


def esc(s):
    return html.escape(str(s), quote=True)


def section(s, cands):
    sid = s["id"]
    cur = current(sid)
    rows = []
    for c in cands:
        tags = ", ".join(c.get("tags", []))
        rows.append(f"""
      <label class="cand">
        <input type="checkbox" data-sound="{sid}" value="{c['fs']}">
        <div class="meta">
          <div class="title">{esc(c['title'])} <span class="dim">— {esc(c['user'])}, {c['duration']:.1f} s</span></div>
          <img class="wave" src="{esc(c['wave'])}" alt="" loading="lazy">
          <audio controls preload="none" src="{esc(c['preview'])}"></audio>
          <div class="dim small">{esc(tags)} · <a href="{esc(c['page'])}" target="_blank">page Freesound</a> · CC0</div>
        </div>
      </label>""")
    cur_html = (f'<div class="cur">Actuel (synthèse) : <audio controls preload="none" src="{esc(cur)}"></audio></div>'
                if cur else "")
    return f"""
  <section id="{sid}">
    <h3>{esc(s['fr'])} <span class="dim small">{sid}</span></h3>
    {cur_html}
    {''.join(rows)}
    <label class="none"><input type="checkbox" data-sound="{sid}" value="aucun"> Aucun ne va, cherche autre chose :
      <input type="text" data-idea="{sid}" placeholder="idée de recherche (facultatif)"></label>
  </section>"""


def derived():
    """Tirs lointains déjà fabriqués à partir d'un tir proche : à écouter seulement."""
    rows = [f'<div class="cur">{f.stem.replace("_1", "")} : <audio controls preload="none" '
            f'src="../../{f.relative_to(ROOT).as_posix()}"></audio></div>'
            for f in sorted((AUDIO / "Recorded").glob("Shot*Far_1.wav"))]
    if not rows:
        return ""
    return ("<h2>À écouter : tirs lointains fabriqués</h2><p class=\"dim\">Faits à partir du tir proche choisi "
            "(étouffé, écho qui décroît). Rien à cocher : dis-moi juste s'ils ne vont pas.</p>" + "".join(rows))


def main(only=None):
    sounds = json.loads((HERE / "sons.json").read_text(encoding="utf-8"))
    cands = json.loads((HERE / "candidats.json").read_text(encoding="utf-8"))
    if only:
        sounds = [s for s in sounds if s["id"] in only]
    body = [derived()] if only else []
    left = list(sounds)
    for name, match in FAMILIES:
        group = [s for s in left if match(s["id"])]
        left = [s for s in left if s not in group]
        body.append(f"<h2>{esc(name)}</h2>")
        body += [section(s, cands.get(s["id"], {}).get("candidates", [])) for s in group]
        if not group:
            body.pop()
    name = "choix-tour2.html" if only else "choix.html"
    page = (TEMPLATE.replace("{{BODY}}", "\n".join(body)).replace("{{COUNT}}", str(len(sounds)))
            .replace("vrfps-choix-sons", "vrfps-choix-sons-" + name))
    (HERE / name).write_text(page, encoding="utf-8")
    print(f"{name} : {len(sounds)} sons, {sum(len(cands[s['id']]['candidates']) for s in sounds)} candidats")


TEMPLATE = """<!DOCTYPE html>
<html lang="fr"><head><meta charset="utf-8"><title>VRFPS — choix des sons</title>
<style>
 body{font:15px/1.45 system-ui,sans-serif;background:#16181b;color:#e6e6e6;max-width:980px;margin:0 auto;padding:0 20px 120px}
 h1{font-size:22px;margin:24px 0 4px} h2{margin:36px 0 8px;border-bottom:1px solid #333;padding-bottom:4px;color:#9fd3a8}
 h3{font-size:16px;margin:22px 0 6px} section{padding:4px 0 10px;border-bottom:1px solid #24272b}
 .cand{display:flex;gap:10px;align-items:flex-start;padding:8px;border-radius:6px;cursor:pointer}
 .cand:hover{background:#1f2226} .cand input{margin-top:4px;transform:scale(1.3)}
 .cand:has(input:checked){background:#1e3324} .meta{flex:1} .title{font-weight:600}
 .wave{display:block;width:100%;max-width:520px;height:46px;object-fit:fill;filter:invert(1) opacity(.55);margin:4px 0}
 audio{width:100%;max-width:520px;height:32px} .dim{color:#9aa0a6;font-weight:400} .small{font-size:12px}
 .none{display:block;padding:6px 8px;color:#e0b070} .none input[type=text]{width:320px;background:#222;color:#eee;border:1px solid #444;padding:3px 6px}
 .cur{margin:2px 8px 4px;color:#9aa0a6;font-size:13px} .cur audio{height:26px;max-width:360px;vertical-align:middle}
 a{color:#8ab4f8} #bar{position:fixed;left:0;right:0;bottom:0;background:#0e0f11;border-top:1px solid #333;padding:10px 20px;display:flex;gap:14px;align-items:center}
 button{font-size:15px;padding:8px 16px;background:#2f6b3d;color:#fff;border:0;border-radius:6px;cursor:pointer}
 #out{flex:1;font:12px monospace;color:#9aa0a6;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
</style></head><body>
<h1>Choix des sons — VRFPS</h1>
<p class="dim">Pour chaque son du jeu : écoute les candidats (licence CC0, Freesound) et coche ceux qui te plaisent.
Plusieurs cases = plusieurs variantes jouées en alternance. « Aucun » = je cherche autre chose (ton idée m'aide).
Un son sans case cochée garde le son actuel. Tes cases sont gardées si tu fermes la page.
Quand tu as fini : <b>Copier mes choix</b>, puis colle le texte dans la conversation.</p>
{{BODY}}
<div id="bar"><button id="copy">Copier mes choix</button><span id="count"></span><span id="out"></span></div>
<script>
const KEY='vrfps-choix-sons';
const boxes=[...document.querySelectorAll('input[type=checkbox][data-sound]')];
const ideas=[...document.querySelectorAll('input[data-idea]')];
function save(){localStorage.setItem(KEY,JSON.stringify({b:boxes.filter(x=>x.checked).map(x=>x.dataset.sound+':'+x.value),
  i:Object.fromEntries(ideas.map(x=>[x.dataset.idea,x.value]))}));render();}
function load(){try{const s=JSON.parse(localStorage.getItem(KEY)||'{}');const set=new Set(s.b||[]);
  boxes.forEach(x=>x.checked=set.has(x.dataset.sound+':'+x.value));ideas.forEach(x=>x.value=(s.i||{})[x.dataset.idea]||'');}catch(e){}}
function text(){const by={};boxes.filter(x=>x.checked).forEach(x=>(by[x.dataset.sound]??=[]).push(x.value));
  return Object.entries(by).map(([k,v])=>{if(v.includes('aucun')){const i=ideas.find(x=>x.dataset.idea==k).value.trim();
  return k+'=aucun'+(i?':'+i.replace(/[;=]/g,' '):'');}return k+'='+v.join(',');}).join(';');}
function render(){const t=text();document.getElementById('out').textContent=t;
  document.getElementById('count').textContent=new Set(boxes.filter(x=>x.checked).map(x=>x.dataset.sound)).size+' / {{COUNT}} sons choisis';}
boxes.forEach(x=>x.addEventListener('change',save));ideas.forEach(x=>x.addEventListener('input',save));
document.querySelectorAll('audio').forEach(a=>a.addEventListener('play',()=>document.querySelectorAll('audio').forEach(o=>{if(o!==a)o.pause();})));
document.getElementById('copy').onclick=async()=>{const t=text();try{await navigator.clipboard.writeText(t);
  document.getElementById('copy').textContent='Copié !';}catch(e){prompt('Copie ce texte :',t);}
  setTimeout(()=>document.getElementById('copy').textContent='Copier mes choix',1500);};
load();render();
</script></body></html>
"""

if __name__ == "__main__":
    main(set(sys.argv[1:]) or None)
