"""Suivi des agents : fenêtre de tableau de bord + commandes pour mettre à jour l'état.

  python tools/agents.py window                         ouvre la fenêtre (se rafraîchit toute seule)
  python tools/agents.py set <id> <pourcent> "<étape>"  [--role "<rôle>"]
  python tools/agents.py msg <de> <à> "<texte>"         message entre agents (affiché dans la fenêtre)

Les états sont dans <dépôt principal>/.superpowers/agents/ (un JSON par agent + messages.jsonl).
Le dossier est fixe pour que les agents travaillant dans d'autres copies (worktrees) écrivent au même endroit.
"""
import json
import os
import sys
import time

DIR = r"C:\Users\utilisateur\Documents\0VRFPS\.superpowers\agents"
MSGS = os.path.join(DIR, "messages.jsonl")


def now():
    return time.strftime("%H:%M:%S")


def cmd_set(args):
    aid, pct, step = args[0], int(float(args[1])), args[2]
    role = None
    if "--role" in args:
        role = args[args.index("--role") + 1]
    os.makedirs(DIR, exist_ok=True)
    path = os.path.join(DIR, aid + ".json")
    state = {}
    if os.path.exists(path):
        try:
            with open(path, encoding="utf-8") as f:
                state = json.load(f)
        except Exception:
            state = {}
    state.update({"id": aid, "percent": max(0, min(100, pct)), "step": step, "updated": now()})
    if role:
        state["role"] = role
    tmp = path + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(state, f, ensure_ascii=False)
    os.replace(tmp, path)


def cmd_msg(args):
    os.makedirs(DIR, exist_ok=True)
    with open(MSGS, "a", encoding="utf-8") as f:
        f.write(json.dumps({"time": now(), "from": args[0], "to": args[1], "text": args[2]}, ensure_ascii=False) + "\n")


def load():
    agents, msgs = [], []
    if os.path.isdir(DIR):
        for name in sorted(os.listdir(DIR)):
            if name.endswith(".json"):
                try:
                    with open(os.path.join(DIR, name), encoding="utf-8") as f:
                        agents.append(json.load(f))
                except Exception:
                    pass
        if os.path.exists(MSGS):
            with open(MSGS, encoding="utf-8") as f:
                for line in f.readlines()[-200:]:
                    try:
                        msgs.append(json.loads(line))
                    except Exception:
                        pass
    agents.sort(key=lambda a: (a.get("id") != "claude", a.get("id", "")))
    return agents, msgs


def cmd_window():
    import tkinter as tk
    from tkinter import ttk

    BG, FG, DIM, ACC = "#16181d", "#e6e6e6", "#8a8f98", "#e8a33d"
    root = tk.Tk()
    root.title("VRFPS — agents")
    root.geometry("760x620")
    root.configure(bg=BG)
    root.attributes("-topmost", True)
    style = ttk.Style(root)
    style.theme_use("clam")
    style.configure("A.Horizontal.TProgressbar", troughcolor="#2a2d34", background=ACC, bordercolor=BG,
                    lightcolor=ACC, darkcolor=ACC)
    style.configure("D.Horizontal.TProgressbar", troughcolor="#2a2d34", background="#4caf50", bordercolor=BG,
                    lightcolor="#4caf50", darkcolor="#4caf50")

    tk.Label(root, text="Agents", bg=BG, fg=FG, font=("Segoe UI", 14, "bold")).pack(anchor="w", padx=12, pady=(10, 4))
    frame = tk.Frame(root, bg=BG)
    frame.pack(fill="x", padx=12)
    total_var = tk.StringVar()
    tk.Label(root, textvariable=total_var, bg=BG, fg=DIM, font=("Segoe UI", 10)).pack(anchor="w", padx=12, pady=(4, 0))
    tk.Label(root, text="Messages entre agents", bg=BG, fg=FG, font=("Segoe UI", 12, "bold")).pack(anchor="w", padx=12, pady=(12, 4))
    log = tk.Text(root, bg="#1e2128", fg=FG, font=("Consolas", 10), relief="flat", height=12, wrap="word")
    log.pack(fill="both", expand=True, padx=12, pady=(0, 12))
    log.tag_config("who", foreground=ACC)
    log.tag_config("time", foreground=DIM)
    rows = {}
    last_msgs = [-1]

    def refresh():
        agents, msgs = load()
        for a in agents:
            aid = a.get("id", "?")
            if aid not in rows:
                r = tk.Frame(frame, bg=BG)
                r.pack(fill="x", pady=4)
                title = tk.Label(r, bg=BG, fg=FG, font=("Segoe UI", 11, "bold"), anchor="w")
                title.pack(fill="x")
                bar_line = tk.Frame(r, bg=BG)
                bar_line.pack(fill="x")
                bar = ttk.Progressbar(bar_line, maximum=100, style="A.Horizontal.TProgressbar")
                bar.pack(side="left", fill="x", expand=True)
                pct = tk.Label(bar_line, bg=BG, fg=FG, width=5, font=("Segoe UI", 10, "bold"))
                pct.pack(side="left", padx=(6, 0))
                step = tk.Label(r, bg=BG, fg=DIM, font=("Segoe UI", 9), anchor="w", justify="left", wraplength=700)
                step.pack(fill="x")
                rows[aid] = (title, bar, pct, step)
            title, bar, pct, step = rows[aid]
            p = a.get("percent", 0)
            title.config(text=f"{aid} — {a.get('role', '')}")
            bar.config(value=p, style="D.Horizontal.TProgressbar" if p >= 100 else "A.Horizontal.TProgressbar")
            pct.config(text=f"{p}%")
            step.config(text=f"{a.get('step', '')}   (màj {a.get('updated', '')})")
        if agents:
            avg = sum(a.get("percent", 0) for a in agents) / len(agents)
            total_var.set(f"Avancement global : {avg:.0f}%  ·  {sum(1 for a in agents if a.get('percent', 0) >= 100)}/{len(agents)} terminés")
        if len(msgs) != last_msgs[0]:
            last_msgs[0] = len(msgs)
            log.config(state="normal")
            log.delete("1.0", "end")
            for m in msgs:
                log.insert("end", f"{m.get('time', '')} ", "time")
                log.insert("end", f"{m.get('from', '?')} → {m.get('to', '?')} : ", "who")
                log.insert("end", m.get("text", "") + "\n")
            log.see("end")
            log.config(state="disabled")
        root.after(1500, refresh)

    refresh()
    root.mainloop()


if __name__ == "__main__":
    if len(sys.argv) < 2:
        print(__doc__)
    elif sys.argv[1] == "window":
        cmd_window()
    elif sys.argv[1] == "set":
        cmd_set(sys.argv[2:])
    elif sys.argv[1] == "msg":
        cmd_msg(sys.argv[2:])
    else:
        print(__doc__)
