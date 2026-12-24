// Allège un maillage (meshoptimizer) : node combattants.mjs entree.bin sortie.bin cible erreur
// entree : nv, nt (int32), positions (3 f), attributs (12 f : normale, uv, 7 poids regroupés), indices (uint32). sortie : indices.
import fs from 'fs'; import { createRequire } from 'module';
const { MeshoptSimplifier: S } = createRequire(process.env.MESHOPT + '/')('meshoptimizer');
await S.ready;
const [, , src, out, target, error] = process.argv;
const b = fs.readFileSync(src), a = b.buffer.slice(b.byteOffset, b.byteOffset + b.length);
const [nv, nt] = new Int32Array(a, 0, 2);
const P = new Float32Array(a, 8, nv * 3), A = new Float32Array(a, 8 + nv * 12, nv * 12), I = new Uint32Array(a, 8 + nv * 60, nt * 3);
const w = [.35, .35, .35, .05, .05, .25, .25, .25, .25, .25, .25, .25];
const [r, e] = S.simplifyWithAttributes(I, P, 3, A, 12, w, null, +target * 3, +error, ['Prune']);
console.log(nt, '->', r.length / 3, 'erreur', e.toFixed(4));
fs.writeFileSync(out, Buffer.from(r.buffer, r.byteOffset, r.byteLength));
