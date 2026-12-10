// Annuaire des codes de partie de VRFPS : un code à 6 caractères → l'adresse du pont de l'hôte.
// Rien d'autre n'est gardé, et tout est oublié 10 minutes après les dernières nouvelles de l'hôte.
import { DurableObject } from "cloudflare:workers";
import { nouveauCode, codeValide, adresseValide, OUBLI_MS } from "./regles.js";

const json = (corps, status = 200) =>
  new Response(JSON.stringify(corps), { status, headers: { "content-type": "application/json", "cache-control": "no-store" } });

export class Partie extends DurableObject {
  async lire() {
    const p = await this.ctx.storage.get("partie");
    return p && p.fin > Date.now() ? p : null;
  }

  async garder(partie) {
    partie.fin = Date.now() + OUBLI_MS;
    await this.ctx.storage.put("partie", partie);
    await this.ctx.storage.setAlarm(partie.fin);
  }

  // Faux : ce code sert déjà.
  async ouvrir(adresse, cle) {
    if (await this.lire()) return false;
    await this.garder({ adresse, cle });
    return true;
  }

  async adresse() {
    return (await this.lire())?.adresse ?? null;
  }

  async prolonger(cle) {
    const p = await this.lire();
    if (!p || p.cle !== cle) return false;
    await this.garder(p);
    return true;
  }

  async fermer(cle) {
    const p = await this.lire();
    if (!p || p.cle !== cle) return false;
    await this.ctx.storage.deleteAll();
    return true;
  }

  async alarm() {
    if (!(await this.lire())) await this.ctx.storage.deleteAll();
  }
}

async function corps(request) {
  if (Number(request.headers.get("content-length") ?? 1e9) > 1000) return {};
  try { return (await request.json()) ?? {}; } catch { return {}; }
}

export default {
  async fetch(request, env) {
    const chemin = new URL(request.url).pathname.split("/").filter(Boolean);
    if (chemin[0] !== "parties" || chemin.length > 2) return json({ erreur: "inconnu" }, 404);
    const { success } = await env.LIMITE.limit({ key: request.headers.get("cf-connecting-ip") ?? "local" });
    if (!success) return json({ erreur: "trop de demandes" }, 429);

    if (chemin.length === 1) {
      if (request.method !== "POST") return json({ erreur: "méthode" }, 405);
      const { adresse } = await corps(request);
      if (!adresseValide(adresse)) return json({ erreur: "adresse" }, 400);
      const cle = crypto.randomUUID();
      for (let essai = 0; essai < 5; essai++) {
        const code = nouveauCode();
        if (await env.PARTIES.getByName(code).ouvrir(adresse, cle)) return json({ code, cle }, 201);
      }
      return json({ erreur: "plus de code libre" }, 503);
    }

    const code = chemin[1].toUpperCase();
    if (!codeValide(code)) return json({ erreur: "code" }, 404);
    const partie = env.PARTIES.getByName(code);
    const cle = request.headers.get("x-cle") ?? "";
    switch (request.method) {
      case "GET": {
        const adresse = await partie.adresse();
        return adresse ? json({ adresse }) : json({ erreur: "code" }, 404);
      }
      case "PUT": return (await partie.prolonger(cle)) ? json({}) : json({ erreur: "code" }, 404);
      case "DELETE": return (await partie.fermer(cle)) ? json({}) : json({ erreur: "code" }, 404);
      default: return json({ erreur: "méthode" }, 405);
    }
  },
};
