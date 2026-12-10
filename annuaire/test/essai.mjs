// Essai de l'annuaire : node test/essai.mjs [adresse] (par défaut celle de « npm run local »).
import assert from "node:assert/strict";
import { nouveauCode, codeValide, adresseValide } from "../src/regles.js";

for (let i = 0; i < 1000; i++) assert(codeValide(nouveauCode()));
assert(!codeValide("ABC10L"));
assert(adresseValide("un-deux-trois.trycloudflare.com"));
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
let refus = 0;
for (let i = 0; i < 40; i++) if ((await demande("GET", "/parties/ZZZZZZ")).status === 429) refus++;
console.log("annuaire : tout est bon" + (refus ? `, ${refus} demandes freinées sur 40` : ", MAIS aucune demande freinée"));
