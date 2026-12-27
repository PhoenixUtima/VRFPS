using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VRFPS.Core
{
    /// <summary>Zones d'une arme qui se peignent. Toujours ajouter à la fin.</summary>
    public enum PaintZone : byte { Body, Guard, Stock, Magazine, Grip }

    /// <summary>Peinture d'une arme : une teinte et un motif par zone. Tient dans un nombre, qui passe sur le réseau. 0 : d'origine.</summary>
    public readonly struct PaintJob : IEquatable<PaintJob>
    {
        public const int Zones = 5;
        /// <summary>Un octet par zone : teinte sur 5 bits (0 : d'origine), motif sur 3.</summary>
        public readonly ulong Raw;
        public PaintJob(ulong raw) => Raw = raw;

        public int Color(PaintZone z) => (int)(Raw >> ((int)z * 8)) & 31;
        public int Pattern(PaintZone z) => (int)(Raw >> ((int)z * 8 + 5)) & 7;
        /// <summary>Aucune peinture (la forme de la poignée ne compte pas).</summary>
        public bool Bare => (Raw & Paints) == 0;
        const ulong Paints = (1ul << Zones * 8) - 1;
        public PaintJob Unpainted => new PaintJob(Raw & ~Paints);

        /// <summary>Forme de la poignée (3 bits après les zones), puis la petite poignée à l'avant (1 bit).</summary>
        public GripShape Grip => (GripShape)((Raw >> Zones * 8) & 7);
        public bool Fore => (Raw >> Zones * 8 + 3 & 1) != 0;
        public PaintJob With(GripShape shape, bool fore) =>
            new PaintJob((Raw & ~(15ul << Zones * 8)) | (ulong)((int)shape & 7) << Zones * 8 | (fore ? 1ul : 0ul) << Zones * 8 + 3);

        /// <summary>Usure, 0 (neuve) à 15 : seulement de l'apparence. Passe sur le réseau avec la peinture, jamais écrite avec elle.</summary>
        public int Wear => (int)(Raw >> WearAt) & 15;
        const int WearAt = Zones * 8 + 4;
        public PaintJob Worn(int wear) => new PaintJob((Raw & ~(15ul << WearAt)) | (ulong)Math.Max(0, Math.Min(15, wear)) << WearAt);

        public PaintJob With(PaintZone z, int color, int pattern)
        {
            int shift = (int)z * 8;
            ulong one = color <= 0 ? 0ul : (ulong)((color & 31) | ((pattern & 7) << 5));
            return new PaintJob((Raw & ~(255ul << shift)) | (one << shift));
        }

        public bool Equals(PaintJob o) => Raw == o.Raw;
        public override bool Equals(object o) => o is PaintJob p && Equals(p);
        public override int GetHashCode() => Raw.GetHashCode();
    }

    /// <summary>
    /// Ce que le joueur a gagné sur cet appareil : points, achats, équipement de départ, peintures. Un texte simple, une ligne par chose. Une ligne
    /// qu'une version ne connaît pas est gardée telle quelle : rien ne se perd en changeant de version, dans un sens ou dans l'autre.
    /// </summary>
    public sealed class Progress
    {
        const string Title = "VRFPS progression";
        /// <summary>À augmenter si le sens d'une ligne change ; jamais pour un simple ajout.</summary>
        public const int Version = 1;
        public const int MostPoints = 9999999;

        readonly SortedSet<string> _owned = new SortedSet<string>(StringComparer.Ordinal);
        readonly SortedDictionary<string, ulong> _paints = new SortedDictionary<string, ulong>(StringComparer.Ordinal);
        readonly List<string> _unknown = new List<string>();

        public int Points { get; private set; }
        /// <summary>Gagnés depuis le début, dépensés ou non.</summary>
        public int Earned { get; private set; }
        public int Matches { get; private set; }
        /// <summary>Équipement de départ choisi ; vide : celui de tout le monde.</summary>
        public string Kit { get; private set; } = "";
        public IReadOnlyCollection<string> Owned => _owned;

        public bool Owns(string id) => _owned.Contains(id);

        // Cassettes ramassées en ville ; écoutées en entier au moins une fois.
        readonly SortedSet<int> _found = new SortedSet<int>(), _heard = new SortedSet<int>();
        public int CassetteCount => _found.Count;
        public IReadOnlyCollection<int> CassettesFound => _found;
        public bool Found(int cassette) => _found.Contains(cassette);
        public bool Heard(int cassette) => _heard.Contains(cassette);
        public bool Find(int cassette) => cassette > 0 && _found.Add(cassette);
        public bool Hear(int cassette) => _found.Contains(cassette) && _heard.Add(cassette);

        /// <summary>Record du défi de 60 secondes au stand, en difficile.</summary>
        public int Challenge { get; private set; }
        /// <summary>Faux : pas mieux que son record.</summary>
        public bool Beat(int points)
        {
            if (points <= Challenge) return false;
            Challenge = Math.Min(MostPoints, points);
            return true;
        }

        public void Earn(int points)
        {
            Matches++;
            if (points <= 0) return;
            Points = Math.Min(MostPoints, Points + points);
            Earned = Math.Min(MostPoints, Earned + points);
        }

        /// <summary>Faux : déjà à lui, ou pas assez de points.</summary>
        public bool Buy(string id, int price)
        {
            if (string.IsNullOrEmpty(id) || price < 0 || Owns(id) || Points < price) return false;
            Points -= price;
            _owned.Add(id);
            return true;
        }

        public bool Choose(string kit)
        {
            if (!string.IsNullOrEmpty(kit) && !(ShopRules.Find(kit) is Goods g && g.Kind == GoodsKind.Kit && ShopRules.Has(this, g))) return false;
            Kit = kit ?? "";
            return true;
        }

        // Manches où cette arme a tiré.
        readonly SortedDictionary<string, int> _served = new SortedDictionary<string, int>(StringComparer.Ordinal);
        public int Served(string weapon) => _served.TryGetValue(weapon, out int n) ? n : 0;
        public void Serve(string weapon) => _served[weapon] = Math.Min(9999, Served(weapon) + 1);

        /// <summary>L'arme telle qu'on la voit : peinture et usure.</summary>
        public PaintJob Look(string weapon) => Paint(weapon).Worn(ShopRules.WearAfter(Served(weapon)));

        /// <summary>Les armes sont rangées par nom : leur ordre peut changer d'une version à l'autre.</summary>
        public PaintJob Paint(string weapon) => new PaintJob(_paints.TryGetValue(weapon, out var raw) ? raw : 0ul);

        public void SetPaint(string weapon, PaintJob job)
        {
            job = job.Worn(0);
            if (job.Raw == 0) _paints.Remove(weapon); else _paints[weapon] = job.Raw;
        }

        // ---------- Texte ----------

        public string Write()
        {
            var b = new StringBuilder();
            b.Append(Title).Append(' ').Append(Version).Append('\n');
            Line(b, "points", Points);
            Line(b, "gagnes", Earned);
            Line(b, "parties", Matches);
            if (Challenge > 0) Line(b, "defi", Challenge);
            if (Kit != "") b.Append("depart=").Append(Kit).Append('\n');
            foreach (var id in _owned) b.Append("achat=").Append(id).Append('\n');
            // Les quatre premières zones comme avant, la poignée sur sa ligne : une version plus ancienne relit les siennes et garde l'autre.
            foreach (var p in _paints) b.Append("peinture=").Append(p.Key).Append(':').Append(((uint)p.Value).ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var p in _paints) b.Append("poignee=").Append(p.Key).Append(':').Append((p.Value >> 32 & 255).ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var p in _paints) if (p.Value >> 40 != 0) b.Append("forme=").Append(p.Key).Append(':').Append((p.Value >> 40).ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (var s in _served) b.Append("service=").Append(s.Key).Append(':').Append(s.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (int n in _found) Line(b, _heard.Contains(n) ? "ecoutee" : "cassette", n);
            foreach (var l in _unknown) b.Append(l).Append('\n');
            uint sum = Sum(b.ToString()); // avant d'écrire la dernière ligne
            return b.Append("fin=").Append(sum.ToString(CultureInfo.InvariantCulture)).Append('\n').ToString();
        }

        static void Line(StringBuilder b, string key, int value) => b.Append(key).Append('=').Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');

        /// <summary>Repère un fichier abîmé ou coupé en route (panne de courant).</summary>
        static uint Sum(string text)
        {
            uint h = 2166136261;
            foreach (char c in text) unchecked { h = (h ^ c) * 16777619; }
            return h;
        }

        /// <summary>Null : ce texte n'est pas une progression entière.</summary>
        public static Progress Read(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            text = text.Replace("\r\n", "\n");
            int end = text.LastIndexOf("\nfin=", StringComparison.Ordinal);
            if (!text.StartsWith(Title + " ", StringComparison.Ordinal) || end < 0) return null;
            var body = text.Substring(0, end + 1);
            if (!uint.TryParse(text.Substring(end + 5).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out uint sum) || sum != Sum(body)) return null;
            var p = new Progress();
            bool first = true;
            var grips = new Dictionary<string, uint>(StringComparer.Ordinal);
            var shapes = new Dictionary<string, uint>(StringComparer.Ordinal);
            foreach (var line in body.Split('\n'))
            {
                if (first) { first = false; continue; }
                if (line == "") continue;
                int eq = line.IndexOf('=');
                var key = eq < 0 ? line : line.Substring(0, eq);
                var value = eq < 0 ? "" : line.Substring(eq + 1);
                switch (key)
                {
                    case "points": p.Points = Number(value); break;
                    case "gagnes": p.Earned = Number(value); break;
                    case "parties": p.Matches = Number(value); break;
                    case "defi": p.Challenge = Number(value); break;
                    case "depart": p.Kit = value; break;
                    case "achat": if (value != "") p._owned.Add(value); break;
                    case "peinture":
                        if (Coat(value, out var gun, out uint raw)) p._paints[gun] = raw;
                        break;
                    case "poignee":
                        if (Coat(value, out gun, out raw)) grips[gun] = raw & 255u;
                        break;
                    case "forme":
                        if (Coat(value, out gun, out raw)) shapes[gun] = raw & 15u;
                        break;
                    case "service":
                        if (Coat(value, out gun, out raw) && raw > 0) p._served[gun] = (int)Math.Min(raw, 9999u);
                        break;
                    case "cassette": if (Number(value) > 0) p._found.Add(Number(value)); break;
                    case "ecoutee": if (Number(value) > 0) { p._found.Add(Number(value)); p._heard.Add(Number(value)); } break;
                    default: p._unknown.Add(line); break;
                }
            }
            // Peinte avant que la poignée ait sa zone : elle faisait partie du corps, elle en garde la peinture.
            foreach (var gun in new List<string>(p._paints.Keys))
            {
                ulong grip = grips.TryGetValue(gun, out uint own) ? own : p._paints[gun] & 255ul;
                if ((p._paints[gun] |= grip << 32 | (shapes.TryGetValue(gun, out uint shape) ? (ulong)shape << 40 : 0ul)) == 0) p._paints.Remove(gun);
            }
            foreach (var (id, price) in ShopRules.Refunded) if (p._owned.Remove(id)) p.Points = Math.Min(MostPoints, p.Points + price);
            return p;
        }

        /// <summary>« arme:nombre ».</summary>
        static bool Coat(string value, out string gun, out uint raw)
        {
            int at = value.LastIndexOf(':');
            gun = at > 0 ? value.Substring(0, at) : "";
            raw = 0;
            return at > 0 && uint.TryParse(value.Substring(at + 1), NumberStyles.None, CultureInfo.InvariantCulture, out raw);
        }

        static int Number(string s) => int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? Math.Min(n, MostPoints) : 0;
    }
}
