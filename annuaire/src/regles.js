// Mêmes caractères que JoinCode.cs : ni 0 ni O, ni 1 ni I ni L.
export const ALPHABET = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
export const OUBLI_MS = 10 * 60 * 1000;

export function nouveauCode() {
  let code = "";
  while (code.length < 6) {
    const [b] = crypto.getRandomValues(new Uint8Array(1));
    if (b < 248) code += ALPHABET[b % 31]; // 248 = 8 × 31 : pas de caractère favorisé
  }
  return code;
}

export const codeValide = (c) => typeof c === "string" && c.length === 6 && [...c].every((x) => ALPHABET.includes(x));

// Seulement des ponts Cloudflare temporaires : l'annuaire ne doit pas servir à raccourcir d'autres liens.
export const adresseValide = (a) => typeof a === "string" && a.length < 100 && /^[a-z0-9-]+(\.[a-z0-9-]+)?\.trycloudflare\.com$/.test(a);
