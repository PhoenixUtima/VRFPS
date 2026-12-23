// Essai de l'annuaire : node test/essai.mjs [adresse] (par défaut celle de « npm run local »).
import assert from "node:assert/strict";
import { nouveauCode, codeValide, adresseValide } from "../src/regles.js";

for (let i = 0; i < 1000; i++) assert(codeValide(nouveauCode()));
assert(!codeValide("ABC10L"));
assert(adresseValide("un-deux-trois.trycloudflare.com"));
assert(adresseValide("un-deux-trois.z1.trycloudflare.com")); // vu le 2026-12-23
for (const a of ["exemple.fr", "x.trycloudflare.com.mal.fr", "https://x.trycloudflare.com", "x.trycloudflare.com/a", "", null]) assert(!adresseValide(a), String(a));

const base = process.argv[2] ?? "http://127.0.0.1:8787";
const demande = (method, chemin, corps, cle) =>
  fetch(base + chemin, { method, body: corps && JSON.stringify(corps), headers: cle ? { "x-cle": cle } : {} });

assert.equal((await demande("POST", "/parties", { adresse: "exemple.fr" })).status, 400);
let r = await demande("POST", "/parties", { adresse: "un-deux.trycloudflare.com" });
assert.equal(r.status, 201);
const { code, cle } = await r.json();
assert(codeValide(code), code);
r = await demande("GET", "/parties/" + code.toLowerCase());
assert.deepEqual(await r.json(), { adresse: "un-deux.trycloudflare.com" });
assert.equal((await demande("PUT", "/parties/" + code, null, "fausse")).status, 404);
assert.equal((await demande("PUT", "/parties/" + code, null, cle)).status, 200);
assert.equal((await demande("DELETE", "/parties/" + code, null, "fausse")).status, 404);
assert.equal((await demande("DELETE", "/parties/" + code, null, cle)).status, 200);
assert.equal((await demande("GET", "/parties/" + code)).status, 404);
assert.equal((await demande("GET", "/autre")).status, 404);
// En ligne, le frein arrive avec quelques secondes de retard (compteurs de Cloudflare).
let demandes = 0, frein = false;
while (!frein && demandes < 300) { demandes++; frein = (await demande("GET", "/parties/ZZZZZZ")).status === 429; }
assert(frein, "aucune demande freinée sur " + demandes);
console.log(`annuaire : tout est bon, freiné à la demande ${demandes}`);
